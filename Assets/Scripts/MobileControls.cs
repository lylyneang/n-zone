// N Zone — MobileControls.cs
// Touch controls for Android (landscape): left virtual joystick to move,
// right-side drag to look/aim, FIRE button, wall button, reload button.
// Desktop input (WASD/mouse) still works through PlayerController.
//
// Joystick feel (Lyly: run control movement not correct yet):
// floating origin inside a tight bottom-left capture zone so the
// thumb never jumps, 0.12 deadzone with rescaled analogue magnitude,
// a gentle response curve for fine low-end control, light smoothing
// (responsive, not floaty), and run hysteresis with a progressive
// gold ring so walk -> run is clear without flicker.
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Sample touches in Update BEFORE PlayerController (execution
// order -50 vs default 0) so input applies the same frame —
// LateUpdate sampling added a full frame of latency (research J).
[DefaultExecutionOrder(-50)]
public class MobileControls : MonoBehaviour
{
    public static Vector2 MoveStick { get; private set; }
    public static Vector2 LookDelta { get; private set; }
    public static bool FireHeld { get; private set; }
    // Snap is a TAP TOGGLE (Lyly: "snap press once = zoom in"):
    // one tap zooms in (ADS), next tap zooms out. SnapHeld is
    // kept as a read alias for the zoomed state.
    public static bool SnapZoomed { get; private set; }
    public static bool SnapHeld => SnapZoomed;
    // Auto-run toggle (Lyly): tap once = hands-free sprint
    // forward, tap again / pull stick back / prone / crouch /
    // snap-zoom stops it. PlayerController drives the motion.
    public static bool AutoRunActive { get; private set; }
    public static void SetAutoRun(bool active) =>
        AutoRunActive = active;
    // True once real/simulated touch input is in use. PlayerController
    // uses this (plus Application.isMobilePlatform) to disable ALL
    // legacy desktop mouse/keyboard polling on touch devices: Unity
    // emulates mouse button 0 from touches, and the default Fire1
    // axis is mouse 0, so polling it on Android made EVERY tap —
    // joystick, look drag, stance buttons — shoot (Lyly, v1.5.0).
    public static bool TouchControlsActive { get; private set; }
    public static bool WallPressed { get; private set; }
    public static bool JumpPressed { get; private set; }
    public static bool VehiclePressed { get; private set; }
    public static bool BrakeHeld { get; private set; }
    public static float StickMagnitude => MoveStick.magnitude;
    // Hysteresis state: enters run at RunThreshold, leaves only
    // below RunReleaseThreshold, so hovering at the boundary
    // cannot flicker sprint on/off.
    public static bool IsRunning { get; private set; }
    public const float RunThreshold = 0.78f;
    public const float RunReleaseThreshold = 0.70f;
    public const float Deadzone = 0.12f;

    [Header("Joystick")]
    public RectTransform joystickBase;
    public RectTransform joystickKnob;
    public float joystickRadius = 70f;
    public Image runRing;
    public GameObject runLabel;

    const int NoTouchId = -1000000;
    int moveTouchId = -1;
    int lookTouchId = -1;
    int fireTouchId = NoTouchId;
    int snapTouchId = NoTouchId;
    Vector2 lookLastPos;
    PlayerController cachedPlayer;
    Vector2 targetStick;          // processed stick the thumb asks for
    Vector2 stickOrigin;          // floating origin, screen pixels
    Vector2 baseHome;             // home anchored position (bottom-left)
    bool baseHomeKnown;
    float joystickScale = 1f; // v1.9.0 custom HUD layout scale
    Vector2 lastKnobPos = new Vector2(9999f, 9999f);
    float lastRingAlpha = -1f;
    bool lastRunLabel;

    void Awake()
    {
        // Never let touches masquerade as mouse input. UI buttons
        // receive real touch pointer events from the EventSystem;
        // legacy mouse axes/buttons are desktop-only (see above).
        Input.simulateMouseWithTouches = false;
        if (Application.isMobilePlatform)
            TouchControlsActive = true;
    }

    void Update()
    {
        LookDelta = Vector2.zero;
        // NOTE: WallPressed is NOT cleared here. This Update runs
        // at execution order -50, before PlayerController; the
        // old clear-every-frame ate button presses that landed
        // after the player's Update (Lyly: "wall button doesn't
        // work"). PlayerController consumes the queued press.
        if (!Application.isMobilePlatform && !Input.touchSupported)
        { SmoothStick(); return; }

        // GetTouch avoids the Input.touches array allocation.
        for (int i = 0; i < Input.touchCount; i++)
        {
            var t = Input.GetTouch(i);
            HandleTouch(t.fingerId, t.phase, t.position);
        }
        SmoothStick();
        if (moveTouchId < 0) ReturnBaseHome();
    }

    // Single touch router (also driven by the play test with
    // simulated touches). A finger is claimed by exactly one
    // control: interactive UI first (FIRE/snap/stance/reload/wall/
    // settings buttons own their touches via the EventSystem and
    // are never claimed here), then the joystick, then look-drag.
    // Returns true when this router claimed/continued the finger.
    public bool HandleTouch(int fingerId, TouchPhase phase,
                            Vector2 position)
    {
        TouchControlsActive = true;
        if (phase == TouchPhase.Began)
        {
            if (IsPointerOverInteractiveUI(position))
                return false;
            if (moveTouchId < 0 && IsJoystickArea(position))
            {
                moveTouchId = fingerId;
                BeginStick(position);
                return true;
            }
            if (lookTouchId < 0)
            {
                lookTouchId = fingerId;
                lookLastPos = position;
                return true;
            }
            return false;
        }
        if (fingerId == moveTouchId)
        {
            if (phase == TouchPhase.Moved ||
                phase == TouchPhase.Stationary)
                UpdateStick(position);
            else if (phase == TouchPhase.Ended ||
                     phase == TouchPhase.Canceled)
                EndStick();
            return true;
        }
        if (fingerId == lookTouchId)
        {
            if (phase == TouchPhase.Moved)
            {
                LookDelta = (position - lookLastPos) * 0.05f;
                lookLastPos = position;
            }
            else if (phase == TouchPhase.Stationary)
                lookLastPos = position;
            else if (phase == TouchPhase.Ended ||
                     phase == TouchPhase.Canceled)
                lookTouchId = -1;
            return true;
        }
        return false;
    }

    // True when the touch starts on an interactive HUD element.
    // Buttons/EventTriggers own those fingers; the joystick/look
    // router must not also claim them (that double-claim plus
    // legacy Fire1 polling made button taps shoot + drag).
    // Cached interactive-UI lists: FindObjectsOfType allocates and
    // scans the whole scene (~11.8k map objects) on every touch
    // Began — a tap hitch on the Y21. Refresh at most 1x/second;
    // HUD buttons are built once, so staleness is harmless (a
    // destroyed entry reads as fake-null and is skipped).
    Button[] cachedButtons;
    EventTrigger[] cachedTriggers;
    float nextUiCacheRefresh;
    public bool IsPointerOverInteractiveUI(Vector2 screenPos)
    {
        if (cachedButtons == null ||
            Time.unscaledTime >= nextUiCacheRefresh)
        {
            nextUiCacheRefresh = Time.unscaledTime + 1f;
            cachedButtons = FindObjectsOfType<Button>();
            cachedTriggers = FindObjectsOfType<EventTrigger>();
        }
        foreach (var b in cachedButtons)
        {
            if (b == null || !b.isActiveAndEnabled) continue;
            var rt = b.transform as RectTransform;
            if (rt != null && RectTransformUtility
                    .RectangleContainsScreenPoint(rt, screenPos, null))
                return true;
        }
        foreach (var et in cachedTriggers)
        {
            if (et == null || !et.isActiveAndEnabled) continue;
            var rt = et.transform as RectTransform;
            if (rt != null && RectTransformUtility
                    .RectangleContainsScreenPoint(rt, screenPos, null))
                return true;
        }
        return false;
    }

    // Screen-space centre of a named HUD control (play test /
    // diagnostics): where a real finger would land on it.
    public static bool TryGetControlScreenCentre(string objectName,
                                                 out Vector2 centre)
    {
        centre = Vector2.zero;
        var go = GameObject.Find(objectName);
        var rt = go != null ? go.transform as RectTransform : null;
        if (rt == null) return false;
        Vector3[] corners = new Vector3[4];
        rt.GetWorldCorners(corners);
        centre = (corners[0] + corners[2]) * 0.5f;
        return true;
    }

    // Canvas-only scale (excludes the joystick's own custom-layout
    // localScale, which is applied separately via joystickScale).
    float CanvasScale() => joystickBase != null &&
        joystickBase.parent != null
        ? Mathf.Max(0.01f, joystickBase.parent.lossyScale.x) : 1f;

    // v1.9.0 HUD layout editor: home position + size scale.
    public void ApplyLayoutHome(Vector2 home, float scale)
    {
        baseHome = home;
        baseHomeKnown = true;
        joystickScale = Mathf.Clamp(scale, 0.6f, 1.6f);
        if (moveTouchId < 0 && joystickBase != null)
            joystickBase.anchoredPosition = baseHome;
    }

    void EnsureBaseHome()
    {
        if (baseHomeKnown || joystickBase == null) return;
        baseHome = joystickBase.anchoredPosition;
        baseHomeKnown = true;
    }

    // Tight capture zone around the bottom-left base (was the whole
    // left 45% x bottom 58%, which stole look touches and stance
    // button taps). Touches elsewhere on the left become look drag.
    bool IsJoystickArea(Vector2 screenPos)
    {
        if (joystickBase == null)
            return screenPos.x < Screen.width * 0.24f &&
                   screenPos.y < Screen.height * 0.46f;
        EnsureBaseHome();
        Vector2 pos = screenPos / CanvasScale();
        float capture = 158f * joystickScale;
        if (pos.x > baseHome.x + 92f * joystickScale ||
            pos.y > baseHome.y + 165f * joystickScale)
            return false;
        return (pos - baseHome).sqrMagnitude <= capture * capture;
    }

    // Floating origin: wherever the thumb lands inside the zone is
    // zero, so there is no initial jump. The base visual glides to
    // the thumb (clamped so it stays on screen, clear of the
    // stance buttons) and follows if the thumb pushes past the rim.
    void BeginStick(Vector2 screenPos)
    {
        stickOrigin = screenPos;
        targetStick = Vector2.zero;
        MoveBaseVisual();
    }

    void UpdateStick(Vector2 screenPos)
    {
        float radiusPx = joystickRadius * joystickScale *
                         CanvasScale();
        Vector2 delta = screenPos - stickOrigin;
        if (delta.sqrMagnitude > radiusPx * radiusPx)
        {
            // Rim follow: origin trails the thumb at full deflection.
            stickOrigin += delta - delta.normalized * radiusPx;
            delta = Vector2.ClampMagnitude(delta, radiusPx);
            MoveBaseVisual();
        }
        targetStick = ProcessStick(delta / radiusPx);
    }

    void EndStick()
    {
        moveTouchId = -1;
        targetStick = Vector2.zero;
    }

    void MoveBaseVisual()
    {
        if (joystickBase == null) return;
        EnsureBaseHome();
        Vector2 pos = stickOrigin / CanvasScale();
        pos.x = Mathf.Clamp(pos.x, baseHome.x - 54f * joystickScale,
                            baseHome.x + 92f * joystickScale);
        pos.y = Mathf.Clamp(pos.y, baseHome.y - 54f * joystickScale,
                            baseHome.y + 154f * joystickScale);
        joystickBase.anchoredPosition = pos;
    }

    void ReturnBaseHome()
    {
        if (joystickBase == null || !baseHomeKnown) return;
        Vector2 pos = joystickBase.anchoredPosition;
        if ((pos - baseHome).sqrMagnitude < 0.25f)
        {
            if (pos != baseHome) joystickBase.anchoredPosition = baseHome;
            return;
        }
        float a = 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime);
        joystickBase.anchoredPosition = Vector2.Lerp(pos, baseHome, a);
    }

    // Deadzone + rescale + response curve. Direction is preserved;
    // magnitude 0 at the deadzone edge, 1 at the rim, with finer
    // control at low deflection (curve exponent > 1).
    public static Vector2 ProcessStick(Vector2 raw)
    {
        raw = Vector2.ClampMagnitude(raw, 1f);
        float mag = raw.magnitude;
        if (mag <= Deadzone) return Vector2.zero;
        float rescaled = (mag - Deadzone) / (1f - Deadzone);
        float curved = Mathf.Pow(rescaled, 1.35f);
        return raw / mag * curved;
    }

    // Light exponential smoothing toward the thumb's processed
    // stick: ~55 ms time constant while steering, faster release
    // so stopping feels immediate. No laggy float.
    void SmoothStick()
    {
        if ((targetStick - MoveStick).sqrMagnitude < 0.000001f)
        {
            if (MoveStick != targetStick) ApplyStick(targetStick);
            return;
        }
        float rate = targetStick == Vector2.zero ? 26f : 17f;
        float a = 1f - Mathf.Exp(-rate * Time.unscaledDeltaTime);
        Vector2 next = Vector2.Lerp(MoveStick, targetStick, a);
        if ((targetStick - next).sqrMagnitude < 0.0004f)
            next = targetStick;
        ApplyStick(next);
    }

    void ApplyStick(Vector2 processed)
    {
        MoveStick = Vector2.ClampMagnitude(processed, 1f);
        float mag = StickMagnitude;
        if (!IsRunning && mag >= RunThreshold) IsRunning = true;
        else if (IsRunning && mag < RunReleaseThreshold)
            IsRunning = false;
        if (joystickKnob != null)
        {
            // Knob follows the processed (smoothed) stick.
            Vector2 knobPos = MoveStick * joystickRadius;
            if ((knobPos - lastKnobPos).sqrMagnitude > 0.01f)
            {
                lastKnobPos = knobPos;
                joystickKnob.anchoredPosition = knobPos;
            }
        }
        RefreshRunVisual();
    }

    // Direct set (play test / scripted input): processed and
    // applied immediately, no smoothing lag. Full up = running,
    // zero/mid = not running.
    public void SetStick(Vector2 stick)
    {
        TouchControlsActive = true;
        targetStick = ProcessStick(stick);
        ApplyStick(targetStick);
    }

    // Progressive gold ring: brightens as the stick approaches the
    // run zone; RUN label follows the hysteresis state.
    public void RefreshRunVisual()
    {
        float mag = StickMagnitude;
        float t = Mathf.Clamp01(
            (mag - 0.50f) / (RunThreshold - 0.50f));
        float alpha = 0.24f + 0.71f * t * t;
        if (runRing != null && Mathf.Abs(alpha - lastRingAlpha) > 0.01f)
        {
            lastRingAlpha = alpha;
            var c = runRing.color;
            c.a = alpha;
            runRing.color = c;
        }
        if (runLabel != null && IsRunning != lastRunLabel)
        {
            lastRunLabel = IsRunning;
            if (runLabel.activeSelf != IsRunning)
                runLabel.SetActive(IsRunning);
        }
    }

    PlayerController Player()
    {
        if (cachedPlayer == null)
            cachedPlayer = FindObjectOfType<PlayerController>();
        return cachedPlayer;
    }

    void OnDisable()
    {
        // Never leave a stuck stick/fire/snap behind a disabled HUD.
        moveTouchId = -1;
        lookTouchId = -1;
        fireTouchId = NoTouchId;
        snapTouchId = NoTouchId;
        targetStick = Vector2.zero;
        MoveStick = Vector2.zero;
        IsRunning = false;
        LookDelta = Vector2.zero;
        FireHeld = false;
        SnapZoomed = false;
        AutoRunActive = false;
        WallPressed = false;
        lastKnobPos = new Vector2(9999f, 9999f);
        if (joystickKnob != null)
            joystickKnob.anchoredPosition = Vector2.zero;
        if (joystickBase != null && baseHomeKnown)
            joystickBase.anchoredPosition = baseHome;
        RefreshRunVisual();
    }

    // Wired to HUD buttons (MenuUI passes the pointer id, so the
    // exact finger that pressed FIRE/snap is the one that must
    // release it — another finger ending can never stop or stick
    // the shot, and no other control can start it).
    public void OnFireDown(int pointerId = NoTouchId)
    {
        TouchControlsActive = true;
        if (FireHeld && fireTouchId != pointerId) return;
        fireTouchId = pointerId;
        FireHeld = true;
    }
    public void OnFireUp(int pointerId = NoTouchId)
    {
        if (pointerId != NoTouchId && fireTouchId != pointerId)
            return;
        fireTouchId = NoTouchId;
        FireHeld = false;
    }
    public void OnJumpButton()
    {
        TouchControlsActive = true;
        JumpPressed = true;
    }
    public void OnVehicleButton()
    {
        TouchControlsActive = true;
        VehiclePressed = true;
    }
    public static bool ConsumeVehiclePressed()
    {
        bool v = VehiclePressed;
        VehiclePressed = false;
        return v;
    }
    public void OnBrakeDown() { TouchControlsActive = true; BrakeHeld = true; }
    public void OnBrakeUp() { BrakeHeld = false; }
    public static bool ConsumeJumpPressed()
    {
        bool v = JumpPressed;
        JumpPressed = false;
        return v;
    }
    public void OnWallButton()
    {
        TouchControlsActive = true;
        WallPressed = true; // queued until the player consumes it
    }
    public static bool ConsumeWallPressed()
    {
        bool pressed = WallPressed;
        WallPressed = false;
        return pressed;
    }
    // Tap once = zoom in, tap again = zoom out. Pointer-up does
    // nothing; a second finger cannot re-toggle mid-press.
    public void OnSnapDown(int pointerId = NoTouchId)
    {
        TouchControlsActive = true;
        if (snapTouchId != NoTouchId && snapTouchId != pointerId)
            return;
        if (snapTouchId == pointerId &&
            pointerId != NoTouchId) return; // repeat down, same finger
        snapTouchId = pointerId;
        SnapZoomed = !SnapZoomed;
        if (SnapZoomed) AutoRunActive = false; // zoom cancels auto-run
        NZoneHaptics.Shoot(false);
    }
    public void OnSnapUp(int pointerId = NoTouchId)
    {
        if (pointerId != NoTouchId && snapTouchId != pointerId)
            return;
        snapTouchId = NoTouchId; // zoom state persists (toggle)
    }
    public static void SetSnapZoomed(bool zoomed) =>
        SnapZoomed = zoomed;
    public void OnCrouchButton()
    {
        TouchControlsActive = true;
        AutoRunActive = false;
        Player()?.ToggleCrouch();
    }
    public void OnProneButton()
    {
        TouchControlsActive = true;
        AutoRunActive = false;
        Player()?.ToggleProne();
    }
    public void OnAutoRunButton()
    {
        TouchControlsActive = true;
        AutoRunActive = !AutoRunActive;
        if (AutoRunActive)
        {
            SnapZoomed = false;
            Player()?.SetStance(PlayerStance.Stand);
        }
        NZoneHaptics.Shoot(false);
    }
    public void OnReloadButton()
    {
        TouchControlsActive = true;
        Player()?.weapon?.StartReload();
    }
}
