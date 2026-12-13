// N Zone — PlayTestRunner.cs
// Automated play test ONLY. It is added at runtime by the editor
// PlayTest script (Assets/Editor/PlayTest.cs) and is never instantiated
// in a shipped build — except in a standalone test player launched with
// the -playtest command-line flag (see AutoAdd below), where it
// self-adds after the scene loads and quits the player when done.
// Flow: check the menu is up immediately (first frames, before any
// heavy work) -> press Play through the same code path as the menu
// button -> wait for the deferred match setup to finish -> check
// characters are built -> let the match run -> move the player and
// check the camera follows and the bots have moved -> report PASS /
// FAIL (and any errors logged).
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
    float phaseT;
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
        phaseT += Time.deltaTime;

        if (phase == 0 && t > 0.5f)
        {
            // Menu must be up almost immediately — before the map or
            // characters are built (that work is deferred to Play so a
            // weak phone never sits on a black screen).
            var menu = FindObjectOfType<MenuUI>();
            Check(menu != null, "MenuUI built at runtime");
            Check(menu != null && menu.MenuVisible, "menu visible at start (first frames)");
            Check(GameManager.Instance != null && GameManager.Instance.State == MatchState.Menu,
                "match starts in Menu state");
            var map = GameObject.Find("Map");
            Check(map != null && map.transform.childCount == 0,
                "map NOT built before Play (deferred)");
            var player = GameObject.Find("Player");
            Check(player != null, "Player exists");
            var cam = Camera.main;
            Check(cam != null, "main camera found (MainCamera tag works)");
            Check(cam != null && player != null && cam.transform.parent == player.transform,
                "camera parented to player (follow)");
            var hud = HUD.Instance;
            Check(hud != null && hud.hpText != null && hud.ammoText != null && hud.aliveText != null,
                "HUD refs wired");

            // Tiny diffuse shader material must load (the Standard
            // shader compile is the suspected phone loading hang).
            var mat = NZoneMaterials.For(Color.red);
            Check(mat != null && mat.shader != null && mat.shader.name.Contains("NZone"),
                $"tiny diffuse shader material ({(mat != null && mat.shader != null ? mat.shader.name : "null")})");

            // Every pre-shaped Khmer UI sprite must be in the build.
            string[] khmerKeys =
            {
                "play", "alive", "kills", "zone", "health", "ammo", "victory",
                "defeat", "pause", "resume", "select", "male", "female",
                "difficulty", "reload", "loot", "wall", "loading", "error",
                "lang", "char_sokha", "char_vannak", "char_dara", "char_rith",
                "char_maly", "char_piseth",
            };
            int khmerFound = 0;
            foreach (var key in khmerKeys)
                if (KhmerSprites.Exists(key)) khmerFound++;
            Check(khmerFound == khmerKeys.Length,
                $"Khmer text sprites present ({khmerFound}/{khmerKeys.Length})");

            // Language toggle: Khmer shows the sprite, English shows
            // text, and back. Default language is Khmer.
            if (menu != null)
            {
                Check(Localization.Current == Language.Khmer && menu.PlayLabelSpriteVisible,
                    "Khmer play label sprite visible by default");
                menu.ToggleLanguage();
                Check(Localization.Current == Language.English && menu.PlayLabelTextVisible,
                    "English play label text visible after toggle");
                menu.ToggleLanguage();
                Check(Localization.Current == Language.Khmer && menu.PlayLabelSpriteVisible,
                    "Khmer play label sprite visible after toggling back");
            }

            // Press Play through the same code path as the menu button.
            if (menu != null) menu.PressPlay();
            phase = 1;
            phaseT = 0f;
        }
        else if (phase == 1)
        {
            // Deferred setup runs behind the loading screen; wait for
            // the match to actually start (generous timeout — on the
            // test VM this takes well under a second of frames).
            var state = GameManager.Instance != null ? GameManager.Instance.State : MatchState.Menu;
            if (state == MatchState.Playing || phaseT > 25f)
            {
                Check(state == MatchState.Playing,
                    $"match started after Play + loading (now: {state})");
                var menu = FindObjectOfType<MenuUI>();
                Check(menu != null && !menu.IsLoading && menu.LoadingProgress >= 0.99f,
                    $"loading completed (progress {(menu != null ? menu.LoadingProgress : 0f):0.00})");
                Check(menu != null && menu.LoadingErrorCount == 0,
                    $"no loading step errors ({(menu != null ? menu.LoadingErrorCount : -1)})");
                var player = GameObject.Find("Player");
                Check(player != null && player.transform.childCount > 0,
                    "player character model built");
                int botModels = 0;
                botStart = new Vector3[11];
                for (int i = 1; i <= 11; i++)
                {
                    var b = FindBot(i);
                    if (b != null && b.transform.childCount > 0) botModels++;
                    botStart[i - 1] = b != null ? b.transform.position : Vector3.zero;
                }
                Check(botModels == 11, $"all 11 bot character models built ({botModels}/11)");
                // Colliders must exist on character parts and the
                // ground. Engine code stripping once removed the
                // concrete collider classes from the Android build:
                // primitives arrived collider-less and character
                // setup threw NullReferenceException on device while
                // this (Mono) test player passed. These checks lock
                // in the requirement; BuildScript disables engine
                // stripping and link.xml preserves the types.
                int playerColliders = player != null
                    ? player.GetComponentsInChildren<Collider>().Length : 0;
                Check(playerColliders > 0,
                    $"player model has colliders ({playerColliders})");
                var ground = GameObject.Find("Ground");
                Check(ground != null && ground.GetComponent<Collider>() != null,
                    "ground has a collider (player can stand)");
                var map = GameObject.Find("Map");
                Check(map != null && map.transform.childCount > 50,
                    $"map built after Play ({(map != null ? map.transform.childCount : 0)} objects)");
                var cam = Camera.main;
                if (cam != null) camStart = cam.transform.position;
                phase = 2;
                phaseT = 0f;
            }
        }
        else if (phase == 2 && phaseT > 5f)
        {
            // The match may already be over (Defeat) — the test player
            // stands still in the open while 11 bots shoot at it, and a
            // sniper hit does 90 damage — so Playing, Victory or Defeat
            // all prove the match ran. Bots only move while Playing, so
            // the movement check independently proves it too.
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
            phase = 3;
            phaseT = 0f;
        }
        else if (phase == 3 && phaseT > 1f)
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
