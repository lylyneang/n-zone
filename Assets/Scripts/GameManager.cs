// N Zone — GameManager.cs
// Solo battle royale: 1 player vs 5 bots (Lyly 2026-12-13). Owns match state, difficulty,
// alive/kill counts, victory/defeat. Original code for N Zone only.
using UnityEngine;

public enum Difficulty { Easy, Normal, Hard, ProPlus }
public enum MatchState { Menu, Playing, Paused, Victory, Defeat }

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Match")]
    public Difficulty difficulty = Difficulty.ProPlus; // Neang: Pro Plus default
    public int totalCombatants = 11; // 1 player + 10 bots // 1 player + 5 bots
    public float matchTimeLimit = 300f; // 6-player match pacing

    public MatchState State { get; private set; } = MatchState.Menu;
    public int aliveCount { get; private set; }
    public int killCount { get; private set; }
    public int headshotCount { get; private set; }
    public int damageDealt { get; private set; }
    public float MatchTime { get; private set; }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        // Anti-cheat: make sure the protection system is running on this
        // GameObject even if the scene file was edited by hand.
        if (GetComponent<AntiCheat>() == null) gameObject.AddComponent<AntiCheat>();
        // Hand-written scene YAML serialises the old 12; Lyly's
        // design is 1 player + 5 bots = 6, forced here.
        totalCombatants = 11; // 1 player + 10 bots
        aliveCount = totalCombatants;
    }

    bool matchRecorded;
    bool matchStarted;

    public void StartMatch(Difficulty chosen)
    {
        difficulty = chosen;
        State = MatchState.Playing;
        aliveCount = totalCombatants;
        killCount = 0;
        headshotCount = 0;
        damageDealt = 0;
        MatchTime = 0f;
        matchRecorded = false;
        matchStarted = true;
        Time.timeScale = 1f;
        if (HUD.Instance != null)
            HUD.Instance.RefreshCounts(aliveCount, killCount);
    }

    public void RegisterKill(string killerName)
    {
        // Kill credit only. RegisterDeath owns aliveCount; decrementing
        // here as well would count one bot death twice. (v1.5.0 bug:
        // RegisterKill was never called, so Lyly's kills counter
        // stayed at zero even when a bot died.)
        killCount++;
        if (HUD.Instance != null) HUD.Instance.RefreshCounts(aliveCount, killCount);
    }

    // Real end-screen stats: damage the player dealt and
    // killing headshots (WeaponSystem reports each landed hit).
    public void RegisterHit(int dealt, bool headshotKill)
    {
        if (dealt > 0) damageDealt += dealt;
        if (headshotKill) headshotCount++;
    }

    public void RegisterDeath(bool playerDied)
    {
        aliveCount = Mathf.Max(0, aliveCount - 1);
        if (playerDied) EndMatch(false);
        else if (aliveCount <= 1) EndMatch(true);
        if (HUD.Instance != null) HUD.Instance.RefreshCounts(aliveCount, killCount);
    }

    public void EndMatch(bool victory)
    {
        State = victory ? MatchState.Victory : MatchState.Defeat;
        // v1.9.0: real stats/XP/coins for the Profile + Shop,
        // recorded exactly once per finished match.
        if (!matchRecorded && matchStarted)
        {
            matchRecorded = true;
            matchStarted = false;
            int placement = victory ? 1 : Mathf.Max(2, aliveCount);
            var reward = PlayerProfile.RecordMatch(victory, killCount, placement);
            if (HUD.Instance != null)
                HUD.Instance.ShowEndScreen(victory, killCount, MatchTime,
                    headshotCount, damageDealt,
                    reward.coins, reward.xp, reward.gems);
            return;
        }
        if (HUD.Instance != null) HUD.Instance.ShowEndScreen(victory, killCount, MatchTime);
    }

    public void TogglePause(bool pause)
    {
        if (State != MatchState.Playing && State != MatchState.Paused) return;
        State = pause ? MatchState.Paused : MatchState.Playing;
        Time.timeScale = pause ? 0f : 1f;
        if (HUD.Instance != null) HUD.Instance.ShowPause(pause);
    }

    void Update()
    {
        if (State != MatchState.Playing) return;
        MatchTime += Time.deltaTime;
        if (MatchTime >= matchTimeLimit) EndMatch(aliveCount <= 1);
    }
}
