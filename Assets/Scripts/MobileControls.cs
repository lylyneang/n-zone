// N Zone — MobileControls.cs
// Touch controls for Android (landscape): left virtual joystick to move,
// right-side drag to look/aim, FIRE button, wall button, reload button.
// Desktop input (WASD/mouse) still works through PlayerController.
using UnityEngine;
using UnityEngine.EventSystems;

public class MobileControls : MonoBehaviour
{
    public static Vector2 MoveStick { get; private set; }
    public static Vector2 LookDelta { get; private set; }
    public static bool FireHeld { get; private set; }
    public static bool WallPressed { get; private set; }

    [Header("Joystick")]
    public RectTransform joystickBase;
    public RectTransform joystickKnob;
    public float joystickRadius = 80f;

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
                if (IsLeftHalf(t.position) && moveTouchId < 0)
                {
                    moveTouchId = t.fingerId;
                    // Anchor the joystick where the thumb landed.
                    if (joystickBase != null) joystickBase.position = t.position;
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
                    MoveStick = Vector2.zero;
                    if (joystickKnob != null && joystickBase != null)
                        joystickKnob.position = joystickBase.position;
                }
            }
            else if (t.fingerId == lookTouchId)
            {
                if (t.phase == TouchPhase.Moved) { LookDelta = (t.position - lookLastPos) * 0.05f; lookLastPos = t.position; }
                else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) lookTouchId = -1;
            }
        }
    }

    bool IsLeftHalf(Vector2 pos) => pos.x < Screen.width * 0.45f;

    void UpdateStick(Vector2 pos)
    {
        if (joystickBase == null) { MoveStick = Vector2.zero; return; }
        Vector2 centre = (Vector2)joystickBase.position;
        Vector2 delta = Vector2.ClampMagnitude(pos - centre, joystickRadius);
        MoveStick = new Vector2(delta.x / joystickRadius, delta.y / joystickRadius);
        if (joystickKnob != null) joystickKnob.position = centre + delta;
    }

    // Wired to UI Buttons in the Phnom scene.
    public void OnFireDown() => FireHeld = true;
    public void OnFireUp() => FireHeld = false;
    public void OnWallButton() => WallPressed = true;
    public void OnReloadButton()
    {
        var w = FindObjectOfType<PlayerController>()?.weapon;
        w?.StartReload();
    }
}
