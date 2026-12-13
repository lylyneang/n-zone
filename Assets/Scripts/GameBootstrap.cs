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
            // Explicit capsule: 2 m tall, centre at the transform, so
            // the player standing at y=1 has feet exactly on y=0.
            var cc = player.GetComponent<CharacterController>();
            cc.height = 2f;
            cc.radius = 0.45f;
            cc.center = Vector3.zero;
            cc.stepOffset = 0.3f;
            cc.skinWidth = 0.08f;
            cc.minMoveDistance = 0f;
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
    // quality level (no AA), real-time shadows fully off, 60 fps cap.
    //
    // v1.0.4 black-world hardening: on the Vivo Y21 the match HUD
    // rendered but the 3D world (map, characters, even sky) was pure
    // black. The scene file is hand-written YAML with no
    // RenderSettings block and truncated Camera/Light fields, so
    // nothing about rendering is left to serialized defaults any
    // more — camera clear, light, ambient, fog and LOD limits are
    // all set explicitly here at runtime.
    static void ApplyLowEndSettings()
    {
        QualitySettings.SetQualityLevel(0, true); // Very Low
        QualitySettings.shadows = ShadowQuality.Disable;
        QualitySettings.shadowDistance = 0f;
        QualitySettings.pixelLightCount = 1;
        // Make sure no shader LOD limit can ever cull the game's
        // LOD-100 shader (QualitySettings.maximumLODLevel is for
        // LODGroups; shader passes use Shader.globalMaximumLOD).
        Shader.globalMaximumLOD = 1000;
        Application.targetFrameRate = 60;

        // No fog, no skybox shader dependency, bright flat ambient.
        RenderSettings.fog = false;
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.6f, 0.62f, 0.65f);
        RenderSettings.ambientIntensity = 1f;

        foreach (var light in FindObjectsOfType<Light>())
        {
            light.enabled = true;
            light.shadows = LightShadows.None;
            light.cullingMask = ~0;
            if (light.type == LightType.Directional)
            {
                light.intensity = 1.2f;
                light.color = new Color(1f, 0.96f, 0.88f);
                light.renderMode = LightRenderMode.ForcePixel;
                light.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
            }
        }
    }

    // Third-person camera: parent it to the player. PlayerController
    // already rotates the player (yaw) and sets the camera pitch, so
    // the existing look code works unchanged once the camera is a
    // child. Cheap, so it happens in Awake (menu backdrop included).
    void ParentCamera()
    {
        var cam = Camera.main;
        if (cam == null || player == null) return;
        // Explicit camera setup (hand-written scene YAML — do not
        // trust serialized defaults): solid sky-blue clear so the
        // background can never be black even if every object failed
        // to draw, forward rendering, no HDR/MSAA on the weak GPU.
        Debug.Log($"[Camera] before fix: rect={cam.rect} aspect={cam.aspect:0.00} " +
                  $"physical={cam.usePhysicalProperties} sensor={cam.sensorSize} " +
                  $"focal={cam.focalLength} gateFit={cam.gateFit} " +
                  $"proj00={cam.projectionMatrix.m00:0.000} proj11={cam.projectionMatrix.m11:0.000} " +
                  $"clear={cam.clearFlags} enabled={cam.enabled}");
        cam.enabled = true;
        cam.rect = new Rect(0f, 0f, 1f, 1f);
        cam.usePhysicalProperties = false;
        cam.ResetProjectionMatrix();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.53f, 0.81f, 0.92f, 1f);
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 600f;
        cam.fieldOfView = 60f;
        cam.cullingMask = ~0;
        cam.renderingPath = RenderingPath.Forward;
        cam.allowHDR = false;
        cam.allowMSAA = false;
        cam.useOcclusionCulling = false;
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
    //
    // Spawn safety (v1.0.3 on device: player dead at 0:02 with the
    // HUD still showing 100/100): two sniper bots spawn ~36-42 m
    // from the player with clear line of sight, sniper damage is 90
    // and there was no spawn grace — two hits at t=0 and t=1.2 s
    // killed the player before they could move. Now: the player is
    // snapped grounded, every bot is pushed at least 65 m away, and
    // the player is invulnerable for the first 8 seconds.
    public void StartMatchSetup(Difficulty difficulty)
    {
        if (player != null)
        {
            var p = player.transform.position;
            p.y = 1f; // capsule feet on the y=0 ground plane
            player.transform.position = p;
            var health = player.GetComponent<Health>();
            if (health != null) health.ProtectFor(8f);
        }
        BotPersonality[] cycle = { BotPersonality.Rusher, BotPersonality.Sniper, BotPersonality.Looter, BotPersonality.Flanker };
        WeaponType[] weapons = { WeaponType.SMG, WeaponType.Sniper, WeaponType.AR, WeaponType.Shotgun };
        for (int i = 0; i < bots.Count; i++)
        {
            var pos = bots[i].transform.position;
            pos.y = 0f;
            if (player != null)
            {
                Vector3 flat = pos - player.transform.position;
                flat.y = 0f;
                if (flat.magnitude < 65f)
                {
                    Vector3 dir = flat.sqrMagnitude > 0.01f
                        ? flat.normalized : Vector3.forward;
                    pos = player.transform.position + dir * 75f;
                    pos.y = 0f;
                    pos.x = Mathf.Clamp(pos.x, -180f, 180f);
                    pos.z = Mathf.Clamp(pos.z, -180f, 180f);
                }
            }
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
