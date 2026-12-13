// N Zone — PlayTestRunner.cs
// Automated play test ONLY. Never instantiated in a shipped build —
// except in a standalone test player launched with the -playtest
// flag (see AutoAdd), where it self-adds after the scene loads and
// quits the player when done.
//
// The bar (Lyly: "make it 100% first, then send it"): menu first
// frame, character select, difficulty, EN/Khmer toggle, Play,
// loading 100% with zero step errors, match starts, 3D world objects
// present with renderers + non-null materials on the expected
// shader, camera clear/light/render settings explicit, player
// spawns grounded and stays grounded, bots spawn out of sniping
// range, player alive and able to move/shoot after 10+ seconds,
// camera above ground behind the player, 11 bots built and moving,
// zone active, HUD updating, pause works, victory reachable, zero
// errors. When a graphics device exists (Xvfb/llvmpipe), it also
// captures a screenshot so the rendered world can be pixel-checked
// outside the player — the -nographics run cannot see rendering.
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

public class PlayTestRunner : MonoBehaviour
{
    public static bool Done;
    public static bool Passed;
    public static string Report = "";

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
    bool hasGraphics;
    bool screenshotDone;

    void Start()
    {
        // Under Xvfb the window never gets focus and the desktop
        // reports 0 Hz: without these the player pauses / vsyncs
        // forever and no frame ever advances.
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        Application.logMessageReceived += OnLog;
        hasGraphics = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
        Debug.Log("PLAYTEST graphics device: " + SystemInfo.graphicsDeviceType);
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

    static Transform FindDeep(Transform root, string name)
    {
        if (root.name == name) return root;
        foreach (Transform c in root)
        {
            var found = FindDeep(c, name);
            if (found != null) return found;
        }
        return null;
    }

    // Render the main camera straight into a RenderTexture and read
    // it back. Screen capture under Xvfb/llvmpipe returned a stale
    // composite frame; this proves the 3D world itself draws
    // (sky clear + ground + map), independent of presentation/UI.
    void CaptureShot() => CaptureTo("/tmp/nzone-playtest.png");

    void CaptureTo(string path)
    {
        var cam = Camera.main;
        if (cam == null) return;
        var rt = new RenderTexture(960, 540, 24);
        var prevTarget = cam.targetTexture;
        var prevActive = RenderTexture.active;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        cam.targetTexture = prevTarget;
        RenderTexture.active = prevActive;
        Destroy(tex);
        Destroy(rt);
        screenshotDone = true;
        Debug.Log("PLAYTEST screenshot captured " + path);
    }

    void Update()
    {
        t += Time.deltaTime;
        phaseT += Time.deltaTime;

        if (phase == 0 && t > 0.5f)
        {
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

            // Rendering must be explicit, never serialized defaults
            // (v1.0.3: HUD fine, 3D world + sky pure black on device).
            Check(cam != null && cam.enabled &&
                  cam.clearFlags == CameraClearFlags.SolidColor &&
                  cam.backgroundColor.maxColorComponent > 0.3f,
                $"camera clear is solid sky colour ({(cam != null ? cam.backgroundColor.ToString() : "null")})");
            Check(cam != null && cam.rect == new Rect(0f, 0f, 1f, 1f),
                $"camera viewport rect is full-screen ({(cam != null ? cam.rect.ToString() : "null")}) — " +
                "hand-written scene YAML left it 0x0, rendering a black world");
            Check(!RenderSettings.fog, "fog off");
            var light = FindObjectOfType<Light>();
            Check(light != null && light.enabled && light.intensity > 0.5f &&
                  light.cullingMask == ~0,
                "directional light on, full culling mask");
            Check(Shader.globalMaximumLOD >= 100,
                $"no shader LOD culling (globalMaximumLOD {Shader.globalMaximumLOD})");

            var mat = NZoneMaterials.For(Color.red);
            Check(mat != null && mat.shader != null && mat.shader.name.Contains("NZone"),
                $"tiny diffuse shader material ({(mat != null && mat.shader != null ? mat.shader.name : "null")})");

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

                // Character select cycles to a different character.
                string first = menu.SelectedCharacterName;
                menu.CycleCharacter(1);
                Check(menu.SelectedCharacterName.Length > 0 &&
                      menu.SelectedCharacterName != first,
                    $"character select cycles ({first} -> {menu.SelectedCharacterName})");
                menu.CycleCharacter(-1);
                Check(menu.SelectedCharacterName == first,
                    "character select cycles back");

                // Difficulty select sticks.
                menu.SelectDifficulty(Difficulty.Easy);
                Check(menu.SelectedDifficulty == Difficulty.Easy, "difficulty Easy selectable");
                menu.SelectDifficulty(Difficulty.Normal);
                Check(menu.SelectedDifficulty == Difficulty.Normal, "difficulty Normal selectable");
            }

            if (menu != null) menu.PressPlay();
            phase = 1;
            phaseT = 0f;
        }
        else if (phase == 1)
        {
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
                float minBotDist = float.MaxValue;
                for (int i = 1; i <= 11; i++)
                {
                    var b = FindBot(i);
                    if (b != null && b.transform.childCount > 0) botModels++;
                    botStart[i - 1] = b != null ? b.transform.position : Vector3.zero;
                    if (b != null && player != null)
                        minBotDist = Mathf.Min(minBotDist,
                            Vector3.Distance(b.transform.position, player.transform.position));
                }
                Check(botModels == 11, $"all 11 bot character models built ({botModels}/11)");
                // No bot may spawn in sniping range of the player
                // (v1.0.3: dead at 0:02 from two spawn snipers).
                Check(minBotDist >= 60f,
                    $"nearest bot spawns out of range ({minBotDist:0} m)");
                var pHealth = player != null ? player.GetComponent<Health>() : null;
                Check(pHealth != null && pHealth.IsProtected,
                    "player has spawn protection at match start");
                Check(player != null && Mathf.Abs(player.transform.position.y - 1f) < 0.6f,
                    $"player spawns grounded (y {(player != null ? player.transform.position.y : -99f):0.00})");

                int playerColliders = player != null
                    ? player.GetComponentsInChildren<Collider>().Length : 0;
                Check(playerColliders > 0,
                    $"player model has colliders ({playerColliders})");
                var ground = GameObject.Find("Ground");
                Check(ground != null && ground.GetComponent<Collider>() != null,
                    "ground has a collider (player can stand)");
                var groundRenderer = ground != null ? ground.GetComponent<Renderer>() : null;
                Check(groundRenderer != null && groundRenderer.enabled &&
                      groundRenderer.sharedMaterial != null &&
                      groundRenderer.sharedMaterial.shader != null &&
                      groundRenderer.sharedMaterial.shader.name.Contains("NZone") &&
                      groundRenderer.sharedMaterial.color.maxColorComponent > 0.2f,
                    "ground renderer enabled, non-black material on NZone shader");
                var map = GameObject.Find("Map");
                Check(map != null && map.transform.childCount > 50,
                    $"map built after Play ({(map != null ? map.transform.childCount : 0)} objects)");
                int mapRenderers = 0, mapRenderersOk = 0;
                if (map != null)
                    foreach (var r in map.GetComponentsInChildren<Renderer>())
                    {
                        mapRenderers++;
                        // Merged-static originals are disabled on
                        // purpose (their geometry lives in the merged
                        // meshes); shader correctness is what matters.
                        if (r.sharedMaterial != null &&
                            r.sharedMaterial.shader != null &&
                            r.sharedMaterial.shader.name.Contains("NZone"))
                            mapRenderersOk++;
                    }
                Check(mapRenderers > 50 && mapRenderersOk == mapRenderers,
                    $"all map renderers on NZone shader ({mapRenderersOk}/{mapRenderers})");
                int enabledRenderers = 0, texturedRenderers = 0;
                if (map != null)
                    foreach (var r in map.GetComponentsInChildren<Renderer>())
                        if (r.enabled)
                        {
                            enabledRenderers++;
                            if (r.sharedMaterial != null &&
                                r.sharedMaterial.mainTexture != null)
                                texturedRenderers++;
                        }
                Check(enabledRenderers >= 15 && texturedRenderers >= 15,
                    $"merged textured scenery visible ({texturedRenderers} textured / {enabledRenderers} enabled renderers)");
                Check(groundRenderer != null && groundRenderer.sharedMaterial != null &&
                      groundRenderer.sharedMaterial.mainTexture != null,
                    "ground uses grass texture (not flat colour)");
                // Character realism: face texture, animator, gun, limbs.
                var headT = player != null ? FindDeep(player.transform, "Head") : null;
                var headR = headT != null ? headT.GetComponent<Renderer>() : null;
                Check(headR != null && headR.sharedMaterial != null &&
                      headR.sharedMaterial.mainTexture != null &&
                      headR.sharedMaterial.mainTexture.name.StartsWith("face_"),
                    $"player head has painted face texture ({(headR != null && headR.sharedMaterial != null && headR.sharedMaterial.mainTexture != null ? headR.sharedMaterial.mainTexture.name : "none")})");
                Check(player != null &&
                      player.GetComponentInChildren<CharacterAnimator>() != null,
                    "player has procedural limb animator");
                Check(player != null && FindDeep(player.transform, "Gun") != null &&
                      FindDeep(player.transform, "ArmL") != null &&
                      FindDeep(player.transform, "LegR") != null,
                    "player model has arms/legs/gun");
                var sky = GameObject.Find("SkyDome");
                Check(sky != null && sky.GetComponent<Renderer>() != null &&
                      sky.GetComponent<Renderer>().enabled,
                    "sky dome present and enabled");
                // v1.2.0 realism assets: detailed clothing/gear and
                // scenery/atmosphere textures must all ship.
                string[] realismTextures =
                {
                    "cloud", "foliageCard", "palmBark", "groundPatch",
                    "pathEdge", "shirtDetail", "pantsDetail", "vest",
                    "boot", "gunMetal", "gunPolymer", "distantHill",
                };
                int realismFound = 0;
                foreach (var texName in realismTextures)
                    if (NZoneMaterials.Tex(texName) != null) realismFound++;
                Check(realismFound == realismTextures.Length,
                    $"v1.2.0 realism textures present ({realismFound}/{realismTextures.Length})");
                int playerRenderers = player != null
                    ? player.GetComponentsInChildren<Renderer>().Length : 0;
                Check(playerRenderers >= 45,
                    $"detailed character model parts ({playerRenderers} renderers)");
                // Hero outfit identity: every selectable character
                // has distinct headgear + krama scarf + jacket, and
                // the new outfit textures ship.
                var rosterSel = FindObjectOfType<CharacterSelect>();
                if (rosterSel != null) rosterSel.EnsureInitialized();
                int heroesWithGear = 0, heroCount = 0;
                var jacketColours = new System.Collections.Generic.HashSet<string>();
                if (rosterSel != null)
                {
                    foreach (var heroData in rosterSel.characters)
                    {
                        heroCount++;
                        jacketColours.Add(heroData.jacketColor.ToString());
                        var probe = CharacterBuilder.Build(heroData,
                            "HeroProbe_" + heroData.characterName);
                        if (FindDeep(probe.transform, "Headgear") != null &&
                            FindDeep(probe.transform, "KramaScarf") != null &&
                            FindDeep(probe.transform, "Radio") != null)
                            heroesWithGear++;
                        Destroy(probe);
                    }
                }
                Check(heroCount == 6 && heroesWithGear == 6,
                    $"all 6 heroes have headgear + krama scarf + radio ({heroesWithGear}/{heroCount})");
                Check(jacketColours.Count == 6,
                    $"6 distinct hero jacket colours ({jacketColours.Count})");
                Check(NZoneMaterials.Tex("krama") != null &&
                      NZoneMaterials.Tex("camo") != null &&
                      NZoneMaterials.Tex("jacketDetail") != null,
                    "hero outfit textures present (krama/camo/jacket)");
                // Realistic-humans pass: separate eyeballs + lids,
                // eye texture, spring secondary-motion parts.
                var pAnim = player != null
                    ? player.GetComponentInChildren<CharacterAnimator>() : null;
                Check(player != null &&
                      FindDeep(player.transform, "EyeballL") != null &&
                      FindDeep(player.transform, "EyeballR") != null &&
                      FindDeep(player.transform, "UpperLidL") != null &&
                      NZoneMaterials.Tex("eye") != null,
                    "realistic eyes (eyeballs + lids + eye texture)");
                Check(pAnim != null && pAnim.eyeL != null &&
                      pAnim.lidL != null && pAnim.springParts != null &&
                      pAnim.springParts.Length >= 3,
                    "animator eyes/lids/spring parts wired");
                Check(enabledRenderers <= 220,
                    $"merged scenery draw calls bounded ({enabledRenderers} enabled renderers)");
                // Secret research tech: bot memory + AI Director.
                var director = AIDirector.Instance;
                Check(director != null,
                    "AI Director present");
                if (director != null)
                {
                    var struggling = director.EvaluateForTest(
                        0.2f, 0, 11, 120f, Difficulty.Normal);
                    var dominating = director.EvaluateForTest(
                        1f, 5, 4, 120f, Difficulty.Normal);
                    Check(struggling == DirectorState.EaseOff &&
                          dominating == DirectorState.PushHard,
                        $"AI Director eases off / pushes hard ({struggling}/{dominating})");
                    Check(director.AccuracyMultiplier > 0f &&
                          director.ReactionMultiplier > 0f &&
                          director.AggressionMultiplier > 0f,
                        "AI Director multipliers valid");
                }
                var memoryBot = FindBot(11)?.GetComponent<BotAI>();
                if (memoryBot != null && player != null)
                {
                    Vector3 sighting = player.transform.position + new Vector3(3f, 0f, 4f);
                    memoryBot.NoteSighting(sighting);
                    Check(memoryBot.HasMemory &&
                          Vector3.Distance(memoryBot.LastSeenPosition, sighting) < 0.1f,
                        "bot memory records last-seen position");
                    memoryBot.ClearMemory();
                    Check(!memoryBot.HasMemory,
                        "bot memory clears (forgets)");
                }
                else Check(false, "bot present for memory test");
                // Secret research tech: seeded Phnom variation.
                var planA = SeededVariation.GeneratePlan(12345);
                var planB = SeededVariation.GeneratePlan(12345);
                var planC = SeededVariation.GeneratePlan(54321);
                Check(SeededVariation.PlanSignature(planA) ==
                      SeededVariation.PlanSignature(planB),
                    "same seed reproduces same variation");
                Check(SeededVariation.PlanSignature(planA) !=
                      SeededVariation.PlanSignature(planC),
                    "different seed changes variation");
                Check(planA.Loot.Count >= 36 && planA.BotSpawns.Count == 11,
                    $"seeded loot/bot spawns planned ({planA.Loot.Count} loot, {planA.BotSpawns.Count} bots)");
                var poisWithWeapon = new System.Collections.Generic.HashSet<string>();
                foreach (var loot in planA.Loot)
                    if (loot.Kind == LootKind.Weapon) poisWithWeapon.Add(loot.Poi);
                Check(poisWithWeapon.Count >= 5,
                    $"at least one weapon per POI area ({poisWithWeapon.Count} POIs)");
                float minPlanBotDist = float.MaxValue;
                foreach (var spawn in planA.BotSpawns)
                    minPlanBotDist = Mathf.Min(minPlanBotDist,
                        Vector3.Distance(spawn, new Vector3(-80f, 0f, -60f)));
                Check(minPlanBotDist >= 65f,
                    $"seeded bot spawns fair ({minPlanBotDist:0} m from player spawn)");
                Check(planA.ZoneCentre.magnitude <= 65f,
                    $"seeded zone centre bounded ({planA.ZoneCentre})");
                Check(SeededVariation.CurrentPlan != null &&
                      SeededVariation.CurrentSeed != 0,
                    $"match seed active ({SeededVariation.CurrentSeed})");
                int lootObjects = FindObjectsOfType<LootItem>().Length;
                Check(lootObjects >= 30,
                    $"seeded loot spawned in world ({lootObjects})");
                var zoneMgr = FindObjectOfType<ZoneManager>();
                Check(zoneMgr != null && SeededVariation.CurrentPlan != null &&
                      Vector3.Distance(zoneMgr.Centre,
                          SeededVariation.CurrentPlan.ZoneCentre) < 0.5f,
                    "zone uses seeded centre");
                // Secret research tech: spatial audio + haptics (safe headless).
                NZoneAudio.EnsureStarted();
                int playedBefore = NZoneAudio.PlayedCount;
                if (player != null)
                {
                    NZoneAudio.PlayFootstep(player.transform.position, true);
                    NZoneAudio.PlayPickup(player.transform.position);
                    NZoneAudio.PlayGunshot(WeaponType.AR,
                        player.transform.position, true);
                }
                Check(NZoneAudio.IsStarted && NZoneAudio.ClipCount >= 10 &&
                      NZoneAudio.SourceCount >= 8 &&
                      NZoneAudio.PlayedCount > playedBefore,
                    $"spatial audio started ({NZoneAudio.ClipCount} clips, {NZoneAudio.SourceCount} sources, played {NZoneAudio.PlayedCount})");
                int hapticBefore = NZoneHaptics.CallCount;
                NZoneHaptics.Shoot(false);
                NZoneHaptics.Hit();
                NZoneHaptics.Pickup();
                Check(NZoneHaptics.CallCount >= hapticBefore + 3 &&
                      !string.IsNullOrEmpty(NZoneHaptics.LastPatternName),
                    $"haptics calls safe ({NZoneHaptics.LastPatternName})");
                // Research tech: adaptive performance + aim assist.
                var governor = PerformanceGovernor.Instance;
                Check(governor != null &&
                      Mathf.Approximately(governor.EvaluateForTest(60f), 1f) &&
                      governor.EvaluateForTest(30f) <= 0.82f &&
                      governor.EvaluateForTest(30f) >= 0.75f,
                    $"performance governor render scale ({(governor != null ? governor.EvaluateForTest(30f) : -1f):0.00} at 30 fps)");
                if (player != null)
                {
                    Vector3 origin = player.transform.position + Vector3.up * 1.5f;
                    Vector3 assisted = WeaponSystem.ApplyAimAssist(
                        origin, player.transform.forward, 80f, 7f);
                    Check(assisted.sqrMagnitude > 0.5f &&
                          Vector3.Angle(player.transform.forward, assisted) <= 7.5f,
                        "aim assist bounded to 7 degrees");
                }
                var cam = Camera.main;
                if (cam != null) camStart = cam.transform.position;
                Check(cam != null && cam.transform.position.y > 1.5f,
                    $"camera above ground ({(cam != null ? cam.transform.position.y : -99f):0.0} m)");
                phase = 2;
                phaseT = 0f;
            }
        }
        else if (phase == 2 && phaseT > 11f)
        {
            // 10+ seconds into the match: the player must still be
            // alive, grounded, and able to move and shoot.
            var state = GameManager.Instance != null ? GameManager.Instance.State : MatchState.Menu;
            Check(state == MatchState.Playing,
                $"match still Playing after 11 s (now: {state})");
            var player = GameObject.Find("Player");
            var pHealth = player != null ? player.GetComponent<Health>() : null;
            Check(pHealth != null && !pHealth.IsDead && pHealth.CurrentHealth > 0,
                $"player alive after 11 s (HP {(pHealth != null ? pHealth.CurrentHealth : -1)})");
            Check(player != null && Mathf.Abs(player.transform.position.y - 1f) < 0.6f,
                $"player still grounded, not falling (y {(player != null ? player.transform.position.y : -99f):0.00})");
            var cc = player != null ? player.GetComponent<CharacterController>() : null;
            Check(cc != null && cc.isGrounded, "CharacterController reports grounded");

            int moved = 0;
            for (int i = 1; i <= 11; i++)
            {
                var b = FindBot(i);
                if (b != null && Vector3.Distance(b.transform.position, botStart[i - 1]) > 0.5f) moved++;
            }
            Check(moved >= 3, $"bots moved from spawn ({moved}/11)");

            var zone = FindObjectOfType<ZoneManager>();
            Check(zone != null && zone.CurrentRadius > 0f && zone.TimeToNextPhase >= 0f,
                $"zone active (R {(zone != null ? zone.CurrentRadius : -1f):0}, next {(zone != null ? zone.TimeToNextPhase : -1f):0}s)");
            var hud = HUD.Instance;
            Check(hud != null && hud.hpText != null && pHealth != null &&
                  hud.hpText.text.Contains(pHealth.CurrentHealth.ToString()),
                $"HUD HP matches player HP ({(hud != null && hud.hpText != null ? hud.hpText.text : "?")})");

            // Shooting works: ammo decreases.
            var weapon = player != null ? player.GetComponent<WeaponSystem>() : null;
            var cam = Camera.main;
            if (weapon != null && cam != null)
            {
                int before = weapon.AmmoInMag;
                bool fired = weapon.TryFire(cam.transform.position, cam.transform.forward);
                Check(fired && weapon.AmmoInMag == before - 1,
                    $"shooting works, ammo {before} -> {weapon.AmmoInMag}");
                Check(pHealth != null && !pHealth.IsDead,
                    "player did not shoot themselves");
            }
            else Check(false, "player weapon/camera present for shooting test");

            // Movement works through the CharacterController.
            if (player != null && cc != null)
            {
                Vector3 beforePos = player.transform.position;
                cc.Move(player.transform.forward * 4f);
                float movedDist = Vector3.Distance(player.transform.position, beforePos);
                Check(movedDist > 1f, $"player can move ({movedDist:0.0} m)");
                Check(Mathf.Abs(player.transform.position.y - 1f) < 0.6f,
                    "player grounded after moving");
            }

            var menuNow = FindObjectOfType<MenuUI>();
            Check(menuNow != null && menuNow.HudVisible &&
                  !menuNow.LoadingCanvasVisible && !menuNow.MenuVisible,
                "in match: HUD visible, menu + loading canvases hidden");
            Debug.Log($"PLAYTEST counts MenuUI {FindObjectsOfType<MenuUI>().Length} " +
                      $"Canvas {FindObjectsOfType<Canvas>().Length} " +
                      $"Camera {FindObjectsOfType<Camera>().Length}");
            if (hasGraphics)
            {
                CaptureShot();
                // Character close-up: orbit camera to the front-side.
                var camT = Camera.main != null ? Camera.main.transform : null;
                if (camT != null && player != null)
                {
                    Vector3 savedPos = camT.localPosition;
                    Quaternion savedRot = camT.localRotation;
                    Quaternion savedPlayerRot = player.transform.rotation;
                    camT.localPosition = new Vector3(1.15f, 0.55f, 2.35f);
                    camT.LookAt(player.transform.position + Vector3.up * 0.4f);
                    CaptureTo("/tmp/nzone-character.png");
                    // Village view: face the village centre from spawn.
                    camT.localPosition = savedPos;
                    camT.localRotation = savedRot;
                    Vector3 toVillage = -player.transform.position; toVillage.y = 0f;
                    if (toVillage.sqrMagnitude > 1f)
                        player.transform.rotation =
                            Quaternion.LookRotation(toVillage.normalized);
                    CaptureTo("/tmp/nzone-village.png");
                    player.transform.rotation = savedPlayerRot;
                    // Extra v1.2.0 scenic views for visual inspection.
                    // Temporarily unparent the camera, then restore the
                    // exact follow transform before gameplay resumes.
                    Transform savedParent = camT.parent;
                    camT.SetParent(null, true);
                    void Scenic(string file, Vector3 pos, Vector3 look)
                    {
                        camT.position = pos;
                        camT.LookAt(look);
                        CaptureTo(file);
                    }
                    Scenic("/tmp/nzone-market.png",
                        new Vector3(0f, 4.5f, -88f), new Vector3(0f, 2f, -122f));
                    Scenic("/tmp/nzone-hill.png",
                        new Vector3(-18f, 6f, 52f), new Vector3(0f, 10f, 122f));
                    Scenic("/tmp/nzone-beach.png",
                        new Vector3(-92f, 16f, 42f), new Vector3(-168f, 1f, -14f));
                    Scenic("/tmp/nzone-rice.png",
                        new Vector3(82f, 6f, -18f), new Vector3(138f, 1f, 8f));
                    // Hero lineup: all six original N Zone characters
                    // side by side at the market for visual inspection.
                    var lineupSel = FindObjectOfType<CharacterSelect>();
                    if (lineupSel != null)
                    {
                        lineupSel.EnsureInitialized();
                        var lineup = new System.Collections.Generic.List<GameObject>();
                        for (int hi = 0; hi < lineupSel.characters.Count; hi++)
                        {
                            var hero = CharacterBuilder.Build(
                                lineupSel.characters[hi],
                                "Lineup_" + lineupSel.characters[hi].characterName);
                            hero.transform.position =
                                new Vector3(3.75f - hi * 1.5f, 0.02f, -110f);
                            hero.transform.rotation =
                                Quaternion.Euler(0f, (hi - 2.5f) * 4f, 0f);
                            // Pose the rifle carry (animator has not
                            // ticked yet for these fresh models).
                            void Pose(string part, Vector3 eul)
                            {
                                var t = FindDeep(hero.transform, part);
                                if (t != null) t.localRotation = Quaternion.Euler(eul);
                            }
                            Pose("Chest", new Vector3(5f, 16f, 0f));
                            Pose("HeadGroup", new Vector3(-3f, -12f, 0f));
                            Pose("ArmR", new Vector3(-29f, -22f, -14f));
                            Pose("ForeR", new Vector3(-66f, 0f, 6f));
                            Pose("ArmL", new Vector3(-50f, 4f, 10f));
                            Pose("ForeL", new Vector3(-38f, 0f, 3f));
                            lineup.Add(hero);
                        }
                        Scenic("/tmp/nzone-heroes.png",
                            new Vector3(0f, 1.55f, -105.4f),
                            new Vector3(0f, 0.95f, -110f));
                        foreach (var hero in lineup) Destroy(hero);
                    }
                    camT.SetParent(savedParent, false);
                    camT.localPosition = savedPos;
                    camT.localRotation = savedRot;
                }
            }
            phase = 3;
            phaseT = 0f;
        }
        else if (phase == 3 && phaseT > 1.5f)
        {
            var cam = Camera.main;
            Check(cam != null && Vector3.Distance(cam.transform.position, camStart) > 3f,
                "camera followed the player");
            if (hasGraphics)
                Check(screenshotDone && File.Exists("/tmp/nzone-playtest.png"),
                    "rendered screenshot captured for pixel check");

            // Pause works both ways.
            GameManager.Instance?.TogglePause(true);
            Check(GameManager.Instance != null &&
                  GameManager.Instance.State == MatchState.Paused &&
                  Time.timeScale == 0f, "pause works");
            GameManager.Instance?.TogglePause(false);
            Check(GameManager.Instance != null &&
                  GameManager.Instance.State == MatchState.Playing &&
                  Time.timeScale == 1f, "resume works");

            // Victory is reachable: eliminate all bots.
            for (int i = 1; i <= 11; i++)
            {
                var b = FindBot(i);
                var h = b != null ? b.GetComponent<Health>() : null;
                if (h != null && !h.IsDead) h.TakeDamage(9999, "PlayTest");
            }
            Check(GameManager.Instance != null &&
                  GameManager.Instance.State == MatchState.Victory,
                $"victory reachable (now: {(GameManager.Instance != null ? GameManager.Instance.State.ToString() : "?")})");
            var hud = HUD.Instance;
            Check(hud != null && hud.endPanel != null && hud.endPanel.activeSelf,
                "end panel shown on victory");

            Check(errors.Count == 0,
                $"no errors/exceptions logged ({errors.Count})" +
                (errors.Count > 0 ? " first: " + errors[0] : ""));
            Done = true;
            Passed = failures.Count == 0;
            Report = (Passed ? "PLAYTEST PASS" : "PLAYTEST FAIL") + " | " +
                (failures.Count == 0 ? "all checks passed" : string.Join("; ", failures));
            Debug.Log(Report);
            if (!Application.isEditor) Application.Quit();
        }
    }
}
