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
    // needs, a slice per frame, then invokes onReady (MenuUI then
    // hides the loading screen, shows the HUD and starts the match).
    public void BeginMatch(Difficulty difficulty, Action onReady)
    {
        if (matchSetupRunning) return;
        matchSetupRunning = true;
        StartCoroutine(BeginMatchRoutine(difficulty, onReady));
    }

    IEnumerator BeginMatchRoutine(Difficulty difficulty, Action onReady)
    {
        // Let the loading screen render for a frame before any work.
        yield return null;
        yield return null;

        // Map, one section per frame.
        var map = GameObject.Find("Map");
        var builder = map != null ? map.GetComponent<MapBuilder>() : null;
        if (builder != null && !builder.Built)
            yield return builder.BuildRoutine();

        // Characters, one per frame.
        if (!charactersBuilt)
        {
            charactersBuilt = true;
            RebuildPlayerModel();
            yield return null;
            if (characterSelect != null)
            {
                var roster = characterSelect.BotRoster();
                for (int i = 0; i < bots.Count && i < roster.Count; i++)
                {
                    var model = CharacterBuilder.Build(roster[i], "BotModel_" + roster[i].characterName);
                    model.transform.SetParent(bots[i].transform, false);
                    model.transform.localPosition = Vector3.zero;
                    model.transform.localRotation = Quaternion.identity;
                    yield return null;
                }
            }
        }

        StartMatchSetup(difficulty);
        matchSetupRunning = false;
        onReady?.Invoke();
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
            ai.Init(cycle[i % cycle.Length], difficulty, player.transform);
            var ws = bots[i].GetComponent<WeaponSystem>();
            if (ws != null) ws.Equip(weapons[i % weapons.Length]);
        }
    }
}
