// N Zone — ZoneManager.cs
// Shrinking safe zone: a cylinder that contracts in phases.
// Outside the zone, players and bots take damage over time.
using UnityEngine;

public class ZoneManager : MonoBehaviour
{
    [Header("Zone")]
    public float startRadius = 180f;
    public float endRadius = 10f;
    public float phaseDuration = 45f;   // shrink time per phase
    public float waitDuration = 20f;    // wait between phases
    public int damagePerSecond = 5;

    public float CurrentRadius { get; private set; }
    public Vector3 Centre { get; private set; }
    public float TimeToNextPhase { get; private set; }

    float timer;
    float damageAccumulator;
    bool shrinking;
    Transform player;

    void Start()
    {
        CurrentRadius = startRadius;
        Centre = Vector3.zero;
        timer = waitDuration;
        TimeToNextPhase = waitDuration;
        player = GameObject.FindGameObjectWithTag("Player")?.transform;
    }

    void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.State != MatchState.Playing) return;
        timer -= Time.deltaTime;
        TimeToNextPhase = Mathf.Max(0f, timer);
        if (timer <= 0f)
        {
            if (!shrinking) { shrinking = true; timer = phaseDuration; }
            else { shrinking = false; timer = waitDuration; }
        }
        if (shrinking && CurrentRadius > endRadius)
            CurrentRadius = Mathf.Max(endRadius, CurrentRadius - (startRadius - endRadius) / phaseDuration * Time.deltaTime * 0.2f);

        if (HUD.Instance != null) HUD.Instance.RefreshZone(TimeToNextPhase, CurrentRadius);

        // Damage anyone outside the zone. Accumulate fractional
        // damage: CeilToInt(5 * dt) was 1 HP per FRAME (~60 dps).
        if (player != null && Vector3.Distance(player.position, Centre) > CurrentRadius)
        {
            var h = player.GetComponent<Health>();
            if (h != null && !h.IsDead)
            {
                damageAccumulator += damagePerSecond * Time.deltaTime;
                int whole = Mathf.FloorToInt(damageAccumulator);
                if (whole > 0)
                {
                    damageAccumulator -= whole;
                    h.TakeDamage(whole, "Zone");
                }
            }
        }
        else damageAccumulator = 0f;
    }

    public bool IsInside(Vector3 pos) => Vector3.Distance(pos, Centre) <= CurrentRadius;
}
