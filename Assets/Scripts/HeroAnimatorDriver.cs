// N Zone — HeroAnimatorDriver.cs
// Drives a licensed-model hero: measures the gameplay root's world
// speed (player CharacterController / bot steering move the parent,
// the model is a child) and feeds the Animator blend tree
// (AimIdle -> Walk -> Run on the "Speed" parameter, m/s).
//
// Held-weapon visuals: the hero's own skinned rifle (grip baked
// into the clips) is replaced, once calibrated, by a lightweight
// original held model per WEAPON (10 distinct silhouettes at true
// relative lengths, wave-3 GUN team), parented to a socket on the
// right-hand bone. Only the equipped weapon is active (<=4 merged
// renderers: metal / polymer / accent / wood), recoloured by the
// equipped gun skin for the player/lobby hero.
// Calibration: on the first near-idle LateUpdate (Animator has
// posed the rig) the socket's world pose is aligned to the
// character's facing at the hand — or copied exactly from the
// procedural hand-parented rifle when that fallback is in use —
// then stored in hand-local space, so from then on the held model
// follows the hand through walk/run/reload/prone/crouch/death and
// the lobby exactly like the skinned rifle did. Until calibration
// succeeds the original rifle stays visible (never a missing or
// double weapon). Recoil/reload pose the socket; the original
// rifle transform still receives the legacy per-type scale so
// existing checks keep observing weapon switching.
//
// Also: spine-distributed aim pitch/yaw, breathing/lean (reduced
// in ADS), analytic two-bone IK (left hand to foregrip, feet to
// ground; distance-tiered, off in prone/death/reload for the
// hand), hit flinch, death fall, stance squash/prone rotation.
// Replaces CharacterAnimator for sculpted heroes; procedural
// fallback models keep using CharacterAnimator.
using System.Collections.Generic;
using UnityEngine;

// Held-model silhouette classes (10 weapons -> 6 models, per-type
// scale/accent/optic variants on top).
public enum HeldVisualType
{
    Pistol, SMG, Rifle, Shotgun, LMG, Marksman
}

public class HeroAnimatorDriver : MonoBehaviour
{
    public Animator animator;
    public Transform chestBone;
    public Transform handBone;
    public GameObject rifle;
    public Transform krama;
    public Transform kramaTail;
    public string heroName = "";
    // Player/lobby heroes wear the equipped gun skin; bots keep
    // the factory look (Kosal bot keeps his neon signature).
    public bool usePlayerGunSkin;
    public string HeldSkinId { get; private set; } = "gun_default";
    public string assetUsed = "";       // FBX actually loaded
    public bool isPlaceholder;          // Sokha standing in for another hero
    public float CurrentSpeed { get; private set; }
    public WeaponType CurrentWeapon { get; private set; } = WeaponType.AR;
    public float RecoilScale = 1f;

    // Bones for aim distribution + IK (assigned by HeroFactory;
    // every use is null-safe so partial rigs degrade gracefully).
    public Transform pelvisBone, spineBone, spine1Bone;
    public Transform neckBone, headBone;
    public Transform upperArmLBone, foreLBone, handLBone;
    public Transform upperArmRBone, foreRBone, handRBone;
    public Transform thighLBone, calfLBone, footLBone;
    public Transform thighRBone, calfRBone, footRBone;
    // True when `rifle` is the hero's own skinned rifle (grip baked
    // into clips); false for the procedural hand-parented rifle,
    // whose world pose calibrates the held socket exactly.
    public bool rifleIsSkinned;

    // ---- held-weapon observable state (tests / integration) ----
    public HeldVisualType CurrentHeldVisualType { get; private set; }
        = HeldVisualType.Rifle;
    public bool HeldVisualCalibrated => heldCalibrated;
    public bool HeldVisualVisible =>
        heldCalibrated && heldSocket != null && heldSocket.gameObject.activeSelf;
    // World muzzle of the held model (FX origin); falls back to a
    // point ahead of the chest before calibration.
    public Vector3 HeldMuzzleWorld => HeldVisualVisible
        ? heldSocket.TransformPoint(new Vector3(0f, 0.05f, heldMuzzleZ))
        : transform.position + Vector3.up * 1.42f + transform.forward * 0.78f;
    public Transform HeldSocket => heldSocket;

    public static HeldVisualType HeldClassFor(WeaponType type)
    {
        switch (type)
        {
            case WeaponType.Pistol:
            case WeaponType.Revolver: return HeldVisualType.Pistol;
            case WeaponType.SMG: return HeldVisualType.SMG;
            case WeaponType.Shotgun: return HeldVisualType.Shotgun;
            case WeaponType.LMG: return HeldVisualType.LMG;
            case WeaponType.DMR:
            case WeaponType.Sniper: return HeldVisualType.Marksman;
            default: return HeldVisualType.Rifle; // AR/Ranger/Carbine
        }
    }
    // Velocity contract (secret-team animation research): actual
    // local velocity + turn rate feed animation, not input intent.
    public float MoveX { get; private set; }
    public float MoveZ { get; private set; }
    public float TurnRate { get; private set; }
    float aimPitch, aimPitchSmooth;
    float aimYaw, aimYawSmooth;
    float adsAmt, adsSmooth;
    float hitFlinch, hitVel;
    float deathAmt;
    bool dead;
    float airAmt;
    public void SetAimPitch(float pitchDeg) =>
        aimPitch = Mathf.Clamp(pitchDeg, -50f, 50f);
    // Head/spine look offset (bot searching scan); player stays 0
    // because the body itself yaws with the camera.
    public void SetAimYaw(float yawDeg) =>
        aimYaw = Mathf.Clamp(yawDeg, -35f, 35f);
    // 0 hip .. 1 fully aimed (snap/ADS). Damps breathing/sway and
    // firms up foregrip IK; pose itself comes from the clips.
    public void SetAds(float ads01) => adsAmt = Mathf.Clamp01(ads01);
    public float AdsAmount => adsSmooth;
    // Hip-fire aim amount (firing raises the rifle like ADS for
    // pose/carry purposes); mirrors CutoutCharacter.AimAmount.
    public float AimAmount => Mathf.Max(adsSmooth,
        firingHeld ? 0.9f : 0f);
    // Model-only movement facing (v1.5.0 run fix): PlayerController
    // asks the visible model to yaw toward travel direction while
    // moving and back to aim facing while firing/snapping. Only
    // this model's local rotation changes — the gameplay root,
    // camera and shot direction are untouched. Bots never call
    // this (their root already faces travel), so offset stays 0.
    float moveFacingOffset;   // requested offset, degrees
    float moveFacingWeight;   // 0 = aim facing, 1 = travel facing
    float modelYawOffset;     // smoothed applied offset, degrees
    public float ModelYawOffset => modelYawOffset;
    public void SetMoveFacing(float offsetDeg, float weight01)
    {
        moveFacingOffset = offsetDeg;
        moveFacingWeight = Mathf.Clamp01(weight01);
    }
    public void OnHit() => hitVel += 130f;
    public void OnDeath() => dead = true;
    public void SetAirborne(bool airborne) =>
        airAmt = Mathf.MoveTowards(airAmt, airborne ? 1f : 0f,
                                   Time.deltaTime * 6f);
    float crouchAmt, proneAmt;
    // Smoothed pose amounts + gait phase (movement research
    // 2026-12-14): exposed for play-test stance assertions.
    public float CrouchPoseAmount { get; private set; }
    public float PronePoseAmount { get; private set; }
    public float GaitPhase { get; private set; }
    public float GaitPhaseNormalized => Mathf.Repeat(
        (GaitPhase + Mathf.Max(phaseSeed, 0f)) / (Mathf.PI * 2f), 1f);
    public float GaitStepLength { get; private set; }
    public float GaitCadence { get; private set; }
    public float GaitStanceFootSpeed { get; private set; }
    public float GaitMaxKneeFlexion { get; private set; }
    public float GaitWeight => gaitWeight;
    public float GaitAmp { get; private set; }
    public float GaitStanceFrac { get; private set; }
    public float GaitLegLength { get; private set; }
    public float GaitReach { get; private set; }
    public float LeftFootForward { get; private set; }
    public float RightFootForward { get; private set; }
    Quaternion footRestL = Quaternion.identity;
    Quaternion footRestR = Quaternion.identity;
    bool footRestCaptured;
    Vector3 prevFootL, prevFootR;
    bool hasPrevFeet;
    Vector3 pelvisBaseLocalPos;
    bool pelvisBaseCaptured;
    float gaitWeight;
    float phaseSeed = -1f;
    Vector3 baseLocalPos;
    Quaternion baseLocalRot = Quaternion.identity;
    bool baseCaptured;
    Transform blobShadow;

    // Stance pose amounts (0..1, smoothed by PlayerController).
    // Crouch: squash + chest bend (feet stay planted). Prone:
    // rotate the model forward around the feet so the body lies
    // along the ground aiming ahead; blob shadow stays flat.
    public void SetStance(float crouch, float prone)
    {
        if (!baseCaptured)
        {
            baseCaptured = true;
            baseLocalPos = transform.localPosition;
            baseLocalRot = transform.localRotation;
            blobShadow = transform.Find("BlobShadow");
        }
        crouchAmt = crouch;
        proneAmt = prone;
    }
    public void OnRevive() { dead = false; deathAmt = 0f; }

    Vector3 lastPos;
    bool hasLastPos;
    float smoothSpeed;
    Vector3 smoothVel;
    float recoil, recoilVel;            // degrees of chest kick
    Vector3 rifleBaseScale = Vector3.one;
    Quaternion rifleBaseRotation = Quaternion.identity;
    float reloadStart = -10f;
    float reloadDuration = 1f;
    float lastYaw;
    bool hasLastYaw;
    float lean;
    float forwardLean;      // accel pitch (research E)
    float prevSmoothSpeed;
    // Cached parameter hashes (string lookups x6 heroes/frame
    // are wasted Y21 cycles); params declared in the controller.
    static readonly int SpeedHash = Animator.StringToHash("Speed");
    static readonly int MoveXHash = Animator.StringToHash("MoveX");
    static readonly int MoveZHash = Animator.StringToHash("MoveZ");
    static readonly int TurnRateHash = Animator.StringToHash("TurnRate");
    float animTime;

    // Held-weapon socket state.
    Transform heldSocket;
    readonly Dictionary<WeaponType, GameObject> heldModels =
        new Dictionary<WeaponType, GameObject>();
    bool heldPrepared;
    bool heldCalibrated;
    Vector3 heldCalLocalPos;
    Quaternion heldCalLocalRot = Quaternion.identity;
    Vector3 heldCalLocalScale = Vector3.one;
    float heldMuzzleZ = 0.62f;
    float heldForegripZ = 0.30f;
    // Distance tiering (IK + Animator culling), staggered per hero.
    float tierTimer;
    float camDist = 10f;
    bool isPlayerModel;
    bool playerChecked;
    Camera mainCam;

    // Sprint carry (Lyly: "រត់កាន់កាំភ្លើងអោយដូចពិត" — run
    // holding the gun like real): at sprint speed without firing
    // the weapon drops to a two-hand low-ready carry (pistol:
    // one-hand, support arm swings free), bobbing/swaying with
    // the stride, muzzle angled safely down-forward. Firing or
    // ADS snaps it back to the aim pose fast; easing back into
    // carry is slower so it never flickers between bursts.
    bool firingHeld;
    float lastShotAt = -10f;
    float carryAmt;
    public float CarryAmount => carryAmt;
    public string CarryDebug { get; private set; } = "";
    public static int FiringHeldTrueCalls;
    public void SetFiringHeld(bool held)
    {
        firingHeld = held;
        if (held) FiringHeldTrueCalls++;
    }

    // Recoil impulse: call on every shot (WeaponSystem does).
    // Heavy weapons kick the chest/rifle visibly harder than an SMG.
    public void OnFire(WeaponType type = WeaponType.AR)
    {
        lastShotAt = Time.time;
        float impulse = type == WeaponType.Sniper ? 190f :
            type == WeaponType.Shotgun ? 175f :
            type == WeaponType.DMR || type == WeaponType.Revolver ? 155f :
            type == WeaponType.Ranger || type == WeaponType.LMG ? 125f :
            type == WeaponType.SMG || type == WeaponType.Pistol ? 72f : 96f;
        recoilVel = Mathf.Min(recoilVel + impulse * 0.62f * RecoilScale, 215f);
    }

    // Reload body language: chest dips/rolls and the rifle tips
    // down-in while the magazine changes, then settles back.
    public void OnReload(float duration)
    {
        reloadStart = Time.time;
        reloadDuration = Mathf.Max(0.25f, duration);
    }

    public bool IsReloadPosing =>
        Time.time - reloadStart < reloadDuration;

    // Weapon switching visual (v1.5.0): swap the held class model
    // on the hand socket; per-type variant scale keeps a Revolver
    // longer than a Pistol, a Sniper longer than a DMR, etc. The
    // original rifle transform still gets the legacy per-type
    // scale (existing tests observe it) and stays visible until
    // the socket calibrates, then hides so there is never a
    // double weapon.
    public void SetWeapon(WeaponType type)
    {
        CurrentWeapon = type;
        CurrentHeldVisualType = HeldClassFor(type);
        if (rifle != null)
        {
            Vector3 s;
            switch (type)
            {
                case WeaponType.Pistol:  s = new Vector3(0.8f, 0.85f, 0.42f); break;
                case WeaponType.SMG:     s = new Vector3(0.9f, 0.95f, 0.72f); break;
                case WeaponType.Shotgun: s = new Vector3(1.15f, 1.1f, 0.88f); break;
                case WeaponType.Sniper:  s = new Vector3(0.95f, 1.0f, 1.28f); break;
                case WeaponType.Ranger:  s = new Vector3(1.05f, 1.05f, 1.04f); break;
                case WeaponType.Carbine: s = new Vector3(0.95f, 0.98f, 0.92f); break;
                case WeaponType.LMG:     s = new Vector3(1.28f, 1.22f, 1.14f); break;
                case WeaponType.DMR:     s = new Vector3(1.0f, 1.02f, 1.18f); break;
                case WeaponType.Revolver: s = new Vector3(0.85f, 0.9f, 0.52f); break;
                default:                 s = Vector3.one; break; // AR
            }
            rifle.transform.localScale = Vector3.Scale(rifleBaseScale, s);
        }
        RefreshHeldVisibility();
    }

    public void InitRifleBaseScale()
    {
        if (rifle != null)
        {
            rifleBaseScale = rifle.transform.localScale;
            rifleBaseRotation = rifle.transform.localRotation;
        }
    }

    // Build all ten held weapon models up front (HeroFactory
    // calls this so LODGroup can include their renderers; also
    // called lazily from SetWeapon/Start if a driver was made
    // elsewhere). Each model: grip at origin, barrel +Z, merged
    // to <=4 renderers with shared materials, recoloured by the
    // equipped gun skin. All start inactive except the equipped
    // weapon once calibrated.
    public void PrepareHeldWeapons()
    {
        if (heldPrepared || handBone == null) return;
        heldPrepared = true;
        var socketGo = new GameObject("HeldWeaponSocket");
        heldSocket = socketGo.transform;
        heldSocket.SetParent(handBone, false);
        // Compensate FBX bone unit scale (Blender/Rocketbox exports
        // can carry 100x) exactly like the procedural rifle does.
        Vector3 hs = handBone.lossyScale;
        heldCalLocalScale = new Vector3(
            hs.x != 0f ? 1f / hs.x : 1f,
            hs.y != 0f ? 1f / hs.y : 1f,
            hs.z != 0f ? 1f / hs.z : 1f);
        heldSocket.localScale = heldCalLocalScale;
        var skin = usePlayerGunSkin
            ? GunSkins.ForHero(heroName == "Kosal")
            : heroName == "Kosal"
                ? GunSkins.ById("gun_neon")
                : GunSkins.ById("gun_default");
        HeldSkinId = skin.Id;
        foreach (WeaponType type in
                 System.Enum.GetValues(typeof(WeaponType)))
        {
            var model = HeldWeaponBuilder.Build(type, skin);
            model.transform.SetParent(heldSocket, false);
            model.SetActive(false);
            heldModels[type] = model;
        }
        heldSocket.gameObject.SetActive(false);
        RefreshHeldVisibility();
    }

    // Renderers of every held model (for LODGroup inclusion).
    public Renderer[] HeldRenderers()
    {
        var list = new List<Renderer>();
        foreach (var model in heldModels.Values)
            list.AddRange(model.GetComponentsInChildren<Renderer>(true));
        return list.ToArray();
    }

    // Per-type muzzle/foregrip anchors (models are authored at
    // true length, so no variant scaling distorts the grip).
    void HeldVariant(WeaponType type, out Vector3 scale,
                     out float muzzleZ, out float foregripZ)
    {
        scale = Vector3.one;
        switch (type)
        {
            case WeaponType.Pistol:
                muzzleZ = 0.20f; foregripZ = 0.02f; break;
            case WeaponType.Revolver:
                muzzleZ = 0.27f; foregripZ = 0.02f; break;
            case WeaponType.SMG:
                muzzleZ = 0.44f; foregripZ = 0.22f; break;
            case WeaponType.Shotgun:
                muzzleZ = 0.62f; foregripZ = 0.30f; break;
            case WeaponType.Carbine:
                muzzleZ = 0.56f; foregripZ = 0.28f; break;
            case WeaponType.Ranger:
                muzzleZ = 0.62f; foregripZ = 0.30f; break;
            case WeaponType.LMG:
                muzzleZ = 0.72f; foregripZ = 0.36f; break;
            case WeaponType.DMR:
                muzzleZ = 0.78f; foregripZ = 0.34f; break;
            case WeaponType.Sniper:
                muzzleZ = 0.90f; foregripZ = 0.36f; break;
            default: // AR
                muzzleZ = 0.60f; foregripZ = 0.30f; break;
        }
    }

    void RefreshHeldVisibility()
    {
        if (!heldPrepared) PrepareHeldWeapons();
        HeldVariant(CurrentWeapon, out var variantScale,
                    out heldMuzzleZ, out heldForegripZ);
        foreach (var kv in heldModels)
        {
            bool active = heldCalibrated &&
                          kv.Key == CurrentWeapon;
            if (kv.Value.activeSelf != active) kv.Value.SetActive(active);
            if (active) kv.Value.transform.localScale = variantScale;
        }
        if (heldSocket != null &&
            heldSocket.gameObject.activeSelf != heldCalibrated)
            heldSocket.gameObject.SetActive(heldCalibrated);
        // Original rifle: visible only until the held model takes
        // over (or forever if calibration never becomes safe).
        if (rifle != null && rifle.activeSelf == heldCalibrated)
            rifle.SetActive(!heldCalibrated);
    }

    // Align the socket to the posed hand once, in a near-idle
    // stance, then freeze the transform in hand-local space.
    // Procedural rifle: copy its exact world pose (grip origin,
    // +Z barrel — known good). Skinned rifle: grip at the hand,
    // barrel along character facing, nudged toward the skinned
    // rifle's bounds centre laterally/vertically so the model
    // sits where the baked rifle sat.
    bool TryCalibrateHeld()
    {
        if (heldCalibrated || handBone == null) return heldCalibrated;
        if (!heldPrepared) PrepareHeldWeapons();
        if (heldSocket == null) return false;
        if (dead || proneAmt > 0.25f || crouchAmt > 0.35f ||
            smoothSpeed > 1.6f || Mathf.Abs(modelYawOffset) > 4f)
            return false; // never calibrate mid travel-facing turn
        Vector3 gripWorld;
        Quaternion gunWorldRot;
        if (!rifleIsSkinned && rifle != null)
        {
            gripWorld = rifle.transform.position;
            gunWorldRot = rifle.transform.rotation;
        }
        else
        {
            Vector3 fwd = transform.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            gripWorld = handBone.position + fwd * 0.02f;
            var rend = rifle != null
                ? rifle.GetComponentInChildren<Renderer>() : null;
            if (rend != null && rend.bounds.size.magnitude > 0.15f &&
                rend.bounds.size.magnitude < 2.5f)
            {
                Vector3 toCentre = rend.bounds.center - handBone.position;
                // Keep the forward component small (grip is behind
                // the centre); take most of the lateral/vertical
                // offset so the held model overlays the baked one.
                Vector3 lateral = toCentre -
                    fwd * Vector3.Dot(toCentre, fwd);
                gripWorld += Vector3.ClampMagnitude(lateral, 0.14f);
            }
            gunWorldRot = Quaternion.LookRotation(fwd, Vector3.up);
        }
        // Store in hand-local space (scale already compensated).
        heldSocket.position = gripWorld;
        heldSocket.rotation = gunWorldRot;
        heldSocket.localScale = heldCalLocalScale;
        heldCalLocalPos = heldSocket.localPosition;
        heldCalLocalRot = heldSocket.localRotation;
        heldCalibrated = true;
        RefreshHeldVisibility();
        return true;
    }

    void Start()
    {
        lastPos = transform.position;
        hasLastPos = true;
        if (!heldPrepared) PrepareHeldWeapons();
        // Sync with the owner's already-equipped weapon (Equip ran in
        // Awake, before this model was built at Play).
        var weapon = GetComponentInParent<WeaponSystem>();
        if (weapon != null && weapon.Current != null)
            SetWeapon(weapon.Current.type);
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;
        animTime += dt;
        Vector3 pos = transform.position;
        if (!hasLastPos) { lastPos = pos; hasLastPos = true; }
        Vector3 delta = pos - lastPos; delta.y = 0f;
        lastPos = pos;
        // Real dt for speed measurement: the 0.05 pose cap made
        // rawSpeed explode past the teleport guard at low frame
        // rates (sprint read as 0 m/s under llvmpipe / weak GPUs,
        // killing gait + sprint carry).
        float rawSpeed = delta.magnitude /
                         Mathf.Max(Time.deltaTime, 0.0001f);
        if (rawSpeed > 14f) rawSpeed = 0f; // teleport/respawn
        // Actual ground speed (post-collision, measured from the
        // root's real travel) feeds the blend tree; smoothing is
        // light so accel/decel read promptly without jitter.
        smoothSpeed = Mathf.Lerp(smoothSpeed, rawSpeed,
                                 1f - Mathf.Exp(-12f * dt));
        // Smooth model yaw toward the requested travel-facing
        // offset (shortest arc, rate-capped so firing swings the
        // body back to aim in ~0.15-0.25 s, never a snap).
        float yawTarget = dead ? 0f
            : moveFacingOffset * moveFacingWeight;
        float yawDelta = Mathf.DeltaAngle(modelYawOffset, yawTarget);
        float yawStep = yawDelta * (1f - Mathf.Exp(-11f * dt));
        yawStep = Mathf.Clamp(yawStep, -560f * dt, 560f * dt);
        modelYawOffset = Mathf.Repeat(
            modelYawOffset + yawStep + 180f, 360f) - 180f;
        if (Mathf.Abs(yawDelta) < 0.05f) modelYawOffset = yawTarget;
        CurrentSpeed = smoothSpeed;
        // Distance-based gait phase: one full cycle per two
        // strides; stride length grows with speed (walk ~0.75 m,
        // run ~1.5 m, crawl ~0.45 m) so bob/crawl/counter-yaw
        // stay locked to ground travel instead of wall-clock.
        if (phaseSeed < 0f)
            phaseSeed = (GetInstanceID() & 63) / 63f * Mathf.PI * 2f;
        // Speed-matched step length (Lyly leg fix 2026-12-14):
        // the mocap stride is only 0.55-0.78 m even at sprint,
        // so feet skated at nearly full ground speed. Real
        // steps: walk 2.2 m/s -> 0.80 m, gameplay walk/jog
        // 5.0 -> 1.36 m, bot run 6.5 -> 1.68 m, sprint 7.6 ->
        // 1.91 m (cadence ~2.8-4.0 steps/s); crouch-walk
        // 1.9 -> 0.72 m, prone crawl 0.9 -> 0.45 m.
        float strideLen;
        if (proneAmt > 0.5f) strideLen = 0.45f;
        else if (crouchAmt > 0.5f)
            strideLen = Mathf.Clamp(0.38f + 0.18f * smoothSpeed,
                                    0.55f, 0.85f);
        else if (smoothSpeed <= 2.2f)
            strideLen = 0.45f + 0.16f * smoothSpeed;
        else if (smoothSpeed <= 5f)
            strideLen = 0.80f + 0.20f * (smoothSpeed - 2.2f);
        else
            strideLen = 1.36f + 0.21f * (smoothSpeed - 5f);
        GaitStepLength = strideLen;
        GaitCadence = strideLen > 0.01f
            ? smoothSpeed / strideLen : 0f;
        // Integrate actual ground distance, not capped dt: at
        // low frame rates (Y21 / headless) the 0.05 s pose cap
        // made phase advance slower than travel and feet skated.
        if (smoothSpeed > 0.05f && rawSpeed <= 14f)
            GaitPhase += delta.magnitude / (2f * strideLen) *
                         Mathf.PI * 2f;
        float realDt = Mathf.Max(Time.deltaTime, 0.0001f);
        Vector3 rawVel = rawSpeed > 0f ? delta / realDt : Vector3.zero;
        Vector3 prevVel = smoothVel;
        smoothVel = Vector3.Lerp(smoothVel, rawVel,
                                 1f - Mathf.Exp(-9f * dt));
        float yaw = transform.eulerAngles.y;
        if (!hasLastYaw) { lastYaw = yaw; hasLastYaw = true; }
        float yawRate = Mathf.DeltaAngle(lastYaw, yaw) / dt;
        lastYaw = yaw;
        TurnRate = yawRate;
        Vector3 localVel = transform.InverseTransformDirection(
            delta / realDt);
        MoveX = localVel.x; MoveZ = localVel.z;
        // Lean: turn lean + lateral-acceleration lean (research
        // §3.2), smoothed 6-9/s, scaled by speed so idle is calm.
        Vector3 accel = (smoothVel - prevVel) / dt;
        float latAccel = Vector3.Dot(accel, transform.right);
        float targetLean = (Mathf.Clamp(-yawRate * 0.012f, -5f, 5f) +
                            Mathf.Clamp(-latAccel * 0.55f, -6f, 6f)) *
                           Mathf.Clamp01(smoothSpeed / 4f);
        lean = Mathf.Lerp(lean, targetLean,
                          1f - Mathf.Exp(-7f * dt));
        float accelPitch = Mathf.Clamp(
            (smoothSpeed - prevSmoothSpeed) / dt * 0.45f, -2.5f, 6f);
        prevSmoothSpeed = smoothSpeed;
        forwardLean = Mathf.Lerp(forwardLean, accelPitch,
                                 1f - Mathf.Exp(-8f * dt));
        // Distance tier, checked ~2 Hz staggered by instance:
        // player/lobby always animate; far bots use
        // CullUpdateTransforms (state time still advances, so
        // animation-progress checks keep passing; only transform
        // evaluation is skipped while far away).
        tierTimer -= dt;
        if (tierTimer <= 0f)
        {
            tierTimer = 0.45f + (GetInstanceID() & 7) * 0.03f;
            if (!playerChecked)
            {
                playerChecked = true;
                isPlayerModel =
                    GetComponentInParent<PlayerController>() != null ||
                    GetComponentInParent<WeaponSystem>() == null;
            }
            if (mainCam == null) mainCam = Camera.main;
            if (mainCam != null)
                camDist = Vector3.Distance(transform.position,
                                           mainCam.transform.position);
            if (animator != null && !isPlayerModel)
                animator.cullingMode = camDist > 70f && !dead
                    ? AnimatorCullingMode.CullUpdateTransforms
                    : AnimatorCullingMode.AlwaysAnimate;
        }
        if (animator != null)
        {
            animator.SetFloat(SpeedHash, smoothSpeed);
            animator.SetFloat(MoveXHash, MoveX);
            animator.SetFloat(MoveZHash, MoveZ);
            animator.SetFloat(TurnRateHash, TurnRate);
            // Playback rate matches the distance-based gait
            // cadence (arms/pelvis clip cycle = two steps).
            // Measured clips: Walk 1.042 s, Run 0.708 s; the
            // old 0.80-1.28x rate left the cycle ~40% too slow
            // for gameplay speeds, a core skating cause. Legs
            // themselves are planted by gait IK in LateUpdate.
            float cycleHz = GaitCadence * 0.5f;
            float authoredHz = smoothSpeed <= 2f
                ? Mathf.Lerp(1f / 2.708f, 1f / 1.042f,
                             Mathf.Clamp01(smoothSpeed / 2f))
                : Mathf.Lerp(1f / 1.042f, 1f / 0.708f,
                             Mathf.Clamp01((smoothSpeed - 2f) / 3.6f));
            animator.speed = smoothSpeed < 0.3f ? 1f
                : Mathf.Clamp(cycleHz / Mathf.Max(authoredHz, 0.01f),
                              0.85f, 1.45f);
        }
    }

    void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;
        // Recoil spring (~90 ms decay, same feel as procedural rig).
        recoilVel += (-260f * recoil - 29f * recoilVel) * dt;
        recoil = Mathf.Clamp(recoil + recoilVel * dt, -2f, 5.5f);
        float reloadT = reloadDuration > 0f
            ? (Time.time - reloadStart) / reloadDuration : 1f;
        float reloadPose = reloadT >= 0f && reloadT < 1f
            ? Mathf.Sin(reloadT * Mathf.PI) : 0f;
        // Smooth aim/ADS (research: aim 18-24/s, ADS eased) so
        // stance/aim transitions never pop frame-to-frame.
        float aimK = 1f - Mathf.Exp(-20f * dt);
        aimPitchSmooth = Mathf.Lerp(aimPitchSmooth, aimPitch, aimK);
        aimYawSmooth = Mathf.Lerp(aimYawSmooth, aimYaw, aimK);
        adsSmooth = Mathf.Lerp(adsSmooth, adsAmt,
                               1f - Mathf.Exp(-14f * dt));
        // Sprint carry amount: full at sprint speed standing,
        // zero while firing/ADS/reloading/crouched/prone/dead.
        // Rise ~0.35 s, fall ~0.12 s (aim ready instantly).
        float carryTarget = !dead && !firingHeld &&
            Time.time - lastShotAt > 0.45f && adsSmooth < 0.12f &&
            reloadPose < 0.05f && crouchAmt < 0.25f &&
            proneAmt < 0.25f
            ? Mathf.Clamp01((smoothSpeed - 5.4f) / 1.6f) : 0f;
        float carryRate = carryTarget > carryAmt ? 5.5f : 16f;
        // Real dt (not the 0.05 pose cap) so carry timing holds
        // at low frame rates on weak GPUs.
        carryAmt = Mathf.Lerp(carryAmt, carryTarget,
            1f - Mathf.Exp(-carryRate * Time.deltaTime));
        if (carryAmt < 0.003f) carryAmt = 0f;
        CarryDebug = $"spd{smoothSpeed:0.0} ads{adsSmooth:0.00} " +
            $"rel{reloadPose:0.00} cr{crouchAmt:0.00} " +
            $"pr{proneAmt:0.00} fire{(firingHeld ? 1 : 0)} " +
            $"shot{Time.time - lastShotAt:0.0} tgt{carryTarget:0.00}";
        // Ease stance amounts for the pose (smoothstep settle);
        // gameplay amounts stay linear in PlayerController/BotAI.
        float crouchPose = crouchAmt * crouchAmt *
                           (3f - 2f * crouchAmt);
        float pronePose = proneAmt * proneAmt * (3f - 2f * proneAmt);
        CrouchPoseAmount = crouchPose;
        PronePoseAmount = pronePose;
        // Breathing/aim sway at idle, stride bob while moving, and
        // a small turn lean — secondary motion that keeps the
        // licensed mocap from feeling frozen between poses.
        // Breathing/sway damp hard in ADS (scoped steadiness).
        float idle = 1f - Mathf.Clamp01(smoothSpeed / 2.5f);
        float steady = 1f - 0.75f * adsSmooth;
        float breath = Mathf.Sin(animTime * 1.55f) * 0.55f * idle *
                       steady;
        float sway = Mathf.Sin(animTime * 0.83f + 1.2f) * 0.45f *
                     idle * steady;
        // Phase-locked stride bob (two bobs per gait cycle),
        // amplitude grows walk->run, damped in ADS/prone.
        float stride = Mathf.Sin(GaitPhase * 2f + phaseSeed) *
                       Mathf.Clamp(smoothSpeed * 0.14f, 0f, 1.0f) *
                       (1f - pronePose) * steady;
        hitVel += (-320f * hitFlinch - 24f * hitVel) * dt;
        hitFlinch = Mathf.Clamp(hitFlinch + hitVel * dt, -3f, 7f);
        if (dead) deathAmt = Mathf.MoveTowards(deathAmt, 1f, dt * 2.2f);
        if (!baseCaptured && (dead || crouchAmt > 0.001f ||
                              proneAmt > 0.001f ||
                              Mathf.Abs(modelYawOffset) > 0.01f))
            SetStance(crouchAmt, proneAmt);
        if (baseCaptured && (crouchAmt > 0.001f || proneAmt > 0.001f ||
                             deathAmt > 0.001f ||
                             Mathf.Abs(modelYawOffset) > 0.01f ||
                             transform.localRotation != baseLocalRot))
        {
            float crawlBob = pronePose > 0.5f
                ? Mathf.Sin(GaitPhase * 2f + phaseSeed) * 0.018f *
                  Mathf.Clamp01(smoothSpeed) : 0f;
            // Yaw (travel facing) outermost, then prone/death
            // pitch in the yawed frame; prone/death drive the
            // offset back to 0, so the body lies along aim.
            transform.localRotation = baseLocalRot *
                Quaternion.Euler(0f, modelYawOffset, 0f) *
                Quaternion.Euler(pronePose * 84f * (1f - deathAmt) -
                                 deathAmt * 82f, 0f, deathAmt * 8f);
            // Crouch drops the pelvis ~0.34 m and the joint pose
            // below bends thighs/knees/ankles for real; only a
            // whisper of squash remains (was 0.24 floating toy).
            transform.localPosition = baseLocalPos + new Vector3(
                0f, -0.34f * crouchPose + 0.17f * pronePose + crawlBob,
                -0.55f * pronePose);
            float squash = 1f - 0.10f * crouchPose;
            transform.localScale = new Vector3(
                1f + 0.05f * crouchPose, squash, 1f);
            if (blobShadow != null)
            {
                blobShadow.localRotation =
                    Quaternion.Inverse(transform.localRotation) *
                    Quaternion.Euler(90f, 0f, 0f);
                blobShadow.localPosition = new Vector3(0f,
                    0.012f + pronePose * 0.55f, pronePose * 0.8f);
                float bs = 1f + pronePose * 0.9f;
                blobShadow.localScale = new Vector3(1f, bs, 1f);
            }
        }
        // Aim pitch/yaw distributed across the spine chain
        // (research §3.1: pelvis/spine 20, spine1 30, chest 30,
        // neck/head 20) instead of bending only the chest; the
        // chest keeps recoil/breath/reload/stance terms. Total
        // pitch gain matches the old chest-only 0.55 at the chest
        // end of the chain while the pelvis stays planted.
        float aimP = aimPitchSmooth * (1f - deathAmt);
        float aimY = aimYawSmooth * (1f - deathAmt);
        // Gait counter-rotation: pelvis yaws with the stride,
        // chest counter-yaws, head stabilises — the signature
        // of real walking/running. Idle: slow weight shift
        // (pelvis roll + chest counter-sway) so standing heroes
        // never read as statues.
        float gaitAmt = Mathf.Clamp01(smoothSpeed / 3f) *
                        (1f - pronePose) * (1f - deathAmt);
        float pelvisYaw = Mathf.Sin(GaitPhase + phaseSeed) *
                          5.5f * gaitAmt;
        float weightShift = Mathf.Sin(animTime * 0.42f + phaseSeed) *
                            idle * (1f - crouchPose) * (1f - pronePose);
        if (pelvisBone != null)
            pelvisBone.localRotation *= Quaternion.Euler(
                0f, pelvisYaw, weightShift * 2.2f +
                Mathf.Sin(GaitPhase + phaseSeed) * 2.4f * gaitAmt +
                Mathf.Clamp(-MoveX * 1.1f, -4f, 4f) * gaitAmt);
        if (spineBone != null && spineBone != chestBone)
            spineBone.localRotation *= Quaternion.Euler(
                aimP * 0.11f, aimY * 0.15f, lean * 0.25f);
        if (spine1Bone != null && spine1Bone != chestBone)
            spine1Bone.localRotation *= Quaternion.Euler(
                aimP * 0.16f, aimY * 0.25f, lean * 0.3f);
        if (chestBone != null)
            chestBone.localRotation *= Quaternion.Euler(
                -recoil + breath + stride + reloadPose * 7f +
                crouchPose * 16f - pronePose * 10f + aimP * 0.17f +
                hitFlinch + airAmt * 6f +
                Mathf.Clamp(smoothSpeed * 0.55f, 0f, 4.5f) +
                forwardLean * (1f - adsSmooth),
                sway - reloadPose * 10f + aimY * 0.35f -
                pelvisYaw * 0.75f - weightShift * 1.6f,
                lean * 0.45f + reloadPose * 5f - weightShift * 1.4f);
        if (neckBone != null)
            neckBone.localRotation *= Quaternion.Euler(
                aimP * 0.06f, aimY * 0.15f, 0f);
        if (headBone != null)
            headBone.localRotation *= Quaternion.Euler(
                aimP * 0.05f + breath * 0.3f -
                pronePose * 26f * (1f - deathAmt),
                aimY * 0.10f + pelvisYaw * 0.35f, 0f);
        if (krama != null && chestBone != null)
        {
            // Follow the animated chest in world space, but keep
            // the wrap upright in character space (bone local axes
            // vary by rig; world-space placement never twists it).
            Vector3 chestWorld = chestBone.position;
            Vector3 local = transform.InverseTransformPoint(chestWorld);
            float neckY = Mathf.Clamp(local.y + 0.13f, 1.27f, 1.43f);
            krama.localPosition = new Vector3(local.x * 0.35f, neckY,
                                              0.01f + local.z * 0.25f);
            krama.localRotation = Quaternion.Euler(
                breath * 0.35f, sway * 0.4f, lean * 0.35f);
            if (kramaTail != null)
                kramaTail.localRotation = Quaternion.Euler(
                    Mathf.Sin(animTime * 2.1f) * (1.2f + smoothSpeed * 0.55f),
                    0f,
                    Mathf.Sin(animTime * 1.7f + 0.8f) *
                    (1f + smoothSpeed * 0.45f));
        }
        Quaternion reloadRot = Quaternion.Euler(
            reloadPose * 24f, -reloadPose * 13f, reloadPose * 9f);
        if (rifle != null && rifle.activeSelf)
            rifle.transform.localRotation =
                rifleBaseRotation * reloadRot;

        // Held weapon: calibrate once in a safe pose, then pose
        // the socket from its hand-local calibration each frame
        // (+ reload tip, recoil kick back along the barrel and
        // muzzle rise). Parenting to the hand carries it through
        // locomotion/stance/death/lobby; these offsets are in
        // gun space so they read correctly in every pose.
        if (!heldCalibrated) TryCalibrateHeld();
        if (heldCalibrated && heldSocket != null && handBone != null)
        {
            // Carry: muzzle tips safely down-forward, gun bobs and
            // sways phase-locked to the stride. Long guns tip less
            // than the sidearm (two-hand control vs one-hand swing).
            bool sidearm = CurrentHeldVisualType ==
                           HeldVisualType.Pistol;
            float carryPitch = carryAmt * (sidearm ? 30f : 19f);
            float bob = Mathf.Sin(GaitPhase * 2f + phaseSeed) *
                        0.022f * carryAmt;
            float swayYaw = Mathf.Sin(GaitPhase + phaseSeed) *
                            (sidearm ? 7f : 4f) * carryAmt;
            // Bob is in hand-local units: FBX hand bones can carry
            // 100x scale, so convert metres via calibration scale
            // (unscaled, 0.022 local = metres of detached gun).
            heldSocket.localPosition = heldCalLocalPos +
                new Vector3(0f, bob * heldCalLocalScale.y, 0f);
            heldSocket.localRotation = heldCalLocalRot * reloadRot *
                Quaternion.Euler(-recoil * 0.55f + carryPitch,
                                 swayYaw, carryAmt * 6f);
            heldSocket.localScale = heldCalLocalScale;
            if (recoil > 0.05f)
                heldSocket.position -= heldSocket.forward *
                                       recoil * 0.0035f;
        }

        ApplyStancePose(crouchPose, pronePose);
        ApplyGaitIk(crouchPose, pronePose);
        ApplyCarryPose();
        ApplyIk(reloadPose, pronePose);
    }

    // Real joint stance poses (movement research 2026-12-14),
    // layered over the mocap in LateUpdate with world-axis
    // rotations around the character's right axis, so signs are
    // rig-independent: negative = limb swings forward/up,
    // positive = backward/down. Crouch bends thighs/knees/
    // ankles with the pelvis dropped (foot IK then plants the
    // feet); prone extends legs, points toes, plants elbows
    // and counter-pitches the arms so the rifle stays forward
    // along the ground instead of burying into it; crawl
    // alternates arm reach with opposite knee drive.
    void ApplyStancePose(float crouchPose, float pronePose)
    {
        float live = 1f - deathAmt;
        if (live <= 0.01f) return;
        Vector3 right = transform.right;
        float crawlAmt = pronePose *
            Mathf.Clamp01(smoothSpeed / 0.9f);
        float crouchWalkAmt = crouchPose *
            Mathf.Clamp01(smoothSpeed / 1.9f);
        float swing = Mathf.Sin(GaitPhase + phaseSeed);

        void Rot(Transform bone, float deg, Vector3 axis)
        {
            if (bone != null && Mathf.Abs(deg) > 0.01f)
                bone.rotation = Quaternion.AngleAxis(deg, axis) *
                                bone.rotation;
        }

        if (crouchPose > 0.01f)
        {
            float c = crouchPose * live;
            // Deep tactical crouch: thighs flex, knees bend,
            // ankles flex, heels planted by foot IK.
            Rot(thighLBone, (-66f - swing * 15f * crouchWalkAmt) * c, right);
            Rot(thighRBone, (-66f + swing * 15f * crouchWalkAmt) * c, right);
            Rot(calfLBone, (90f + swing * 10f * crouchWalkAmt) * c, right);
            Rot(calfRBone, (90f - swing * 10f * crouchWalkAmt) * c, right);
            Rot(footLBone, -24f * c, right);
            Rot(footRBone, -24f * c, right);
            // Arms brace slightly forward over the knees.
            Rot(upperArmLBone, -12f * c, right);
            Rot(upperArmRBone, -12f * c, right);
            if (pelvisBone != null)
                pelvisBone.localRotation *= Quaternion.Euler(
                    0f, 0f, swing * 3.5f * crouchWalkAmt);
        }

        if (pronePose > 0.01f)
        {
            float p = pronePose * live;
            // Legs extended, slight spread, toes pointed;
            // crawl drives alternate knees.
            Rot(thighLBone, (6f - swing * 16f * crawlAmt) * p, right);
            Rot(thighRBone, (6f + swing * 16f * crawlAmt) * p, right);
            Rot(calfLBone, (8f + Mathf.Max(0f, swing) * 22f * crawlAmt) * p, right);
            Rot(calfRBone, (8f + Mathf.Max(0f, -swing) * 22f * crawlAmt) * p, right);
            Rot(footLBone, 38f * p, right);
            Rot(footRBone, 38f * p, right);
            Vector3 bodyFwd = transform.forward;
            Rot(thighLBone, -7f * p, bodyFwd);
            Rot(thighRBone, 7f * p, bodyFwd);
            // Elbows under shoulders, forearms forward, rifle
            // counter-pitched to aim along the ground; crawl
            // reaches alternate arms.
            Rot(upperArmLBone, (-60f - swing * 17f * crawlAmt) * p, right);
            Rot(upperArmRBone, (-60f + swing * 17f * crawlAmt) * p, right);
            Rot(foreLBone, (30f + swing * 12f * crawlAmt) * p, right);
            Rot(foreRBone, (30f - swing * 12f * crawlAmt) * p, right);
            if (pelvisBone != null)
                pelvisBone.localRotation *= Quaternion.Euler(
                    0f, swing * 4f * crawlAmt,
                    swing * 6f * crawlAmt);
            if (neckBone != null)
                neckBone.localRotation *= Quaternion.Euler(
                    -14f * p, 0f, 0f);
        }
    }

    // Procedural gait IK (Lyly: "ចលនាជើង រត់មិនត្រឹមត្រូវសោះ"
    // — run leg movement not correct at all). Measured cause:
    // mocap stride only 0.55-0.78 m at 5-7.6 m/s with ~66 deg
    // knee flexion and no pelvis bob, so stance feet slid at
    // nearly full ground speed. This layer plants each foot
    // on a distance-phase target: stance foot travels backward
    // relative to the root at exactly ground speed (world
    // speed ~0, zero skating), swing foot lifts with real knee
    // drive, feet stay on their own side (no crossing), heel-
    // to-toe pitch rolls through stance, pelvis bobs/rolls/
    // yaws in phase. Same driver for player and bots.
    void ApplyGaitIk(float crouchPose, float pronePose)
    {
        if (thighLBone == null || calfLBone == null ||
            footLBone == null || thighRBone == null ||
            calfRBone == null || footRBone == null)
            return;
        if (!footRestCaptured && smoothSpeed < 0.5f &&
            crouchPose < 0.1f && pronePose < 0.1f)
        {
            Quaternion invRoot = Quaternion.Inverse(
                Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
            footRestL = invRoot * footLBone.rotation;
            footRestR = invRoot * footRBone.rotation;
            footRestCaptured = true;
        }
        float targetWeight = dead || deathAmt > 0.05f ? 0f
            : Mathf.Clamp01((smoothSpeed - 0.25f) / 0.95f) *
              (1f - pronePose) * (1f - airAmt);
        gaitWeight = Mathf.Lerp(gaitWeight, targetWeight,
            1f - Mathf.Exp(-10f * Time.deltaTime));
        if (pelvisBone != null && !pelvisBaseCaptured)
        {
            pelvisBaseLocalPos = pelvisBone.localPosition;
            pelvisBaseCaptured = true;
        }
        if (gaitWeight <= 0.02f)
        {
            // Restore pelvis: some heroes' clips do not reset
            // pelvis translation, so offsets would accumulate
            // and sink the model (Kosal foot reached y=-15).
            if (pelvisBone != null && pelvisBaseCaptured)
                pelvisBone.localPosition = pelvisBaseLocalPos;
            hasPrevFeet = false;
            return;
        }

        Vector3 facing = transform.forward; facing.y = 0f;
        if (facing.sqrMagnitude < 0.001f) facing = Vector3.forward;
        facing.Normalize();
        Vector3 right = new Vector3(facing.z, 0f, -facing.x);
        Vector3 travel = smoothVel; travel.y = 0f;
        if (travel.sqrMagnitude < 0.04f) travel = facing;
        travel.Normalize();
        float forwardness = Vector3.Dot(travel, facing);
        float strafeAmt = 1f - Mathf.Abs(forwardness);

        // Ground height under the root (slopes/steps). Raycast
        // from above the feet; model root may be dropped by the
        // crouch pose, so ground is not transform.position.y.
        float groundY = transform.position.y;
        if (Physics.Raycast(
                new Vector3(transform.position.x,
                            transform.position.y + 0.90f,
                            transform.position.z),
                Vector3.down, out var groundHit, 1.60f,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) &&
            groundHit.normal.y > 0.45f &&
            Mathf.Abs(groundHit.point.y - groundY) < 0.55f)
            groundY = groundHit.point.y;

        // Athletic pelvis drop + bob synced to foot strike:
        // lowest at mid-stance, highest in flight. The heroes'
        // legs (0.78 m) are short vs hip height (0.90 m), so
        // without this drop the leg is already straight standing
        // and cannot reach a real stride (measured reach 0.19 m).
        float speedT = Mathf.Clamp01((smoothSpeed - 1.5f) / 6.1f);
        if (pelvisBone != null && crouchPose < 0.5f)
        {
            float drop = Mathf.Lerp(0.030f, 0.080f, speedT);
            float bobAmp = Mathf.Lerp(0.018f, 0.040f, speedT);
            float bob = -Mathf.Sin(
                (GaitPhase + phaseSeed) * 2f - 0.7f) * bobAmp;
            // Assign from captured base, never += : clips that
            // don't animate pelvis translation would otherwise
            // accumulate the drop every frame and sink the hero.
            Vector3 offsetWorld = Vector3.up *
                (bob - drop) * gaitWeight;
            Vector3 offsetLocal = pelvisBone.parent != null
                ? pelvisBone.parent.InverseTransformVector(offsetWorld)
                : offsetWorld;
            pelvisBone.localPosition =
                pelvisBaseLocalPos + offsetLocal;
        }

        // Stance fraction shrinks walk -> sprint (flight phase
        // grows); crouch keeps longer double support.
        float stanceFrac = crouchPose > 0.5f ? 0.46f
            : Mathf.Lerp(0.42f, 0.27f, speedT);
        // Foot forward amplitude: stance travel = 2*amp equals
        // ground speed * stance time = step*2*stanceFrac, so a
        // planted foot's world speed is ~0. Soft-cap amp near
        // the leg's horizontal reach (+ toe-off extension) and
        // shrink stance fraction to match the capped amp.
        float legLen = Vector3.Distance(thighLBone.position,
                                       calfLBone.position) +
                       Vector3.Distance(calfLBone.position,
                                        footLBone.position);
        float hipH = thighLBone.position.y - groundY;
        float reach = Mathf.Sqrt(Mathf.Max(0.04f,
            legLen * legLen - Mathf.Pow(
                Mathf.Max(0.25f, hipH - 0.10f), 2f)));
        float amp = Mathf.Min(GaitStepLength * stanceFrac,
                              reach + 0.25f) *
                    Mathf.Lerp(1f, 0.55f, strafeAmt);
        if (strafeAmt < 0.5f && GaitStepLength > 0.01f)
            stanceFrac = Mathf.Clamp(amp / GaitStepLength,
                                     0.20f, 0.50f);
        GaitAmp = amp; GaitStanceFrac = stanceFrac;
        GaitLegLength = legLen; GaitReach = reach;
        float lift = crouchPose > 0.5f ? 0.10f
            : Mathf.Lerp(0.15f, 0.27f, speedT) *
              Mathf.Lerp(1f, 0.65f, strafeAmt);

        float phase = GaitPhase + phaseSeed;
        float uL = Mathf.Repeat(phase / (Mathf.PI * 2f), 1f);
        float uR = Mathf.Repeat(uL + 0.5f, 1f);
        Vector3 pole = facing * 0.85f + travel * 0.35f +
                       Vector3.up * 0.10f;
        bool stanceL, stanceR;
        LeftFootForward = GaitFoot(thighLBone, calfLBone, footLBone,
            footRestL, -1f, uL, stanceFrac, amp, lift, travel,
            right, facing, groundY, forwardness, pole,
            out stanceL);
        RightFootForward = GaitFoot(thighRBone, calfRBone, footRBone,
            footRestR, 1f, uR, stanceFrac, amp, lift, travel,
            right, facing, groundY, forwardness, pole,
            out stanceR);

        // Metrics for play-test assertions: stance-foot world
        // speed (skating) and peak knee flexion.
        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        if (hasPrevFeet && smoothSpeed > 1f)
        {
            float sample = -1f;
            if (stanceL)
                sample = new Vector2(
                    footLBone.position.x - prevFootL.x,
                    footLBone.position.z - prevFootL.z).magnitude / dt;
            if (stanceR)
            {
                float v = new Vector2(
                    footRBone.position.x - prevFootR.x,
                    footRBone.position.z - prevFootR.z).magnitude / dt;
                sample = sample < 0f ? v : (sample + v) * 0.5f;
            }
            // Ignore teleport/phase-transition spikes: a planted
            // foot cannot legitimately exceed ground speed.
            if (sample >= 0f && sample < smoothSpeed + 2f &&
                Time.deltaTime <= 0.08f)
                GaitStanceFootSpeed = Mathf.Lerp(
                    GaitStanceFootSpeed, sample,
                    1f - Mathf.Exp(-4f * dt));
        }
        prevFootL = footLBone.position;
        prevFootR = footRBone.position;
        hasPrevFeet = true;
        float knee = Mathf.Max(KneeFlexionDeg(thighLBone, calfLBone,
                                              footLBone),
                               KneeFlexionDeg(thighRBone, calfRBone,
                                              footRBone));
        GaitMaxKneeFlexion = Mathf.Max(knee,
            GaitMaxKneeFlexion - dt * 18f);
    }

    float GaitFoot(Transform thigh, Transform calf, Transform foot,
                   Quaternion footRest, float side, float u,
                   float stanceFrac, float amp, float lift,
                   Vector3 travel, Vector3 right, Vector3 facing,
                   float groundY, float forwardness, Vector3 pole,
                   out bool stance)
    {
        float forward, height, pitchDeg;
        stance = u < stanceFrac;
        if (stance)
        {
            float s = u / stanceFrac;
            // Linear backward travel = planted foot, no skating.
            forward = amp * (1f - 2f * s);
            // Heel strike -> flat -> toe-off ankle rise.
            height = s < 0.25f
                ? Mathf.Lerp(0.105f, 0.085f, s / 0.25f)
                : Mathf.Lerp(0.085f, 0.165f, (s - 0.25f) / 0.75f);
            // Heel-to-toe roll: toe up, flat, toe down push-off.
            pitchDeg = s < 0.25f
                ? Mathf.Lerp(-13f, 0f, s / 0.25f)
                : Mathf.Lerp(0f, 30f, (s - 0.25f) / 0.75f);
        }
        else
        {
            float s = (u - stanceFrac) / (1f - stanceFrac);
            // Swing through with knee drive: foot accelerates
            // forward, lifts highest mid-swing, reaches for the
            // next contact with the knee extending late.
            forward = -amp * Mathf.Cos(Mathf.PI * s);
            height = 0.09f + lift *
                     Mathf.Pow(Mathf.Sin(Mathf.PI * s), 0.85f);
            pitchDeg = Mathf.Lerp(24f, -13f,
                                   Mathf.SmoothStep(0f, 1f, s));
        }
        // Hip separation: each foot stays on its own side.
        float hipSide = Vector3.Dot(
            thigh.position - transform.position, right);
        float lateral = Mathf.Sign(
            Mathf.Abs(hipSide) > 0.03f ? hipSide : side) *
            Mathf.Clamp(Mathf.Abs(hipSide), 0.09f, 0.15f);
        Vector3 origin = transform.position;
        origin.y = groundY;
        Vector3 target = origin + right * lateral +
                         travel * forward + Vector3.up * height;
        SolveTwoBone(thigh, calf, foot, target, pole, gaitWeight);
        if (footRestCaptured)
        {
            Quaternion rootYaw = Quaternion.Euler(
                0f, transform.eulerAngles.y, 0f);
            Quaternion desired = Quaternion.AngleAxis(
                pitchDeg * Mathf.Clamp(forwardness, -1f, 1f), right) *
                rootYaw * footRest;
            foot.rotation = Quaternion.Slerp(
                foot.rotation, desired, gaitWeight);
        }
        return forward;
    }

    static float KneeFlexionDeg(Transform thigh, Transform calf,
                                Transform foot)
    {
        Vector3 a = thigh.position - calf.position;
        Vector3 b = foot.position - calf.position;
        if (a.sqrMagnitude < 0.0001f || b.sqrMagnitude < 0.0001f)
            return 0f;
        return 180f - Vector3.Angle(a, b);
    }

    // Sprint carry arm pose, layered over the mocap run: both
    // arms drop from the aim pose to a low-ready carry across
    // the body (support-hand IK still finds the foregrip, so
    // long guns stay two-handed); a sidearm is carried one-hand
    // with the support arm swinging free against the stride.
    // World-axis rotations, same sign convention as stance pose.
    void ApplyCarryPose()
    {
        if (carryAmt <= 0.01f || dead) return;
        Vector3 right = transform.right;
        Vector3 fwd = transform.forward;
        float c = carryAmt * (1f - deathAmt);
        float swing = Mathf.Sin(GaitPhase + phaseSeed);
        bool sidearm = CurrentHeldVisualType == HeldVisualType.Pistol;

        void Rot(Transform bone, float deg, Vector3 axis)
        {
            if (bone != null && Mathf.Abs(deg) > 0.01f)
                bone.rotation = Quaternion.AngleAxis(deg, axis) *
                                bone.rotation;
        }

        // Firing arm lowers; elbow stays bent, grip near the hip.
        Rot(upperArmRBone, (sidearm ? 34f : 19f) * c, right);
        Rot(foreRBone, -14f * c, right);
        Rot(upperArmRBone, -8f * c, fwd); // tuck across the body
        if (sidearm)
        {
            // Support arm free: drops and counter-swings.
            Rot(upperArmLBone, (46f + swing * 16f) * c, right);
            Rot(foreLBone, (-18f - swing * 8f) * c, right);
        }
        else
        {
            // Support arm follows the foregrip down (IK finishes).
            Rot(upperArmLBone, 16f * c, right);
            Rot(foreLBone, -10f * c, right);
            Rot(upperArmLBone, 6f * c, fwd);
        }
        // Chest turns a touch into the carry, stride counter-roll.
        if (chestBone != null)
            chestBone.localRotation *= Quaternion.Euler(
                4f * c, -7f * c, swing * 2.5f * c);
    }

    // Analytic two-bone IK (Generic rig: no Humanoid IK). Rotates
    // the upper bone so the mid joint lands on the law-of-cosines
    // solution in the pole plane, then the mid bone so the end
    // effector reaches the (weighted) target. Allocation-free.
    static void SolveTwoBone(Transform upper, Transform mid,
                             Transform end, Vector3 target,
                             Vector3 poleDir, float weight)
    {
        if (upper == null || mid == null || end == null ||
            weight <= 0.01f) return;
        Vector3 pa = upper.position, pb = mid.position,
                pc = end.position;
        float l1 = Vector3.Distance(pa, pb);
        float l2 = Vector3.Distance(pb, pc);
        if (l1 < 0.02f || l2 < 0.02f) return;
        Vector3 desired = Vector3.Lerp(pc, target, weight);
        Vector3 toDesired = desired - pa;
        float dist = Mathf.Clamp(toDesired.magnitude,
            Mathf.Abs(l1 - l2) + 0.01f, l1 + l2 - 0.005f);
        if (toDesired.sqrMagnitude < 0.0001f) return;
        Vector3 dir = toDesired.normalized;
        desired = pa + dir * dist;
        Vector3 pole = poleDir - dir * Vector3.Dot(poleDir, dir);
        if (pole.sqrMagnitude < 0.001f)
        {
            pole = (pb - pa) - dir * Vector3.Dot(pb - pa, dir);
            if (pole.sqrMagnitude < 0.001f) return;
        }
        pole.Normalize();
        float cosA = Mathf.Clamp(
            (l1 * l1 + dist * dist - l2 * l2) / (2f * l1 * dist),
            -1f, 1f);
        float sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - cosA * cosA));
        Vector3 newMid = pa + dir * (l1 * cosA) + pole * (l1 * sinA);
        upper.rotation = Quaternion.FromToRotation(pb - pa,
                                                   newMid - pa) *
                         upper.rotation;
        pb = mid.position; pc = end.position;
        if ((pc - pb).sqrMagnitude < 0.0001f ||
            (desired - pb).sqrMagnitude < 0.0001f) return;
        mid.rotation = Quaternion.FromToRotation(pc - pb,
                                                 desired - pb) *
                       mid.rotation;
    }

    void ApplyIk(float reloadPose, float pronePose)
    {
        if (dead || deathAmt > 0.05f) return;
        // Distance tiers (research §8): hand IK < 30 m, foot IK
        // < 25 m; player/lobby always in tier.
        float handTier = isPlayerModel ? 1f
            : Mathf.Clamp01((32f - camDist) / 8f);
        float footTier = isPlayerModel ? 1f
            : Mathf.Clamp01((27f - camDist) / 8f);

        // Left hand -> foregrip (or under the sidearm grip).
        // Weight: 0.65 hip, 1.0 ADS, fades out for reload so the
        // reload pose owns the support hand; prone keeps a firm
        // grip (elbows planted).
        if (heldCalibrated && heldSocket != null && handTier > 0.01f)
        {
            float w = Mathf.Lerp(0.65f, 1f, adsSmooth) *
                      (1f - reloadPose) * handTier;
            // One-hand sidearm carry: support hand leaves the gun
            // and swings free; long guns keep the two-hand grip.
            if (CurrentHeldVisualType == HeldVisualType.Pistol)
                w *= 1f - carryAmt;
            Vector3 gripLocal = CurrentHeldVisualType ==
                    HeldVisualType.Pistol
                ? new Vector3(0f, -0.09f, heldForegripZ)
                : new Vector3(0f, -0.045f, heldForegripZ);
            Vector3 target = heldSocket.TransformPoint(gripLocal);
            Vector3 pole = -Vector3.up - transform.forward * 0.35f -
                           transform.right * 0.30f;
            SolveTwoBone(upperArmLBone, foreLBone, handLBone,
                         target, pole, w);
        }

        // Feet -> ground. Plant weight from foot height (lower
        // foot = stance), off in prone/air. Flat map + props:
        // raycast ignores triggers (character hit volumes), so
        // only solid scenery/ground counts.
        if (footTier <= 0.01f || pronePose > 0.3f ||
            airAmt > 0.4f || gaitWeight > 0.05f)
            return;
        FootIk(thighLBone, calfLBone, footLBone, footTier);
        FootIk(thighRBone, calfRBone, footRBone, footTier);
    }

    void FootIk(Transform thigh, Transform calf, Transform foot,
                float tier)
    {
        if (thigh == null || calf == null || foot == null) return;
        float heightAboveRoot = foot.position.y - transform.position.y;
        float plant = Mathf.Clamp01(
            1f - (heightAboveRoot - 0.10f) / 0.20f);
        if (plant <= 0.02f) return;
        Vector3 origin = foot.position + Vector3.up * 0.55f;
        if (!Physics.Raycast(origin, Vector3.down, out var hit, 1.15f,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
            return;
        if (hit.normal.y < 0.45f) return; // wall, not ground
        Vector3 target = hit.point + Vector3.up * 0.09f;
        // Only correct small errors (slope/step grounding); never
        // drag a foot across the world on a bad raycast.
        if (Mathf.Abs(target.y - foot.position.y) > 0.22f) return;
        SolveTwoBone(thigh, calf, foot, target,
                     transform.forward, plant * tier * 0.85f);
        // Flatten the foot toward the ground normal, clamped.
        Vector3 fwd = Vector3.ProjectOnPlane(transform.forward,
                                             hit.normal);
        if (fwd.sqrMagnitude > 0.001f)
        {
            Quaternion flat = Quaternion.LookRotation(
                fwd.normalized, hit.normal);
            foot.rotation = Quaternion.Slerp(foot.rotation, flat,
                                             plant * tier * 0.5f);
        }
    }
}

// Original held-weapon models, one distinct silhouette per
// weapon (wave-3 GUN team; Lyly: "វែង ខ្លី ធ្វើឲ្យដូចពិត" — long
// guns long, short guns short, like real). Grip at origin
// (right palm), barrel along +Z, true relative lengths:
// Sniper 1.28 > DMR 1.14 > LMG 1.12 > Shotgun 1.00 >
// Ranger 0.98 > AR 0.95 > Carbine 0.90 > SMG 0.70 >
// Revolver 0.34 > Pistol 0.27 m. Detail parts merge by material
// into <=4 renderers (metal / polymer / accent / wood) with
// shared NZoneMaterials, recoloured by the equipped gun skin
// (GunSkins). Generic/original designs, no branding.
public static class HeldWeaponBuilder
{
    public static float LengthFor(WeaponType type)
    {
        switch (type)
        {
            case WeaponType.Sniper: return 1.28f;
            case WeaponType.DMR: return 1.14f;
            case WeaponType.LMG: return 1.12f;
            case WeaponType.Shotgun: return 1.00f;
            case WeaponType.Ranger: return 0.98f;
            case WeaponType.AR: return 0.95f;
            case WeaponType.Carbine: return 0.90f;
            case WeaponType.SMG: return 0.70f;
            case WeaponType.Revolver: return 0.34f;
            default: return 0.27f; // Pistol
        }
    }

    // Back-compat class wrapper (representative weapon per class).
    public static GameObject Build(HeldVisualType cls, bool neon = false)
    {
        WeaponType type;
        switch (cls)
        {
            case HeldVisualType.Pistol: type = WeaponType.Pistol; break;
            case HeldVisualType.SMG: type = WeaponType.SMG; break;
            case HeldVisualType.Shotgun: type = WeaponType.Shotgun; break;
            case HeldVisualType.LMG: type = WeaponType.LMG; break;
            case HeldVisualType.Marksman: type = WeaponType.Sniper; break;
            default: type = WeaponType.AR; break;
        }
        return Build(type, neon
            ? GunSkins.ById("gun_neon") : GunSkins.ById("gun_default"));
    }

    public static GameObject Build(WeaponType type, GunSkinDef skin)
    {
        if (skin == null) skin = GunSkins.ById("gun_default");
        bool neon = skin.IsNeon;
        var root = new GameObject("Held_" + type);
        var metal = new List<CombineInstance>();
        var polymer = new List<CombineInstance>();
        var accent = new List<CombineInstance>();
        var wood = new List<CombineInstance>();

        void Part(List<CombineInstance> list, Mesh mesh, Vector3 pos,
                  Vector3 euler)
        {
            list.Add(new CombineInstance
            {
                mesh = neon && list == accent
                    ? MeshGen.WithAO(mesh, 1f, 1f, 1f) : mesh,
                transform = Matrix4x4.TRS(pos, Quaternion.Euler(euler),
                                          Vector3.one),
            });
        }
        // Flat-sided parts read as a real gun; SoftBox pills
        // looked like toys in the variety sheet.
        void Box(List<CombineInstance> l, float w, float h, float d,
                 float x, float y, float z, float pitch = 0f) =>
            Part(l, MeshGen.Box(w, h, d), new Vector3(x, y, z),
                 new Vector3(pitch, 0f, 0f));
        void SBox(List<CombineInstance> l, float w, float h, float d,
                  float x, float y, float z, float pitch = 0f) =>
            Part(l, MeshGen.SoftBox(w, h, d, 0.85f),
                 new Vector3(x, y, z), new Vector3(pitch, 0f, 0f));
        // Cylinder along +Z (barrels, scopes, suppressors).
        void Cyl(List<CombineInstance> l, float r, float len,
                 float x, float y, float z) =>
            Part(l, MeshGen.TaperedCyl(r, r * 0.92f, len, 12),
                 new Vector3(x, y, z), new Vector3(90f, 0f, 0f));
        void Grip(List<CombineInstance> l, float z, float len = 0.13f)
        {
            SBox(l, 0.042f, len, 0.055f, 0f, -len * 0.42f, z, 18f);
            // Trigger guard + trigger ahead of the grip.
            Box(metal, 0.016f, 0.045f, 0.085f, 0f, -0.045f,
                z + 0.075f);
            Box(metal, 0.010f, 0.040f, 0.014f, 0f, -0.042f,
                z + 0.058f, 14f);
        }
        void Rail(float y, float z0, float z1, int teeth)
        {
            for (int i = 0; i < teeth; i++)
                Part(metal, MeshGen.Box(0.045f, 0.018f, 0.03f),
                     new Vector3(0f, y, Mathf.Lerp(z0, z1,
                         teeth == 1 ? 0f : i / (float)(teeth - 1))),
                     Vector3.zero);
        }
        void Optic(float y, float z, float len, float r, bool scope)
        {
            Cyl(metal, r, len, 0f, y, z);
            Cyl(metal, r * 1.18f, 0.03f, 0f, y, z + len * 0.48f);
            Cyl(accent, r * 0.82f, 0.012f, 0f, y, z + len * 0.51f);
            Box(metal, 0.03f, 0.045f, 0.04f, 0f, y - r - 0.018f,
                z - len * 0.28f);
            Box(metal, 0.03f, 0.045f, 0.04f, 0f, y - r - 0.018f,
                z + len * 0.28f);
            if (scope) // elevation turret
                Part(metal, MeshGen.TaperedCyl(0.02f, 0.02f, 0.035f, 10),
                     new Vector3(0f, y + r + 0.012f, z), Vector3.zero);
        }
        void Stock(float len, float z, List<CombineInstance> l)
        {
            SBox(l, 0.048f, 0.105f, len + 0.03f, 0f, 0.005f, z + 0.015f, -7f);
            Box(polymer, 0.052f, 0.125f, 0.028f, 0f, -0.012f,
                z - len * 0.52f, -7f);
        }
        void Bipod(float z)
        {
            for (int sx = -1; sx <= 1; sx += 2)
                Part(metal, MeshGen.TaperedCyl(0.009f, 0.007f, 0.24f, 8),
                     new Vector3(sx * 0.055f, -0.13f, z),
                     new Vector3(10f, 0f, sx * 22f));
        }
        // Curved magazine: two angled segments (AR/Ranger).
        void CurvedMag(float z, float drop)
        {
            var magList = neon ? polymer : accent;
            Box(magList, 0.042f, drop * 0.62f, 0.062f, 0f,
                -drop * 0.36f, z, 13f);
            Box(magList, 0.040f, drop * 0.52f, 0.058f, 0f,
                -drop * 0.82f, z + 0.035f, 30f);
        }
        void BrakeSlots(float y, float z, float w)
        {
            for (int i = 0; i < 3; i++)
                Part(accent, MeshGen.Box(w, 0.022f, 0.018f),
                     new Vector3(0f, y, z + i * 0.032f), Vector3.zero);
        }

        switch (type)
        {
            case WeaponType.Pistol:
                // Compact sidearm (0.27 m): slide, frame, sights.
                Box(metal, 0.045f, 0.055f, 0.21f, 0f, 0.045f, 0.075f);
                Box(metal, 0.04f, 0.04f, 0.17f, 0f, 0.005f, 0.05f);
                Cyl(metal, 0.016f, 0.05f, 0f, 0.05f, 0.185f);
                for (int i = 0; i < 3; i++) // slide serrations
                    Box(metal, 0.048f, 0.04f, 0.012f, 0f, 0.045f,
                        -0.01f + i * 0.025f);
                Grip(polymer, -0.015f, 0.125f);
                Box(accent, 0.044f, 0.028f, 0.06f, 0f, -0.115f,
                    -0.035f, 18f);
                Box(metal, 0.012f, 0.03f, 0.02f, 0f, 0.085f, 0.165f);
                Box(accent, 0.03f, 0.025f, 0.02f, 0f, 0.082f, -0.02f);
                break;

            case WeaponType.Revolver:
                // Long-barrel revolver (0.34 m): cylinder + wood grip.
                Box(metal, 0.045f, 0.07f, 0.15f, 0f, 0.03f, -0.01f);
                Cyl(metal, 0.038f, 0.07f, 0f, 0.035f, 0.02f);
                Cyl(metal, 0.019f, 0.20f, 0f, 0.05f, 0.165f);
                Box(metal, 0.032f, 0.032f, 0.18f, 0f, 0.012f, 0.155f);
                Box(metal, 0.018f, 0.016f, 0.20f, 0f, 0.075f, 0.165f);
                Box(accent, 0.014f, 0.034f, 0.018f, 0f, 0.095f, 0.25f);
                Box(metal, 0.02f, 0.045f, 0.03f, 0f, 0.07f, -0.085f,
                    -24f); // hammer
                Grip(wood, -0.045f, 0.14f);
                break;

            case WeaponType.SMG:
                // Short SMG (0.70 m): suppressor, stick mag, folder.
                Box(metal, 0.055f, 0.085f, 0.30f, 0f, 0.03f, 0.04f);
                Box(polymer, 0.06f, 0.07f, 0.15f, 0f, 0.025f, 0.235f);
                Rail(0.082f, -0.08f, 0.28f, 6);
                Cyl(metal, 0.014f, 0.10f, 0f, 0.04f, 0.345f);
                Cyl(accent, 0.025f, 0.10f, 0f, 0.04f, 0.40f);
                Box(neon ? polymer : accent, 0.04f, 0.21f, 0.055f, 0f, -0.115f, 0.09f,
                    5f);
                Grip(polymer, -0.06f);
                Box(metal, 0.035f, 0.05f, 0.15f, 0f, 0.035f, -0.175f);
                Box(polymer, 0.045f, 0.095f, 0.025f, 0f, 0.02f,
                    -0.255f);
                Optic(0.115f, 0.04f, 0.07f, 0.024f, false);
                break;

            case WeaponType.Shotgun:
                // Pump shotgun (1.00 m): wood pump/stock, tube mag.
                Box(metal, 0.06f, 0.09f, 0.27f, 0f, 0.03f, 0.0f);
                Cyl(metal, 0.021f, 0.46f, 0f, 0.058f, 0.37f);
                Cyl(metal, 0.017f, 0.42f, 0f, 0.008f, 0.35f);
                Cyl(accent, 0.025f, 0.05f, 0f, 0.058f, 0.60f);
                Box(wood, 0.066f, 0.062f, 0.19f, 0f, -0.002f, 0.30f);
                for (int i = 0; i < 4; i++)
                    Part(wood, MeshGen.Box(0.072f, 0.068f, 0.018f),
                         new Vector3(0f, -0.002f, 0.235f + i * 0.045f),
                         Vector3.zero);
                Grip(wood, -0.08f);
                Stock(0.27f, -0.255f, wood);
                Box(accent, 0.012f, 0.035f, 0.02f, 0f, 0.092f, 0.55f);
                Cyl(accent, 0.013f, 0.055f, 0.05f, -0.07f, -0.02f);
                break;

            case WeaponType.Ranger:
                // Wood-furniture rifle (0.98 m): gas tube, tall post,
                // big curved magazine. Original N Zone design.
                Box(metal, 0.055f, 0.09f, 0.30f, 0f, 0.03f, 0.05f);
                Box(metal, 0.05f, 0.035f, 0.28f, 0f, 0.085f, 0.04f);
                Box(wood, 0.062f, 0.07f, 0.19f, 0f, 0.025f, 0.285f);
                Cyl(wood, 0.017f, 0.19f, 0f, 0.075f, 0.285f);
                Cyl(metal, 0.0145f, 0.22f, 0f, 0.045f, 0.48f);
                Cyl(metal, 0.022f, 0.06f, 0f, 0.045f, 0.60f);
                Box(metal, 0.02f, 0.085f, 0.028f, 0f, 0.085f, 0.53f);
                Box(accent, 0.014f, 0.03f, 0.02f, 0f, 0.125f, 0.53f);
                Box(metal, 0.04f, 0.04f, 0.035f, 0f, 0.105f, 0.16f);
                CurvedMag(0.10f, 0.24f);
                Grip(wood, -0.06f);
                Stock(0.26f, -0.24f, wood);
                Box(metal, 0.012f, 0.03f, 0.10f, 0.035f, 0.04f,
                    -0.02f, -18f); // selector
                break;

            case WeaponType.Carbine:
                // Compact carbine (0.90 m): quad rail, carry handle,
                // collapsible stock. Original N Zone design.
                Box(metal, 0.055f, 0.09f, 0.28f, 0f, 0.03f, 0.05f);
                Box(polymer, 0.066f, 0.074f, 0.20f, 0f, 0.028f, 0.27f);
                Rail(0.082f, -0.07f, 0.34f, 7);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int i = 0; i < 3; i++)
                        Part(metal, MeshGen.Box(0.016f, 0.04f, 0.03f),
                             new Vector3(sx * 0.042f, 0.028f,
                                         0.20f + i * 0.07f),
                             Vector3.zero);
                Cyl(metal, 0.0145f, 0.17f, 0f, 0.045f, 0.445f);
                Cyl(metal, 0.022f, 0.055f, 0f, 0.045f, 0.545f);
                Box(metal, 0.022f, 0.075f, 0.028f, 0f, 0.08f, 0.38f);
                Box(metal, 0.034f, 0.028f, 0.19f, 0f, 0.115f, 0.0f);
                Box(metal, 0.034f, 0.04f, 0.03f, 0f, 0.088f, -0.07f);
                Box(metal, 0.034f, 0.04f, 0.03f, 0f, 0.088f, 0.07f);
                Optic(0.115f, 0.20f, 0.075f, 0.025f, false);
                CurvedMag(0.10f, 0.20f);
                Grip(polymer, -0.06f);
                Box(polymer, 0.04f, 0.09f, 0.05f, 0f, -0.045f, 0.27f,
                    10f);
                Cyl(metal, 0.02f, 0.13f, 0f, 0.035f, -0.145f);
                Box(polymer, 0.05f, 0.10f, 0.15f, 0f, 0.0f, -0.27f);
                Box(polymer, 0.052f, 0.125f, 0.028f, 0f, -0.012f,
                    -0.35f);
                break;

            case WeaponType.LMG:
                // Belt-fed LMG (1.12 m): wide receiver, ammo box,
                // bipod, carry handle, heavy barrel + brake.
                Box(metal, 0.078f, 0.115f, 0.36f, 0f, 0.035f, 0.06f);
                Box(metal, 0.072f, 0.04f, 0.28f, 0f, 0.108f, 0.06f);
                Rail(0.138f, -0.05f, 0.17f, 5);
                Box(polymer, 0.072f, 0.078f, 0.19f, 0f, 0.03f, 0.325f);
                Cyl(metal, 0.019f, 0.24f, 0f, 0.05f, 0.53f);
                Cyl(metal, 0.029f, 0.085f, 0f, 0.05f, 0.685f);
                BrakeSlots(0.05f, 0.66f, 0.062f);
                Box(neon ? polymer : accent, 0.115f, 0.15f, 0.16f, 0f, -0.115f, 0.11f);
                Box(metal, 0.125f, 0.03f, 0.17f, 0f, -0.032f, 0.11f);
                for (int i = 0; i < 4; i++) // belt links
                    Part(accent, MeshGen.Box(0.028f, 0.022f, 0.04f),
                         new Vector3(0.055f, -0.03f + i * 0.022f,
                                     0.15f - i * 0.008f),
                         new Vector3(0f, 0f, -20f));
                Grip(polymer, -0.07f);
                Stock(0.27f, -0.26f, polymer);
                Box(metal, 0.03f, 0.025f, 0.16f, 0f, 0.168f, 0.26f);
                Box(metal, 0.03f, 0.05f, 0.03f, 0f, 0.138f, 0.20f);
                Box(metal, 0.03f, 0.05f, 0.03f, 0f, 0.138f, 0.32f);
                Optic(0.158f, 0.0f, 0.08f, 0.026f, false);
                Bipod(0.44f);
                break;

            case WeaponType.DMR:
                // Marksman rifle (1.14 m): long barrel, big scope,
                // cheek stock, bipod.
                Box(metal, 0.055f, 0.09f, 0.32f, 0f, 0.03f, 0.06f);
                Box(polymer, 0.06f, 0.07f, 0.26f, 0f, 0.025f, 0.34f);
                Rail(0.082f, -0.08f, 0.44f, 8);
                Cyl(metal, 0.015f, 0.28f, 0f, 0.045f, 0.60f);
                Cyl(metal, 0.025f, 0.07f, 0f, 0.045f, 0.755f);
                Box(neon ? polymer : accent, 0.042f, 0.14f, 0.06f, 0f, -0.09f, 0.12f,
                    10f);
                Grip(polymer, -0.06f);
                Stock(0.27f, -0.25f, polymer);
                Box(neon ? polymer : accent, 0.055f, 0.04f, 0.16f, 0f, 0.078f, -0.24f);
                Optic(0.128f, 0.06f, 0.21f, 0.031f, true);
                Bipod(0.44f);
                break;

            case WeaponType.Sniper:
                // Longest gun (1.28 m): long barrel + brake, big
                // scope, bolt handle, cheek stock, bipod.
                Box(metal, 0.055f, 0.09f, 0.32f, 0f, 0.03f, 0.06f);
                Box(polymer, 0.06f, 0.07f, 0.24f, 0f, 0.025f, 0.33f);
                Rail(0.082f, -0.08f, 0.42f, 8);
                Cyl(metal, 0.016f, 0.40f, 0f, 0.045f, 0.65f);
                Cyl(metal, 0.027f, 0.10f, 0f, 0.045f, 0.875f);
                BrakeSlots(0.045f, 0.845f, 0.058f);
                Box(neon ? polymer : accent, 0.042f, 0.13f, 0.06f, 0f, -0.085f, 0.12f,
                    10f);
                Grip(polymer, -0.06f);
                Stock(0.28f, -0.26f, polymer);
                Box(neon ? polymer : accent, 0.055f, 0.04f, 0.17f, 0f, 0.078f, -0.25f);
                Part(metal, MeshGen.TaperedCyl(0.010f, 0.010f, 0.07f, 8),
                     new Vector3(0.05f, 0.05f, -0.06f),
                     new Vector3(0f, 0f, 90f)); // bolt handle
                Part(polymer, MeshGen.Sphere(0.020f, 10, 8),
                     new Vector3(0.09f, 0.05f, -0.06f), Vector3.zero);
                Optic(0.132f, 0.06f, 0.24f, 0.034f, true);
                Bipod(0.42f);
                break;

            default: // AR (0.95 m)
                Box(metal, 0.055f, 0.09f, 0.30f, 0f, 0.03f, 0.06f);
                Box(polymer, 0.062f, 0.072f, 0.21f, 0f, 0.028f, 0.30f);
                Rail(0.082f, -0.07f, 0.38f, 7);
                Cyl(metal, 0.0145f, 0.19f, 0f, 0.045f, 0.495f);
                Cyl(metal, 0.022f, 0.06f, 0f, 0.045f, 0.59f);
                BrakeSlots(0.045f, 0.575f, 0.048f);
                CurvedMag(0.11f, 0.22f);
                Grip(polymer, -0.06f);
                Box(polymer, 0.04f, 0.09f, 0.05f, 0f, -0.045f, 0.30f,
                    10f);
                Stock(0.26f, -0.24f, polymer);
                Optic(0.115f, 0.07f, 0.09f, 0.026f, false);
                Box(metal, 0.014f, 0.045f, 0.025f, 0f, 0.085f, 0.42f);
                break;
        }

        if (neon)
        {
            // Original cyan energy lines along receiver + barrel
            // (every weapon, so the Kosal skin reads on all 10).
            float muzzle = LengthFor(type) * 0.62f;
            float lineLen = Mathf.Max(0.12f, muzzle);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Part(accent, MeshGen.SoftBox(0.012f, 0.016f, lineLen,
                         0.35f),
                     new Vector3(sx * 0.034f, 0.035f,
                                 lineLen * 0.32f), Vector3.zero);
                Part(accent, MeshGen.SoftBox(0.010f, 0.012f,
                         lineLen * 0.7f, 0.35f),
                     new Vector3(sx * 0.030f, 0.008f,
                                 lineLen * 0.30f), Vector3.zero);
            }
            Cyl(accent, 0.026f, 0.018f, 0f, 0.045f,
                Mathf.Max(0.16f, muzzle + 0.02f));
        }

        // Default-skin accent identity per weapon (muted military
        // tones); an equipped skin overrides it entirely.
        Color accentTint = skin.AccentTint;
        if (skin.IsDefault)
        {
            switch (type)
            {
                case WeaponType.Pistol:
                case WeaponType.Revolver:
                    accentTint = new Color(1.50f, 1.35f, 1.15f); break;
                case WeaponType.SMG:
                    accentTint = new Color(1.20f, 1.50f, 1.10f); break;
                case WeaponType.Shotgun:
                case WeaponType.Ranger:
                    accentTint = new Color(1.40f, 1.20f, 0.95f); break;
                case WeaponType.LMG:
                    accentTint = new Color(1.35f, 1.40f, 1.05f); break;
                case WeaponType.DMR:
                case WeaponType.Sniper:
                    accentTint = new Color(1.05f, 1.30f, 1.60f); break;
                default:
                    accentTint = new Color(1.35f, 1.40f, 1.15f); break;
            }
        }

        void Finish(List<CombineInstance> parts, string tex,
                    Color tint, string partName, bool emissive = false)
        {
            if (parts.Count == 0) return;
            var mesh = new Mesh { name = partName };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            var go = new GameObject(partName);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            var mat = emissive && skin.EmissionStrength > 0f
                ? NZoneMaterials.For(tex, tint, Vector2.one,
                    NZMatKind.Diffuse, 0f, skin.Emission,
                    skin.EmissionStrength)
                : NZoneMaterials.For(tex, tint);
            if (mat != null) renderer.sharedMaterial = mat;
            renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
        Finish(metal, "gunMetal", skin.MetalTint, "HeldMetal");
        Finish(polymer, skin.PolymerTex, skin.PolymerTint,
               "HeldPolymer");
        Finish(accent, "gunPolymer", accentTint,
               neon ? "HeldAccent_Neon" : "HeldAccent", emissive: true);
        Finish(wood, "wood", skin.IsDefault
                   ? new Color(0.88f, 0.74f, 0.60f)
                   : skin.PolymerTint * 0.55f,
               "HeldWood");
        return root;
    }
}
