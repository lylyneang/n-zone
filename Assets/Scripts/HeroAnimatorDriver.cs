// N Zone — HeroAnimatorDriver.cs
// Drives a licensed-model hero: measures the gameplay root's world
// speed (player CharacterController / bot steering move the parent,
// the model is a child) and feeds the Animator blend tree
// (AimIdle -> Walk -> Run on the "Speed" parameter, m/s).
//
// v1.5.0 held-weapon visuals: the hero's own skinned rifle (grip
// baked into the clips) is replaced, once calibrated, by a
// lightweight original held model per weapon CLASS (pistol /
// revolver share the sidearm silhouette with variant scale+accent,
// AR/Ranger/Carbine the rifle, DMR/Sniper the marksman), parented
// to a socket on the right-hand bone. Only the equipped class is
// active (<=3 merged renderers: metal / polymer-or-wood / accent).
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
    readonly Dictionary<HeldVisualType, GameObject> heldModels =
        new Dictionary<HeldVisualType, GameObject>();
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

    // Recoil impulse: call on every shot (WeaponSystem does).
    // Heavy weapons kick the chest/rifle visibly harder than an SMG.
    public void OnFire(WeaponType type = WeaponType.AR)
    {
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

    // Build all six held class models up front (HeroFactory calls
    // this so LODGroup can include their renderers; also called
    // lazily from SetWeapon/Start if a driver was made elsewhere).
    // Each model: grip at origin, barrel +Z, merged to <=3
    // renderers with shared materials. All start inactive except
    // the equipped class once calibrated.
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
        foreach (HeldVisualType cls in
                 System.Enum.GetValues(typeof(HeldVisualType)))
        {
            var model = HeldWeaponBuilder.Build(cls);
            model.transform.SetParent(heldSocket, false);
            model.SetActive(false);
            heldModels[cls] = model;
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

    // Per-type variant: length scale + muzzle/foregrip anchors.
    void HeldVariant(WeaponType type, out Vector3 scale,
                     out float muzzleZ, out float foregripZ)
    {
        switch (type)
        {
            case WeaponType.Pistol:
                scale = new Vector3(1f, 1f, 0.92f);
                muzzleZ = 0.24f; foregripZ = 0.02f; break;
            case WeaponType.Revolver:
                scale = new Vector3(1.05f, 1.05f, 1.18f);
                muzzleZ = 0.31f; foregripZ = 0.02f; break;
            case WeaponType.SMG:
                scale = Vector3.one;
                muzzleZ = 0.46f; foregripZ = 0.24f; break;
            case WeaponType.Shotgun:
                scale = Vector3.one;
                muzzleZ = 0.62f; foregripZ = 0.30f; break;
            case WeaponType.LMG:
                scale = new Vector3(1.08f, 1.08f, 1.05f);
                muzzleZ = 0.70f; foregripZ = 0.34f; break;
            case WeaponType.DMR:
                scale = new Vector3(1f, 1f, 0.94f);
                muzzleZ = 0.72f; foregripZ = 0.34f; break;
            case WeaponType.Sniper:
                scale = new Vector3(1f, 1f, 1.10f);
                muzzleZ = 0.84f; foregripZ = 0.36f; break;
            case WeaponType.Ranger:
                scale = new Vector3(1.04f, 1.04f, 1.03f);
                muzzleZ = 0.66f; foregripZ = 0.32f; break;
            case WeaponType.Carbine:
                scale = new Vector3(0.97f, 0.97f, 0.94f);
                muzzleZ = 0.60f; foregripZ = 0.30f; break;
            default: // AR
                scale = Vector3.one;
                muzzleZ = 0.64f; foregripZ = 0.31f; break;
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
                          kv.Key == CurrentHeldVisualType;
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
        float rawSpeed = delta.magnitude / dt;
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
        Vector3 rawVel = rawSpeed > 0f ? delta / dt : Vector3.zero;
        Vector3 prevVel = smoothVel;
        smoothVel = Vector3.Lerp(smoothVel, rawVel,
                                 1f - Mathf.Exp(-9f * dt));
        float yaw = transform.eulerAngles.y;
        if (!hasLastYaw) { lastYaw = yaw; hasLastYaw = true; }
        float yawRate = Mathf.DeltaAngle(lastYaw, yaw) / dt;
        lastYaw = yaw;
        TurnRate = yawRate;
        Vector3 localVel = transform.InverseTransformDirection(
            delta / dt);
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
            // Playback rate tracks actual ground speed so feet
            // don't skate: blend tree is AimIdle 0 / Walk 2 /
            // Run 5.6 m/s, gameplay walk 5.0 / sprint 7.6 (bots
            // 5-6.5). Rate ~0.85x at walk-clip speed, ~1.08x at
            // gameplay walk, ~1.27x at sprint; clamp 0.80-1.28x
            // (research: beyond ~±28% the gait looks rushed).
            // Idle breathing stays at authored rate.
            animator.speed = smoothSpeed < 0.3f ? 1f
                : Mathf.Clamp(0.70f + smoothSpeed * 0.075f, 0.80f, 1.28f);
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
        // Ease stance amounts for the pose (smoothstep settle);
        // gameplay amounts stay linear in PlayerController/BotAI.
        float crouchPose = crouchAmt * crouchAmt *
                           (3f - 2f * crouchAmt);
        float pronePose = proneAmt * proneAmt * (3f - 2f * proneAmt);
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
        float stride = Mathf.Sin(animTime * (5.2f + smoothSpeed * 0.55f)) *
                       Mathf.Clamp(smoothSpeed * 0.16f, 0f, 1.15f);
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
                ? Mathf.Sin(animTime * 6f) * 0.02f *
                  Mathf.Clamp01(smoothSpeed) : 0f;
            // Yaw (travel facing) outermost, then prone/death
            // pitch in the yawed frame; prone/death drive the
            // offset back to 0, so the body lies along aim.
            transform.localRotation = baseLocalRot *
                Quaternion.Euler(0f, modelYawOffset, 0f) *
                Quaternion.Euler(pronePose * 84f * (1f - deathAmt) -
                                 deathAmt * 82f, 0f, deathAmt * 8f);
            transform.localPosition = baseLocalPos + new Vector3(
                0f, -0.10f * crouchPose + 0.02f * pronePose + crawlBob,
                -0.55f * pronePose);
            float squash = 1f - 0.24f * crouchPose;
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
                sway - reloadPose * 10f + aimY * 0.35f,
                lean * 0.45f + reloadPose * 5f);
        if (neckBone != null)
            neckBone.localRotation *= Quaternion.Euler(
                aimP * 0.06f, aimY * 0.15f, 0f);
        if (headBone != null)
            headBone.localRotation *= Quaternion.Euler(
                aimP * 0.05f + breath * 0.3f, aimY * 0.10f, 0f);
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
            heldSocket.localPosition = heldCalLocalPos;
            heldSocket.localRotation = heldCalLocalRot * reloadRot *
                Quaternion.Euler(-recoil * 0.55f, 0f, 0f);
            heldSocket.localScale = heldCalLocalScale;
            if (recoil > 0.05f)
                heldSocket.position -= heldSocket.forward *
                                       recoil * 0.0035f;
        }

        ApplyIk(reloadPose, pronePose);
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
        if (footTier <= 0.01f || pronePose > 0.3f || airAmt > 0.4f)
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

// Original held-weapon models, one silhouette per class. Grip at
// origin (right palm), barrel along +Z, real-world proportions
// (rifle ~0.96 m, sidearm ~0.26 m). Detail parts are merged by
// material into <=3 renderers (metal / polymer / muted accent or
// wood) with shared NZoneMaterials, so a held gun costs the same
// as the old single rifle. Accents are desaturated military tones
// (olive/tan/slate) — readable class identity without a toy look.
public static class HeldWeaponBuilder
{
    public static GameObject Build(HeldVisualType cls)
    {
        var root = new GameObject("Held_" + cls);
        var metal = new List<CombineInstance>();
        var polymer = new List<CombineInstance>();
        var accent = new List<CombineInstance>();

        void Part(List<CombineInstance> list, Mesh mesh, Vector3 pos,
                  Vector3 euler)
        {
            list.Add(new CombineInstance
            {
                mesh = mesh,
                transform = Matrix4x4.TRS(pos, Quaternion.Euler(euler),
                                          Vector3.one),
            });
        }
        void Box(List<CombineInstance> l, float w, float h, float d,
                 float x, float y, float z, float pitch = 0f) =>
            Part(l, MeshGen.SoftBox(w, h, d), new Vector3(x, y, z),
                 new Vector3(pitch, 0f, 0f));
        void Cyl(List<CombineInstance> l, float r, float len,
                 float x, float y, float z) =>
            Part(l, MeshGen.TaperedCyl(r, r * 0.92f, len, 12),
                 new Vector3(x, y, z), new Vector3(90f, 0f, 0f));
        void Grip(List<CombineInstance> l, float z, float len = 0.13f) =>
            Box(l, 0.042f, len, 0.055f, 0f, -len * 0.42f, z, 18f);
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
            Cyl(accent, r * 0.8f, 0.012f, 0f, y, z + len * 0.51f);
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
            Box(l, 0.048f, 0.105f, len, 0f, 0.005f, z, -7f);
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

        switch (cls)
        {
            case HeldVisualType.Pistol:
                // Slide + frame; revolver variant stretches z and
                // the cylinder bulge below reads at a glance.
                Box(metal, 0.045f, 0.055f, 0.21f, 0f, 0.045f, 0.075f);
                Box(metal, 0.04f, 0.04f, 0.17f, 0f, 0.005f, 0.05f);
                Cyl(metal, 0.016f, 0.05f, 0f, 0.05f, 0.20f);
                Cyl(metal, 0.034f, 0.055f, 0f, 0.012f, 0.015f);
                Grip(polymer, -0.015f, 0.125f);
                Box(accent, 0.044f, 0.028f, 0.06f, 0f, -0.115f, -0.035f, 18f);
                Box(metal, 0.012f, 0.03f, 0.02f, 0f, 0.085f, 0.165f);
                Box(metal, 0.03f, 0.025f, 0.02f, 0f, 0.082f, -0.02f);
                break;

            case HeldVisualType.SMG:
                Box(metal, 0.055f, 0.085f, 0.30f, 0f, 0.03f, 0.06f);
                Box(polymer, 0.06f, 0.07f, 0.16f, 0f, 0.025f, 0.26f);
                Rail(0.082f, -0.06f, 0.30f, 6);
                Cyl(metal, 0.014f, 0.12f, 0f, 0.04f, 0.39f);
                Cyl(accent, 0.024f, 0.09f, 0f, 0.04f, 0.455f);
                Box(accent, 0.04f, 0.20f, 0.055f, 0f, -0.11f, 0.10f, 5f);
                Grip(polymer, -0.05f);
                Box(metal, 0.035f, 0.05f, 0.17f, 0f, 0.035f, -0.18f);
                Box(polymer, 0.045f, 0.095f, 0.025f, 0f, 0.02f, -0.27f);
                Optic(0.115f, 0.06f, 0.07f, 0.024f, false);
                break;

            case HeldVisualType.Shotgun:
                Box(metal, 0.06f, 0.09f, 0.26f, 0f, 0.03f, 0.02f);
                Cyl(metal, 0.020f, 0.40f, 0f, 0.055f, 0.34f);
                Cyl(metal, 0.016f, 0.36f, 0f, 0.005f, 0.32f);
                Cyl(accent, 0.024f, 0.05f, 0f, 0.055f, 0.555f);
                Box(accent, 0.065f, 0.06f, 0.17f, 0f, -0.005f, 0.28f);
                for (int i = 0; i < 4; i++)
                    Part(accent, MeshGen.Box(0.07f, 0.065f, 0.018f),
                         new Vector3(0f, -0.005f, 0.22f + i * 0.04f),
                         Vector3.zero);
                Grip(accent, -0.07f);
                Stock(0.24f, -0.24f, accent);
                Box(metal, 0.012f, 0.035f, 0.02f, 0f, 0.09f, 0.50f);
                break;

            case HeldVisualType.LMG:
                Box(metal, 0.075f, 0.11f, 0.36f, 0f, 0.035f, 0.08f);
                Box(metal, 0.07f, 0.04f, 0.28f, 0f, 0.105f, 0.08f);
                Rail(0.135f, -0.04f, 0.18f, 5);
                Box(polymer, 0.07f, 0.075f, 0.18f, 0f, 0.03f, 0.33f);
                Cyl(metal, 0.019f, 0.24f, 0f, 0.05f, 0.53f);
                Cyl(metal, 0.028f, 0.08f, 0f, 0.05f, 0.67f);
                Box(accent, 0.11f, 0.14f, 0.15f, 0f, -0.11f, 0.12f);
                Box(metal, 0.12f, 0.03f, 0.16f, 0f, -0.03f, 0.12f);
                Grip(polymer, -0.06f);
                Stock(0.24f, -0.24f, polymer);
                Box(metal, 0.03f, 0.025f, 0.16f, 0f, 0.165f, 0.26f);
                Box(metal, 0.03f, 0.05f, 0.03f, 0f, 0.135f, 0.20f);
                Box(metal, 0.03f, 0.05f, 0.03f, 0f, 0.135f, 0.32f);
                Optic(0.155f, 0.02f, 0.08f, 0.026f, false);
                Bipod(0.42f);
                break;

            case HeldVisualType.Marksman:
                Box(metal, 0.055f, 0.09f, 0.32f, 0f, 0.03f, 0.06f);
                Box(polymer, 0.06f, 0.07f, 0.24f, 0f, 0.025f, 0.32f);
                Rail(0.082f, -0.08f, 0.40f, 8);
                Cyl(metal, 0.015f, 0.34f, 0f, 0.045f, 0.59f);
                Cyl(metal, 0.025f, 0.09f, 0f, 0.045f, 0.775f);
                Box(accent, 0.042f, 0.13f, 0.06f, 0f, -0.085f, 0.12f, 10f);
                Grip(polymer, -0.05f);
                Stock(0.26f, -0.25f, polymer);
                Box(accent, 0.055f, 0.04f, 0.15f, 0f, 0.075f, -0.24f);
                Optic(0.125f, 0.06f, 0.22f, 0.031f, true);
                Bipod(0.40f);
                break;

            default: // Rifle (AR / Ranger / Carbine)
                Box(metal, 0.055f, 0.09f, 0.30f, 0f, 0.03f, 0.06f);
                Box(polymer, 0.062f, 0.072f, 0.20f, 0f, 0.028f, 0.29f);
                Rail(0.082f, -0.07f, 0.36f, 7);
                Cyl(metal, 0.0145f, 0.20f, 0f, 0.045f, 0.48f);
                Cyl(metal, 0.022f, 0.06f, 0f, 0.045f, 0.60f);
                Box(accent, 0.042f, 0.17f, 0.062f, 0f, -0.105f, 0.11f, 13f);
                Grip(polymer, -0.05f);
                Box(polymer, 0.04f, 0.09f, 0.05f, 0f, -0.045f, 0.30f, 10f);
                Stock(0.24f, -0.24f, polymer);
                Optic(0.115f, 0.07f, 0.09f, 0.026f, false);
                Box(metal, 0.014f, 0.045f, 0.025f, 0f, 0.085f, 0.40f);
                break;
        }

        // Muted per-class accent identity.
        Color accentTint;
        string accentTex = "gunPolymer";
        switch (cls)
        {
            case HeldVisualType.Pistol:
                accentTint = new Color(0.85f, 0.78f, 0.68f); break;
            case HeldVisualType.SMG:
                accentTint = new Color(0.75f, 0.85f, 0.72f); break;
            case HeldVisualType.Shotgun:
                accentTint = new Color(0.72f, 0.52f, 0.34f);
                accentTex = "wood"; break;
            case HeldVisualType.LMG:
                accentTint = new Color(0.80f, 0.82f, 0.66f); break;
            case HeldVisualType.Marksman:
                accentTint = new Color(0.68f, 0.78f, 0.90f); break;
            default:
                accentTint = new Color(0.82f, 0.84f, 0.74f); break;
        }

        void Finish(List<CombineInstance> parts, string tex,
                    Color tint, string partName)
        {
            if (parts.Count == 0) return;
            var mesh = new Mesh { name = partName };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            var go = new GameObject(partName);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            var mat = NZoneMaterials.For(tex, tint);
            if (mat != null) renderer.sharedMaterial = mat;
            renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
        Finish(metal, "gunMetal", new Color(1.55f, 1.65f, 1.80f),
               "HeldMetal");
        Finish(polymer, "gunPolymer", new Color(1.30f, 1.28f, 1.24f),
               "HeldPolymer");
        Finish(accent, accentTex, accentTint, "HeldAccent");
        return root;
    }
}
