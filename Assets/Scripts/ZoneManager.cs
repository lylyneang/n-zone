// N Zone — ZoneManager.cs
// Shrinking safe zone: a cylinder that contracts in phases.
// Outside the zone, players and bots take damage over time.
// v1.2.0: the centre is seeded per match (SeededVariation) via
// ResetForMatch, and each shrink phase warns the player once with
// sound + haptics.
using UnityEngine;

public class ZoneManager : MonoBehaviour
{
    [Header("Zone")]
    public float startRadius = 180f;
    public float endRadius = 10f;
    public float phaseDuration = 38f;   // shrink time (6-player pacing)
    public float waitDuration = 16f;    // wait between phases
    public int damagePerSecond = 5;

    // Phase target radii: final minutes shrink to a small circle.
    static readonly float[] PhaseRadii = { 180f, 125f, 85f, 55f, 32f, 16f, 10f };
    public int Phase { get; private set; }
    public float TargetRadius => PhaseRadii[Mathf.Min(Phase, PhaseRadii.Length - 1)];
    public bool PlayerOutside { get; private set; }
    GameObject wall;
    Material wallMat;
    GameObject darkGround;
    Material darkMat;
    float shrinkFrom, shrinkTo;
    public float CurrentRadius { get; private set; }
    public Vector3 Centre { get; private set; }
    public float TimeToNextPhase { get; private set; }
    public bool IsShrinking => shrinking;

    float timer;
    float damageAccumulator;
    bool shrinking;
    bool warnedThisPhase;
    bool resetForMatch;
    Transform player;
    BotAI[] bots;
    float botsCachedAt = -10f;

    void Start()
    {
        // ResetForMatch (seeded centre) may already have run during
        // loading setup; never stomp it back to the origin.
        if (!resetForMatch) ResetForMatch(Vector3.zero);
        if (player == null)
            player = GameObject.FindGameObjectWithTag("Player")?.transform;
    }

    // Moves the zone centre without touching radius/timers.
    public void SetCentre(Vector3 centre)
    {
        Centre = new Vector3(centre.x, 0f, centre.z);
    }

    // Full per-match reset around the seeded centre: full radius,
    // fresh wait timer, no shrinking, damage/warning state cleared.
    public void ResetForMatch(Vector3 centre)
    {
        SetCentre(centre);
        CurrentRadius = startRadius;
        Phase = 0;
        shrinkFrom = shrinkTo = startRadius;
        timer = waitDuration;
        TimeToNextPhase = waitDuration;
        shrinking = false;
        warnedThisPhase = false;
        damageAccumulator = 0f;
        resetForMatch = true;
        if (player == null)
            player = GameObject.FindGameObjectWithTag("Player")?.transform;
        if (HUD.Instance != null) HUD.Instance.RefreshZone(TimeToNextPhase, CurrentRadius);
    }

    void WarnOnce()
    {
        if (warnedThisPhase) return;
        warnedThisPhase = true;
        NZoneAudio.PlayZoneWarning();
        NZoneHaptics.ZonePulse();
    }

    void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.State != MatchState.Playing) return;
        timer -= Time.deltaTime;
        TimeToNextPhase = Mathf.Max(0f, timer);

        // Warn once per phase: 5 s before a shrink starts, and again
        // (next phase) the moment shrinking actually begins.
        if (!shrinking && timer <= 5f) WarnOnce();

        if (timer <= 0f)
        {
            if (!shrinking && Phase < PhaseRadii.Length - 1)
            {
                shrinking = true;
                Phase++;
                shrinkFrom = CurrentRadius;
                shrinkTo = PhaseRadii[Phase];
                timer = phaseDuration;
                warnedThisPhase = false;
                WarnOnce();
            }
            else
            {
                shrinking = false;
                timer = waitDuration;
                warnedThisPhase = false;
            }
        }
        if (shrinking)
        {
            float k = 1f - Mathf.Clamp01(timer / phaseDuration);
            CurrentRadius = Mathf.Lerp(shrinkFrom, shrinkTo, k);
        }
        PlayerOutside = player != null && !IsInside(player.position);
        UpdateWall();

        if (HUD.Instance != null) HUD.Instance.RefreshZone(TimeToNextPhase, CurrentRadius);

        // Damage anyone outside the zone (player AND bots;
        // bots used to be immune and could camp outside forever
        // — QA sweep 2026-12-14). Accumulate fractional damage:
        // CeilToInt(5 * dt) was 1 HP per FRAME (~60 dps). Flat
        // (XZ) distance so hill height never counts as outside.
        damageAccumulator += (damagePerSecond + Phase * 3) * Time.deltaTime;
        int whole = Mathf.FloorToInt(damageAccumulator);
        if (whole > 0)
        {
            damageAccumulator -= whole;
            if (player != null && !IsInside(player.position))
            {
                var h = player.GetComponent<Health>();
                if (h != null && !h.IsDead)
                    h.TakeDamage(whole, "Zone");
            }
            if (bots == null || Time.time - botsCachedAt > 2f)
            {
                bots = FindObjectsOfType<BotAI>();
                botsCachedAt = Time.time;
            }
            foreach (var bot in bots)
            {
                if (bot == null || IsInside(bot.transform.position))
                    continue;
                var bh = bot.GetComponent<Health>();
                if (bh != null && !bh.IsDead)
                    bh.TakeDamage(whole, "Zone");
            }
        }
    }

    // Visible zone wall: transparent cyan cylinder + ground ring,
    // rebuilt only by scaling a unit cylinder (cheap, no textures).
    void UpdateWall()
    {
        if (wall == null)
        {
            wall = new GameObject("ZoneWall");
            var mf = wall.AddComponent<MeshFilter>();
            mf.sharedMesh = BuildCylinderMesh(64);
            wallMat = new Material(Shader.Find("Sprites/Default"));
            wallMat.color = new Color(0.15f, 0.85f, 1f, 0.22f);
            var rend = wall.AddComponent<MeshRenderer>();
            rend.sharedMaterial = wallMat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }
        // Dark outside the zone (Neang): black annulus from the
        // zone edge to the horizon + dim fog when player outside.
        if (darkGround == null)
        {
            darkGround = new GameObject("ZoneDarkOutside");
            var dmf = darkGround.AddComponent<MeshFilter>();
            dmf.sharedMesh = BuildAnnulusMesh(64);
            darkMat = new Material(Shader.Find("Sprites/Default"));
            darkMat.color = new Color(0.01f, 0.01f, 0.05f, 0.62f);
            var dr = darkGround.AddComponent<MeshRenderer>();
            dr.sharedMaterial = darkMat;
            dr.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            dr.receiveShadows = false;
        }
        darkGround.transform.position =
            new Vector3(Centre.x, 0.06f, Centre.z);
        darkGround.transform.localScale =
            new Vector3(CurrentRadius, 1f, CurrentRadius);
        if (darkMat != null)
            darkMat.color = new Color(0.01f, 0.01f, 0.05f,
                CurrentRadius < 175f ? 0.62f : 0f);
        RenderSettings.fogColor = PlayerOutside
            ? new Color(0.05f, 0.05f, 0.12f)
            : new Color(0.62f, 0.78f, 0.92f);
        wall.transform.position = new Vector3(Centre.x, 0f, Centre.z);
        wall.transform.localScale = new Vector3(CurrentRadius, 60f, CurrentRadius);
        if (wallMat != null)
            wallMat.color = PlayerOutside
                ? new Color(1f, 0.25f, 0.2f, 0.20f)
                : new Color(0.15f, 0.85f, 1f, shrinking ? 0.20f : 0.13f);
    }

    static Mesh BuildCylinderMesh(int seg)
    {
        var verts = new System.Collections.Generic.List<Vector3>();
        var tris = new System.Collections.Generic.List<int>();
        for (int i = 0; i <= seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            verts.Add(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)));
            verts.Add(new Vector3(Mathf.Cos(a), 1f, Mathf.Sin(a)));
        }
        for (int i = 0; i < seg; i++)
        {
            int b = i * 2;
            tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
            tris.Add(b + 1); tris.Add(b + 2); tris.Add(b + 3);
            // back faces so the wall is visible from inside too
            tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
            tris.Add(b + 1); tris.Add(b + 3); tris.Add(b + 2);
        }
        var mesh = new Mesh { name = "ZoneWall" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    static Mesh BuildAnnulusMesh(int seg)
    {
        // Unit inner radius, outer radius 3 (scaled by zone radius).
        var verts = new System.Collections.Generic.List<Vector3>();
        var tris = new System.Collections.Generic.List<int>();
        for (int i = 0; i <= seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            verts.Add(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)));
            verts.Add(new Vector3(Mathf.Cos(a) * 3f, 0f,
                                  Mathf.Sin(a) * 3f));
        }
        for (int i = 0; i < seg; i++)
        {
            int b = i * 2;
            tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
            tris.Add(b + 1); tris.Add(b + 3); tris.Add(b + 2);
        }
        var mesh = new Mesh { name = "ZoneDark" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    // Test/screenshot hook: jump straight to a shrink phase.
    public void ForcePhase(int phase, float radius)
    {
        Phase = Mathf.Clamp(phase, 0, PhaseRadii.Length - 1);
        CurrentRadius = radius;
        shrinkFrom = radius;
        shrinkTo = PhaseRadii[Phase];
        shrinking = true;
        timer = phaseDuration * 0.5f;
        UpdateWall();
    }

    public bool IsInside(Vector3 pos)
    {
        float dx = pos.x - Centre.x;
        float dz = pos.z - Centre.z;
        return dx * dx + dz * dz <= CurrentRadius * CurrentRadius;
    }
}
