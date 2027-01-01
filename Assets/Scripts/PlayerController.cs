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
    // Relative to the player root, which sits 1 m up: stand muzzle
    // ~1.42 m world = +0.42 here (was +1.42, FX floated overhead).
    public float MuzzleHeight =>
        Mathf.Lerp(0.42f, 0.02f, CrouchAmount) * (1f - ProneAmount) -
        0.55f * ProneAmount;
    HeroAnimatorDriver heroDriver;
    public int HeroDriverId => heroDriver != null
        ? heroDriver.GetInstanceID() : -1;
    CharacterAnimator fallbackAnim;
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
    // prone crawl ~0.9 m/s (walk base 5 m/s, v1.5.0 run fix).
    public float StanceSpeedMultiplier =>
        Stance == PlayerStance.Prone ? 0.18f :
        Stance == PlayerStance.Crouch ? 0.38f : 1f;
    public float AdsAmount { get; private set; }
    // Snap zoom (tap toggle): per-weapon ADS FOV; look
    // sensitivity scales with the zoom ratio so aiming stays
    // proportionally steady (sniper 22/63, AR 42/63, ...).
    public float AdsFov => weapon == null || weapon.Current == null
        ? 50f
        : weapon.Current.type == WeaponType.Sniper ? 22f
        : weapon.Current.type == WeaponType.DMR ? 30f
        : weapon.Current.type == WeaponType.Ranger ||
          weapon.Current.type == WeaponType.Carbine ||
          weapon.Current.type == WeaponType.AR ? 42f : 50f;
    public float LookSensitivityFactor =>
        Mathf.Lerp(1f, AdsFov / 63f, AdsAmount);
    bool desktopZoom;
    Vector3 planarVelocity;
    // Accuracy model (Lyly run-and-shoot 2026-12-14): stance and
    // snap tighten, ground speed widens — standing 1x, walk
    // ~2.0x, full sprint ~2.6x hip spread, so running fire is
    // viable but standing/crouch/prone aim stays clearly better.
    public float MoveSpreadFactor =>
        1f + 1.6f * Mathf.Pow(
            Mathf.Clamp01(CurrentSpeed / sprintSpeed), 1.2f);
    public float SpreadMultiplier =>
        (Stance == PlayerStance.Prone ? 0.45f :
         Stance == PlayerStance.Crouch ? 0.65f : 1f) *
        (IsSnapping ? 0.55f : 1f) * MoveSpreadFactor;

    [Header("Movement")]
    // v1.5.0 run-control fix: walk 5.0 / sprint 7.6 m/s. The old
    // 6/9 sat far above the hero blend tree (pure Run at ~5.6) so
    // every gait was one stretched run cycle (foot skating); 7.6
    // is still +52% over walk — clearly faster — and stays well
    // under the anti-cheat legit-speed cap.
    public float walkSpeed = 5f;
    public float sprintSpeed = 7.6f;
    public float jumpForce = 5f;
    public float mouseSensitivity = 2f;

    // v1.9.0 Settings: aim sensitivity multiplier (0.5x..2x),
    // persisted; the Settings slider writes through here so the
    // change applies immediately in the next match.
    static float aimSensitivity = -1f;
    public static float AimSensitivity
    {
        get
        {
            if (aimSensitivity < 0f)
                aimSensitivity = Mathf.Clamp(
                    PlayerPrefs.GetFloat("nz_aim_sensitivity", 1f),
                    0.5f, 2f);
            return aimSensitivity;
        }
        set
        {
            aimSensitivity = Mathf.Clamp(value, 0.5f, 2f);
            PlayerPrefs.SetFloat("nz_aim_sensitivity", aimSensitivity);
            PlayerPrefs.Save();
        }
    }

    [Header("Combat")]
    public WeaponSystem weapon;
    public int armour = 0; // 0-100, absorbs half damage while > 0
    public int coverWalls = 2;
    public bool IsRunning { get; private set; }
    public VehicleController DrivingVehicle { get; private set; }
    public bool NearVehicle => DrivingVehicle != null ||
        VehicleController.NearestFree(transform.position, 4.5f) != null;
    // Actual planar speed after collision (not input intent).
    public float CurrentSpeed { get; private set; }
    // Actual planar velocity after collision, world space, m/s.
    public Vector3 PlanarVelocity { get; private set; }
    // Clamped analogue move-input magnitude 0..1 (stick / WASD).
    public float MoveInputMagnitude { get; private set; }
    // Desired ground speed from the analogue curve, pre-accel.
    public float DesiredSpeed { get; private set; }
    bool runLatched; // outer-ring hysteresis, see movement code
    float sprintCamAmt; // smoothed sprint FOV/pull-back amount
    float lastFireTime = -10f;

    // Camera framing (Neang 2026-12-27 screenshot: character tiny
    // in the centre, camera too far/high — "ប្លង់កាមេរា ដាក់អោយត្រូវ").
    // Over-shoulder hip view like Free Fire: 4.0 m behind (was 6.5),
    // lower, offset right so the hero stands left of the crosshair
    // and fills ~40% of screen height. Root sits 1 m up, so world
    // camera height is offset.y + 1.
    // Neang 2026-12-27 again: hero still small/dark on his phone
    // ("រូបភាពមនុស្សដាក់ទំហំ អោយមើលឃើញច្បាស់") — closer still:
    // 3.2 m hip (hero ~45% of screen height), sprint pull-back
    // included in the playtest framing bounds.
    // Sculpted back-view hero (2026-12-28): at 2.6 m the feet
    // fell below the frame and the run cycle was invisible.
    // 3.7 m + higher keeps the WHOLE body (head to feet) in
    // frame at ~42% of screen height, Free Fire framing.
    public static readonly Vector3 HipCamOffset =
        new Vector3(0.55f, 1.45f, -3.7f);
    public static readonly Vector3 CrouchCamOffset =
        new Vector3(0.55f, 1.15f, -3.4f);
    public static readonly Vector3 ProneCamOffset =
        new Vector3(0.50f, 0.70f, -3.2f);
    public const float DefaultPitch = 6f; // slight look-down at spawn

    CharacterController controller;
    Health health;
    Camera cam;
    float pitch = DefaultPitch;
    Vector3 velocity;
    Vector3 lastPos;
    float strideAccum;

    // Playtest hook: enter through the real driving path so
    // the pull-back vehicle camera engages (direct
    // VehicleController.Enter bypassed it, 2027-01-01).
    public bool EnterVehicle(VehicleController v)
    {
        if (v == null || DrivingVehicle != null) return false;
        if (!v.Enter(transform)) return false;
        DrivingVehicle = v;
        return true;
    }

    public void ExitVehicle()
    {
        if (DrivingVehicle == null) return;
        DrivingVehicle.Exit();
        DrivingVehicle = null;
    }

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        health = GetComponent<Health>();
        cam = Camera.main;
        lastPos = transform.position;
        health.onDeath += _ =>
        {
            GetComponentInChildren<HeroAnimatorDriver>()?.OnDeath();
            GetComponentInChildren<CutoutCharacter>()?.OnDeath();
            // Corpse must not block bullets/movement.
            foreach (var col in GetComponentsInChildren<Collider>())
                col.enabled = false;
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

        // Touch devices: ONLY MobileControls/HUD buttons drive
        // the player. Legacy desktop polling must stay off there:
        // Unity emulates mouse 0 from touches and Fire1 = mouse 0,
        // so Input.GetButton("Fire1") made every tap shoot
        // (Lyly, v1.5.0). Desktop keeps WASD/mouse as before.
        bool desktopInput = !Application.isMobilePlatform &&
                            !MobileControls.TouchControlsActive;
        // Drivable cars/motorbikes (Neang): F or DRIVE button
        // enters/exits; joystick/WASD throttle+steer, brake button
        // or Space brakes. Camera pulls back behind the vehicle.
        if ((desktopInput && Input.GetKeyDown(KeyCode.F)) ||
            MobileControls.ConsumeVehiclePressed())
        {
            if (DrivingVehicle != null)
            {
                DrivingVehicle.Exit();
                DrivingVehicle = null;
            }
            else
            {
                var v = VehicleController.NearestFree(
                    transform.position, 4.5f);
                if (v != null && v.Enter(transform))
                    DrivingVehicle = v;
            }
        }
        if (DrivingVehicle != null)
        {
            Vector2 stickD = MobileControls.MoveStick;
            float throttle = stickD.y + (desktopInput
                ? Input.GetAxis("Vertical") : 0f);
            float steer = stickD.x + (desktopInput
                ? Input.GetAxis("Horizontal") : 0f);
            bool brake = MobileControls.BrakeHeld ||
                (desktopInput && Input.GetKey(KeyCode.Space));
            DrivingVehicle.Drive(Mathf.Clamp(throttle, -1f, 1f),
                Mathf.Clamp(steer, -1f, 1f), brake, Time.deltaTime);
            CurrentSpeed = Mathf.Abs(DrivingVehicle.Speed);
            IsRunning = CurrentSpeed > 8f;
            if (cam != null)
            {
                float k2 = 1f - Mathf.Exp(-6f * Time.deltaTime);
                cam.transform.localPosition = Vector3.Lerp(
                    cam.transform.localPosition,
                    new Vector3(0f, 2.4f, -8.5f), k2);
                cam.transform.localEulerAngles =
                    new Vector3(10f, 0f, 0f);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView,
                    63f + Mathf.Clamp01(CurrentSpeed / 20f) * 8f, k2);
            }
            return;
        }
        // Stance keys (desktop) + snap aim (RMB / SNAP button).
        if (desktopInput && Input.GetKeyDown(KeyCode.C))
            ToggleCrouch();
        if (desktopInput && Input.GetKeyDown(KeyCode.Z))
            ToggleProne();
        // Snap tap-toggle zoom (Lyly): SNAP button tap zooms
        // in, next tap zooms out; desktop RMB click toggles too.
        if (desktopInput && Input.GetMouseButtonDown(1))
            desktopZoom = !desktopZoom;
        IsSnapping = desktopZoom || MobileControls.SnapZoomed;
        if (IsSnapping && !wasSnapping) SnapToEnemy();
        wasSnapping = IsSnapping;
        // Smooth stance blend (research §4.2 timings: crouch
        // ~0.28 s, prone down ~0.65 s, prone up ~0.85 s) driving
        // model pose + collider + camera together, never popping.
        CrouchAmount = Mathf.MoveTowards(CrouchAmount,
            Stance == PlayerStance.Crouch ? 1f : 0f,
            Time.deltaTime / 0.28f);
        float proneTime = Stance == PlayerStance.Prone ? 0.65f : 0.85f;
        ProneAmount = Mathf.MoveTowards(ProneAmount,
            Stance == PlayerStance.Prone ? 1f : 0f,
            Time.deltaTime / proneTime);
        if (controller != null)
        {
            float h = Mathf.Lerp(2f, 1.25f, CrouchAmount);
            h = Mathf.Lerp(h, 0.7f, ProneAmount);
            // Only write on real change: height/center writes
            // recreate the controller and drop trigger contacts.
            if (Mathf.Abs(controller.height - h) > 0.001f)
            {
                controller.height = h;
                controller.center = new Vector3(0f, (h - 2f) * 0.5f, 0f);
            }
        }
        // Refresh when the hero model was rebuilt (select/shop):
        // a stale inactive driver would swallow stance/aim/fire
        // state while the visible model never receives it.
        if (heroDriver == null || !heroDriver.isActiveAndEnabled ||
            !heroDriver.transform.IsChildOf(transform))
            heroDriver = GetComponentInChildren<HeroAnimatorDriver>();
        if (heroDriver != null)
        {
            heroDriver.SetStance(CrouchAmount, ProneAmount);
            heroDriver.RecoilScale = SpreadMultiplier;
            heroDriver.SetAimPitch(pitch);
            heroDriver.SetAds(AdsAmount);
            heroDriver.SetAirborne(controller != null &&
                                   !controller.isGrounded);
        }
        // Firing state must update even when the visible model is
        // the cutout picture (heroDriver null): lastFireTime used
        // to update only inside the heroDriver block below, so the
        // cutout never aimed while firing (playtest run-and-shoot
        // aim 0.00, carry stuck 1.00).
        bool firingHeld = (desktopInput &&
                           Input.GetButton("Fire1")) ||
                          MobileControls.FireHeld;
        if (firingHeld) lastFireTime = Time.time;
        var cutout = GetComponentInChildren<CutoutCharacter>();
        if (cutout != null)
        {
            cutout.SetStance(CrouchAmount, ProneAmount);
            cutout.SetAimPitch(pitch);
            cutout.SetAds(AdsAmount);
            cutout.SetAirborne(controller != null &&
                               !controller.isGrounded);
            cutout.SetFiringHeld(firingHeld ||
                Time.time - lastFireTime < 0.45f);
        }
        if (fallbackAnim == null && heroDriver == null)
            fallbackAnim = GetComponentInChildren<CharacterAnimator>();
        if (fallbackAnim != null)
        {
            fallbackAnim.SetStance(CrouchAmount, ProneAmount);
            fallbackAnim.SetAimPitch(pitch);
            fallbackAnim.SetAds(AdsAmount);
        }
        if (weapon != null)
        {
            weapon.SpreadMultiplier = SpreadMultiplier;
            weapon.RecoilMultiplier = SpreadMultiplier;
        }
        // Crosshair gap mirrors the live spread (widens running,
        // tightens stance/snap) so accuracy is readable at a glance.
        if (HUD.Instance != null)
            HUD.Instance.SetCrosshairSpread(SpreadMultiplier);
        if (HUD.Instance != null)
            HUD.Instance.SetScope(IsSnapping && weapon != null &&
                weapon.Current != null &&
                (weapon.Current.type == WeaponType.Sniper ||
                 weapon.Current.type == WeaponType.DMR));

        // Look: mouse on desktop, drag-to-look from MobileControls on phone.
        float sens = mouseSensitivity * AimSensitivity *
                     LookSensitivityFactor;
        float lookX = (desktopInput ? Input.GetAxis("Mouse X") : 0f) +
                      MobileControls.LookDelta.x;
        float lookY = (desktopInput ? Input.GetAxis("Mouse Y") : 0f) +
                      MobileControls.LookDelta.y;
        pitch = Mathf.Clamp(pitch - lookY * sens, -80f, 80f);
        transform.Rotate(0f, lookX * sens, 0f);
        if (cam != null)
        {
            cam.transform.localEulerAngles = new Vector3(pitch, 0f, 0f);
            // Camera drops with stance and pushes in on snap;
            // FOV zoom is per weapon (scope for DMR/sniper).
            Vector3 camTarget = HipCamOffset;
            camTarget = Vector3.Lerp(camTarget,
                CrouchCamOffset, CrouchAmount);
            camTarget = Vector3.Lerp(camTarget,
                ProneCamOffset, ProneAmount);
            float fovTarget = 63f;
            float adsEase = AdsAmount * AdsAmount *
                            (3f - 2f * AdsAmount);
            if (AdsAmount > 0.01f && weapon != null &&
                weapon.Current != null)
            {
                camTarget = Vector3.Lerp(camTarget, new Vector3(0.65f,
                    camTarget.y - 0.30f, -2.15f), adsEase);
                fovTarget = Mathf.Lerp(63f, AdsFov, adsEase);
            }
            // Sprint speed cue (research H): +4 FOV and 0.35 m
            // pull-back eased over ~0.35 s, hip only (ADS lerp
            // below overrides toward the scope FOV/position).
            sprintCamAmt = Mathf.MoveTowards(sprintCamAmt,
                IsRunning && AdsAmount < 0.1f ? 1f : 0f,
                Time.deltaTime / 0.35f);
            camTarget.z -= 0.30f * sprintCamAmt;
            camTarget.y += 0.12f * sprintCamAmt;
            fovTarget += 4f * sprintCamAmt * (1f - AdsAmount);
            float k = 1f - Mathf.Exp(-10f * Time.deltaTime);
            cam.transform.localPosition = Vector3.Lerp(
                cam.transform.localPosition, camTarget, k);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fovTarget, k);
        }

        // Move: WASD keys + virtual joystick (either source works).
        // input.x = strafe, input.z = forward (input.y is ALWAYS 0
        // here — the old code tested input.y for sprint/backpedal,
        // so run speed never triggered and the backpedal cap never
        // applied; the RUN ring showed while only walking).
        Vector2 stick = MobileControls.MoveStick;
        // Auto-run: pull the joystick back/down stops it; left/
        // right stick nudges direction; look-drag steers (yaw).
        if (MobileControls.AutoRunActive && stick.y < -0.35f)
            MobileControls.SetAutoRun(false);
        Vector3 input = new Vector3(
            (desktopInput ? Input.GetAxis("Horizontal") : 0f) + stick.x,
            0f,
            (desktopInput ? Input.GetAxis("Vertical") : 0f) + stick.y);
        if (MobileControls.AutoRunActive)
            input = new Vector3(stick.x * 0.65f, 0f, 1f);
        input = Vector3.ClampMagnitude(input, 1f);
        float mag = input.magnitude;
        MoveInputMagnitude = mag;
        float forwardness = mag > 0.001f ? input.z / mag : 0f;
        bool shiftHeld = desktopInput &&
            (Input.GetKey(KeyCode.LeftShift) ||
             Input.GetKey(KeyCode.RightShift));
        // Run intent: joystick outer ring (same threshold as the
        // RUN ring/label) or Shift. Hysteresis on the ring so the
        // state does not flicker at the edge; speed itself is a
        // continuous curve of magnitude, so no pop either way.
        if (MobileControls.IsRunning) runLatched = true;
        else if (mag < MobileControls.RunThreshold - 0.06f)
            runLatched = false;
        bool runIntent = runLatched || shiftHeld ||
                         MobileControls.AutoRunActive;
        // Sprint cancels snap zoom (FPS convention): pushing the
        // stick into the run ring while zoomed zooms back out.
        if (IsSnapping && runIntent && mag >= MobileControls.RunThreshold &&
            forwardness > 0.35f && Stance == PlayerStance.Stand)
        {
            desktopZoom = false;
            MobileControls.SetSnapZoomed(false);
            IsSnapping = false;
            wasSnapping = false;
        }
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
        // Sprint only in the forward cone, standing, not aiming:
        // strafing / backpedalling caps below walk speed.
        IsRunning = runIntent && Stance == PlayerStance.Stand &&
                    forwardness > 0.35f && mag >= 0.5f &&
                    AdsAmount < 0.35f;
        // Smooth analogue speed curve, continuous across the
        // walk->run boundary (no binary 0.81/0.82 jump):
        //   mag 0..0.82  walk zone, eased up to walkSpeed
        //   mag 0.82..1  run zone, eased walkSpeed -> sprintSpeed
        // Keyboard W without Shift (mag 1, no run intent) stays at
        // walkSpeed; W+Shift takes the full run boost.
        float runT = MobileControls.RunThreshold;
        float walkT = Mathf.Clamp01(mag / runT);
        float walkCurve = walkSpeed *
            (0.35f * walkT + 0.65f * walkT * walkT * (3f - 2f * walkT));
        // Direction caps blend continuously: pure strafe 0.80x,
        // pure backpedal 0.62x, forward 1x.
        float dirFactor = forwardness >= 0f
            ? Mathf.Lerp(0.80f, 1f, forwardness)
            : Mathf.Lerp(0.80f, 0.62f, -forwardness);
        float speed = walkCurve * dirFactor;
        // Ramp starts just inside the ring (0.76) so crossing
        // into the outer ring already feels like running, and
        // full deflection = full sprint speed.
        if (runIntent && Stance == PlayerStance.Stand && mag > 0.76f)
        {
            float u = Mathf.Clamp01((mag - 0.76f) / 0.24f);
            float cone = Mathf.Clamp01((forwardness - 0.2f) / 0.6f);
            speed += (sprintSpeed - walkSpeed) *
                     (u * u * (3f - 2f * u)) * cone;
        }
        // Stance scales the analogue curve (crouch ~1.9, prone
        // ~0.9 at full stick); ADS slows and caps scoped speed.
        if (Stance != PlayerStance.Stand)
            speed = Mathf.Min(speed, walkSpeed) * StanceSpeedMultiplier;
        speed *= Mathf.Lerp(1f, 0.5f, AdsAmount);
        speed = Mathf.Min(speed,
            Mathf.Lerp(sprintSpeed, 2.6f, AdsAmount));
        DesiredSpeed = speed;
        Vector3 desired = mag > 0.001f
            ? transform.TransformDirection(input / mag) * speed
            : Vector3.zero;
        // Responsive accel/decel/turn (research E): 0->walk
        // ~0.21 s, walk->sprint ~0.19 s, stop from sprint ~0.27 s,
        // direction changes bleed through the velocity vector
        // instead of snapping or fighting camera yaw. Weak air
        // control so jumps keep their arc.
        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        float curPlanar = planarVelocity.magnitude;
        float angle = curPlanar > 0.1f && speed > 0.1f
            ? Vector3.Angle(planarVelocity, desired) : 0f;
        float rate = !controller.isGrounded ? 4f :
            angle > 90f ? 38f :   // reversal: accel x1.6, no dead halt
            angle > 50f ? 26f :
            speed > curPlanar
                ? (curPlanar < walkSpeed ? 24f : 14f) // jog->sprint ramp
                : 28f;
        planarVelocity = Vector3.MoveTowards(planarVelocity, desired,
                                             rate * dt);
        if (speed < 0.01f && planarVelocity.magnitude < 0.05f)
            planarVelocity = Vector3.zero;
        // Visible facing (model-only yaw in the driver; root,
        // camera and shot direction never change): turn toward
        // travel direction while moving, face aim while firing /
        // snapping / prone. Backpedal keeps aim facing (backing
        // away shooting); strafe turns part-way, run turns fully.
        if (heroDriver != null)
        {
            // Sprint carry pose drops the instant FIRE is held
            // (and stays down briefly after the last shot).
            heroDriver.SetFiringHeld(firingHeld ||
                Time.time - lastFireTime < 0.45f);
            bool aimFacing = firingHeld || IsSnapping ||
                             Time.time - lastFireTime < 0.5f ||
                             AdsAmount > 0.25f || ProneAmount > 0.35f;
            float facingWeight = 0f;
            float facingOffset = 0f;
            if (!aimFacing && mag > 0.18f && speed > 0.6f)
            {
                facingOffset = Vector3.SignedAngle(transform.forward,
                    desired.normalized, Vector3.up);
                facingWeight =
                    Mathf.Clamp01((mag - 0.18f) / 0.45f) *
                    Mathf.Clamp01(speed / 2.5f) *
                    Mathf.Clamp01((forwardness + 0.55f) / 0.9f) *
                    (1f - CrouchAmount * 0.6f);
            }
            heroDriver.SetMoveFacing(facingOffset, facingWeight);
        }
        Vector3 move = planarVelocity;
        // Grounded: pin vertical velocity so it cannot accumulate
        // while standing (it used to grow without bound).
        if (controller.isGrounded && velocity.y < 0f)
            velocity.y = -Mathf.Min(2f + CurrentSpeed * 0.3f, 4.5f);
        velocity.y -= 20f * Time.deltaTime;
        bool jumpPressed = MobileControls.ConsumeJumpPressed();
        if (controller.isGrounded &&
            ((desktopInput && Input.GetButtonDown("Jump")) ||
             jumpPressed) &&
            Stance == PlayerStance.Stand) velocity.y = jumpForce;
        Vector3 preMovePos = transform.position;
        // Substep at low frame rates (Y21 at 30 fps: sprint step
        // 0.25 m/frame) so stairs/slopes/walls stay stable.
        int subSteps = dt > 1f / 30f ? 2 : 1;
        CollisionFlags hitFlags = CollisionFlags.None;
        for (int i = 0; i < subSteps; i++)
            hitFlags |= controller.Move(
                (move + new Vector3(0f, velocity.y, 0f)) *
                (dt / subSteps));
        // Actual velocity after collision drives speed/diagnostics
        // and animation (via the driver's own measurement), so
        // running into a wall reads as stopped, not sprinting.
        Vector3 actualDelta = transform.position - preMovePos;
        actualDelta.y = 0f;
        Vector3 actualVel = actualDelta / dt;
        if (actualVel.magnitude > 14f) actualVel = planarVelocity;
        PlanarVelocity = actualVel;
        CurrentSpeed = actualVel.magnitude;
        // Don't store push-velocity against a wall: blend the
        // internal velocity toward what actually happened (keeps
        // the slide component, kills the pop when leaving cover).
        if ((hitFlags & CollisionFlags.Sides) != 0)
            planarVelocity = Vector3.Lerp(planarVelocity, actualVel,
                                          0.65f);
        // Footsteps: stride length from actual ground speed.
        Vector3 delta = transform.position - lastPos;
        lastPos = transform.position;
        if (controller.isGrounded && CurrentSpeed > 0.5f)
        {
            strideAccum += new Vector2(delta.x, delta.z).magnitude;
            float stride = Mathf.Clamp(1.4f + 0.22f * CurrentSpeed,
                                       1.6f, 3.1f);
            if (strideAccum >= stride)
            {
                strideAccum = 0f;
                NZoneAudio.PlayFootstep(transform.position, true);
            }
        }
        else strideAccum = Mathf.Min(strideAccum, 1.2f);
        // Anti-fall safety: if anything ever drops the player through
        // the world, put them back on the ground instead of dying.
        if (transform.position.y < -5f)
        {
            var p = transform.position;
            p.y = 1f;
            transform.position = p;
            velocity.y = 0f;
        }

        // Fire / reload / wall. On touch, MobileControls.FireHeld
        // (the FIRE button's own finger) is the ONLY way to shoot.
        if (firingHeld && weapon != null)
        {
            Vector3 origin = cam != null ? cam.transform.position : transform.position + Vector3.up * 1.6f;
            Vector3 dir = cam != null ? cam.transform.forward : transform.forward;
            weapon.TryFire(origin, dir);
        }
        if (desktopInput && Input.GetKeyDown(KeyCode.R))
            weapon?.StartReload();
        if ((desktopInput && Input.GetKeyDown(KeyCode.Q)) ||
            MobileControls.ConsumeWallPressed()) DeployWall();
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
            GetComponentInChildren<CutoutCharacter>()?.OnHit();
            NZoneAudio.PlayHurt();
            NZoneHaptics.Hurt();
            if (HUD.Instance != null) HUD.Instance.FlashHurt();
        }
    }

    public void ResetCoverWalls()
    {
        coverWalls = 2;
        if (HUD.Instance != null) HUD.Instance.RefreshWalls(coverWalls);
    }

    public void DeployWall()
    {
        if (coverWalls <= 0)
        {
            // Never a silent no-op: bilingual notice + buzz.
            if (HUD.Instance != null)
            {
                HUD.Instance.RefreshWalls(0);
                HUD.Instance.ShowWallNotice();
            }
            NZoneHaptics.Shoot(false);
            return;
        }
        coverWalls--;
        Vector3 pos = transform.position + transform.forward * 2.2f;
        CoverWall.Spawn(pos, transform.rotation);
        NZoneAudio.PlayWall();
        NZoneHaptics.Shoot(false);
        if (HUD.Instance != null) HUD.Instance.RefreshWalls(coverWalls);
    }

    public void AddArmour(int amount) { armour = Mathf.Min(100, armour + amount); }
}
