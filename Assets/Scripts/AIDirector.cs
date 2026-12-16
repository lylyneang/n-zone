// N Zone — AIDirector.cs
// Lightweight dynamic-difficulty director (secret research team tech,
// v1.2.0). It watches how the match is going for the player — HP,
// kills, how many combatants are left, match time, and recent
// kill/damage pace — and nudges bot accuracy, reaction speed and
// aggression up or down so matches stay tense but fair:
//
//   EaseOff  player is struggling (low HP / no kills / many bots left)
//   Neutral  match is balanced — bots play at base difficulty values
//   PushHard player is dominating (healthy, killing fast) — bots press
//
// Fairness rules (never broken, any difficulty):
//   * No damage multiplier — bots never hit harder, only aim/react
//     a little better or worse.
//   * BotAI clamps reaction time to a 0.70 s floor and miss chance
//     to a 0.12 floor, so bots always remain beatable and always
//     miss sometimes.
//   * Easy gets a gentler multiplier range, Hard may push harder.
//
// The director needs no scene setup: it self-creates after scene
// load, or on first BotAI.Init, whichever comes first.
//
// MULTIPLAYER NOTE (design only, not implemented): in a networked
// version this director must run server-authoritatively. HP, kills
// and damage pace must come from server-validated state, never from
// values a client reports about itself — a modified client would
// otherwise fake low HP to force EaseOff. Bot perception/memory
// stays local to each bot; only these three multipliers would be
// replicated from the server.
using UnityEngine;

public enum DirectorState { EaseOff, Neutral, PushHard }

public class AIDirector : MonoBehaviour
{
    static AIDirector instance;
    static bool creating;

    // Self-creating singleton: no scene edit required. Accessing
    // Instance before scene load completes still works.
    public static AIDirector Instance
    {
        get
        {
            if (instance == null && !creating) EnsureExists(null);
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreate() { EnsureExists(null); }

    // Called by BotAI.Init with the player transform (most reliable
    // way to find the player's Health), or with null to just exist.
    public static AIDirector EnsureExists(Transform playerTransform)
    {
        if (instance == null && !creating)
        {
            creating = true;
            var go = new GameObject("AIDirector");
            instance = go.AddComponent<AIDirector>();
            if (Application.isPlaying) DontDestroyOnLoad(go);
            creating = false;
        }
        if (instance != null && playerTransform != null)
            instance.RegisterPlayer(playerTransform);
        return instance;
    }

    public DirectorState CurrentState { get; private set; } = DirectorState.Neutral;

    // Applied by BotAI as: missChance = baseMiss / AccuracyMultiplier,
    // reaction = baseReaction * ReactionMultiplier,
    // speed / attack range / hunt persistence scale with
    // AggressionMultiplier (modest, clamped in BotAI).
    public float AccuracyMultiplier { get; private set; } = 1f;
    public float ReactionMultiplier { get; private set; } = 1f;
    public float AggressionMultiplier { get; private set; } = 1f;

    const float PollInterval = 0.5f;      // evaluate twice a second
    const float ChangeCooldown = 6f;      // min seconds between state flips
    const int ConfirmPolls = 2;           // desired state must persist ~1 s
    const float MultiplierRate = 0.6f;    // multiplier units per second (smooth)

    Health playerHealth;
    float pollTimer;
    float lastChangeTime = -100f;
    DirectorState pendingState = DirectorState.Neutral;
    int pendingPolls;

    // Match tracking for reset detection + recent-pace windows.
    // Fixed-size ring buffers: no per-frame allocation.
    bool wasPlaying;
    float prevMatchTime;
    int prevKills;
    float prevHp01 = 1f;
    readonly float[] killTimes = new float[8];
    int killTimeCount;
    readonly float[] damageTimes = new float[16];
    readonly float[] damageAmounts = new float[16];
    int damageCount;

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    public void RegisterPlayer(Transform playerTransform)
    {
        if (playerTransform == null) return;
        var h = playerTransform.GetComponent<Health>();
        if (h != null) playerHealth = h;
    }

    void Update()
    {
        // Smooth multipliers toward the current state's targets so
        // difficulty never jumps abruptly mid-fight.
        TargetsFor(CurrentState, CurrentDifficulty(),
            out float acc, out float react, out float aggr);
        float step = MultiplierRate * Time.deltaTime;
        AccuracyMultiplier = Mathf.MoveTowards(AccuracyMultiplier, acc, step);
        ReactionMultiplier = Mathf.MoveTowards(ReactionMultiplier, react, step);
        AggressionMultiplier = Mathf.MoveTowards(AggressionMultiplier, aggr, step);

        pollTimer -= Time.deltaTime;
        if (pollTimer > 0f) return;
        pollTimer = PollInterval;
        Poll();
    }

    Difficulty CurrentDifficulty()
    {
        return GameManager.Instance != null
            ? GameManager.Instance.difficulty : Difficulty.Normal;
    }

    void Poll()
    {
        var gm = GameManager.Instance;
        if (gm == null) return;

        bool playing = gm.State == MatchState.Playing;
        // New match: entered Playing, or the match clock rewound.
        if (playing && (!wasPlaying || gm.MatchTime < prevMatchTime - 0.01f))
            ResetMatchTracking(gm);
        wasPlaying = playing;
        prevMatchTime = gm.MatchTime;
        if (!playing) return;

        if (playerHealth == null)
        {
            var p = GameObject.Find("Player");
            if (p != null) RegisterPlayer(p.transform);
            if (playerHealth == null) return;
        }

        float hp01 = playerHealth.maxHealth > 0
            ? Mathf.Clamp01((float)playerHealth.CurrentHealth / playerHealth.maxHealth)
            : 1f;
        float now = Time.time;

        // Recent pace: record kill events and damage taken since
        // the last poll (heals are ignored — only drops count).
        if (gm.killCount > prevKills)
        {
            for (int i = prevKills; i < gm.killCount && killTimeCount < killTimes.Length; i++)
                killTimes[killTimeCount++] = now;
        }
        prevKills = gm.killCount;
        if (hp01 < prevHp01 - 0.001f && damageCount < damageTimes.Length)
        {
            damageTimes[damageCount] = now;
            damageAmounts[damageCount] = (prevHp01 - hp01) * playerHealth.maxHealth;
            damageCount++;
        }
        prevHp01 = hp01;

        DirectorState desired = EvaluateCore(
            hp01, gm.killCount, gm.aliveCount, gm.MatchTime, gm.difficulty);

        // Pace overrides: a sudden kill streak pushes, a sudden
        // beating eases off, even if the totals look balanced.
        if (desired != DirectorState.EaseOff
            && RecentKills(now, 30f) >= 2 && hp01 >= 0.6f)
            desired = DirectorState.PushHard;
        if (RecentDamage(now, 12f) >= 35f)
            desired = DirectorState.EaseOff;

        ApplyDesired(desired, hp01, now);
    }

    void ApplyDesired(DirectorState desired, float hp01, float now)
    {
        if (desired == CurrentState) { pendingPolls = 0; return; }

        if (desired == pendingState) pendingPolls++;
        else { pendingState = desired; pendingPolls = 1; }

        // Hysteresis: the desired state must persist for ConfirmPolls
        // polls and respect the cooldown, so the director cannot
        // flip-flop. Exception: a player about to die gets relief
        // immediately.
        bool urgentEase = desired == DirectorState.EaseOff && hp01 < 0.25f;
        if (!urgentEase)
        {
            if (pendingPolls < ConfirmPolls) return;
            if (now - lastChangeTime < ChangeCooldown) return;
        }

        CurrentState = desired;
        lastChangeTime = now;
        pendingPolls = 0;
    }

    int RecentKills(float now, float window)
    {
        int n = 0;
        for (int i = 0; i < killTimeCount; i++)
            if (now - killTimes[i] <= window) n++;
        return n;
    }

    float RecentDamage(float now, float window)
    {
        float sum = 0f;
        for (int i = 0; i < damageCount; i++)
            if (now - damageTimes[i] <= window) sum += damageAmounts[i];
        return sum;
    }

    void ResetMatchTracking(GameManager gm)
    {
        CurrentState = DirectorState.Neutral;
        AccuracyMultiplier = 1f;
        ReactionMultiplier = 1f;
        AggressionMultiplier = 1f;
        pendingState = DirectorState.Neutral;
        pendingPolls = 0;
        lastChangeTime = -100f;
        killTimeCount = 0;
        damageCount = 0;
        prevKills = gm != null ? gm.killCount : 0;
        prevHp01 = 1f;
        pollTimer = 0f;
    }

    // ---------- deterministic evaluation (shared live + test) ----------

    // Pure function of its inputs: no hysteresis, no pace windows,
    // no side effects. Difficulty does not change WHICH state is
    // chosen, only how strong the multipliers are (see TargetsFor).
    static DirectorState EvaluateCore(float hp01, int kills, int alive,
        float matchTime, Difficulty difficulty)
    {
        hp01 = Mathf.Clamp01(hp01);
        kills = Mathf.Max(0, kills);
        alive = Mathf.Clamp(alive, 1, 12);
        matchTime = Mathf.Max(0f, matchTime);

        // Ease off: player is struggling.
        if (hp01 < 0.35f) return DirectorState.EaseOff;               // low HP
        if (hp01 < 0.50f && kills == 0 && matchTime >= 45f)
            return DirectorState.EaseOff;                             // hurt, no kills yet
        if (kills == 0 && matchTime >= 90f && alive >= 8 && hp01 < 0.65f)
            return DirectorState.EaseOff;                             // time passing, field still full
        if (hp01 < 0.45f && alive >= 9)
            return DirectorState.EaseOff;                             // hurt with many bots left

        // Push hard: player is dominating and healthy. All branches
        // require high HP so a wounded player is never pressed.
        if (kills >= 3 && hp01 >= 0.65f) return DirectorState.PushHard;
        if (kills >= 2 && matchTime <= 90f && hp01 >= 0.70f)
            return DirectorState.PushHard;                            // fast start
        if (kills >= 2 && alive <= 6 && hp01 >= 0.75f)
            return DirectorState.PushHard;                            // endgame, healthy
        float paceBaseline = matchTime / 75f;                         // ~1 kill / 75 s is "on pace"
        if (kills >= 2 && kills >= paceBaseline + 1.5f && hp01 >= 0.70f)
            return DirectorState.PushHard;                            // ahead of pace

        return DirectorState.Neutral;
    }

    static void TargetsFor(DirectorState state, Difficulty difficulty,
        out float accuracy, out float reaction, out float aggression)
    {
        // Easy: gentle range both ways. Hard: may push noticeably
        // harder (BotAI still enforces reaction/miss floors).
        switch (state)
        {
            case DirectorState.EaseOff:
                if (difficulty == Difficulty.Easy)       { accuracy = 0.80f; reaction = 1.20f; aggression = 0.90f; }
                else if (difficulty == Difficulty.Hard)  { accuracy = 0.65f; reaction = 1.35f; aggression = 0.82f; }
                else if (difficulty == Difficulty.ProPlus) { accuracy = 0.72f; reaction = 1.25f; aggression = 0.90f; }
                else                                     { accuracy = 0.72f; reaction = 1.30f; aggression = 0.85f; }
                break;
            case DirectorState.PushHard:
                if (difficulty == Difficulty.Easy)       { accuracy = 1.15f; reaction = 0.90f; aggression = 1.07f; }
                else if (difficulty == Difficulty.Hard)  { accuracy = 1.45f; reaction = 0.75f; aggression = 1.15f; }
                else if (difficulty == Difficulty.ProPlus) { accuracy = 1.55f; reaction = 0.68f; aggression = 1.22f; }
                else                                     { accuracy = 1.30f; reaction = 0.82f; aggression = 1.12f; }
                break;
            default: // Neutral
                accuracy = 1f; reaction = 1f; aggression = 1f;
                break;
        }
    }

    // ---------- test API ----------

    // Deterministic: returns the state the director WOULD choose for
    // these inputs. Does not change CurrentState or the multipliers.
    public DirectorState EvaluateForTest(float hp01, int kills, int alive,
        float matchTime, Difficulty difficulty)
    {
        return EvaluateCore(hp01, kills, alive, matchTime, difficulty);
    }

    // Back to Neutral with 1.0 multipliers and empty pace windows.
    // Live polling resumes from the real match state afterwards.
    public void ResetForTest()
    {
        ResetMatchTracking(GameManager.Instance);
        wasPlaying = GameManager.Instance != null
            && GameManager.Instance.State == MatchState.Playing;
        prevMatchTime = GameManager.Instance != null
            ? GameManager.Instance.MatchTime : 0f;
    }
}
