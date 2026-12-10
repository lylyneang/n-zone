// N Zone — GameManager.cs
// Solo battle royale: 1 player vs 11 bots. Owns match state, difficulty,
// alive/kill counts, victory/defeat. Original code for N Zone only.
using UnityEngine;

public enum Difficulty { Easy, Normal, Hard }
public enum MatchState { Menu, Playing, Paused, Victory, Defeat }

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Match")]
    public Difficulty difficulty = Difficulty.Normal;
    public int totalCombatants = 12; // 1 player + 11 bots
    public float matchTimeLimit = 360f;

    public MatchState State { get; private set; } = MatchState.Menu;
    public int aliveCount { get; private set; }
    public int killCount { get; private set; }
    public float MatchTime { get; private set; }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        // Anti-cheat: make sure the protection system is running on this
        // GameObject even if the scene file was edited by hand.
        if (GetComponent<AntiCheat>() == null) gameObject.AddComponent<AntiCheat>();
        aliveCount = totalCombatants;
    }

    public void StartMatch(Difficulty chosen)
    {
        difficulty = chosen;
        State = MatchState.Playing;
        aliveCount = totalCombatants;
        killCount = 0;
        MatchTime = 0f;
        Time.timeScale = 1f;
    }

    public void RegisterKill(string killerName)
    {
        killCount++;
        aliveCount = Mathf.Max(1, aliveCount - 1);
        if (HUD.Instance != null) HUD.Instance.RefreshCounts(aliveCount, killCount);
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
