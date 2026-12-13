// N Zone — CharacterAnimator.cs
// Procedural limb animation (no rigged model needed): arms and legs
// swing with ground speed, knees/elbows bend, body bobs, idle
// breathing when still. Speed is measured from the model root's
// world movement, so it works for the player and steering bots alike.
using UnityEngine;

public class CharacterAnimator : MonoBehaviour
{
    public Transform hips, chest, head;
    public Transform armL, armR, foreL, foreR;
    public Transform legL, legR, shinL, shinR;

    Vector3 lastPos;
    float phase;
    float smoothSpeed;

    void Start() => lastPos = transform.position;

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Vector3 pos = transform.position;
        Vector3 delta = pos - lastPos; delta.y = 0f;
        lastPos = pos;
        float speed = delta.magnitude / dt;
        smoothSpeed = Mathf.Lerp(smoothSpeed, speed, 1f - Mathf.Exp(-8f * dt));
        float run = Mathf.Clamp01(smoothSpeed / 6f);          // 0 idle .. 1 run
        phase += dt * (2.2f + smoothSpeed * 1.55f);            // stride rate
        float swing = Mathf.Sin(phase) * (8f + 38f * run);
        float swing2 = Mathf.Sin(phase + Mathf.PI) * (8f + 38f * run);

        if (legL) legL.localRotation = Quaternion.Euler(swing, 0, 0);
        if (legR) legR.localRotation = Quaternion.Euler(swing2, 0, 0);
        // Knees bend most while the leg swings forward.
        if (shinL) shinL.localRotation =
            Quaternion.Euler(Mathf.Max(0f, -Mathf.Cos(phase)) * (10f + 45f * run), 0, 0);
        if (shinR) shinR.localRotation =
            Quaternion.Euler(Mathf.Max(0f, Mathf.Cos(phase)) * (10f + 45f * run), 0, 0);
        // Arms counter-swing; right arm stays raised holding the gun.
        if (armL) armL.localRotation = Quaternion.Euler(swing2 * 0.8f - 8f, 0, 6f);
        if (armR) armR.localRotation = Quaternion.Euler(-38f + swing * 0.25f, 0, -6f);
        if (foreL) foreL.localRotation = Quaternion.Euler(-18f - 14f * run, 0, 0);
        if (foreR) foreR.localRotation = Quaternion.Euler(-52f, 0, 0);
        // Bob + lean + breathing.
        float bob = Mathf.Abs(Mathf.Sin(phase)) * 0.05f * run
                  + Mathf.Sin(Time.time * 1.8f) * 0.006f * (1f - run);
        if (hips) hips.localPosition = new Vector3(0f, 0.95f + bob, 0f);
        if (chest) chest.localRotation =
            Quaternion.Euler(4f + 9f * run, Mathf.Sin(phase) * 4f * run, 0f);
        if (head) head.localRotation =
            Quaternion.Euler(-3f - 5f * run, Mathf.Sin(phase * 0.5f) * 3f, 0f);
    }
}
