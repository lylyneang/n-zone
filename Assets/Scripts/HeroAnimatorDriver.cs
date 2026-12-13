// N Zone — HeroAnimatorDriver.cs
// Drives a Blender-sculpted hero: measures the gameplay root's world
// speed (player CharacterController / bot steering move the parent,
// the model is a child) and feeds the Animator blend tree
// (AimIdle -> Walk -> Run on the "Speed" parameter, m/s). Also owns
// the hand-parented rifle visual (weapon switching scales it per
// weapon type) and a small recoil impulse applied to the chest bone
// after the Animator has posed the rig. Replaces CharacterAnimator
// for sculpted heroes; procedural fallback models keep using
// CharacterAnimator exactly as before.
using UnityEngine;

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
    // Velocity contract (secret-team animation research): actual
    // local velocity + turn rate feed animation, not input intent.
    public float MoveX { get; private set; }
    public float MoveZ { get; private set; }
    public float TurnRate { get; private set; }
    float aimPitch;
    float hitFlinch, hitVel;
    float deathAmt;
    bool dead;
    float airAmt;
    public void SetAimPitch(float pitchDeg) =>
        aimPitch = Mathf.Clamp(pitchDeg, -50f, 50f);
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
    float recoil, recoilVel;            // degrees of chest kick
    Vector3 rifleBaseScale = Vector3.one;
    Quaternion rifleBaseRotation = Quaternion.identity;
    float reloadStart = -10f;
    float reloadDuration = 1f;
    float lastYaw;
    bool hasLastYaw;
    float lean;
    float animTime;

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

    // Weapon switching visual: one hand-parented rifle mesh, scaled
    // per weapon (short pistol, long sniper...). The sculpted mesh's
    // own merged rifle submesh is hidden by HeroFactory, so there is
    // never a double rifle. Accent tint shifts subtly per type.
    public void SetWeapon(WeaponType type)
    {
        CurrentWeapon = type;
        if (rifle == null) return;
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

    public void InitRifleBaseScale()
    {
        if (rifle != null)
        {
            rifleBaseScale = rifle.transform.localScale;
            rifleBaseRotation = rifle.transform.localRotation;
        }
    }

    void Start()
    {
        lastPos = transform.position;
        hasLastPos = true;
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
        smoothSpeed = Mathf.Lerp(smoothSpeed, rawSpeed,
                                 1f - Mathf.Exp(-10f * dt));
        CurrentSpeed = smoothSpeed;
        float yaw = transform.eulerAngles.y;
        if (!hasLastYaw) { lastYaw = yaw; hasLastYaw = true; }
        float yawRate = Mathf.DeltaAngle(lastYaw, yaw) / dt;
        lastYaw = yaw;
        TurnRate = yawRate;
        Vector3 localVel = transform.InverseTransformDirection(
            delta / dt);
        MoveX = localVel.x; MoveZ = localVel.z;
        float targetLean = Mathf.Clamp(-yawRate * 0.018f, -4.5f, 4.5f) *
                           Mathf.Clamp01(smoothSpeed / 4f);
        lean = Mathf.Lerp(lean, targetLean,
                          1f - Mathf.Exp(-7f * dt));
        if (animator != null)
        {
            animator.SetFloat("Speed", smoothSpeed);
            animator.SetFloat("MoveX", MoveX);
            animator.SetFloat("MoveZ", MoveZ);
            animator.SetFloat("TurnRate", TurnRate);
            // Playback rate tracks ground speed so feet don't skate
            // badly at bot/player speeds (5-9 m/s); idle breathing
            // stays at authored rate.
            // Playback clamp 0.80-1.25x (research): beyond that
            // the gait itself looks rushed/floaty (foot skating).
            animator.speed = smoothSpeed < 0.3f ? 1f
                : Mathf.Clamp(0.62f + smoothSpeed * 0.085f, 0.80f, 1.25f);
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
        // Breathing/aim sway at idle, stride bob while moving, and
        // a small turn lean — secondary motion that keeps the
        // licensed mocap from feeling frozen between poses.
        float idle = 1f - Mathf.Clamp01(smoothSpeed / 2.5f);
        float breath = Mathf.Sin(animTime * 1.55f) * 0.55f * idle;
        float sway = Mathf.Sin(animTime * 0.83f + 1.2f) * 0.45f * idle;
        float stride = Mathf.Sin(animTime * (5.2f + smoothSpeed * 0.55f)) *
                       Mathf.Clamp(smoothSpeed * 0.16f, 0f, 1.15f);
        hitVel += (-320f * hitFlinch - 24f * hitVel) * dt;
        hitFlinch = Mathf.Clamp(hitFlinch + hitVel * dt, -3f, 7f);
        if (dead) deathAmt = Mathf.MoveTowards(deathAmt, 1f, dt * 2.2f);
        if (!baseCaptured && (dead || crouchAmt > 0.001f ||
                              proneAmt > 0.001f))
            SetStance(crouchAmt, proneAmt);
        if (baseCaptured && (crouchAmt > 0.001f || proneAmt > 0.001f ||
                             deathAmt > 0.001f ||
                             transform.localRotation != baseLocalRot))
        {
            float crawlBob = proneAmt > 0.5f
                ? Mathf.Sin(animTime * 6f) * 0.02f *
                  Mathf.Clamp01(smoothSpeed) : 0f;
            transform.localRotation = baseLocalRot *
                Quaternion.Euler(proneAmt * 84f * (1f - deathAmt) -
                                 deathAmt * 82f, 0f, deathAmt * 8f);
            transform.localPosition = baseLocalPos + new Vector3(
                0f, -0.10f * crouchAmt + 0.02f * proneAmt + crawlBob,
                -0.55f * proneAmt);
            float squash = 1f - 0.24f * crouchAmt;
            transform.localScale = new Vector3(
                1f + 0.05f * crouchAmt, squash, 1f);
            if (blobShadow != null)
            {
                blobShadow.localRotation =
                    Quaternion.Inverse(transform.localRotation) *
                    Quaternion.Euler(90f, 0f, 0f);
                blobShadow.localPosition = new Vector3(0f,
                    0.012f + proneAmt * 0.55f, proneAmt * 0.8f);
                float bs = 1f + proneAmt * 0.9f;
                blobShadow.localScale = new Vector3(1f, bs, 1f);
            }
        }
        if (chestBone != null)
            chestBone.localRotation *= Quaternion.Euler(
                -recoil + breath + stride + reloadPose * 7f +
                crouchAmt * 16f - proneAmt * 10f + aimPitch * 0.55f +
                hitFlinch + airAmt * 6f +
                Mathf.Clamp(smoothSpeed * 0.55f, 0f, 4.5f),
                sway - reloadPose * 10f,
                lean + reloadPose * 5f);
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
        if (rifle != null)
        {
            Quaternion reloadRot = Quaternion.Euler(
                reloadPose * 24f, -reloadPose * 13f,
                reloadPose * 9f);
            rifle.transform.localRotation =
                rifleBaseRotation * reloadRot;
        }
    }
}
