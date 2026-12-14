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
            if (!shrinking)
            {
                shrinking = true;
                timer = phaseDuration;
                WarnOnce(); // no-op if the 5 s warning already fired
            }
            else
            {
                shrinking = false;
                timer = waitDuration;
                warnedThisPhase = false;
            }
        }
        if (shrinking && CurrentRadius > endRadius)
            CurrentRadius = Mathf.Max(endRadius, CurrentRadius - (startRadius - endRadius) / phaseDuration * Time.deltaTime * 0.2f);

        if (HUD.Instance != null) HUD.Instance.RefreshZone(TimeToNextPhase, CurrentRadius);

        // Damage anyone outside the zone (player AND bots;
        // bots used to be immune and could camp outside forever
        // — QA sweep 2026-12-14). Accumulate fractional damage:
        // CeilToInt(5 * dt) was 1 HP per FRAME (~60 dps). Flat
        // (XZ) distance so hill height never counts as outside.
        damageAccumulator += damagePerSecond * Time.deltaTime;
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

    public bool IsInside(Vector3 pos)
    {
        float dx = pos.x - Centre.x;
        float dz = pos.z - Centre.z;
        return dx * dx + dz * dz <= CurrentRadius * CurrentRadius;
    }
}
