// N Zone — VehicleController.cs
// Drivable cars + motorbikes (Neang 2026-12-16): enter, drive
// forward/reverse, steer, brake, exit. Player and bots drive.
// Simple arcade physics: acceleration, steering scaled by speed,
// box-collision stop against buildings/props/other vehicles.
using System.Collections.Generic;
using UnityEngine;

public class VehicleController : MonoBehaviour
{
    public static readonly List<VehicleController> All =
        new List<VehicleController>();

    public bool IsBike;
    public Transform Occupant { get; private set; }
    public float Speed { get; private set; } // m/s, signed
    public bool Occupied => Occupant != null;
    public Vector3 SeatLocal => IsBike
        ? new Vector3(0f, 0.55f, -0.35f)
        : new Vector3(-0.42f, 0.35f, 0.25f);

    float MaxSpeed => IsBike ? 23f : 18f;
    float Accel => IsBike ? 11f : 8.5f;
    BoxCollider bodyCol;
    Transform[] wheels;
    Transform occupantParent;
    Vector3 occupantScale;

    void Awake()
    {
        IsBike = name.Contains("Motorbike");
        bodyCol = GetComponent<BoxCollider>();
        var list = new List<Transform>();
        foreach (var t in GetComponentsInChildren<Transform>())
            if (t.name == "VehicleWheel") list.Add(t);
        wheels = list.ToArray();
        if (!All.Contains(this)) All.Add(this);
    }

    void OnDestroy() => All.Remove(this);

    public static VehicleController NearestFree(Vector3 pos, float maxDist)
    {
        VehicleController best = null;
        float bd = maxDist;
        foreach (var v in All)
        {
            if (v == null || v.Occupied) continue;
            float d = Vector3.Distance(pos, v.transform.position);
            if (d < bd) { bd = d; best = v; }
        }
        return best;
    }

    public bool Enter(Transform who)
    {
        if (Occupied || who == null) return false;
        Occupant = who;
        occupantParent = who.parent;
        occupantScale = who.localScale;
        var cc = who.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        who.SetParent(transform, false);
        who.localPosition = SeatLocal;
        who.localRotation = Quaternion.identity;
        who.localScale = occupantScale;
        Speed = 0f;
        return true;
    }

    public void Exit()
    {
        if (Occupant == null) return;
        var who = Occupant;
        Occupant = null;
        Speed = 0f;
        who.SetParent(occupantParent, false);
        Vector3 side = transform.TransformPoint(
            new Vector3(IsBike ? 0.9f : 1.7f, 0f, 0f));
        side.y = 1f;
        who.position = side;
        who.rotation = Quaternion.Euler(0f,
            transform.eulerAngles.y, 0f);
        who.localScale = occupantScale;
        var cc = who.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = true;
    }

    // throttle -1..1, steer -1..1 (right positive), brake held.
    public void Drive(float throttle, float steer, bool brake, float dt)
    {
        if (!Occupied) { Speed = 0f; return; }
        if (brake)
            Speed = Mathf.MoveTowards(Speed, 0f, 22f * dt);
        else if (Mathf.Abs(throttle) > 0.05f)
        {
            float target = throttle > 0f
                ? MaxSpeed * throttle : -6f * -throttle;
            Speed = Mathf.MoveTowards(Speed, target, Accel * dt);
        }
        else
            Speed = Mathf.MoveTowards(Speed, 0f, 3.5f * dt); // coast

        if (Mathf.Abs(Speed) > 0.05f)
        {
            float turn = steer * (IsBike ? 62f : 48f)
                * Mathf.Clamp(Mathf.Abs(Speed) / 8f, 0.25f, 1f)
                * Mathf.Sign(Speed);
            transform.Rotate(0f, turn * dt, 0f);
            // Bike lean into the turn, like a real motorbike.
            if (IsBike)
            {
                var e = transform.eulerAngles;
                float lean = Mathf.LerpAngle(e.z, -steer * 18f
                    * Mathf.Clamp01(Mathf.Abs(Speed) / 12f), dt * 5f);
                transform.eulerAngles = new Vector3(0f, e.y, lean);
            }
            Vector3 next = transform.position
                + transform.forward * Speed * dt;
            next.y = 0f;
            if (Blocked(next))
            {
                Speed = 0f; // hit something: stop, no clipping
            }
            else
            {
                transform.position = next;
                foreach (var w in wheels)
                    if (w != null) w.Rotate(Speed * dt * 120f, 0f, 0f,
                        Space.Self);
            }
        }
        else if (IsBike)
        {
            var e = transform.eulerAngles;
            transform.eulerAngles = new Vector3(0f, e.y,
                Mathf.LerpAngle(e.z, 0f, dt * 5f));
        }
    }

    bool Blocked(Vector3 next)
    {
        if (bodyCol == null) return false;
        Vector3 half = Vector3.Scale(bodyCol.size, transform.lossyScale)
            * 0.46f;
        half.y = Mathf.Max(0.3f, half.y - 0.25f);
        Vector3 centre = next + transform.rotation * bodyCol.center;
        centre.y = Mathf.Max(centre.y, 0.7f);
        var hits = Physics.OverlapBox(centre, half,
            transform.rotation, ~0, QueryTriggerInteraction.Ignore);
        foreach (var h in hits)
        {
            if (h == bodyCol) continue;
            if (h.transform.IsChildOf(transform)) continue;
            if (Occupant != null && h.transform.IsChildOf(Occupant))
                continue;
            // Ground/terrain colliders sit below the box centre.
            if (h.bounds.max.y < 0.35f) continue;
            return true;
        }
        return false;
    }

    // Bot driver helper: steer toward a world point.
    public void DriveToward(Vector3 target, float dt, float arriveDist)
    {
        Vector3 to = target - transform.position;
        to.y = 0f;
        float dist = to.magnitude;
        if (dist < arriveDist) { Drive(0f, 0f, true, dt); return; }
        float angle = Vector3.SignedAngle(transform.forward,
            to.normalized, Vector3.up);
        float steer = Mathf.Clamp(angle / 35f, -1f, 1f);
        float throttle = Mathf.Abs(angle) > 70f ? 0.25f : 1f;
        Drive(throttle, steer, false, dt);
    }
}
