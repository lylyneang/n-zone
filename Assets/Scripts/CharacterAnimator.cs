// N Zone — CharacterAnimator.cs
// Procedural animation (no rigged model needed): speed-based
// walk/run stride with knee bend and ankle flex, hip sway and
// rotation countered by the shoulders, a bladed two-handed rifle
// carry (right hand on the grip, left supporting the handguard)
// that raises from low-ready when moving, head stabilisation and
// idle breathing/weight shift. Speed is measured from the model
// root's world movement, so it works for the player and steering
// bots alike. Cheap: a handful of Euler rotations per frame.
using UnityEngine;

public class CharacterAnimator : MonoBehaviour
{
    public Transform hips, chest, head;
    public Transform armL, armR, foreL, foreR;
    public Transform legL, legR, shinL, shinR;
    public Transform footL, footR;
    public Transform gun;

    Vector3 lastPos;
    float baseHipsY = 0.95f;
    float phase;
    float smoothSpeed;
    float aim;          // 0 low-ready .. 1 raised carry

    void Start()
    {
        lastPos = transform.position;
        if (hips) baseHipsY = hips.localPosition.y;
    }

    void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;
        Vector3 pos = transform.position;
        Vector3 delta = pos - lastPos; delta.y = 0f;
        lastPos = pos;
        float speed = delta.magnitude / dt;
        if (speed > 14f) speed = 0f;               // teleport/respawn
        smoothSpeed = Mathf.Lerp(smoothSpeed, speed,
                                 1f - Mathf.Exp(-7f * dt));
        float move = Mathf.Clamp01(smoothSpeed / 1.4f);
        float run = Mathf.Clamp01((smoothSpeed - 1.5f) / 4.5f);
        aim = Mathf.Lerp(aim, 0.3f + 0.7f * move,
                         1f - Mathf.Exp(-5f * dt));
        float t = Time.time;
        float breathe = Mathf.Sin(t * 1.7f) * (1f - move);

        // Stride phase advances with ground speed; amplitude fades
        // out at a standstill so the pose settles to idle.
        phase += dt * (move * 1.1f + smoothSpeed * 1.5f);
        float sinP = Mathf.Sin(phase), cosP = Mathf.Cos(phase);
        float legAmp = move * (16f + 30f * run);
        float legLx = sinP * legAmp;
        float legRx = -sinP * legAmp;
        // Knees bend through swing-through, peaking just before
        // foot strike; a slight bend remains at idle.
        float kneeAmp = move * (8f + 50f * run);
        float kneeL = 2f + kneeAmp *
            Mathf.Pow(Mathf.Max(0f, -Mathf.Cos(phase - 0.35f)), 1.4f);
        float kneeR = 2f + kneeAmp *
            Mathf.Pow(Mathf.Max(0f, Mathf.Cos(phase - 0.35f)), 1.4f);
        if (legL) legL.localRotation = Quaternion.Euler(legLx, 0, 1.5f);
        if (legR) legR.localRotation = Quaternion.Euler(legRx, 0, -1.5f);
        if (shinL) shinL.localRotation = Quaternion.Euler(kneeL, 0, 0);
        if (shinR) shinR.localRotation = Quaternion.Euler(kneeR, 0, 0);
        // Ankles: counter-rotate to keep the boot flatter in
        // stance, then plantar-flex for toe-off push.
        float pushAmp = move * (10f + 17f * run);
        float pushL = pushAmp *
            Mathf.Pow(Mathf.Max(0f, Mathf.Cos(phase - 1.9f)), 2f);
        float pushR = pushAmp *
            Mathf.Pow(Mathf.Max(0f, Mathf.Cos(phase - 1.9f - Mathf.PI)), 2f);
        if (footL) footL.localRotation = Quaternion.Euler(
            Mathf.Clamp(-legLx * 0.35f - kneeL * 0.25f + pushL, -22f, 30f), 0, 0);
        if (footR) footR.localRotation = Quaternion.Euler(
            Mathf.Clamp(-legRx * 0.35f - kneeR * 0.25f + pushR, -22f, 30f), 0, 0);

        // Hips: landing bob, lateral weight shift, yaw/roll with
        // the stride (plus a slow idle sway).
        float bob = move * (-0.014f + (Mathf.Abs(sinP) - 0.55f) * 0.045f * run)
                  + breathe * 0.004f;
        if (hips)
        {
            hips.localPosition = new Vector3(
                sinP * 0.020f * move + Mathf.Sin(t * 0.5f) * 0.008f * (1f - move),
                baseHipsY + bob, 0f);
            hips.localRotation = Quaternion.Euler(
                2f * move, sinP * 6f * move, cosP * 3.5f * move);
        }

        // Chest: forward lean grows with speed, bladed yaw for the
        // rifle carry, shoulders counter-rotate against the hips.
        float lean = 2f + 6f * run + 3f * aim + breathe * 0.8f;
        float chestYaw = 18f * aim - sinP * 5f * move;
        if (chest) chest.localRotation = Quaternion.Euler(
            lean, chestYaw, sinP * 2.5f * move + cosP * 1.2f * run);
        // Breathing + stride shoulder roll (secondary motion).
        if (chest) chest.localScale = new Vector3(
            1f + breathe * 0.006f, 1f, 1f + breathe * 0.010f);
        // Head stabilises against lean/yaw so the gaze stays level
        // and forward; idle look-around when standing.
        if (head) head.localRotation = Quaternion.Euler(
            -lean * 0.55f + breathe * 0.6f + Mathf.Abs(cosP) * 1.6f * run,
            -chestYaw * 0.72f + Mathf.Sin(t * 0.37f) * 7f * (1f - move),
            -sinP * 1.8f * move);

        // Rifle carry: right arm drives the grip (counter-yawed so
        // the barrel stays on the facing direction despite the
        // bladed chest), left arm reaches across to support the
        // handguard. Both bob a little with the stride instead of
        // swinging free, which reads as a trained carry.
        float armBob = Mathf.Sin(phase * 2f) * 2.2f * run + breathe * 1.2f;
        // Angles tuned by forward-kinematics check: at full aim
        // the barrel points on the facing direction (slightly
        // down), the grip sits at chest height and the left palm
        // lands under the rear handguard/foregrip.
        if (armR) armR.localRotation = Quaternion.Euler(
            Mathf.Lerp(-18f, -29f, aim) + armBob, -22f * aim, -14f - sinP * 2f * move);
        if (foreR) foreR.localRotation = Quaternion.Euler(
            Mathf.Lerp(-46f, -66f, aim) - armBob * 0.5f, 0f, 6f);
        if (armL) armL.localRotation = Quaternion.Euler(
            Mathf.Lerp(-28f, -50f, aim) + armBob * 0.8f
                + sinP * 3f * move,
            4f * aim, Mathf.Lerp(8f, 10f, aim));
        if (foreL) foreL.localRotation = Quaternion.Euler(
            Mathf.Lerp(-42f, -38f, aim) + cosP * 3f * move, 0f, 3f);
        // Muzzle sway around the grip, kept tiny so the hand and
        // grip never visibly separate.
        if (gun) gun.localRotation = Quaternion.Euler(
            90f + Mathf.Sin(phase * 2f + 0.6f) * 1.6f * run + breathe * 0.8f,
            0f, sinP * 1.3f * run);
    }
}
