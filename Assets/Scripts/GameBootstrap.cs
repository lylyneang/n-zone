// N Zone — GameBootstrap.cs
// Runtime wiring for the Phnom scene, tuned so the game OPENS on a
// weak phone (Vivo Y21: Helio P35 CPU, PowerVR GE8320 GPU, 4 GB RAM).
//
// What used to happen: MapBuilder built the map in Start, then this
// bootstrap synchronously baked a 300x300 m NavMesh at runtime, built
// 12 character models, and only then built the menu. On a Helio P35
// the NavMesh bake alone blocks the main thread for a very long time,
// so the phone sat on a black screen after the Unity splash and the
// menu never appeared.
//
// Now:
//   - Awake does only cheap wiring + low-end rendering settings and
//     builds the MENU immediately, so the first frame is the menu.
//   - All heavy work (map, characters, bot setup) is deferred until
//     the player presses Play, spread across frames behind a loading
//     screen (BeginMatch coroutine).
//   - No NavMesh at all: bots use simple steering (see BotAI).
//   - Lowest quality level, real-time shadows off (PowerVR-friendly).
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GameBootstrap : MonoBehaviour
{
    public static GameBootstrap Instance { get; private set; }

    GameObject player;
    PlayerController playerController;
    CharacterSelect characterSelect;
    readonly List<GameObject> bots = new List<GameObject>();
    bool charactersBuilt;
    bool matchSetupRunning;

    void Awake()
    {
        Instance = this;
        ApplyLowEndSettings();

        player = GameObject.Find("Player");
        characterSelect = FindObjectOfType<CharacterSelect>();

        // Add the components the hand-written scene is missing, BEFORE
        // PlayerController / BotAI Awake runs (they GetComponent these).
        // This bootstrap has executionOrder -100, so its Awake is first.
        if (player != null)
        {
            if (player.GetComponent<CharacterController>() == null)
                player.AddComponent<CharacterController>();
            if (player.GetComponent<Health>() == null)
                player.AddComponent<Health>();
            playerController = player.GetComponent<PlayerController>();
            var weapon = player.GetComponent<WeaponSystem>();
            if (playerController != null && playerController.weapon == null && weapon != null)
                playerController.weapon = weapon;
        }
        for (int i = 1; i <= 11; i++)
        {
            var bot = GameObject.Find("Bot" + i);
            if (bot == null) continue;
            bots.Add(bot);
            if (bot.GetComponent<Health>() == null)
                bot.AddComponent<Health>();
        }

        ParentCamera();

        // Menu FIRST, before anything heavy: the first rendered frame
        // must be the menu, even on the weakest phone.
        var menu = gameObject.AddComponent<MenuUI>();
        menu.Build(this);
    }

    // Rendering settings a PowerVR GE8320 can actually handle: lowest
    // quality level (no pixel lights, no AA), real-time shadows fully
    // off, and a 60 fps cap so the GPU is not driven flat-out.
    static void ApplyLowEndSettings()
    {
        QualitySettings.SetQualityLevel(0, true); // Very Low
        QualitySettings.shadows = ShadowQuality.Disable;
        QualitySettings.shadowDistance = 0f;
        Application.targetFrameRate = 60;
        foreach (var light in FindObjectsOfType<Light>())
            light.shadows = LightShadows.None;
    }

    // Third-person camera: parent it to the player. PlayerController
    // already rotates the player (yaw) and sets the camera pitch, so
    // the existing look code works unchanged once the camera is a
    // child. Cheap, so it happens in Awake (menu backdrop included).
    void ParentCamera()
    {
        var cam = Camera.main;
        if (cam == null || player == null) return;
        cam.transform.SetParent(player.transform, false);
        cam.transform.localPosition = new Vector3(0f, 2.6f, -6.5f);
        cam.transform.localRotation = Quaternion.identity;
    }

    // Called by the menu Play button. Builds everything the match
    // needs, a slice per frame, reporting progress (0..1 + step name)
    // so the loading screen can show where it is. Every step is
    // wrapped: an exception in one step is recorded and setup
    // continues with the next, so the loading screen can never be
    // left up forever by a silent coroutine death. onDone always
    // runs and receives the list of step errors (empty = clean).
    public void BeginMatch(Difficulty difficulty,
        Action<float, string> onProgress, Action<List<string>> onDone)
    {
        if (matchSetupRunning) return;
        matchSetupRunning = true;
        StartCoroutine(BeginMatchRoutine(difficulty, onProgress, onDone));
    }

    IEnumerator BeginMatchRoutine(Difficulty difficulty,
        Action<float, string> onProgress, Action<List<string>> onDone)
    {
        var errors = new List<string>();
        float startTime = Time.realtimeSinceStartup;
        void Progress(float p, string step)
        {
            Debug.Log($"[Loading] {step} {Mathf.RoundToInt(p * 100f)}% " +
                      $"({Time.realtimeSinceStartup - startTime:0.0}s)");
            onProgress?.Invoke(p, step);
        }

        // Let the loading screen render for a frame before any work.
        Progress(0.02f, "start");
        yield return null;
        yield return null;

        // Map, spread across frames (0.02 -> 0.50).
        var map = GameObject.Find("Map");
        var builder = map != null ? map.GetComponent<MapBuilder>() : null;
        if (builder != null && !builder.Built)
            yield return RunStep(
                builder.BuildRoutine(p => Progress(0.02f + p * 0.48f, "map")),
                "map", errors);
        Progress(0.50f, "map");

        // Player character (0.50 -> 0.55).
        charactersBuilt = true;
        RunSync(RebuildPlayerModel, "player", errors);
        Progress(0.55f, "player");
        yield return null;

        // Bot characters, one per frame (0.55 -> 0.95). Idempotent:
        // a bot that already has a model (retry after an error) is
        // skipped instead of stacking a second model.
        List<CharacterData> roster = null;
        RunSync(() => roster = characterSelect != null
            ? characterSelect.BotRoster() : new List<CharacterData>(),
            "roster", errors);
        if (roster != null)
        {
            for (int i = 0; i < bots.Count && i < roster.Count; i++)
            {
                int index = i;
                RunSync(() =>
                {
                    if (HasModel(bots[index], "BotModel")) return;
                    var model = CharacterBuilder.Build(roster[index],
                        "BotModel_" + roster[index].characterName);
                    model.transform.SetParent(bots[index].transform, false);
                    model.transform.localPosition = Vector3.zero;
                    model.transform.localRotation = Quaternion.identity;
                }, "bot" + (index + 1), errors);
                Progress(0.55f + 0.40f * (i + 1) / Mathf.Max(1, bots.Count), "bots");
                yield return null;
            }
        }
        Progress(0.95f, "bots");

        // Bot personalities / weapons / difficulty (0.95 -> 1.0).
        RunSync(() => StartMatchSetup(difficulty), "setup", errors);
        Progress(1f, "done");

        matchSetupRunning = false;
        if (errors.Count > 0)
            Debug.LogError("[Loading] setup finished with errors: " +
                           string.Join("; ", errors));
        onDone?.Invoke(errors);
    }

    static bool HasModel(GameObject go, string prefix)
    {
        foreach (Transform child in go.transform)
            if (child.name.StartsWith(prefix)) return true;
        return false;
    }

    // Drives a nested coroutine manually so an exception inside it is
    // caught here instead of silently killing the whole loading flow
    // (yield return inside try/catch is not allowed in C#).
    static IEnumerator RunStep(IEnumerator step, string name, List<string> errors)
    {
        while (true)
        {
            object current;
            try
            {
                if (!step.MoveNext()) yield break;
                current = step.Current;
            }
            catch (Exception e)
            {
                errors.Add(name + ": " + e.Message);
                Debug.LogException(e);
                yield break;
            }
            yield return current;
        }
    }

    static void RunSync(Action step, string name, List<string> errors)
    {
        try { step(); }
        catch (Exception e)
        {
            errors.Add(name + ": " + e.Message);
            Debug.LogException(e);
        }
    }

    // Rebuilds the player model for the currently selected character.
    // Before the first match is set up there is no model yet (building
    // is deferred to Play), so menu character cycling just records the
    // selection and the model is built with it at Play.
    public void RebuildPlayerModel()
    {
        if (!charactersBuilt) return;
        if (player == null || characterSelect == null || characterSelect.Selected == null) return;
        foreach (Transform child in player.transform)
            if (child.name.StartsWith("PlayerModel"))
                Destroy(child.gameObject);
        var data = characterSelect.Selected;
        var model = CharacterBuilder.Build(data, "PlayerModel_" + data.characterName);
        model.transform.SetParent(player.transform, false);
        // Player transform sits 1 m up (CharacterController capsule spans
        // -1..1), so the model drops 1 m to put its feet on the ground.
        model.transform.localPosition = new Vector3(0f, -1f, 0f);
        model.transform.localRotation = Quaternion.identity;
    }

    // Gives each bot a personality, a matching weapon and the
    // difficulty. Bots spawn 1 m above the ground in the scene; with
    // steering movement (no NavMeshAgent) they are snapped to the
    // ground here.
    public void StartMatchSetup(Difficulty difficulty)
    {
        BotPersonality[] cycle = { BotPersonality.Rusher, BotPersonality.Sniper, BotPersonality.Looter, BotPersonality.Flanker };
        WeaponType[] weapons = { WeaponType.SMG, WeaponType.Sniper, WeaponType.AR, WeaponType.Shotgun };
        for (int i = 0; i < bots.Count; i++)
        {
            var pos = bots[i].transform.position;
            pos.y = 0f;
            bots[i].transform.position = pos;
            var ai = bots[i].GetComponent<BotAI>();
            if (ai == null) continue;
            ai.Init(cycle[i % cycle.Length], difficulty,
                player != null ? player.transform : null);
            var ws = bots[i].GetComponent<WeaponSystem>();
            if (ws != null) ws.Equip(weapons[i % weapons.Length]);
        }
    }
}
