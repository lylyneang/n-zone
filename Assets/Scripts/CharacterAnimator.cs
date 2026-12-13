// N Zone — CharacterAnimator.cs
// Procedural animation (no rigged model needed), research-driven
// realism pass. Speed/direction are measured from the model root's
// world movement and split into local forward/lateral velocity, so
// it works for the player and steering bots alike, including
// backpedal, strafe and turn-in-place shuffle.
//
// Gait: stride-matched phase (step length from speed, leg amplitude
// from asin(stepLen/2*legLen)) kills foot skating; SignPow-shaped
// leg swing for near-constant stance foot velocity. COM bob is
// lowest at heel strike / highest at mid-stance. Two-part knee
// (loading-response stance bump + swing flexion peaking ~60 deg
// walk / ~100 deg run), ankle roll (toe-up strike, flat stance,
// 35-40 deg plantar-flex toe-off, dorsiflexed swing clearance).
// Pelvis yaw/roll/lateral shift with chest counter-yaw at 65% and
// a phase lag, bladed rifle carry kept. Acceleration pitches the
// torso, hard stops crouch, turns lean in.
//
// Life: per-character seed (own LCG, never touches UnityEngine
// .Random) desynchronises breathing (3.5-4.5 s, chest scale +
// shoulder/gun rise), idle weight shift (summed incommensurate
// sines), saccadic head glances with eyeballs leading the head,
// blinking lids, 3-5% L/R stride asymmetry. Spring secondary
// motion (ponytail / krama tails / backpack) is an underdamped
// spring driven by root acceleration + stride bob. OnFire() adds
// a recoil impulse (muzzle rise decaying in ~90 ms, chest/elbow
// absorb); harmless if gameplay does not call it yet.
//
// Phase convention: legL angle = +amp*SignPow(sin(phase)) with
// +X = leg backward, so left heel strike at phase 3pi/2, left
// mid-stance at 0, left toe-off at pi/2, left mid-swing at pi
// (right leg offset by pi). Knee +X = flexion, ankle +X =
// plantar-flexion, chest +X = forward lean, +Y yaw turns the
// left side forward. Cheap: a few dozen trig calls per character
// per frame, zero allocations in LateUpdate (arrays preallocated
// in Start / on first sight of the assigned parts).
using UnityEngine;

public class CharacterAnimator : MonoBehaviour
{
    public Transform hips, chest, head;
    public Transform armL, armR, foreL, foreR;
    public Transform legL, legR, shinL, shinR;
    public Transform footL, footR;
    public Transform gun;
    // Assigned by CharacterBuilder; all null-safe if unassigned.
    public Transform eyeL, eyeR, lidL, lidR;  // eyeballs + upper lids
    public Transform[] springParts;           // secondary motion parts
    public float[] springStiffness;           // optional per-part k

    // ---- motion state ----
    Vector3 lastPos;
    Vector3 smoothVel;        // world velocity, smoothed
    Vector3 smoothAccel;      // world acceleration, smoothed
    float lastYaw, yawRate;   // deg/s, smoothed
    float smoothSpeed;
    float phase;              // gait cycle, see header convention
    float aim;                // 0 low-ready .. 1 raised carry
    float animTime;           // own clock (pause-safe)
    float dip;                // crouch from hard stop / launch

    // ---- per-character desync seed ----
    uint rngState = 123456789u;
    float breathPeriod = 4f, breathPhase;
    float swaySeed1, swaySeed2;
    float legAsymL = 1f, legAsymR = 1f;

    // ---- head / eyes / blink ----
    float glanceTimer, glanceYaw, glancePitch;
    float glanceTargetYaw, glanceTargetPitch;
    float eyeYaw, eyePitch, microYaw, microPitch, microTimer;
    float blinkTimer = 2f, blinkT = -1f;   // blinkT<0 = not blinking
    bool doubleBlink;

    // ---- recoil ----
    float recoil, recoilVel;  // degrees of muzzle rise

    // ---- captured rest poses (lazy, null-safe) ----
    bool initialized;
    float baseHipsY = 0.95f; bool hipsCaptured;
    Vector3 headBasePos; bool headCaptured;
    Vector3 gunRestPos; bool gunCaptured;
    Quaternion eyeRestL, eyeRestR, lidRestL, lidRestR;
    Vector3 eyeScaleL, eyeScaleR;
    bool eyeLCaptured, eyeRCaptured, lidLCaptured, lidRCaptured;

    // ---- spring secondary motion ----
    Transform[] capturedSprings;
    float[] capturedStiffness;
    Quaternion[] springRestRot;
    Vector2[] springAngle, springVel;   // x = pitch, y = roll (deg)
    float[] springK, springAmp;
    int springCount;

    // Recoil impulse: call on every shot. Stacks for auto fire.
    public void OnFire()
    {
        recoilVel = Mathf.Min(recoilVel + 115f, 340f);
    }

    // ---- v1.5.0 fallback parity with HeroAnimatorDriver ----
    public WeaponType CurrentWeapon { get; private set; } = WeaponType.AR;
    public HeldVisualType CurrentHeldVisualType =>
        HeroAnimatorDriver.HeldClassFor(CurrentWeapon);
    float reloadStart = -10f, reloadDuration = 1f;
    float crouchAmt, proneAmt, aimPitchAmt, adsAmt;
    Vector3 stanceBasePos;
    Quaternion stanceBaseRot = Quaternion.identity;
    bool stanceCaptured;

    // Held gun follows the equipped weapon class (length/bulk
    // scaling of the procedural carbine; hero path uses real
    // per-class models).
    public void SetWeapon(WeaponType type)
    {
        CurrentWeapon = type;
        if (gun == null) return;
        Vector3 s;
        switch (type)
        {
            case WeaponType.Pistol:  s = new Vector3(0.8f, 0.85f, 0.42f); break;
            case WeaponType.Revolver: s = new Vector3(0.85f, 0.9f, 0.52f); break;
            case WeaponType.SMG:     s = new Vector3(0.9f, 0.95f, 0.72f); break;
            case WeaponType.Shotgun: s = new Vector3(1.15f, 1.1f, 0.88f); break;
            case WeaponType.Sniper:  s = new Vector3(0.95f, 1.0f, 1.28f); break;
            case WeaponType.DMR:     s = new Vector3(1.0f, 1.02f, 1.18f); break;
            case WeaponType.LMG:     s = new Vector3(1.28f, 1.22f, 1.14f); break;
            case WeaponType.Ranger:  s = new Vector3(1.05f, 1.05f, 1.04f); break;
            case WeaponType.Carbine: s = new Vector3(0.95f, 0.98f, 0.92f); break;
            default:                 s = Vector3.one; break;
        }
        gun.localScale = s;
    }

    public void OnReload(float duration)
    {
        reloadStart = Time.time;
        reloadDuration = Mathf.Max(0.25f, duration);
    }
    public bool IsReloadPosing =>
        Time.time - reloadStart < reloadDuration;

    public void SetStance(float crouch, float prone)
    {
        if (!stanceCaptured)
        {
            stanceCaptured = true;
            stanceBasePos = transform.localPosition;
            stanceBaseRot = transform.localRotation;
        }
        crouchAmt = crouch; proneAmt = prone;
    }
    public void SetAimPitch(float pitchDeg) =>
        aimPitchAmt = Mathf.Clamp(pitchDeg, -50f, 50f);
    public void SetAds(float ads01) => adsAmt = Mathf.Clamp01(ads01);

    void Start() { EnsureInit(); }

    void EnsureInit()
    {
        if (initialized) return;
        initialized = true;
        lastPos = transform.position;
        lastYaw = transform.eulerAngles.y;
        aim = 0.3f;
        // Seed from instance + spawn position; own LCG so gameplay
        // RNG (bots, seeded variation) is never perturbed.
        uint h = (uint)GetInstanceID() * 2654435761u;
        h ^= (uint)(Mathf.RoundToInt(transform.position.x * 37f) * 73856093);
        h ^= (uint)(Mathf.RoundToInt(transform.position.z * 53f) * 19349663);
        rngState = h == 0u ? 123456789u : h;
        phase = NextFloat() * Mathf.PI * 2f;      // no synchronised stepping
        breathPeriod = 3.5f + NextFloat() * 1.0f; // 3.5-4.5 s
        breathPhase = NextFloat() * Mathf.PI * 2f;
        swaySeed1 = NextFloat() * 20f;
        swaySeed2 = NextFloat() * 20f;
        float asym = 0.015f + NextFloat() * 0.010f; // 3-5% L/R difference
        if (NextFloat() < 0.5f) { legAsymL = 1f + asym; legAsymR = 1f - asym; }
        else { legAsymL = 1f - asym; legAsymR = 1f + asym; }
        glanceTimer = NextFloat() * 2f;
        blinkTimer = 1f + NextFloat() * 4f;
        microTimer = NextFloat();
    }

    float NextFloat()
    {
        rngState = rngState * 1664525u + 1013904223u;
        return (rngState >> 8) * (1f / 16777216f);
    }

    static float SignPow(float x, float p)
    {
        return x >= 0f ? Mathf.Pow(x, p) : -Mathf.Pow(-x, p);
    }

    // Cosine bump: 1 at centre, 0 beyond +-90 deg, shaped by p.
    static float Bump(float cosDiff, float p)
    {
        return cosDiff <= 0f ? 0f : Mathf.Pow(cosDiff, p);
    }

    // Knee flexion for a leg whose cycle angle is u (strike at
    // 3pi/2, mid-stance 0, toe-off pi/2, mid-swing pi): loading
    // stance bump just after strike + early-swing rise + main
    // swing peak just after mid-swing, extending before strike.
    static float KneeFlex(float u, float stanceAmp, float peak)
    {
        float stance = stanceAmp * Bump(Mathf.Cos(u + 0.82f), 2.5f);
        float early = peak * 0.45f * Bump(Mathf.Cos(u - 2.07f), 2f);
        float main = peak * 0.92f * Bump(Mathf.Cos(u - 3.29f), 2f);
        return 3f + stance + early + main;
    }

    // Desired world foot pitch over the cycle: toe-up at strike,
    // flat through stance, plantar-flexed toe-off, dorsiflexed
    // swing clearance. Ankle local angle compensates shin pitch.
    static float FootPitchTarget(float u)
    {
        float toeOff = 38f * Bump(Mathf.Cos(u - 1.57f), 3.5f);
        float swing = 11f * Bump(Mathf.Cos(u - 3.39f), 1.6f);
        float strike = 9f * Bump(Mathf.Cos(u - 4.26f), 2.2f);
        float stance = 4f * Bump(Mathf.Cos(u), 2f);
        return toeOff - swing - strike - stance;
    }

    void CaptureSprings()
    {
        capturedSprings = springParts;
        capturedStiffness = springStiffness;
        springCount = springParts != null ? springParts.Length : 0;
        if (springCount == 0) return;
        springRestRot = new Quaternion[springCount];
        springAngle = new Vector2[springCount];
        springVel = new Vector2[springCount];
        springK = new float[springCount];
        springAmp = new float[springCount];
        for (int i = 0; i < springCount; i++)
        {
            Transform p = springParts[i];
            if (p == null) { springK[i] = 60f; springAmp[i] = 1f; continue; }
            springRestRot[i] = p.localRotation;
            // Name heuristics (once, here): stiff heavy backpack,
            // medium krama tails, soft hair tips.
            string n = p.name;
            float k = 55f, amp = 1f;
            if (n.Contains("Backpack")) { k = 85f; amp = 0.40f; }
            else if (n.Contains("Krama")) { k = 58f; amp = 0.85f; }
            else if (n.Contains("Ponytail3") || n.Contains("HairBack"))
            { k = 42f; amp = 1.15f; }
            else if (n.Contains("Ponytail")) { k = 50f; amp = 1.05f; }
            if (springStiffness != null && i < springStiffness.Length
                && springStiffness[i] > 0f)
                k = Mathf.Clamp(springStiffness[i], 25f, 140f);
            springK[i] = k;
            springAmp[i] = amp;
        }
    }

    void LateUpdate()
    {
        EnsureInit();
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;
        animTime += dt;
        // Stance pose (fallback parity): eased squash/prone tilt.
        if (stanceCaptured && (crouchAmt > 0.001f || proneAmt > 0.001f ||
                               transform.localRotation != stanceBaseRot))
        {
            float cp = crouchAmt * crouchAmt * (3f - 2f * crouchAmt);
            float pp = proneAmt * proneAmt * (3f - 2f * proneAmt);
            transform.localRotation = stanceBaseRot *
                Quaternion.Euler(pp * 84f, 0f, 0f);
            transform.localPosition = stanceBasePos + new Vector3(
                0f, -0.10f * cp + 0.02f * pp, -0.55f * pp);
        }

        // ---- measure root motion, split into local velocity ----
        Vector3 pos = transform.position;
        Vector3 delta = pos - lastPos; delta.y = 0f;
        lastPos = pos;
        Vector3 rawVel = delta / dt;
        float rawSpeed = rawVel.magnitude;
        float yaw = transform.eulerAngles.y;
        float rawYawRate = Mathf.DeltaAngle(lastYaw, yaw) / dt;
        lastYaw = yaw;
        if (rawSpeed > 14f)   // teleport / respawn: no phantom stride
        {
            rawVel = Vector3.zero;
            smoothVel = Vector3.zero;
            smoothAccel = Vector3.zero;
            rawYawRate = 0f;
            yawRate = 0f;
        }
        Vector3 prevVel = smoothVel;
        smoothVel = Vector3.Lerp(smoothVel, rawVel,
                                 1f - Mathf.Exp(-9f * dt));
        Vector3 accelRaw = (smoothVel - prevVel) / dt;
        if (accelRaw.magnitude > 14f)
            accelRaw *= 14f / accelRaw.magnitude;
        smoothAccel = Vector3.Lerp(smoothAccel, accelRaw,
                                   1f - Mathf.Exp(-7f * dt));
        yawRate = Mathf.Lerp(yawRate,
                             Mathf.Clamp(rawYawRate, -540f, 540f),
                             1f - Mathf.Exp(-10f * dt));
        smoothSpeed = smoothVel.magnitude;

        Vector3 fwd3 = transform.forward; fwd3.y = 0f;
        if (fwd3.sqrMagnitude < 0.001f) fwd3 = Vector3.forward;
        fwd3.Normalize();
        Vector3 right3 = Vector3.Cross(Vector3.up, fwd3);
        float velFwd = Vector3.Dot(smoothVel, fwd3);
        float velLat = Vector3.Dot(smoothVel, right3);
        float accelFwd = Vector3.Dot(smoothAccel, fwd3);
        float accelLat = Vector3.Dot(smoothAccel, right3);

        float move = Mathf.Clamp01(smoothSpeed / 1.4f);
        float run = Mathf.Clamp01((smoothSpeed - 1.5f) / 4.5f);
        float gait = Mathf.Clamp01(smoothSpeed / 0.6f);
        float idle = 1f - move;
        // Turn-in-place: shuffle-step when yawing fast at low speed.
        float turnWeight = Mathf.Clamp01((Mathf.Abs(yawRate) - 40f) / 100f)
                         * Mathf.Clamp01(1f - smoothSpeed * 1.1f);
        float gaitEff = Mathf.Max(gait, turnWeight * 0.85f);
        aim = Mathf.Lerp(aim,
                         Mathf.Clamp01(0.3f + 0.7f * move + 0.2f * turnWeight),
                         1f - Mathf.Exp(-5f * dt));

        // ---- stride-matched gait phase (kills foot skating) ----
        float strideMag = Mathf.Sqrt(velFwd * velFwd
                                     + 0.42f * velLat * velLat);
        float stepLen = Mathf.Clamp(0.35f + 0.25f * strideMag, 0.4f, 1.7f);
        float strideSign = velFwd < -0.15f ? -1f : 1f; // backpedal reverses
        phase += Mathf.PI * strideSign * strideMag / stepLen * dt
               + yawRate * Mathf.Deg2Rad * 1.5f * turnWeight * dt;
        if (phase > 12.566f || phase < 0f)
            phase = Mathf.Repeat(phase, Mathf.PI * 2f);
        float sinP = Mathf.Sin(phase), cosP = Mathf.Cos(phase);
        float cos2P = Mathf.Cos(phase * 2f);

        // Direction blending: sagittal swing shrinks when strafing,
        // backpedal runs at ~70% amplitude.
        float fwdRatio = smoothSpeed > 0.05f
            ? Mathf.Abs(velFwd) / smoothSpeed : 1f;
        float sagScale = 0.30f + 0.70f * Mathf.Clamp01(fwdRatio * 1.25f);
        if (velFwd < 0f) sagScale *= 0.72f;
        float strafe = Mathf.Clamp(velLat / 3f, -1f, 1f) * gait;

        // ---- breathing / idle sway (desynchronised) ----
        breathPhase += dt * Mathf.PI * 2f / breathPeriod * (1f + 0.5f * run);
        if (breathPhase > 12.566f)
            breathPhase = Mathf.Repeat(breathPhase, Mathf.PI * 2f);
        float breathe = Mathf.Sin(breathPhase)
                      * Mathf.Lerp(1f, 0.4f, move);
        float sway1 = Mathf.Sin(animTime * 0.43f + swaySeed1);
        float sway2 = Mathf.Sin(animTime * 0.71f + swaySeed2);
        float sway3 = Mathf.Sin(animTime * 1.13f + swaySeed1 * 1.7f);

        // ---- acceleration dynamics ----
        float accelPitch = Mathf.Clamp(accelFwd * 1.15f, -6f, 10f);
        float dipTarget = Mathf.Max(
            Mathf.Clamp01((-accelFwd - 3f) / 5f) * 0.040f,   // hard stop
            Mathf.Clamp01((accelFwd - 4f) / 6f) * 0.015f);   // launch
        dip = Mathf.Lerp(dip, dipTarget, 1f - Mathf.Exp(-8f * dt));
        float turnLean = Mathf.Clamp(
            yawRate * Mathf.Deg2Rad * smoothSpeed * 1.8f, -11f, 11f);

        // ---- recoil spring (~90 ms decay) ----
        recoilVel += (-260f * recoil - 29f * recoilVel) * dt;
        recoil = Mathf.Clamp(recoil + recoilVel * dt, -2f, 9f);

        // ---- legs ----
        float legAmp = Mathf.Asin(Mathf.Clamp(stepLen / 1.84f, 0f, 0.85f))
                     * Mathf.Rad2Deg * gaitEff * sagScale;
        float shaped = SignPow(sinP, 0.85f);
        float legLx = legAmp * legAsymL * shaped;
        float legRx = -legAmp * legAsymR * shaped;
        float kneeScale = gaitEff * (0.6f + 0.4f * sagScale)
                        * (velFwd < 0f ? 0.78f : 1f);
        float kneePeak = Mathf.Lerp(60f, 100f, run) * kneeScale;
        float kneeStance = Mathf.Lerp(15f, 25f, run) * kneeScale;
        float kneeBase = dip * 160f;
        float kneeL = Mathf.Min(KneeFlex(phase, kneeStance,
                                         kneePeak * legAsymL), 118f)
                    + kneeBase + Mathf.Max(0f, -sway1) * 3f * idle;
        float kneeR = Mathf.Min(KneeFlex(phase + Mathf.PI, kneeStance,
                                         kneePeak * legAsymR), 118f)
                    + kneeBase + Mathf.Max(0f, sway1) * 3f * idle;
        // Strafe abduction/adduction: leading leg reaches out,
        // trailing leg adducts across, synced to the cycle.
        float legLz = 1.5f + strafe * (4f - 7f * cosP);
        float legRz = -1.5f + strafe * (4f + 7f * cosP);
        if (legL) legL.localRotation = Quaternion.Euler(legLx, 0f, legLz);
        if (legR) legR.localRotation = Quaternion.Euler(legRx, 0f, legRz);
        if (shinL) shinL.localRotation = Quaternion.Euler(kneeL, 0f, 0f);
        if (shinR) shinR.localRotation = Quaternion.Euler(kneeR, 0f, 0f);
        float ankleL = Mathf.Clamp(
            gaitEff * (FootPitchTarget(phase) - 0.8f * (legLx + kneeL))
            - 2.5f * (1f - gaitEff), -34f, 42f);
        float ankleR = Mathf.Clamp(
            gaitEff * (FootPitchTarget(phase + Mathf.PI)
                       - 0.8f * (legRx + kneeR))
            - 2.5f * (1f - gaitEff), -34f, 42f);
        if (footL) footL.localRotation = Quaternion.Euler(ankleL, 0f, 0f);
        if (footR) footR.localRotation = Quaternion.Euler(ankleR, 0f, 0f);

        // ---- pelvis: bob, lateral shift, yaw, swing-side drop ----
        float bobAmp = Mathf.Lerp(0.020f, 0.035f, run) * gaitEff;
        float crouch = Mathf.Lerp(0.015f, 0.045f, run) * gaitEff + dip;
        float bob = -crouch + bobAmp * cos2P; // low at strike, high mid-stance
        float yawAmp = Mathf.Lerp(6f, 10f, run) * gaitEff
                     * (0.3f + 0.7f * sagScale);
        float hipsYaw = -sinP * yawAmp
                      + Mathf.Clamp(-yawRate * 0.035f, -9f, 9f)
                        * (1f - move * 0.6f);
        float rollAmp = Mathf.Lerp(4.5f, 6.5f, run) * gaitEff;
        float hipsRoll = -cosP * rollAmp - strafe * 3f + turnLean * 0.5f
                       + sway1 * 1.6f * idle;
        float hipsPitch = (2f + 4f * run) * gaitEff
                        + (1f - cos2P) * 1.1f * gaitEff  // strike dip
                        + accelPitch * 0.45f + dip * 60f;
        if (hips)
        {
            if (!hipsCaptured)
            { baseHipsY = hips.localPosition.y; hipsCaptured = true; }
            float shiftX = -cosP * Mathf.Lerp(0.020f, 0.030f, run)
                           * gaitEff * sagScale
                         + strafe * 0.015f
                         + (sway1 * 0.011f + sway2 * 0.006f) * idle;
            float shiftZ = (sway2 * 0.008f + sway3 * 0.004f) * idle
                         - Mathf.Clamp(accelFwd * 0.004f, -0.02f, 0.03f);
            hips.localPosition = new Vector3(
                shiftX, baseHipsY + bob + breathe * 0.003f * idle, shiftZ);
            hips.localRotation = Quaternion.Euler(hipsPitch, hipsYaw, hipsRoll);
        }

        // ---- chest: lean, bladed carry, counter-yaw with lag ----
        float pelvisYawLag = -Mathf.Sin(phase - 0.15f) * yawAmp;
        float reloadT = reloadDuration > 0f
            ? (Time.time - reloadStart) / reloadDuration : 1f;
        float reloadPose = reloadT >= 0f && reloadT < 1f
            ? Mathf.Sin(reloadT * Mathf.PI) : 0f;
        float lean = 2f + 6f * run + 3f * aim + accelPitch
                   + breathe * 0.8f * (1f - 0.75f * adsAmt)
                   - recoil * 0.3f + crouchAmt * 14f - proneAmt * 8f
                   + aimPitchAmt * 0.45f + reloadPose * 6f;
        float chestYaw = 18f * aim - 0.65f * pelvisYawLag
                       + Mathf.Clamp(-yawRate * 0.055f, -13f, 13f)
                         * (1f - move * 0.6f)
                       + recoil * 0.15f;
        float chestRoll = cosP * rollAmp * 0.55f - strafe * 5f
                        + turnLean - sway1 * 1.0f * idle;
        if (chest)
        {
            chest.localRotation = Quaternion.Euler(lean, chestYaw, chestRoll);
            // Visible breathing: chest expands, shoulders/gun rise.
            chest.localScale = new Vector3(
                1f + breathe * 0.019f,
                1f + breathe * 0.009f,
                1f + breathe * 0.025f);
        }

        // ---- head: stabilised, saccadic idle glances ----
        glanceTimer -= dt;
        if (glanceTimer <= 0f)
        {
            glanceTimer = 2f + NextFloat() * 2.5f;
            glanceTargetYaw = (NextFloat() * 2f - 1f) * 26f;
            glanceTargetPitch = (NextFloat() * 2f - 1f) * 7f - 1f;
        }
        float glanceK = 1f - Mathf.Exp(-dt / 0.12f); // fast move, then hold
        glanceYaw = Mathf.Lerp(glanceYaw, glanceTargetYaw, glanceK);
        glancePitch = Mathf.Lerp(glancePitch, glanceTargetPitch, glanceK);
        if (head)
        {
            if (!headCaptured)
            { headBasePos = head.localPosition; headCaptured = true; }
            float headPitch = -lean * 0.55f - hipsPitch * 0.3f
                            + glancePitch * (1f - move * 0.65f)
                            + cos2P * 1.8f * run + breathe * 0.5f
                            - recoil * 0.2f;
            float headYaw = -(hipsYaw + chestYaw) * 0.85f
                          + glanceYaw * (1f - move * 0.78f)
                          + sinP * 1.2f * gaitEff
                          + Mathf.Clamp(yawRate * 0.02f, -6f, 6f) * idle;
            float headRoll = -(hipsRoll + chestRoll) * 0.65f
                           + sway2 * 1.2f * idle;
            head.localRotation = Quaternion.Euler(headPitch, headYaw, headRoll);
            // Counter-translate against bob so gaze stays level.
            head.localPosition = headBasePos + new Vector3(
                0f, -bob * 0.38f + breathe * 0.003f, 0f);
        }

        // ---- eyes: gaze leads the head, micro-saccades, blink ----
        microTimer -= dt;
        if (microTimer <= 0f)
        {
            microTimer = 0.7f + NextFloat() * 1.1f;
            microYaw = (NextFloat() * 2f - 1f) * 3.5f;
            microPitch = (NextFloat() * 2f - 1f) * 2f;
        }
        float eyeTargetYaw = Mathf.Clamp(
            (glanceTargetYaw - glanceYaw) * 1.3f * (1f - move * 0.78f)
            + microYaw, -12f, 12f);
        float eyeTargetPitch = Mathf.Clamp(
            (glanceTargetPitch - glancePitch) * 1.3f * (1f - move * 0.65f)
            + microPitch, -6f, 6f);
        float eyeK = 1f - Mathf.Exp(-dt / 0.045f);
        eyeYaw = Mathf.Lerp(eyeYaw, eyeTargetYaw, eyeK);
        eyePitch = Mathf.Lerp(eyePitch, eyeTargetPitch, eyeK);

        float lidClose = 0f;
        if (blinkT >= 0f)
        {
            blinkT += dt / 0.12f;               // 120 ms blink
            if (blinkT >= 1f)
            {
                blinkT = -1f;
                if (doubleBlink)
                { doubleBlink = false; blinkTimer = 0.24f; }
                else blinkTimer = 2f + NextFloat() * 4f;
            }
            else
            {
                float p = blinkT;
                lidClose = p < 0.4f ? p / 0.4f : 1f - (p - 0.4f) / 0.6f;
                lidClose = lidClose * lidClose * (3f - 2f * lidClose);
            }
        }
        else
        {
            blinkTimer -= dt;
            if (blinkTimer <= 0f)
            {
                blinkT = 0f;
                if (NextFloat() < 0.14f) doubleBlink = true;
            }
        }
        Quaternion eyeRot = Quaternion.Euler(eyePitch, eyeYaw, 0f);
        Quaternion lidRot = Quaternion.Euler(lidClose * 68f, 0f, 0f);
        if (eyeL)
        {
            if (!eyeLCaptured)
            {
                eyeRestL = eyeL.localRotation;
                eyeScaleL = eyeL.localScale;
                eyeLCaptured = true;
            }
            eyeL.localRotation = eyeRestL * eyeRot;
            eyeL.localScale = new Vector3(eyeScaleL.x,
                eyeScaleL.y * (1f - 0.55f * lidClose), eyeScaleL.z);
        }
        if (eyeR)
        {
            if (!eyeRCaptured)
            {
                eyeRestR = eyeR.localRotation;
                eyeScaleR = eyeR.localScale;
                eyeRCaptured = true;
            }
            eyeR.localRotation = eyeRestR * eyeRot;
            eyeR.localScale = new Vector3(eyeScaleR.x,
                eyeScaleR.y * (1f - 0.55f * lidClose), eyeScaleR.z);
        }
        if (lidL)
        {
            if (!lidLCaptured)
            { lidRestL = lidL.localRotation; lidLCaptured = true; }
            lidL.localRotation = lidRestL * lidRot;
        }
        if (lidR)
        {
            if (!lidRCaptured)
            { lidRestR = lidR.localRotation; lidRCaptured = true; }
            lidR.localRotation = lidRestR * lidRot;
        }

        // ---- rifle carry: low-ready -> raised, asymmetric life ----
        // Base angles FK-tuned (barrel on facing, grip at chest,
        // left palm under handguard); only small deltas added.
        float armBob = Mathf.Sin(phase * 2f) * 2.2f * run
                     + breathe * 1.2f;
        float shoulderRise = breathe * 1.1f * (1f - move * 0.7f);
        if (armR) armR.localRotation = Quaternion.Euler(
            Mathf.Lerp(-18f, -29f, aim) + armBob - shoulderRise * 0.8f
                + recoil * 0.35f,
            -22f * aim, -14f - sinP * 2f * move);
        if (foreR) foreR.localRotation = Quaternion.Euler(
            Mathf.Lerp(-46f, -66f, aim) - armBob * 0.5f + recoil * 0.5f,
            0f, 6f);
        if (armL) armL.localRotation = Quaternion.Euler(
            Mathf.Lerp(-28f, -50f, aim) + armBob * 0.8f
                + sinP * 3f * move - shoulderRise * 1.15f,
            4f * aim, Mathf.Lerp(8f, 10f, aim));
        if (foreL) foreL.localRotation = Quaternion.Euler(
            Mathf.Lerp(-42f, -38f, aim) + cosP * 3f * move, 0f, 3f);
        if (gun)
        {
            if (!gunCaptured)
            { gunRestPos = gun.localPosition; gunCaptured = true; }
            // Tiny summed-sine muzzle sway; recoil pitches muzzle up
            // (gun base X is 90, so rise subtracts) and kicks back
            // along the forearm axis (+Y in forearm space).
            float swayPitch = Mathf.Sin(phase * 2f + 0.6f) * 1.6f * run
                + breathe * 0.8f
                + (Mathf.Sin(animTime * 1.93f + swaySeed1) * 0.45f
                   + Mathf.Sin(animTime * 3.07f + swaySeed2) * 0.28f)
                  * (1f - move * 0.55f);
            float swayYaw = (Mathf.Sin(animTime * 1.61f + swaySeed2) * 0.5f
                             + Mathf.Sin(animTime * 2.71f + swaySeed1) * 0.25f)
                            * (1f - move * 0.6f)
                          + sinP * 0.5f * run;
            gun.localRotation = Quaternion.Euler(
                90f - recoil + swayPitch + reloadPose * 22f,
                swayYaw - reloadPose * 10f,
                sinP * 1.3f * run + reloadPose * 8f);
            gun.localPosition = gunRestPos
                + new Vector3(0f, recoil * 0.0028f, 0f);
        }

        // ---- spring secondary motion ----
        if (springParts != capturedSprings
            || springStiffness != capturedStiffness)
            CaptureSprings();
        if (springCount > 0)
        {
            float drivePitch = Mathf.Clamp(accelFwd * 1.7f, -15f, 15f)
                + Mathf.Sin(phase * 2f + 0.9f) * 3.2f * run * gaitEff
                + Mathf.Sin(phase - 0.6f) * 1.8f * gaitEff
                + breathe * 0.7f * idle;
            float driveRoll = Mathf.Clamp(-accelLat * 1.7f, -13f, 13f)
                + Mathf.Clamp(yawRate * Mathf.Deg2Rad * 5.5f, -9f, 9f) * move
                + Mathf.Sin(phase + 0.4f) * 2.0f * gaitEff;
            for (int i = 0; i < springCount; i++)
            {
                Transform p = springParts[i];
                if (p == null) continue;
                float k = springK[i];
                float c = 0.9f * Mathf.Sqrt(k); // zeta 0.45: underdamped
                float sway = Mathf.Sin(animTime * 1.27f + swaySeed1
                                       + i * 1.7f) * 0.8f * idle;
                Vector2 target = new Vector2(
                    (drivePitch + sway) * springAmp[i],
                    driveRoll * springAmp[i]);
                Vector2 a = springAngle[i], v = springVel[i];
                v.x += (k * (target.x - a.x) - c * v.x) * dt;
                v.y += (k * (target.y - a.y) - c * v.y) * dt;
                v.x = Mathf.Clamp(v.x, -260f, 260f);
                v.y = Mathf.Clamp(v.y, -260f, 260f);
                a.x = Mathf.Clamp(a.x + v.x * dt, -22f, 22f);
                a.y = Mathf.Clamp(a.y + v.y * dt, -18f, 18f);
                springAngle[i] = a;
                springVel[i] = v;
                p.localRotation = springRestRot[i]
                    * Quaternion.Euler(a.x, 0f, a.y);
            }
        }
    }
}
