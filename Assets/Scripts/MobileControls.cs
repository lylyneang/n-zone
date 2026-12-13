// N Zone — MobileControls.cs
// Touch controls for Android (landscape): left virtual joystick to move,
// right-side drag to look/aim, FIRE button, wall button, reload button.
// Desktop input (WASD/mouse) still works through PlayerController.
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class MobileControls : MonoBehaviour
{
    public static Vector2 MoveStick { get; private set; }
    public static Vector2 LookDelta { get; private set; }
    public static bool FireHeld { get; private set; }
    public static bool SnapHeld { get; private set; }
    public static bool WallPressed { get; private set; }
    public static float StickMagnitude => MoveStick.magnitude;
    public static bool IsRunning => StickMagnitude >= RunThreshold;
    public const float RunThreshold = 0.82f;

    [Header("Joystick")]
    public RectTransform joystickBase;
    public RectTransform joystickKnob;
    public float joystickRadius = 76f;
    public Image runRing;
    public GameObject runLabel;

    int moveTouchId = -1;
    int lookTouchId = -1;
    Vector2 lookLastPos;

    void LateUpdate()
    {
        LookDelta = Vector2.zero;
        WallPressed = false;
        if (!Application.isMobilePlatform && !Input.touchSupported) return;

        foreach (var t in Input.touches)
        {
            if (t.phase == TouchPhase.Began)
            {
                if (IsJoystickArea(t.position) && moveTouchId < 0)
                {
                    moveTouchId = t.fingerId;
                    // Fixed circular joystick, bottom-left (Lyly's
                    // layout): the base never jumps under the thumb.
                    UpdateStick(t.position);
                }
                else if (lookTouchId < 0) { lookTouchId = t.fingerId; lookLastPos = t.position; }
            }
            else if (t.fingerId == moveTouchId)
            {
                if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary) UpdateStick(t.position);
                else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                {
                    moveTouchId = -1;
                    SetStick(Vector2.zero);
                }
            }
            else if (t.fingerId == lookTouchId)
            {
                if (t.phase == TouchPhase.Moved) { LookDelta = (t.position - lookLastPos) * 0.05f; lookLastPos = t.position; }
                else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) lookTouchId = -1;
            }
        }
    }

    bool IsJoystickArea(Vector2 pos) =>
        pos.x < Screen.width * 0.45f && pos.y < Screen.height * 0.58f;

    void UpdateStick(Vector2 pos)
    {
        if (joystickBase == null) { SetStick(Vector2.zero); return; }
        Vector2 centre = (Vector2)joystickBase.position;
        float scale = Mathf.Max(0.01f, joystickBase.lossyScale.x);
        float radiusPx = joystickRadius * scale;
        Vector2 delta = Vector2.ClampMagnitude(pos - centre, radiusPx);
        SetStick(delta / radiusPx);
    }

    // Smooth analogue stick; outer zone = run/sprint with a
    // glowing gold ring + RUN label so the state is unmistakable.
    public void SetStick(Vector2 stick)
    {
        MoveStick = Vector2.ClampMagnitude(stick, 1f);
        if (joystickKnob != null)
            joystickKnob.anchoredPosition = MoveStick * joystickRadius;
        RefreshRunVisual();
    }

    public void RefreshRunVisual()
    {
        bool running = IsRunning;
        if (runRing != null)
        {
            var c = runRing.color;
            c.a = running ? 0.95f : 0.28f;
            runRing.color = c;
        }
        if (runLabel != null) runLabel.SetActive(running);
    }

    // Wired to UI Buttons in the Phnom scene.
    public void OnFireDown() => FireHeld = true;
    public void OnFireUp() => FireHeld = false;
    public void OnWallButton() => WallPressed = true;
    public void OnSnapDown() => SnapHeld = true;
    public void OnSnapUp() => SnapHeld = false;
    public void OnCrouchButton() =>
        FindObjectOfType<PlayerController>()?.ToggleCrouch();
    public void OnProneButton() =>
        FindObjectOfType<PlayerController>()?.ToggleProne();
    public void OnReloadButton()
    {
        var w = FindObjectOfType<PlayerController>()?.weapon;
        w?.StartReload();
    }
}
