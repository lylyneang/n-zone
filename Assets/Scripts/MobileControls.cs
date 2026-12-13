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
    public static bool SnapHeld { get; private set; }
    public static bool WallPressed { get; private set; }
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

    int moveTouchId = -1;
    int lookTouchId = -1;
    Vector2 lookLastPos;
    PlayerController cachedPlayer;
    Vector2 targetStick;          // processed stick the thumb asks for
    Vector2 stickOrigin;          // floating origin, screen pixels
    Vector2 baseHome;             // home anchored position (bottom-left)
    bool baseHomeKnown;
    Vector2 lastKnobPos = new Vector2(9999f, 9999f);
    float lastRingAlpha = -1f;
    bool lastRunLabel;

    void Update()
    {
        LookDelta = Vector2.zero;
        WallPressed = false;
        if (!Application.isMobilePlatform && !Input.touchSupported) return;

        // GetTouch avoids the Input.touches array allocation.
        for (int i = 0; i < Input.touchCount; i++)
        {
            var t = Input.GetTouch(i);
            if (t.phase == TouchPhase.Began)
            {
                if (moveTouchId < 0 && IsJoystickArea(t.position))
                {
                    moveTouchId = t.fingerId;
                    BeginStick(t.position);
                }
                else if (lookTouchId < 0)
                {
                    lookTouchId = t.fingerId;
                    lookLastPos = t.position;
                }
            }
            else if (t.fingerId == moveTouchId)
            {
                if (t.phase == TouchPhase.Moved ||
                    t.phase == TouchPhase.Stationary)
                    UpdateStick(t.position);
                else if (t.phase == TouchPhase.Ended ||
                         t.phase == TouchPhase.Canceled)
                    EndStick();
            }
            else if (t.fingerId == lookTouchId)
            {
                if (t.phase == TouchPhase.Moved)
                {
                    LookDelta = (t.position - lookLastPos) * 0.05f;
                    lookLastPos = t.position;
                }
                else if (t.phase == TouchPhase.Ended ||
                         t.phase == TouchPhase.Canceled)
                    lookTouchId = -1;
            }
        }
        SmoothStick();
        if (moveTouchId < 0) ReturnBaseHome();
    }

    float CanvasScale() => joystickBase != null
        ? Mathf.Max(0.01f, joystickBase.lossyScale.x) : 1f;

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
        if (pos.x > baseHome.x + 92f || pos.y > baseHome.y + 165f)
            return false;
        return (pos - baseHome).sqrMagnitude <= 158f * 158f;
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
        float radiusPx = joystickRadius * CanvasScale();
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
        pos.x = Mathf.Clamp(pos.x, baseHome.x - 54f, baseHome.x + 92f);
        pos.y = Mathf.Clamp(pos.y, baseHome.y - 54f, baseHome.y + 154f);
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
        targetStick = Vector2.zero;
        MoveStick = Vector2.zero;
        IsRunning = false;
        LookDelta = Vector2.zero;
        FireHeld = false;
        SnapHeld = false;
        WallPressed = false;
        lastKnobPos = new Vector2(9999f, 9999f);
        if (joystickKnob != null)
            joystickKnob.anchoredPosition = Vector2.zero;
        if (joystickBase != null && baseHomeKnown)
            joystickBase.anchoredPosition = baseHome;
        RefreshRunVisual();
    }

    // Wired to UI Buttons in the Phnom scene.
    public void OnFireDown() => FireHeld = true;
    public void OnFireUp() => FireHeld = false;
    public void OnWallButton() => WallPressed = true;
    public void OnSnapDown() => SnapHeld = true;
    public void OnSnapUp() => SnapHeld = false;
    public void OnCrouchButton() => Player()?.ToggleCrouch();
    public void OnProneButton() => Player()?.ToggleProne();
    public void OnReloadButton() => Player()?.weapon?.StartReload();
}
