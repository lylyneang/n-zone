// N Zone — PlayTestRunner.cs
// Automated play test ONLY. It is added at runtime by the editor
// PlayTest script (Assets/Editor/PlayTest.cs) and is never instantiated
// in a shipped build — except in a standalone test player launched with
// the -playtest command-line flag (see AutoAdd below), where it
// self-adds after the scene loads and quits the player when done.
// Flow: wait 2 s in the menu -> check the menu, characters and camera
// are set up -> press Play through the same code path as the menu button
// -> let the match run -> move the player and check the camera follows
// and the bots have moved -> report PASS / FAIL (and any errors logged).
using System.Collections.Generic;
using UnityEngine;

public class PlayTestRunner : MonoBehaviour
{
    public static bool Done;
    public static bool Passed;
    public static string Report = "";

    // Standalone test players are launched with -playtest; the shipped
    // Android build never gets that flag, so the runner never runs there.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoAdd()
    {
        foreach (var arg in System.Environment.GetCommandLineArgs())
        {
            if (arg == "-playtest")
            {
                new GameObject("PlayTestRunner").AddComponent<PlayTestRunner>();
                break;
            }
        }
    }

    readonly List<string> failures = new List<string>();
    readonly List<string> errors = new List<string>();
    float t;
    int phase;
    Vector3[] botStart;
    Vector3 camStart;

    void Start()
    {
        Application.logMessageReceived += OnLog;
    }

    void OnLog(string msg, string stack, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception)
            errors.Add(msg);
    }

    void Check(bool ok, string name)
    {
        if (ok) Debug.Log("PLAYTEST OK: " + name);
        else failures.Add("FAIL: " + name);
    }

    GameObject FindBot(int i) => GameObject.Find("Bot" + i);

    void Update()
    {
        t += Time.deltaTime;
        if (phase == 0 && t > 2f)
        {
            var menu = FindObjectOfType<MenuUI>();
            Check(menu != null, "MenuUI built at runtime");
            Check(menu != null && menu.MenuVisible, "menu visible at start");
            Check(GameManager.Instance != null && GameManager.Instance.State == MatchState.Menu,
                "match starts in Menu state");
            var player = GameObject.Find("Player");
            Check(player != null, "Player exists");
            Check(player != null && player.transform.childCount > 0, "player character model built");
            int botModels = 0;
            for (int i = 1; i <= 11; i++)
            {
                var b = FindBot(i);
                if (b != null && b.transform.childCount > 0) botModels++;
            }
            Check(botModels == 11, $"all 11 bot character models built ({botModels}/11)");
            var cam = Camera.main;
            Check(cam != null, "main camera found (MainCamera tag works)");
            Check(cam != null && player != null && cam.transform.parent == player.transform,
                "camera parented to player (follow)");
            var hud = HUD.Instance;
            Check(hud != null && hud.hpText != null && hud.ammoText != null && hud.aliveText != null,
                "HUD refs wired");

            // Press Play through the same code path as the menu button.
            if (menu != null) menu.PressPlay();
            botStart = new Vector3[11];
            for (int i = 1; i <= 11; i++)
            {
                var b = FindBot(i);
                botStart[i - 1] = b != null ? b.transform.position : Vector3.zero;
            }
            if (cam != null) camStart = cam.transform.position;
            phase = 1;
        }
        else if (phase == 1 && t > 9f)
        {
            // The match must have left the Menu state. It may already be
            // over by now (Defeat) — the test player stands still in the
            // open while 11 bots shoot at it, and a sniper hit does 90
            // damage — so Playing, Victory or Defeat all prove the match
            // started. (Bots only move while Playing, so the movement
            // check below independently proves the match ran.)
            var state = GameManager.Instance != null ? GameManager.Instance.State : MatchState.Menu;
            Check(state != MatchState.Menu, $"match left Menu state (now: {state})");
            int moved = 0;
            for (int i = 1; i <= 11; i++)
            {
                var b = FindBot(i);
                if (b != null && Vector3.Distance(b.transform.position, botStart[i - 1]) > 0.5f) moved++;
            }
            Check(moved >= 3, $"bots moved from spawn ({moved}/11)");
            // Move the player 5 m forward; the camera (child) must follow.
            var player = GameObject.Find("Player");
            if (player != null)
                player.transform.position = player.transform.position + player.transform.forward * 5f;
            phase = 2;
        }
        else if (phase == 2 && t > 10f)
        {
            var cam = Camera.main;
            Check(cam != null && Vector3.Distance(cam.transform.position, camStart) > 3f,
                "camera followed the player");
            Check(errors.Count == 0,
                $"no errors/exceptions logged ({errors.Count})" +
                (errors.Count > 0 ? " first: " + errors[0] : ""));
            Done = true;
            Passed = failures.Count == 0;
            Report = (Passed ? "PLAYTEST PASS" : "PLAYTEST FAIL") + " | " +
                (failures.Count == 0 ? "all checks passed" : string.Join("; ", failures));
            Debug.Log(Report);
            // In a standalone test player, quit so the run ends.
            // In the editor this is a no-op (the editor driver exits).
            if (!Application.isEditor) Application.Quit();
        }
    }
}
