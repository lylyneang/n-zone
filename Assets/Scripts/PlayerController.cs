// N Zone — PlayerController.cs
// Third-person player: WASD + mouse on desktop, MobileControls joystick
// + fire button on Android. Health, armour, deployable cover wall.
using UnityEngine;

public enum PlayerStance { Stand, Crouch, Prone }

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(Health))]
public class PlayerController : MonoBehaviour
{
    // v1.4.0 stance + snap-aim (Lyly: prone / crouch / snap).
    public PlayerStance Stance { get; private set; }
    public bool IsSnapping { get; private set; }
    public float CrouchAmount { get; private set; }
    public float ProneAmount { get; private set; }
    public float MuzzleHeight =>
        Mathf.Lerp(1.42f, 1.02f, CrouchAmount) * (1f - ProneAmount) +
        0.45f * ProneAmount;
    HeroAnimatorDriver heroDriver;
    bool wasSnapping;

    public void ToggleCrouch() =>
        SetStance(Stance == PlayerStance.Crouch
            ? PlayerStance.Stand : PlayerStance.Crouch);
    public void ToggleProne() =>
        SetStance(Stance == PlayerStance.Prone
            ? PlayerStance.Stand : PlayerStance.Prone);
    public void SetStance(PlayerStance stance)
    {
        Stance = stance;
        NZoneHaptics.Shoot(false);
    }
    // Research caps at this game's scale: crouch ~1.9 m/s,
    // prone crawl ~0.9 m/s (walk base 6 m/s).
    public float StanceSpeedMultiplier =>
        Stance == PlayerStance.Prone ? 0.15f :
        Stance == PlayerStance.Crouch ? 0.32f : 1f;
    public float AdsAmount { get; private set; }
    Vector3 planarVelocity;
    public float SpreadMultiplier =>
        (Stance == PlayerStance.Prone ? 0.45f :
         Stance == PlayerStance.Crouch ? 0.65f : 1f) *
        (IsSnapping ? 0.55f : 1f);

    [Header("Movement")]
    public float walkSpeed = 6f;
    public float sprintSpeed = 9f;
    public float jumpForce = 5f;
    public float mouseSensitivity = 2f;

    [Header("Combat")]
    public WeaponSystem weapon;
    public int armour = 0; // 0-100, absorbs half damage while > 0
    public int coverWalls = 2;
    public bool IsRunning { get; private set; }
    public float CurrentSpeed { get; private set; }

    CharacterController controller;
    Health health;
    Camera cam;
    float pitch;
    Vector3 velocity;
    Vector3 lastPos;
    float strideAccum;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        health = GetComponent<Health>();
        cam = Camera.main;
        lastPos = transform.position;
        health.onDeath += _ =>
        {
            GetComponentInChildren<HeroAnimatorDriver>()?.OnDeath();
            GameManager.Instance?.RegisterDeath(true);
        };
        // HUD HP can never go stale, whatever damaged the player.
        health.onChanged += () =>
        {
            if (HUD.Instance != null)
                HUD.Instance.RefreshHealth(health.CurrentHealth, health.maxHealth, armour);
        };
    }

    void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.State != MatchState.Playing) return;

        // Stance keys (desktop) + snap aim (RMB / SNAP button).
        if (Input.GetKeyDown(KeyCode.C)) ToggleCrouch();
        if (Input.GetKeyDown(KeyCode.Z)) ToggleProne();
        IsSnapping = Input.GetMouseButton(1) || MobileControls.SnapHeld;
        if (IsSnapping && !wasSnapping) SnapToEnemy();
        wasSnapping = IsSnapping;
        // Smooth stance blend (animation research: transitions,
        // never pops) driving model pose + collider + camera.
        float blendRate = 4.5f * Time.deltaTime;
        CrouchAmount = Mathf.MoveTowards(CrouchAmount,
            Stance == PlayerStance.Crouch ? 1f : 0f, blendRate);
        ProneAmount = Mathf.MoveTowards(ProneAmount,
            Stance == PlayerStance.Prone ? 1f : 0f, blendRate);
        if (controller != null)
        {
            float h = Mathf.Lerp(2f, 1.25f, CrouchAmount);
            h = Mathf.Lerp(h, 0.7f, ProneAmount);
            controller.height = h;
            controller.center = new Vector3(0f, (h - 2f) * 0.5f, 0f);
        }
        if (heroDriver == null)
            heroDriver = GetComponentInChildren<HeroAnimatorDriver>();
        if (heroDriver != null)
        {
            heroDriver.SetStance(CrouchAmount, ProneAmount);
            heroDriver.RecoilScale = SpreadMultiplier;
            heroDriver.SetAimPitch(pitch);
            heroDriver.SetAirborne(controller != null &&
                                   !controller.isGrounded);
        }
        if (weapon != null)
        {
            weapon.SpreadMultiplier = SpreadMultiplier;
            weapon.RecoilMultiplier = SpreadMultiplier;
        }
        if (HUD.Instance != null)
            HUD.Instance.SetScope(IsSnapping && weapon != null &&
                weapon.Current != null &&
                (weapon.Current.type == WeaponType.Sniper ||
                 weapon.Current.type == WeaponType.DMR));

        // Look: mouse on desktop, drag-to-look from MobileControls on phone.
        float sens = mouseSensitivity *
                     Mathf.Lerp(1f, 0.45f, AdsAmount);
        float lookX = Input.GetAxis("Mouse X") + MobileControls.LookDelta.x;
        float lookY = Input.GetAxis("Mouse Y") + MobileControls.LookDelta.y;
        pitch = Mathf.Clamp(pitch - lookY * sens, -80f, 80f);
        transform.Rotate(0f, lookX * sens, 0f);
        if (cam != null)
        {
            cam.transform.localEulerAngles = new Vector3(pitch, 0f, 0f);
            // Camera drops with stance and pushes in on snap;
            // FOV zoom is per weapon (scope for DMR/sniper).
            Vector3 camTarget = new Vector3(0f, 2.6f, -6.5f);
            camTarget = Vector3.Lerp(camTarget,
                new Vector3(0f, 1.95f, -5.7f), CrouchAmount);
            camTarget = Vector3.Lerp(camTarget,
                new Vector3(0f, 1.25f, -5.3f), ProneAmount);
            float fovTarget = 63f;
            if (AdsAmount > 0.01f && weapon != null &&
                weapon.Current != null)
            {
                camTarget = Vector3.Lerp(camTarget, new Vector3(0.55f,
                    camTarget.y - 0.55f, -3.1f), AdsAmount);
                float adsFov = weapon.Current.type == WeaponType.Sniper
                    ? 22f : weapon.Current.type == WeaponType.DMR
                    ? 30f : weapon.Current.type == WeaponType.Ranger ||
                      weapon.Current.type == WeaponType.Carbine ||
                      weapon.Current.type == WeaponType.AR ? 42f : 50f;
                fovTarget = Mathf.Lerp(63f, adsFov, AdsAmount);
            }
            float k = 1f - Mathf.Exp(-10f * Time.deltaTime);
            cam.transform.localPosition = Vector3.Lerp(
                cam.transform.localPosition, camTarget, k);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fovTarget, k);
        }

        // Move: WASD keys + virtual joystick (either source works).
        Vector2 stick = MobileControls.MoveStick;
        Vector3 input = new Vector3(Input.GetAxis("Horizontal") + stick.x, 0f,
                                     Input.GetAxis("Vertical") + stick.y);
        input = Vector3.ClampMagnitude(input, 1f);
        // Sprint only in the forward cone (research): strafing /
        // backpedalling caps at walk speed.
        IsRunning = Stance == PlayerStance.Stand && input.y > 0.35f &&
            (Input.GetKey(KeyCode.LeftShift) || MobileControls.IsRunning);
        // ADS01: smooth aim amount, weapon-class ADS time.
        float adsTime = weapon != null && weapon.Current != null
            ? (weapon.Current.type == WeaponType.Sniper ? 0.33f :
               weapon.Current.type == WeaponType.DMR ||
               weapon.Current.type == WeaponType.LMG ? 0.26f :
               weapon.Current.type == WeaponType.SMG ||
               weapon.Current.type == WeaponType.Pistol ? 0.14f : 0.19f)
            : 0.19f;
        AdsAmount = Mathf.MoveTowards(AdsAmount,
            IsSnapping ? 1f : 0f, Time.deltaTime / adsTime);
        float speed = (IsRunning ? sprintSpeed : walkSpeed) *
                      StanceSpeedMultiplier *
                      Mathf.Lerp(1f, 0.45f, AdsAmount);
        if (input.y < -0.1f) speed *= 0.72f; // backpedal cap
        Vector3 desired = transform.TransformDirection(input) * speed;
        // Acceleration/deceleration (research): no instant pops.
        float accel = desired.sqrMagnitude > planarVelocity.sqrMagnitude
            ? 16f : 22f;
        planarVelocity = Vector3.MoveTowards(planarVelocity, desired,
                                             accel * Time.deltaTime);
        CurrentSpeed = planarVelocity.magnitude;
        Vector3 move = planarVelocity;
        // Grounded: pin vertical velocity so it cannot accumulate
        // while standing (it used to grow without bound).
        if (controller.isGrounded && velocity.y < 0f) velocity.y = -2f;
        velocity.y -= 20f * Time.deltaTime;
        if (controller.isGrounded && Input.GetButtonDown("Jump") &&
            Stance == PlayerStance.Stand) velocity.y = jumpForce;
        controller.Move((move + new Vector3(0f, velocity.y, 0f)) * Time.deltaTime);
        // Footsteps: distance-based stride while grounded and moving.
        Vector3 delta = transform.position - lastPos;
        lastPos = transform.position;
        if (controller.isGrounded)
        {
            strideAccum += new Vector2(delta.x, delta.z).magnitude;
            float stride = speed > walkSpeed ? 3.0f : 2.3f;
            if (strideAccum >= stride)
            {
                strideAccum = 0f;
                NZoneAudio.PlayFootstep(transform.position, true);
            }
        }
        else strideAccum = 0f;
        // Anti-fall safety: if anything ever drops the player through
        // the world, put them back on the ground instead of dying.
        if (transform.position.y < -5f)
        {
            var p = transform.position;
            p.y = 1f;
            transform.position = p;
            velocity.y = 0f;
        }

        // Fire / reload / wall.
        if ((Input.GetButton("Fire1") || MobileControls.FireHeld) && weapon != null)
        {
            Vector3 origin = cam != null ? cam.transform.position : transform.position + Vector3.up * 1.6f;
            Vector3 dir = cam != null ? cam.transform.forward : transform.forward;
            weapon.TryFire(origin, dir);
        }
        if (Input.GetKeyDown(KeyCode.R)) weapon?.StartReload();
        if (Input.GetKeyDown(KeyCode.Q) || MobileControls.WallPressed) DeployWall();
    }

    // Snap-aim: on entering snap, rotate toward a visible enemy
    // already near the crosshair (existing aim-assist LOS rules,
    // wider 12-degree snap cone). No enemy near = plain ADS zoom.
    void SnapToEnemy()
    {
        if (cam == null || weapon == null || weapon.Current == null)
            return;
        Vector3 dir = WeaponSystem.ApplyAimAssist(
            cam.transform.position, cam.transform.forward,
            weapon.Current.range, 12f);
        if (Vector3.Angle(dir, cam.transform.forward) < 0.05f)
            return;
        Vector3 flat = new Vector3(dir.x, 0f, dir.z);
        if (flat.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(
                flat.normalized);
        pitch = -Mathf.Asin(Mathf.Clamp(dir.normalized.y, -1f, 1f)) *
                Mathf.Rad2Deg;
        pitch = Mathf.Clamp(pitch, -80f, 80f);
        NZoneHaptics.Shoot(false);
    }

    public void TakeHit(int damage, string attacker)
    {
        int absorbed = Mathf.Min(armour, damage / 2);
        armour -= absorbed;
        int hpBefore = health.CurrentHealth;
        health.TakeDamage(damage - absorbed, attacker);
        if (HUD.Instance != null) HUD.Instance.RefreshHealth(health.CurrentHealth, health.maxHealth, armour);
        // Hurt feedback only when HP actually dropped (spawn
        // protection silently absorbs hits): sound + buzz + red
        // vignette flash, so damage reads even with sound off.
        if (health.CurrentHealth < hpBefore)
        {
            GetComponentInChildren<HeroAnimatorDriver>()?.OnHit();
            NZoneAudio.PlayHurt();
            NZoneHaptics.Hurt();
            if (HUD.Instance != null) HUD.Instance.FlashHurt();
        }
    }

    public void DeployWall()
    {
        if (coverWalls <= 0) return;
        coverWalls--;
        Vector3 pos = transform.position + transform.forward * 2f;
        CoverWall.Spawn(pos, transform.rotation);
        NZoneAudio.PlayWall();
        if (HUD.Instance != null) HUD.Instance.RefreshWalls(coverWalls);
    }

    public void AddArmour(int amount) { armour = Mathf.Min(100, armour + amount); }
}
