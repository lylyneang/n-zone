// N Zone — GameBootstrap.cs
// Runtime wiring for the Phnom scene. The scene file was written by hand
// and is missing several pieces the scripts expect:
//   - Player has no CharacterController / Health (PlayerController and
//     Health need them; Health is a second class in WeaponSystem.cs so it
//     can only be added at runtime, never from the scene file)
//   - Bots have no NavMeshAgent / Health (BotAI needs them)
//   - PlayerController.weapon is never assigned in the scene
//   - No character models are built (CharacterBuilder is only called from
//     CharacterSelect when a preview anchor exists — it is null)
//   - No NavMesh data exists for the procedurally built map
//   - The camera is fixed at (0,2,-8) and never follows the player
//   - No menu UI exists, so nothing ever calls GameManager.StartMatch()
//
// This bootstrap runs FIRST (executionOrder -100 in its .meta) so its
// Awake adds the missing components before PlayerController / BotAI
// Awake runs. The rest runs in a Start coroutine: one frame later every
// other Start has run (MapBuilder built the map, CharacterSelect made the
// roster), so we can bake the NavMesh, build the characters, attach the
// camera and build the menu UI.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class GameBootstrap : MonoBehaviour
{
    public static GameBootstrap Instance { get; private set; }

    GameObject player;
    PlayerController playerController;
    CharacterSelect characterSelect;
    readonly List<GameObject> bots = new List<GameObject>();
    bool charactersBuilt;

    void Awake()
    {
        Instance = this;
        player = GameObject.Find("Player");
        characterSelect = FindObjectOfType<CharacterSelect>();

        // Add the components the hand-written scene is missing, BEFORE
        // PlayerController / BotAI Awake runs (they GetComponent these).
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
            if (bot.GetComponent<NavMeshAgent>() == null)
                bot.AddComponent<NavMeshAgent>();
            if (bot.GetComponent<Health>() == null)
                bot.AddComponent<Health>();
        }
    }

    IEnumerator Start()
    {
        // Let every other Start run first (MapBuilder builds the map,
        // CharacterSelect creates the roster) — one frame is enough.
        yield return null;
        EnsureMapBuilt();
        BakeNavMesh();
        BuildCharacters();
        ParentCamera();
        var menu = gameObject.AddComponent<MenuUI>();
        menu.Build(this);
    }

    void EnsureMapBuilt()
    {
        var map = GameObject.Find("Map");
        if (map != null && map.transform.childCount == 0)
        {
            var builder = map.GetComponent<MapBuilder>();
            if (builder != null) builder.Build();
        }
    }

    // The map is built procedurally at runtime, so no editor-baked NavMesh
    // can cover it. Bake one at runtime over the central play area only
    // (300x300 m) so the bake stays fast on a phone. Uses the built-in
    // NavMeshBuilder (no extra package): NavMeshSurface lives in the AI
    // Navigation package, which this project does not use.
    void BakeNavMesh()
    {
        var map = GameObject.Find("Map");
        if (map == null) return;
        var sources = new List<NavMeshBuildSource>();
        NavMeshBuilder.CollectSources(map.transform, ~0,
            NavMeshCollectGeometry.RenderMeshes, 0,
            new List<NavMeshBuildMarkup>(), sources);
        var settings = NavMesh.GetSettingsByID(0);
        var data = NavMeshBuilder.BuildNavMeshData(settings, sources,
            new Bounds(Vector3.zero, new Vector3(300f, 60f, 300f)),
            Vector3.zero, Quaternion.identity);
        if (data != null) NavMesh.AddNavMeshData(data);
        // Snap bots onto the new NavMesh (they spawn 1 m above the ground).
        foreach (var bot in bots)
        {
            var agent = bot.GetComponent<NavMeshAgent>();
            if (agent == null) continue;
            var pos = bot.transform.position;
            pos.y = 0f;
            bot.transform.position = pos;
            agent.Warp(pos);
        }
    }

    void BuildCharacters()
    {
        if (charactersBuilt) return;
        charactersBuilt = true;
        RebuildPlayerModel();
        if (characterSelect == null) return;
        var roster = characterSelect.BotRoster();
        for (int i = 0; i < bots.Count && i < roster.Count; i++)
        {
            var model = CharacterBuilder.Build(roster[i], "BotModel_" + roster[i].characterName);
            model.transform.SetParent(bots[i].transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
        }
    }

    // Rebuilds the player model for the currently selected character
    // (used when the player cycles characters in the menu).
    public void RebuildPlayerModel()
    {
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

    // Third-person camera: parent it to the player. PlayerController
    // already rotates the player (yaw) and sets the camera pitch, so the
    // existing look code works unchanged once the camera is a child.
    void ParentCamera()
    {
        var cam = Camera.main;
        if (cam == null || player == null) return;
        cam.transform.SetParent(player.transform, false);
        cam.transform.localPosition = new Vector3(0f, 2.6f, -6.5f);
        cam.transform.localRotation = Quaternion.identity;
    }

    // Called by the menu Play button, after GameManager.StartMatch().
    // Gives each bot a personality, a matching weapon and the difficulty.
    public void StartMatchSetup(Difficulty difficulty)
    {
        BotPersonality[] cycle = { BotPersonality.Rusher, BotPersonality.Sniper, BotPersonality.Looter, BotPersonality.Flanker };
        WeaponType[] weapons = { WeaponType.SMG, WeaponType.Sniper, WeaponType.AR, WeaponType.Shotgun };
        for (int i = 0; i < bots.Count; i++)
        {
            var ai = bots[i].GetComponent<BotAI>();
            if (ai == null) continue;
            ai.Init(cycle[i % cycle.Length], difficulty, player.transform);
            var ws = bots[i].GetComponent<WeaponSystem>();
            if (ws != null) ws.Equip(weapons[i % weapons.Length]);
        }
    }
}
