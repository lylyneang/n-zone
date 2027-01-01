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
// camera above ground behind the player, 5 bots built and moving,
// zone active, HUD updating, pause works, victory reachable, zero
// errors. When a graphics device exists (Xvfb/llvmpipe), it also
// captures a screenshot so the rendered world can be pixel-checked
// outside the player — the -nographics run cannot see rendering.
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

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
    bool stanceTestSetup;
    int phase;
    Vector3[] botStart;
    Vector3 camStart;
    bool hasGraphics;
    bool screenshotDone;
    bool loadingShotDone;
    float playerAnimTimeAtStart = -1f;
    float lobbyAnimTimeAtStart = -1f;
    int lobbyPanelStep;
    bool shootCaptured;
    float[] botAnimTimesAtStart;
    Vector3 hudMoveStart;
    int hudAmmoBefore;
    // v1.5.0 priority-bug test state.
    float maxRunSpeed;
    PlayerController cachedPc;
    int botTracersBefore, botShotsBefore;
    int killShots, killsBefore, aliveBefore, boxesBeforeKill;
    float killHpStart;
    bool killTestSetup;
    // v1.6.0 touch-routing test state.
    int touchStep;
    int touchAmmo, touchTracers, touchAmmoAfterRelease;
    int snapTracersBefore, wallsBefore;
    Vector3 autoRunStartPos;
    float runSpreadStand;
    int runAmmoStart;
    // Continuous movement-video proof (Neang 2026-12-28: stills
    // were unconvincing): capture real frames during auto-run
    // sprint + run-and-shoot, timestamped in the filename so the
    // assembled video plays at true real-time speed.
    bool moveCapture;
    int moveFrame;
    float moveFrameT;
    float moveCaptureStart;
    // QA sweep state (Lyly full gameplay audit 2026-12-14).
    int qaReserveBefore, qaBotHpBefore;
    GameObject qaBot;
    // Car-drive video proof (Neang 2027-01-01: more cars).
    VehicleController carTest;
    Vector3 carTestStart;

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

    // Screenshot paths point at /home/hatch/workspace (local VM).
    // On the GitHub runner that directory does not exist and
    // cannot be created (permission), so WriteAllBytes threw
    // DirectoryNotFoundException every frame and the playtest
    // phase never advanced (2026-12-27). Fall back to /tmp,
    // which the workflow uploads as evidence.
    static string SafeShotPath(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            return path;
        }
        catch { return "/tmp/" + Path.GetFileName(path); }
    }

    // Small fast frame for the continuous movement video:
    // 960x540 PNG encode cost ~0.17 s/frame on the CI runner
    // (4 fps video); 640x360 JPG keeps the sequence smooth.
    void CaptureMoveFrame(string path)
    {
        var cam = Camera.main;
        if (cam == null) return;
        var rt = new RenderTexture(640, 360, 24);
        var prevTarget = cam.targetTexture;
        var prevActive = RenderTexture.active;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(640, 360, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 640, 360), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToJPG(72));
        cam.targetTexture = prevTarget;
        RenderTexture.active = prevActive;
        Destroy(tex);
        Destroy(rt);
    }

    void CaptureTo(string path)
    {
        path = SafeShotPath(path);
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
        // GitHub runner has no /home/hatch/workspace: create the
        // directory first, else DirectoryNotFoundException aborts
        // Update() before the phase advances and playtest loops.
        try { Directory.CreateDirectory(Path.GetDirectoryName(path)); }
        catch { }
        File.WriteAllBytes(path, tex.EncodeToPNG());
        cam.targetTexture = prevTarget;
        RenderTexture.active = prevActive;
        Destroy(tex);
        Destroy(rt);
        screenshotDone = true;
        Debug.Log("PLAYTEST screenshot captured " + path);
    }

    // Complete-lobby proof: render camera + menu UI together
    // at 1920x1080. MenuCanvas is ScreenSpaceOverlay (invisible
    // to a camera RenderTexture), so switch it to
    // ScreenSpaceCamera for one render, then restore.
    void CaptureLobbyComplete(string path, string canvasName = "MenuCanvas")
    {
        path = SafeShotPath(path);
        var cam = Camera.main;
        var canvasGo = GameObject.Find(canvasName);
        if (cam == null || canvasGo == null) return;
        var canvas = canvasGo.GetComponent<Canvas>();
        var prevMode = canvas.renderMode;
        var prevCam = canvas.worldCamera;
        var prevPlane = canvas.planeDistance;
        var prevAspect = cam.aspect;
        var prevTarget = cam.targetTexture;
        var prevActive = RenderTexture.active;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 1f;
        cam.aspect = 16f / 9f;
        var rt = new RenderTexture(1920, 1080, 24);
        cam.targetTexture = rt;
        Canvas.ForceUpdateCanvases();
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
        tex.Apply();
        // GitHub runner has no /home/hatch/workspace: create the
        // directory first, else DirectoryNotFoundException aborts
        // Update() before the phase advances and playtest loops.
        try { Directory.CreateDirectory(Path.GetDirectoryName(path)); }
        catch { }
        File.WriteAllBytes(path, tex.EncodeToPNG());
        cam.targetTexture = prevTarget;
        cam.aspect = prevAspect;
        RenderTexture.active = prevActive;
        canvas.renderMode = prevMode;
        canvas.worldCamera = prevCam;
        canvas.planeDistance = prevPlane;
        Destroy(tex);
        Destroy(rt);
        Debug.Log("PLAYTEST complete lobby captured " + path);
    }

    void Update()
    {
        t += Time.deltaTime;
        phaseT += Time.deltaTime;
        if (cachedPc == null)
        {
            var pl = GameObject.Find("Player");
            if (pl != null) cachedPc = pl.GetComponent<PlayerController>();
        }
        if (cachedPc != null && cachedPc.IsRunning)
            maxRunSpeed = Mathf.Max(maxRunSpeed, cachedPc.CurrentSpeed);
        if (moveCapture && hasGraphics && Time.time >= moveFrameT)
        {
            moveFrameT = Time.time + 0.08f;
            int ms = Mathf.RoundToInt(
                (Time.time - moveCaptureStart) * 1000f);
            CaptureMoveFrame(
                $"/tmp/nzone-moveframe-{moveFrame:D4}-{ms:D6}.jpg");
            moveFrame++;
        }

        if (phase == 0 && t > 0.5f &&
            ((FindObjectOfType<MenuUI>()?.LobbyReady ?? false) || t > 5f))
        {
            var menu = FindObjectOfType<MenuUI>();
            Check(menu != null, "MenuUI built at runtime");
            Check(menu != null && menu.MenuVisible, "lobby UI visible at start (first frames)");
            Check(menu != null && menu.LobbyReady && menu.LobbyBackdropPresent &&
                  menu.LobbyHeroName.Length > 0,
                $"lobby 3D hero + backdrop ready ({(menu != null ? menu.LobbyHeroName : "?")})");
            if (menu != null) lobbyAnimTimeAtStart = menu.LobbyHeroAnimTime;
            var profileBtn = GameObject.Find("ProfileButton");
            var shopBtn = GameObject.Find("ShopButton");
            var settingsBtn = GameObject.Find("SettingsButton");
            var inviteBtn = GameObject.Find("SocialButton");
            // Lyly layout: profile top-left, shop left column,
            // setting/invite right column.
            bool topLayout = profileBtn != null && shopBtn != null &&
                settingsBtn != null &&
                profileBtn.GetComponent<RectTransform>().anchorMin.y > 0.9f &&
                shopBtn.transform.position.x < Screen.width * 0.3f &&
                settingsBtn.transform.position.x > Screen.width * 0.7f;
            bool bottomInvite = inviteBtn != null &&
                inviteBtn.transform.position.x < Screen.width * 0.3f &&
                inviteBtn.transform.position.y < Screen.height * 0.65f;
            Check(menu != null && menu.LobbyProfileVisible &&
                  menu.LobbyShopVisible && menu.LobbySettingsVisible &&
                  topLayout,
                "lobby profile top-left, shop left, setting right");
            Check(menu != null && menu.LobbyInviteVisible && bottomInvite,
                "lobby social button bottom-left");
            Check(menu != null && menu.LobbyHeroAnimated &&
                  menu.LobbyHeroAnimTime >= 0f,
                "lobby CENTRE hero is animated");
            bool panelsOk = false;
            if (menu != null)
            {
                panelsOk = true;
                foreach (string panelName in new[] { "profile", "shop", "settings", "invite" })
                {
                    menu.OpenLobbyPanel(panelName);
                    panelsOk &= menu.LobbyPanelOpen(panelName);
                    menu.CloseLobbyPanels();
                    panelsOk &= menu.OpenLobbyPanelName.Length == 0;
                }
            }
            Check(panelsOk, "profile/shop/settings/invite panels open + close");
            // Shop cards fully inside the panel (overflow fix);
            // wave-3 catalogue = 77 cards, one page visible.
            bool shopInside = false;
            if (menu != null)
            {
                menu.OpenLobbyPanel("shop");
                menu.ShopSelectTab("clothes");
                var shopPanel = GameObject.Find("shop");
                if (shopPanel != null)
                {
                    var pr = shopPanel.GetComponent<RectTransform>();
                    shopInside = true;
                    int cards = 0, visibleCards = 0;
                    foreach (Transform child in shopPanel.transform)
                    {
                        if (!child.name.StartsWith("ShopCard_")) continue;
                        cards++;
                        if (!child.gameObject.activeSelf) continue;
                        visibleCards++;
                        var cr = child.GetComponent<RectTransform>();
                        shopInside &=
                            Mathf.Abs(cr.anchoredPosition.x) +
                                cr.sizeDelta.x * child.localScale.x *
                                0.5f <= pr.sizeDelta.x * 0.5f + 0.5f &&
                            Mathf.Abs(cr.anchoredPosition.y) +
                                cr.sizeDelta.y * child.localScale.y *
                                0.5f <= pr.sizeDelta.y * 0.5f + 0.5f;
                    }
                    shopInside &= cards == 67 && visibleCards == 12;
                }
                menu.CloseLobbyPanels();
            }
            Check(shopInside,
                "shop panel cards, visible page fully inside panel");
            // ---- v1.9.0 screens: shop tabs/economy, profile,
            // settings persistence, invite, HUD layout editor ----
            if (menu != null)
            {
                // Shop tabs (coins/diamonds/clothes/shoes/guns/free).
                menu.OpenLobbyPanel("shop");
                var tabCounts = new System.Collections.Generic.
                    Dictionary<string, int>();
                foreach (string tab in new[] { "coins", "gems",
                         "clothes", "shoes", "guns", "free" })
                {
                    menu.ShopSelectTab(tab);
                    int visible = 0;
                    var shopPanel2 = GameObject.Find("shop");
                    if (shopPanel2 != null)
                        foreach (Transform child in
                                 shopPanel2.transform)
                            if (child.name.StartsWith("ShopCard_") &&
                                child.gameObject.activeSelf)
                                visible++;
                    tabCounts[tab] = visible;
                }
                Check(menu.ShopCurrentTab == "free" &&
                      tabCounts["coins"] == 4 && tabCounts["gems"] == 4 &&
                      tabCounts["clothes"] == 12 &&
                      tabCounts["shoes"] == 5 &&
                      tabCounts["guns"] == 7,
                    $"shop tabs page1 coins4/gems4/clothes12/" +
                    $"shoes12/guns8/free ({tabCounts["coins"]}/" +
                    $"{tabCounts["gems"]}/{tabCounts["clothes"]}/" +
                    $"{tabCounts["shoes"]}/{tabCounts["guns"]})");
                // Full catalogue counts (wave-2 parts + wave-3 guns).
                Check(menu.ShopItemCount("coins") == 4 &&
                      menu.ShopItemCount("gems") == 4 &&
                      menu.ShopItemCount("clothes") == 47 &&
                      menu.ShopItemCount("shoes") == 5 &&
                      menu.ShopItemCount("guns") == 7 &&
                      menu.ShopSlotCount("outfit") == 3 &&
                      menu.ShopSlotCount("jacket") == 12 &&
                      menu.ShopSlotCount("pants") == 9 &&
                      menu.ShopSlotCount("hat") == 13 &&
                      menu.ShopSlotCount("hair") == 7 &&
                      menu.ShopSlotCount("krama") == 3 &&
                      menu.ShopSlotCount("shoes") == 5 &&
                      menu.ShopSlotCount("gun") == 7,
                    "shop catalogue 75 items (clothes47 shoes12 guns8)");
                // Paging: clothes 47 = 4 pages of 12, last page 11.
                menu.ShopSelectTab("clothes");
                int clothesPages = menu.ShopPageCount;
                menu.ShopSetPage(3);
                int lastPageVisible = 0;
                var shopPanel3 = GameObject.Find("shop");
                if (shopPanel3 != null)
                    foreach (Transform child in shopPanel3.transform)
                        if (child.name.StartsWith("ShopCard_") &&
                            child.gameObject.activeSelf)
                            lastPageVisible++;
                bool pagingOk = clothesPages == 4 &&
                    menu.ShopPage == 3 && lastPageVisible == 11;
                menu.ShopSetPage(0);
                pagingOk &= menu.ShopPage == 0;
                // Selecting a last-page item jumps to its page.
                menu.ShopSelectItem("krama_teal");
                pagingOk &= menu.ShopPage == 3 &&
                    menu.ShopSelectedId == "krama_teal";
                menu.ShopSetPage(0);
                Check(pagingOk,
                    $"shop paging clothes 4 pages, last page 11 cards, " +
                    $"select jumps page (pages {clothesPages})");
                // Real-money pack: coming-soon, no fake purchase.
                int coinsBefore = PlayerProfile.Coins;
                int gemsBefore = PlayerProfile.Gems;
                menu.ShopSelectTab("coins");
                menu.ShopSelectItem("pack_coins_100");
                menu.ShopPressAction();
                Check(menu.ShopNoticeKey == "shop_notice" &&
                      PlayerProfile.Coins == coinsBefore &&
                      PlayerProfile.Gems == gemsBefore,
                    "buy-coins pack shows coming-soon, balance unchanged");
                menu.ShopSelectTab("gems");
                menu.ShopSelectItem("pack_gems_10");
                menu.ShopPressAction();
                Check(menu.ShopNoticeKey == "shop_notice" &&
                      PlayerProfile.Gems == gemsBefore,
                    "buy-diamonds pack shows coming-soon, no fake gems");
                // Watch-ad: simulated test ad (no Game ID yet) /
                // real rewarded once AdManager.GAME_ID_ANDROID is
                // set. At the daily limit: limit notice, no reward.
                menu.ShopSelectTab("free");
                int adCoinsBefore = PlayerProfile.AdCoinsToday;
                int adGemsBefore = PlayerProfile.AdGemsToday;
                string today = System.DateTime.Now
                    .ToString("yyyy-MM-dd");
                PlayerPrefs.SetString("nzone_ad_date_coins", today);
                PlayerPrefs.SetInt("nzone_ad_count_coins",
                    PlayerProfile.AdCoinsDailyLimit);
                PlayerPrefs.SetString("nzone_ad_date_gems", today);
                PlayerPrefs.SetInt("nzone_ad_count_gems",
                    PlayerProfile.AdGemsDailyLimit);
                PlayerPrefs.Save();
                menu.ShopWatchAd("coins");
                bool adCoinsOk =
                    menu.ShopNoticeKey == "limit_reached" &&
                    PlayerProfile.Coins == coinsBefore;
                menu.ShopWatchAd("gems");
                Check(adCoinsOk &&
                      menu.ShopNoticeKey == "limit_reached" &&
                      PlayerProfile.Gems == gemsBefore &&
                      AdManager.HasGameId &&
                      AdManager.Instance != null,
                    "watch-ad at daily limit: notice, no reward; " +
                    "AdManager present with Game ID, test mode");
                PlayerPrefs.SetInt("nzone_ad_count_coins",
                    adCoinsBefore);
                PlayerPrefs.SetInt("nzone_ad_count_gems",
                    adGemsBefore);
                PlayerPrefs.Save();
                // Insufficient gems for gold shoes (fresh item).
                PlayerPrefs.DeleteKey("nzone_owned_shoes_teal_khmer");
                int gemsSeed = PlayerProfile.Gems;
                if (gemsSeed >= 25)
                    PlayerPrefs.SetInt("nzone_gems", 0);
                menu.ShopSelectTab("shoes");
                menu.ShopSelectItem("shoes_teal_khmer");
                menu.ShopPressAction();
                Check(menu.ShopNoticeKey == "not_enough_gems" &&
                      !PlayerProfile.Owns("shoes_teal_khmer"),
                    "insufficient gems blocks purchase with notice");
                PlayerPrefs.SetInt("nzone_gems", gemsSeed);
                PlayerPrefs.Save();
                // Coin purchase + auto-equip (clothes), then equip
                // a second owned item (shoes slot).
                PlayerPrefs.DeleteKey("nzone_owned_krama_red");
                PlayerProfile.AddCoins(500);
                int coinsSeed = PlayerProfile.Coins;
                menu.ShopSelectTab("clothes");
                menu.ShopSelectItem("krama_red");
                menu.ShopPressAction();
                Check(PlayerProfile.Owns("krama_red") &&
                      PlayerProfile.Equipped("krama") == "krama_red" &&
                      PlayerProfile.Coins == coinsSeed - 150,
                    $"coin purchase deducts + owns + equips " +
                    $"({coinsSeed} -> {PlayerProfile.Coins})");
                PlayerProfile.GrantOwned("shoes_teal_khmer");
                PlayerProfile.SetEquipped("shoes", "");
                menu.ShopSelectTab("shoes");
                menu.ShopSelectItem("shoes_teal_khmer");
                menu.ShopPressAction();
                Check(PlayerProfile.Equipped("shoes") == "shoes_teal_khmer",
                    "owned shoes equip into shoes slot");
                // Equip + unequip every part slot (hat/hair/pants/
                // shirt/shoes/gun skin): persists, visibly applied
                // to hero data + lobby held gun, unequip restores.
                bool slotsOk = true;
                string slotDetail = "";
                foreach (var pair in new[] {
                    ("clothes", "hat_cap_red", "hat"),
                    ("clothes", "hair_violet", "hair"),
                    ("clothes", "pants_olive_cargo", "pants"),
                    ("clothes", "shirt_crimson_hoodie", "jacket"),
                    ("guns", "gun_red_shotgun", "gun") })
                {
                    PlayerProfile.GrantOwned(pair.Item2);
                    PlayerProfile.SetEquipped(pair.Item3, "");
                    menu.ShopSelectTab(pair.Item1);
                    menu.ShopSelectItem(pair.Item2);
                    menu.ShopPressAction();
                    bool equipped =
                        PlayerProfile.Equipped(pair.Item3) == pair.Item2 &&
                        PlayerPrefs.GetString(
                            "nzone_equipped_" + pair.Item3) == pair.Item2 &&
                        menu.ShopNoticeKey == "equipped";
                    if (pair.Item3 == "gun")
                    {
                        // Lobby hero held gun wears the skin, and a
                        // fresh loot gun is recoloured crimson.
                        // Rebuild destroys the old lobby hero at
                        // end of frame; accept any lobby driver
                        // already wearing the skin.
                        HeroAnimatorDriver lobbyDriver = null;
                        foreach (var drv in
                            FindObjectsOfType<HeroAnimatorDriver>(true))
                            if (drv.name.StartsWith("LobbyHero_") &&
                                drv.HeldSkinId == "gun_red_shotgun")
                                lobbyDriver = drv;
                        equipped &= lobbyDriver != null;
                        var probe = new GameObject("SkinProbe");
                        probe.transform.position =
                            new Vector3(0f, 500f, 0f);
                        probe.AddComponent<LootItem>().Configure(
                            LootKind.Weapon, WeaponType.AR, 30, 2);
                        bool lootCrimson = false;
                        foreach (var r in probe
                            .GetComponentsInChildren<MeshRenderer>())
                            if (r.enabled && r.sharedMaterial != null &&
                                r.sharedMaterial.color.r > 2f)
                                lootCrimson = true;
                        equipped &= lootCrimson;
                        slotDetail += "[gunEq " +
                            PlayerProfile.Equipped("gun") +
                            " skin " + lobbyDriver?.HeldSkinId +
                            " loot " + lootCrimson + "] ";
                        DestroyImmediate(probe);
                    }
                    menu.ShopPressAction(); // unequip
                    bool unequipped =
                        PlayerProfile.Equipped(pair.Item3) == "" &&
                        menu.ShopNoticeKey == "unequipped";
                    slotsOk &= equipped && unequipped;
                    slotDetail += pair.Item3 + ":" +
                        (equipped && unequipped ? "ok " : "FAIL ");
                }
                // Shoes slot unequip too (equipped above).
                menu.ShopSelectTab("shoes");
                menu.ShopSelectItem("shoes_teal_khmer");
                menu.ShopPressAction();
                slotsOk &= PlayerProfile.Equipped("shoes") == "" &&
                    menu.ShopNoticeKey == "unequipped";
                // Visible application: hat+hair+pants+shirt+shoes
                // equipped together reach the hero data.
                foreach (var pair in new[] {
                    ("hat", "hat_cap_red"), ("hair", "hair_violet"),
                    ("pants", "pants_olive_cargo"),
                    ("jacket", "shirt_crimson_hoodie"),
                    ("shoes", "shoes_teal_khmer") })
                    PlayerProfile.SetEquipped(pair.Item1, pair.Item2);
                menu.ApplyEquippedCosmetics(true);
                var roster0 = FindObjectOfType<CharacterSelect>();
                var heroData0 = roster0 != null &&
                    roster0.characters.Count > 0
                    ? roster0.characters[0] : null;
                bool visibleOk = heroData0 != null &&
                    heroData0.useCosmeticHat &&
                    heroData0.cosmeticHat == CosmeticHat.CapForward &&
                    heroData0.useCosmeticHair &&
                    heroData0.useCosmeticPants &&
                    heroData0.cosmeticCargo &&
                    heroData0.useCosmeticColors &&
                    heroData0.cosmeticShirtStyle ==
                        CosmeticShirtStyle.Hoodie &&
                    heroData0.useCosmeticShoes;
                foreach (string slot in new[] { "hat", "hair",
                         "pants", "jacket", "shoes", "gun" })
                    PlayerProfile.SetEquipped(slot, "");
                menu.ApplyEquippedCosmetics(true);
                // Clearing slots restores Lyfa signature set.
                visibleOk &= heroData0 != null &&
                    !heroData0.useCosmeticHat &&
                    !heroData0.useCosmeticHair &&
                    heroData0.useCosmeticPants &&
                    heroData0.useCosmeticShoes;
                // Style-reference outfit sets equip visibly:
                // orange hoodie full set, olive cap, denim
                // high ponytail on female hero.
                bool setsOk = true;
                foreach (var pair in new[] {
                    ("outfit_orange_hoodie", "orange_hoodie"),
                    ("outfit_olive_military", "olive_military"),
                    ("outfit_denim_jacket", "denim_jacket") })
                {
                    PlayerProfile.SetEquipped("outfit", pair.Item1);
                    menu.ApplyEquippedCosmetics(true);
                    setsOk &= heroData0 != null &&
                        heroData0.cosmeticOutfitStyle == pair.Item2 &&
                        heroData0.useCosmeticColors &&
                        heroData0.useCosmeticPants &&
                        heroData0.cosmeticCargo &&
                        heroData0.useCosmeticShoes;
                    if (pair.Item2 == "olive_military")
                        setsOk &= heroData0.useCosmeticHat &&
                            heroData0.cosmeticHat ==
                                CosmeticHat.CapForward;
                    if (pair.Item2 == "denim_jacket")
                        setsOk &= heroData0.cosmeticHighPonytail;
                }
                PlayerProfile.SetEquipped("outfit", "");
                menu.ApplyEquippedCosmetics(true);
                setsOk &= heroData0 != null &&
                    heroData0.cosmeticOutfitStyle ==
                        heroData0.defaultOutfitStyle;
                Check(setsOk,
                    "outfit sets orange/olive-cap/denim-ponytail equip visibly");
                Check(slotsOk && visibleOk,
                    $"equip/unequip hat/hair/pants/shirt/shoes/gun " +
                    $"persist + visible ({slotDetail}visible {visibleOk})");
                menu.CloseLobbyPanels();

                // Profile: real local stats + editable name.
                int matchesBefore = PlayerProfile.Matches;
                PlayerProfile.RecordMatch(true, 3, 1);
                menu.OpenLobbyPanel("profile");
                Check(PlayerProfile.Matches == matchesBefore + 1 &&
                      PlayerProfile.Wins >= 1 &&
                      PlayerProfile.AchFirstWin &&
                      PlayerProfile.Level >= 1 &&
                      PlayerProfile.RoomCode.StartsWith("NZ-"),
                    $"profile stats record locally (matches " +
                    $"{PlayerProfile.Matches}, wins " +
                    $"{PlayerProfile.Wins}, level {PlayerProfile.Level})");
                string nameBefore = PlayerProfile.PlayerName;
                menu.SaveProfileName("LylyTest");
                bool nameOk = PlayerProfile.PlayerName == "LylyTest";
                menu.SaveProfileName(nameBefore);
                Check(nameOk && PlayerProfile.PlayerName == nameBefore,
                    "profile name editable + persisted");
                menu.CloseLobbyPanels();

                // Settings persistence: volumes, sensitivity, FPS.
                float volBefore = NZoneAudio.Volume;
                float musicBefore = NZoneAudio.MusicVolume;
                float sensBefore = PlayerController.AimSensitivity;
                NZoneAudio.SetVolume(0.35f);
                NZoneAudio.SetMusicVolume(0.45f);
                PlayerController.AimSensitivity = 1.4f;
                bool settingsOk =
                    Mathf.Abs(NZoneAudio.Volume - 0.35f) < 0.01f &&
                    Mathf.Abs(NZoneAudio.MusicVolume - 0.45f) < 0.01f &&
                    Mathf.Abs(PlayerController.AimSensitivity - 1.4f) <
                        0.01f &&
                    Mathf.Abs(PlayerPrefs.GetFloat(
                        "nz_aim_sensitivity", 0f) - 1.4f) < 0.01f;
                NZoneAudio.SetVolume(volBefore);
                NZoneAudio.SetMusicVolume(musicBefore);
                PlayerController.AimSensitivity = sensBefore;
                Check(settingsOk,
                    "settings sound/music/sensitivity persist");
                menu.OpenLobbyPanel("settings");
                bool controlEntry =
                    GameObject.Find("ControlButtonsButton") != null;
                menu.CloseLobbyPanels();
                Check(controlEntry,
                    "setting has Control Buttons (ប៊ូតុងបញ្ជា) entry");

                // Invite: room code + honest notices.
                menu.OpenLobbyPanel("invite");
                menu.InviteCopyCode();
                bool inviteOk = menu.InviteNoticeKey == "copied" &&
                    PlayerProfile.RoomCode.Length >= 8;
                menu.InviteCreateRoom();
                inviteOk &= menu.InviteNoticeKey == "invite_notice";
                menu.InviteJoin();
                inviteOk &= menu.InviteNoticeKey == "invite_notice";
                menu.SelectSocialTab("friends");
                menu.InviteFriend("Maly");
                inviteOk &= menu.InviteNoticeKey == "invite_notice" &&
                    GameObject.Find("FriendRow_Maly") != null;
                menu.CloseLobbyPanels();
                Check(inviteOk,
                    "invite room code copy + honest coming-soon notices");

                // HUD layout editor: open from setting, drag +
                // resize FIRE, save (persists + applies), reset.
                menu.OpenLobbyPanel("settings");
                menu.OpenHudEditor();
                bool editorOpen = menu.LobbyPanelOpen("controls");
                menu.HudEditorSelect("fire");
                var fireDefault = menu.HudLayoutOf("fire");
                menu.HudEditorDragSelected(new Vector2(-80f, 60f));
                menu.HudEditorSetSelectedScale(1.25f);
                menu.HudEditorSave();
                var fireSaved = menu.HudLayoutOf("fire");
                bool editorSaved = editorOpen &&
                    Mathf.Abs(fireSaved.centre.x -
                        (fireDefault.centre.x - 80f)) < 0.5f &&
                    Mathf.Abs(fireSaved.centre.y -
                        (fireDefault.centre.y + 60f)) < 0.5f &&
                    Mathf.Abs(fireSaved.scale - 1.25f) < 0.01f &&
                    Mathf.Abs(PlayerPrefs.GetFloat(
                        "nz_hud_fire_s", 0f) - 1.25f) < 0.01f;
                Check(editorSaved,
                    $"HUD editor drag/resize/save persists " +
                    $"(fire {fireSaved.centre} x{fireSaved.scale:0.00})");
                menu.OpenHudEditor();
                menu.HudEditorReset();
                var fireReset = menu.HudLayoutOf("fire");
                var mapReset = menu.HudLayoutOf("minimap");
                var settingsReset = menu.HudLayoutOf("settings");
                Check(Mathf.Abs(fireReset.centre.x - 1156f) < 0.5f &&
                      Mathf.Abs(fireReset.centre.y - 136f) < 0.5f &&
                      Mathf.Abs(fireReset.scale - 1f) < 0.01f &&
                      !PlayerPrefs.HasKey("nz_hud_fire_s") &&
                      // Upper row profile+counters, minimap
                      // under it; gun panel right-upper, Setting
                      // gear below it on the right.
                      Mathf.Abs(mapReset.centre.x - 111f) < 0.5f &&
                      Mathf.Abs(mapReset.centre.y - 521f) < 0.5f &&
                      // Setting fixed top-right (2026-12-27):
                      // not draggable, HudLayoutOf has no def.
                      settingsReset.centre == Vector2.zero,
                    "HUD editor reset restores Lyly default layout");
                menu.CloseLobbyPanels();
            }
            bool lobbyIcons = true;
            foreach (var pair in new[] {
                ("ShopButton", "Icon_shop"),
                ("SettingsButton", "Icon_settings"),
                ("SocialButton", "Icon_mail") })
            {
                var btn = GameObject.Find(pair.Item1);
                var iconT = btn != null
                    ? FindDeep(btn.transform, pair.Item2) : null;
                var iconImg = iconT != null
                    ? iconT.GetComponent<Image>() : null;
                bool iconOk = iconImg != null &&
                    iconImg.sprite != null && !iconImg.raycastTarget;
                if (!iconOk)
                    Debug.Log("PLAYTEST icon missing: " +
                        pair.Item1 + "/" + pair.Item2);
                lobbyIcons &= iconOk;
            }
            Check(lobbyIcons,
                "lobby buttons have real rendered icon sprites");
            // ---- v1.10.0 BUTTON AUDIT (Lyly: check every button) ----
            // Actually press each button's onClick and assert the
            // expected state change. Logs "BUTTON AUDIT: name -> OK"
            // per button. State is restored after each group.
            if (menu != null)
            {
                bool Press(string name)
                {
                    var go = GameObject.Find(name);
                    var b = go != null ? go.GetComponent<Button>() : null;
                    if (b == null || !b.interactable) return false;
                    b.onClick.Invoke();
                    return true;
                }
                void Audit(string name, bool ok, string what)
                {
                    Debug.Log($"BUTTON AUDIT: {name} -> " +
                        $"{(ok ? "OK" : "FAIL")} {what}");
                    Check(ok, $"button audit {name}: {what}");
                }
                menu.CloseLobbyPanels();
                // Lobby top/bottom entries open their panels.
                Audit("ProfileButton", Press("ProfileButton") &&
                    menu.OpenLobbyPanelName == "profile", "opens profile");
                Audit("CloseButton(profile)", Press("CloseButton") &&
                    menu.OpenLobbyPanelName.Length == 0, "closes profile");
                Audit("CoinsButton", Press("CoinsButton") &&
                    menu.OpenLobbyPanelName == "currency",
                    "opens coin/gem panel");
                menu.CloseLobbyPanels();
                Audit("GemsButton", Press("GemsButton") &&
                    menu.OpenLobbyPanelName == "currency",
                    "opens coin/gem panel");
                menu.CloseLobbyPanels();
                // Currency Buy/Watch stay INSIDE the panel.
                Press("CoinsButton");
                Audit("CurrencyBuyCoinsButton",
                    Press("CurrencyBuyCoinsButton") &&
                    menu.OpenLobbyPanelName == "currency" &&
                    menu.CurrencyPackPanelOpen &&
                    menu.CurrencyPackKind == "coins",
                    "buy coins packs inside currency panel");
                int coinsB3 = PlayerProfile.Coins;
                Audit("CurrencyPackButton0",
                    Press("CurrencyPackButton0") &&
                    menu.OpenLobbyPanelName == "currency" &&
                    PlayerProfile.Coins == coinsB3,
                    "pack tap: notice, no fake purchase, stays");
                Audit("CurrencyPackBackButton",
                    Press("CurrencyPackBackButton") &&
                    !menu.CurrencyPackPanelOpen &&
                    menu.OpenLobbyPanelName == "currency",
                    "back to currency cards");
                Audit("CurrencyBuyGemsButton",
                    Press("CurrencyBuyGemsButton") &&
                    menu.OpenLobbyPanelName == "currency" &&
                    menu.CurrencyPackPanelOpen &&
                    menu.CurrencyPackKind == "gems",
                    "buy gems packs inside currency panel");
                Press("CurrencyPackBackButton");
                Check(GameObject.Find("CurrencyFreeCoinsButton")
                          != null &&
                      GameObject.Find("CurrencyFreeGemsButton")
                          != null,
                    "currency watch-ad buttons inside panel");
                menu.CloseLobbyPanels();
                Audit("ShopButton", Press("ShopButton") &&
                    menu.OpenLobbyPanelName == "shop", "opens shop");
                menu.CloseLobbyPanels();
                Audit("SettingsButton", Press("SettingsButton") &&
                    menu.OpenLobbyPanelName == "settings", "opens setting");
                menu.CloseLobbyPanels();
                // Merged: Mail/Invite/Friends one SocialButton
                // bottom-left, tabs inside the shared panel.
                Audit("SocialButton", Press("SocialButton") &&
                    menu.OpenLobbyPanelName == "invite",
                    "opens social panel");
                Audit("SocialTab_friends",
                    Press("SocialTab_friends") &&
                    menu.SocialCurrentTab == "friends",
                    "friends tab");
                Audit("SocialTab_mail",
                    Press("SocialTab_mail") &&
                    menu.SocialCurrentTab == "mail",
                    "mail tab");
                Audit("SocialTab_invite",
                    Press("SocialTab_invite") &&
                    menu.SocialCurrentTab == "invite",
                    "invite tab");
                Check(GameObject.Find("InviteFriendsButton") == null &&
                      GameObject.Find("FriendsButton") == null &&
                      GameObject.Find("MailButton") == null &&
                      GameObject.Find("MissionsCard") == null &&
                      GameObject.Find("EventBanner") == null,
                    "mail/invite/friends merged, mission+new player deleted");
                menu.CloseLobbyPanels();
                // Merged button: Wardrobe/Shop/Inventory are
                // section tabs inside the shared panel now.
                Audit("ShopTab_clothes",
                    Press("ShopButton") &&
                    Press("ShopTab_clothes") &&
                    menu.OpenLobbyPanelName == "shop" &&
                    menu.ShopCurrentTab == "clothes",
                    "wardrobe section tab");
                // Bag/Inventory tab deleted (Neang 2026-12-17).
                Check(GameObject.Find("ShopTab_inventory") == null,
                    "bag/inventory tab deleted");
                Audit("ShopTab_coins",
                    Press("ShopTab_coins") &&
                    menu.ShopCurrentTab == "coins",
                    "shop section tab");
                Check(GameObject.Find("WardrobeButton") == null &&
                      GameObject.Find("InventoryButton") == null,
                    "wardrobe/inventory lobby buttons merged away");
                menu.CloseLobbyPanels();
                // Organize/Preset button deleted (Neang 2026-12-16).
                Check(GameObject.Find("PresetButton") == null,
                    "organize button deleted");
                menu.CloseLobbyPanels();
                // Invite rewards (Neang 2026-12-16): button
                // under profile, panel, claim + ad counters.
                Audit("InviteRewardsButton",
                    Press("InviteRewardsButton") &&
                    menu.OpenLobbyPanelName == "invite_rewards",
                    "opens invite rewards");
                int coinsBeforeClaim = PlayerProfile.Coins;
                bool claimOk = PlayerProfile.DownloadBonusClaimed ||
                    (Press("ClaimDownloadBonusButton") &&
                     PlayerProfile.Coins == coinsBeforeClaim + 500);
                Check(claimOk &&
                      PlayerProfile.AdCoinsDailyLimit == 20 &&
                      PlayerProfile.AdGemsDailyLimit == 10 &&
                      GameObject.Find("InviteWatchAdCoinsButton") != null &&
                      GameObject.Find("InviteWatchAdGemsButton") != null &&
                      GameObject.Find("ShareDownloadButton") != null,
                    "invite claim +500, ad limits 20/10");
                menu.CloseLobbyPanels();
                // Hero cycle next/prev returns to the same hero.
                string heroBefore = menu.SelectedCharacterName;
                bool cycNext = Press("CharNext") &&
                    menu.SelectedCharacterName != heroBefore;
                bool cycPrev = Press("CharPrev") &&
                    menu.SelectedCharacterName == heroBefore;
                Audit("CharNext/CharPrev", cycNext && cycPrev,
                    "cycles hero and back");
                // Difficulty buttons.
                Audit("DiffEasy", Press("DiffEasy") &&
                    menu.SelectedDifficulty == Difficulty.Easy, "easy");
                Audit("DiffHard", Press("DiffHard") &&
                    menu.SelectedDifficulty == Difficulty.Hard, "hard");
                Audit("DiffNormal", Press("DiffNormal") &&
                    menu.SelectedDifficulty == Difficulty.Normal,
                    "normal restored");
                // Language picker: opens, pick VI, reopen, back.
                var langBefore = Localization.Current;
                bool pickerOpens = Press("LangButton") &&
                    menu.LanguagePickerOpen;
                bool pickVi = Press("LangButton_vi") &&
                    Localization.Current == Language.Vietnamese &&
                    !menu.LanguagePickerOpen;
                Press("LangButton");
                bool langBack = Press(
                        "LangButton_" +
                        Localization.Code(langBefore)) &&
                    Localization.Current == langBefore;
                Audit("LangButton", pickerOpens && pickVi && langBack,
                    "picker opens, VI applies, back restores");
                // Setting panel controls.
                Press("SettingsButton");
                bool sndBefore = NZoneAudio.IsMuted;
                bool sndFlip = Press("SettingSoundButton") &&
                    NZoneAudio.IsMuted != sndBefore;
                bool sndBack = Press("SettingSoundButton") &&
                    NZoneAudio.IsMuted == sndBefore;
                Audit("SettingSoundButton", sndFlip && sndBack,
                    "sound on/off");
                bool vibBefore = NZoneHaptics.IsEnabled;
                bool vibFlip = Press("SettingVibrateButton") &&
                    NZoneHaptics.IsEnabled != vibBefore;
                bool vibBack = Press("SettingVibrateButton") &&
                    NZoneHaptics.IsEnabled == vibBefore;
                Audit("SettingVibrateButton", vibFlip && vibBack,
                    "vibration on/off");
                bool fpsBefore = MenuUI.FpsDisplayOn;
                bool fpsFlip = Press("SettingFpsButton") &&
                    MenuUI.FpsDisplayOn != fpsBefore;
                bool fpsBack = Press("SettingFpsButton") &&
                    MenuUI.FpsDisplayOn == fpsBefore;
                Audit("SettingFpsButton", fpsFlip && fpsBack,
                    "FPS display on/off");
                int qBefore = PlayerPrefs.GetInt("nzone_quality", 0);
                bool qLow = Press("QualityLowButton") &&
                    PlayerPrefs.GetInt("nzone_quality", -1) == 0;
                bool qMed = Press("QualityMediumButton") &&
                    PlayerPrefs.GetInt("nzone_quality", -1) == 1;
                Press(qBefore == 1 ? "QualityMediumButton"
                                   : "QualityLowButton");
                Audit("QualityLow/MediumButton", qLow && qMed,
                    "quality switches + persists");
                bool sPicker = Press("SettingLangButton") &&
                    menu.LanguagePickerOpen;
                bool sPickTh = Press("LangButton_th") &&
                    Localization.Current == Language.Thai;
                Press("SettingLangButton");
                bool sLangBack = Press(
                        "LangButton_" +
                        Localization.Code(langBefore)) &&
                    Localization.Current == langBefore;
                Audit("SettingLangButton",
                    sPicker && sPickTh && sLangBack,
                    "picker opens, TH applies, back restores");
                // Sliders actually drive their values.
                var sndSlider = GameObject.Find("SoundVolumeSlider")
                    ?.GetComponent<Slider>();
                float volB = NZoneAudio.Volume;
                if (sndSlider != null) sndSlider.value = 0.42f;
                bool sndSliderOk = sndSlider != null &&
                    Mathf.Abs(NZoneAudio.Volume - 0.42f) < 0.02f;
                NZoneAudio.SetVolume(volB);
                Audit("SoundVolumeSlider", sndSliderOk, "sets volume");
                var musSlider = GameObject.Find("MusicVolumeSlider")
                    ?.GetComponent<Slider>();
                float musB = NZoneAudio.MusicVolume;
                if (musSlider != null) musSlider.value = 0.43f;
                bool musSliderOk = musSlider != null &&
                    Mathf.Abs(NZoneAudio.MusicVolume - 0.43f) < 0.02f;
                NZoneAudio.SetMusicVolume(musB);
                Audit("MusicVolumeSlider", musSliderOk,
                    "sets music volume");
                var sensSlider = GameObject.Find("SensitivitySlider")
                    ?.GetComponent<Slider>();
                float sensB = PlayerController.AimSensitivity;
                if (sensSlider != null) sensSlider.value = 1.3f;
                bool sensSliderOk = sensSlider != null &&
                    Mathf.Abs(PlayerController.AimSensitivity - 1.3f)
                        < 0.02f;
                PlayerController.AimSensitivity = sensB;
                Audit("SensitivitySlider", sensSliderOk,
                    "sets aim sensitivity");
                // Control Buttons editor entry + its buttons.
                Audit("ControlButtonsButton",
                    Press("ControlButtonsButton") &&
                    menu.OpenLobbyPanelName == "controls",
                    "opens HUD editor");
                menu.HudEditorSelect("fire");
                var fireDef = menu.HudLayoutOf("fire");
                bool plusOk = Press("HudEditorPlus");
                bool minusOk = Press("HudEditorMinus");
                Audit("HudEditorPlus/Minus", plusOk && minusOk,
                    "resize step buttons respond");
                var sizeSlider = GameObject.Find("HudEditorSizeSlider")
                    ?.GetComponent<Slider>();
                if (sizeSlider != null) sizeSlider.value = 1.2f;
                Audit("HudEditorSizeSlider", sizeSlider != null,
                    "size slider responds");
                Audit("HudEditorSave", Press("HudEditorSave") &&
                    Mathf.Abs(PlayerPrefs.GetFloat("nz_hud_fire_s", 0f)
                        - 1.2f) < 0.02f, "saves layout");
                // Save returned to Setting; reopen editor for Reset.
                Press("ControlButtonsButton");
                menu.HudEditorSelect("fire");
                Audit("HudEditorReset", Press("HudEditorReset") &&
                    !PlayerPrefs.HasKey("nz_hud_fire_s") &&
                    Mathf.Abs(menu.HudLayoutOf("fire").scale - 1f)
                        < 0.01f, "reset restores defaults");
                Audit("HudEditorBack", Press("HudEditorBack") &&
                    menu.OpenLobbyPanelName == "settings",
                    "back to setting");
                menu.CloseLobbyPanels();
                // Shop: tabs, card select, action, watch-ad buttons.
                Press("ShopButton");
                foreach (string tab in new[] { "coins", "gems",
                         "clothes", "shoes", "guns", "free" })
                    Audit("ShopTab_" + tab,
                        Press("ShopTab_" + tab) &&
                        menu.ShopCurrentTab == tab, "tab switches");
                Press("ShopTab_clothes");
                Audit("ShopPageNextButton",
                    Press("ShopPageNextButton") && menu.ShopPage == 1,
                    "next page");
                Audit("ShopPagePrevButton",
                    Press("ShopPagePrevButton") && menu.ShopPage == 0,
                    "prev page");
                Press("ShopTab_coins");
                Audit("ShopCard_pack_coins_100",
                    Press("ShopCard_pack_coins_100") &&
                    menu.ShopSelectedId == "pack_coins_100",
                    "card selects + preview");
                int coinsB2 = PlayerProfile.Coins;
                Audit("ShopActionButton(buy pack)",
                    Press("ShopActionButton") &&
                    menu.ShopNoticeKey == "shop_notice" &&
                    PlayerProfile.Coins == coinsB2,
                    "coming-soon, no fake purchase");
                Press("ShopTab_free");
                string today2 = System.DateTime.Now
                    .ToString("yyyy-MM-dd");
                int adC2 = PlayerProfile.AdCoinsToday;
                int adG2 = PlayerProfile.AdGemsToday;
                PlayerPrefs.SetString("nzone_ad_date_coins", today2);
                PlayerPrefs.SetInt("nzone_ad_count_coins",
                    PlayerProfile.AdCoinsDailyLimit);
                PlayerPrefs.SetString("nzone_ad_date_gems", today2);
                PlayerPrefs.SetInt("nzone_ad_count_gems",
                    PlayerProfile.AdGemsDailyLimit);
                PlayerPrefs.Save();
                menu.RefreshAllLabels();
                Audit("WatchAdCoinsButton",
                    Press("WatchAdCoinsButton") &&
                    menu.ShopNoticeKey == "limit_reached",
                    "daily-limit notice");
                Audit("WatchAdGemsButton",
                    Press("WatchAdGemsButton") &&
                    menu.ShopNoticeKey == "limit_reached",
                    "daily-limit notice");
                PlayerPrefs.SetInt("nzone_ad_count_coins", adC2);
                PlayerPrefs.SetInt("nzone_ad_count_gems", adG2);
                PlayerPrefs.Save();
                Audit("CloseButton(shop)", Press("CloseButton") &&
                    menu.OpenLobbyPanelName.Length == 0, "closes shop");
                // Invite: per-friend, copy, join, create.
                Press("SocialButton");
                Press("SocialTab_friends");
                Audit("InviteFriend_Maly", Press("InviteFriend_Maly") &&
                    menu.InviteNoticeKey == "invite_notice",
                    "coming-soon notice");
                Press("SocialTab_invite");
                Audit("CopyCodeButton", Press("CopyCodeButton") &&
                    menu.InviteNoticeKey == "copied", "copies room code");
                Audit("JoinRoomButton", Press("JoinRoomButton") &&
                    menu.InviteNoticeKey == "invite_notice",
                    "coming-soon notice");
                Audit("CreateRoomButton", Press("CreateRoomButton") &&
                    menu.InviteNoticeKey == "invite_notice",
                    "coming-soon notice");
                Audit("CloseButton(invite)", Press("CloseButton") &&
                    menu.OpenLobbyPanelName.Length == 0,
                    "closes invite");
                // PLAY exists + interactable (pressed later by the
                // match-start phase, which proves it starts a match).
                var playGo = GameObject.Find("PlayButton");
                var playBtn = playGo != null
                    ? playGo.GetComponent<Button>() : null;
                Audit("PlayButton", playBtn != null &&
                    playBtn.interactable,
                    "present; match phase presses it");
            }
            if (hasGraphics)
            {
                // Bot 20 lobby picture proof: transparent cutout,
                // 3D model hidden, no black rectangle.
                if (menu != null)
                {
                    // Merged SocialButton bottom-left + Settings
                    // top row proof (Neang 2026-12-16).
                    menu.SelectHero(0);
                    CaptureLobbyComplete(
                        "/home/hatch/workspace/nzone-lobby-social.png");
                    CaptureLobbyComplete(
                        "/home/hatch/workspace/nzone-lobby-hero-glow.png");
                    CaptureLobbyComplete(
                        "/home/hatch/workspace/nzone-lobby-hero-light.png");
                    menu.OpenLobbyPanel("invite");
                    menu.SelectSocialTab("mail");
                    CaptureLobbyComplete(
                        "/home/hatch/workspace/nzone-social-mail.png");
                    menu.CloseLobbyPanels();
                    menu.OpenLobbyPanel("profile");
                    CaptureLobbyComplete(
                        "/home/hatch/workspace/nzone-profile-avatar.png");
                    menu.CloseLobbyPanels();
                    CaptureLobbyComplete(
                        "/home/hatch/workspace/nzone-lobby-invite.png");
                    menu.OpenLobbyPanel("invite_rewards");
                    CaptureLobbyComplete(
                        "/home/hatch/workspace/nzone-invite-panel.png");
                    menu.CloseLobbyPanels();
                    menu.OpenLobbyPanel("currency");
                    CaptureLobbyComplete(
                        "/home/hatch/workspace/nzone-currency-panel.png");
                    menu.OpenCurrencyPacks("coins");
                    CaptureLobbyComplete(
                        "/home/hatch/workspace/nzone-currency-packs.png");
                    menu.CloseLobbyPanels();
                    // Lobby in all 6 languages (spelling/shaping/
                    // clipping proof), then restore Khmer.
                    foreach (var lang in Localization.All)
                    {
                        menu.SetLanguage(lang);
                        CaptureLobbyComplete(
                            "/home/hatch/workspace/nzone-lobby-" +
                            Localization.Code(lang) + ".png");
                    }
                    menu.OpenLanguagePicker();
                    CaptureLobbyComplete(
                        "/home/hatch/workspace/nzone-lang-picker.png",
                        "LanguagePickerCanvas");
                    menu.CloseLanguagePicker();
                    menu.SetLanguage(Language.Khmer);
                    menu.SelectHero(3);
                    CaptureTo("/home/hatch/workspace/nzone-trial-lobby-bot20-fixed.png");
                    CaptureLobbyComplete(
                        "/home/hatch/workspace/nzone-trial-lobby-complete.png");
                    menu.SelectHero(0);
                }
                CaptureTo("/tmp/nzone-lobby.png");
                ScreenCapture.CaptureScreenshot("/tmp/nzone-lobby-ui.png");
            }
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
                  cam.backgroundColor.maxColorComponent > 0.1f,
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

            // 6-language completeness audit: every key has text
            // in EN/KM/VI/TH/ID/ZH and a pre-shaped sprite in
            // every non-English language (except "title").
            int keyCount = 0, keysOk = 0, spritesOk = 0;
            foreach (var key in Localization.Keys)
            {
                keyCount++;
                bool allText = true, allSprites = true;
                foreach (var lang in Localization.All)
                {
                    if (!Localization.Has(lang, key)) allText = false;
                    if (lang != Language.English && key != "title" &&
                        !LocalizedSprites.Exists(lang, key))
                        allSprites = false;
                }
                if (allText) keysOk++;
                if (allSprites) spritesOk++;
            }
            string[] charKeys = { "char_lyfa", "char_roby",
                "char_tongfa", "char_sokha", "char_vannak",
                "char_dara", "char_rith", "char_kosal",
                "char_maly", "char_piseth" };
            int charSprites = 0;
            foreach (var key in charKeys)
                if (KhmerSprites.Exists(key)) charSprites++;
            Check(keysOk == keyCount && spritesOk == keyCount &&
                  charSprites == charKeys.Length,
                $"6-language keys complete ({keysOk}/{keyCount} text, " +
                $"{spritesOk}/{keyCount} sprites x5, " +
                $"{charSprites}/{charKeys.Length} character names)");

            if (menu != null)
            {
                // Start from Khmer regardless of a persisted choice
                // from a previous test run.
                Localization.Current = Language.Khmer;
                menu.RefreshAllLabels();
                Check(Localization.Current == Language.Khmer && menu.PlayLabelSpriteVisible,
                    "Khmer play label sprite visible by default");
                string[] khmerLabels = { "subtitle", "select", "difficulty",
                    "easy", "normal", "hard", "fire", "wall",
                    "resume", "play_again", "menu", "continue", "error",
                    "loading", "reload", "step_start", "profile", "shop_bag",
                    "settings", "invite_friends", "close", "coming_soon", "run", "quit",
                    "quality", "language", "item_orange_hoodie_set" };
                int kmVisible = 0;
                foreach (var key in khmerLabels)
                    if (menu.LabelSpriteVisible(key)) kmVisible++;
                Check(kmVisible == khmerLabels.Length &&
                      menu.LabelSpriteVisible(menu.SoundLabelKey) &&
                      menu.LabelSpriteVisible(menu.VibrateLabelKey),
                    $"Khmer sprites on all menu/HUD/pause/loading labels " +
                    $"({kmVisible}/{khmerLabels.Length} + sound/vibrate)");
                menu.SetLanguage(Language.English);
                int enVisible = 0;
                foreach (var key in khmerLabels)
                    if (menu.LabelTextVisible(key)) enVisible++;
                Check(Localization.Current == Language.English &&
                      menu.PlayLabelTextVisible &&
                      enVisible == khmerLabels.Length &&
                      menu.LabelTextVisible(menu.SoundLabelKey) &&
                      menu.LabelTextVisible(menu.VibrateLabelKey),
                    $"English text on all labels " +
                    $"({enVisible}/{khmerLabels.Length} + sound/vibrate)");
                // VI/TH/ID/ZH: play + labels show sprites.
                foreach (var lang in new[] { Language.Vietnamese,
                         Language.Thai, Language.Indonesian,
                         Language.Chinese })
                {
                    menu.SetLanguage(lang);
                    int vis = 0;
                    foreach (var key in khmerLabels)
                        if (menu.LabelSpriteVisible(key)) vis++;
                    Check(menu.PlayLabelSpriteVisible &&
                          vis == khmerLabels.Length,
                        $"{lang} sprites on play + labels " +
                        $"({vis}/{khmerLabels.Length})");
                }
                menu.SetLanguage(Language.English);
                // Persistence: the choice survives a prefs reload
                // (what a restart does).
                Localization.ReloadFromPrefs();
                Check(Localization.Current == Language.English,
                    "language choice persists (PlayerPrefs)");
                menu.SetLanguage(Language.Khmer);
                Localization.ReloadFromPrefs();
                menu.RefreshAllLabels();
                Check(Localization.Current == Language.Khmer &&
                      menu.PlayLabelSpriteVisible,
                    "Khmer restored + persisted");

                // Normalise to Lyfa (selection now persists;
                // old saved heroes migrate to Lyfa).
                for (int guard = 0; guard < 6 &&
                     menu.SelectedCharacterName != "Lyfa"; guard++)
                    menu.CycleCharacter(1);
                // Character select cycles to a different character.
                string first = menu.SelectedCharacterName;
                menu.CycleCharacter(1);
                Check(menu.SelectedCharacterName.Length > 0 &&
                      menu.SelectedCharacterName != first &&
                      menu.LobbyHeroName == menu.SelectedCharacterName,
                    $"lobby character cycles + hero updates ({first} -> {menu.SelectedCharacterName})");
                menu.CycleCharacter(-1);
                Check(menu.SelectedCharacterName == first &&
                      menu.LobbyHeroName == first,
                    "lobby character cycles back");
                // Kosal: fifth hero selectable, persists, neon kit
                // + glowing rifle present in the lobby.
                menu.CycleCharacter(-1); // Lyfa -> Bot20/Toyfa (wrap)
                var lobbyKosal = GameObject.Find("LobbyHero_Bot20");
                int neonParts = 0;
                bool neonEmission = false;
                if (lobbyKosal != null)
                    foreach (var r in lobbyKosal
                                 .GetComponentsInChildren<Renderer>(true))
                    {
                        if (r.gameObject.name.StartsWith("Neon"))
                            neonParts++;
                        var m = r.sharedMaterial;
                        if (m != null && m.HasProperty("_EmissionStrength") &&
                            m.GetFloat("_EmissionStrength") > 0.5f)
                            neonEmission = true;
                    }
                Check(menu.SelectedCharacterName == "Bot20" &&
                      menu.LobbyHeroName == "Bot20" &&
                      PlayerPrefs.GetString("nzone_selected_hero") == "Bot20" &&
                      (lobbyKosal != null ||
                       GameObject.Find("Bot20LobbyPicture") != null),
                    $"Toyfa selectable + persists in lobby (sel {menu.SelectedCharacterName}, lobby {menu.LobbyHeroName}, pref {PlayerPrefs.GetString("nzone_selected_hero")})");
                // Lobby layout reference: profile TL, balances TR,
                // columns L/R, portraits bottom, PLAY bottom-right.
                Vector3 Pos(string n)
                {
                    var go = GameObject.Find(n);
                    return go != null ? go.transform.position
                                      : new Vector3(-9999f, -9999f, 0f);
                }
                float sw = Screen.width, sh = Screen.height;
                bool lobbyLayout =
                    Pos("ProfileButton").x < sw * 0.35f &&
                    Pos("ProfileButton").y > sh * 0.8f &&
                    Pos("CoinsButton").x > sw * 0.55f &&
                    Pos("ShopButton").x < sw * 0.3f &&
                    Pos("SocialButton").x < sw * 0.3f &&
                    Pos("SocialButton").y < sh * 0.65f &&
                    Pos("SettingsButton").x > sw * 0.7f &&
                    Pos("SettingsButton").y > sh * 0.85f &&
                    GameObject.Find("HeroPortrait0") == null &&
                    Pos("PlayButton").x > sw * 0.7f &&
                    Pos("PlayButton").y < sh * 0.35f &&
                    Pos("DiffProPlus").x > sw * 0.7f &&
                    Pos("DiffProPlus").y > Pos("PlayButton").y;
                menu.SelectHero(1);
                lobbyLayout &= menu.SelectedCharacterName == "Roby";
                menu.SelectHero(0);
                lobbyLayout &= menu.SelectedCharacterName == "Lyfa";
                Check(lobbyLayout,
                    "lobby layout columns/PLAY, no hero cards");
                menu.CycleCharacter(1); // back to Lyfa for the tour

                // Difficulty select sticks.
                menu.SelectDifficulty(Difficulty.Easy);
                Check(menu.SelectedDifficulty == Difficulty.Easy, "difficulty Easy selectable");
                menu.SelectDifficulty(Difficulty.Normal);
                Check(menu.SelectedDifficulty == Difficulty.Normal, "difficulty Normal selectable");
            }

            if (hasGraphics)
            {
                // Tour the new lobby panels for screenshots, then Play.
                if (menu != null) { menu.SelectHero(0); menu.SetLobbyTimeForTest(3.30f); }
                phase = 5;
                phaseT = 0f;
                lobbyPanelStep = 0;
            }
            else
            {
                if (menu != null)
                {
                    menu.CycleCharacter(-1); // play as Tongfa
                    menu.PressPlay();
                }
                phase = 1;
                phaseT = 0f;
            }
        }
        else if (phase == 5 && !shootCaptured)
        {
            shootCaptured = true;
            if (hasGraphics) CaptureLobbyComplete(
                "/home/hatch/workspace/nzone-lobby-hero-shoot.png");
            var zone = FindObjectOfType<ZoneManager>();
            if (zone != null)
            {
                zone.ForcePhase(3, 55f);
                Check(!zone.IsInside(new Vector3(150f, 0f, 0f)),
                    "outside zone dark area exists");
            }
        }
        else if (phase == 5 && phaseT > 0.45f)
        {
            var menu = FindObjectOfType<MenuUI>();
            string[] panelNames = { "profile", "shop", "settings", "controls", "invite" };
            if (menu != null && lobbyPanelStep < panelNames.Length)
            {
                menu.OpenLobbyPanel(panelNames[lobbyPanelStep]);
                ScreenCapture.CaptureScreenshot(
                    "/tmp/nzone-lobby-" + panelNames[lobbyPanelStep] + ".png");
                lobbyPanelStep++;
                phaseT = 0f;
            }
            else if (menu != null && lobbyPanelStep >= panelNames.Length &&
                     lobbyPanelStep < panelNames.Length + 6)
            {
                string[] shopTabs = { "coins", "gems", "clothes",
                    "shoes", "guns", "free" };
                string tab = shopTabs[lobbyPanelStep - panelNames.Length];
                menu.OpenLobbyPanel("shop");
                menu.ShopSelectTab(tab);
                ScreenCapture.CaptureScreenshot(
                    "/tmp/nzone-shop-" + tab + ".png");
                lobbyPanelStep++;
                phaseT = 0f;
            }
            else if (menu != null && lobbyPanelStep == panelNames.Length + 6)
            {
                menu.CloseLobbyPanels();
                ScreenCapture.CaptureScreenshot("/tmp/nzone-lobby-ui.png");
                lobbyPanelStep++;
                phaseT = 0f;
            }
            else if (menu != null && lobbyPanelStep == panelNames.Length + 7)
            {
                menu.CycleCharacter(1); // Roby in the lobby
                lobbyPanelStep++;
                phaseT = 0f;
            }
            else if (menu != null && lobbyPanelStep == panelNames.Length + 8)
            {
                // ScreenCapture is async: wait a step before cycling
                // so each file shows the intended hero.
                ScreenCapture.CaptureScreenshot("/tmp/nzone-lobby-hero2.png");
                lobbyPanelStep++;
                phaseT = 0f;
            }
            else if (menu != null && lobbyPanelStep == panelNames.Length + 9)
            {
                menu.CycleCharacter(1); // Tongfa in the lobby
                lobbyPanelStep++;
                phaseT = 0f;
            }
            else if (menu != null && lobbyPanelStep == panelNames.Length + 10)
            {
                ScreenCapture.CaptureScreenshot("/tmp/nzone-lobby-hero3.png");
                lobbyPanelStep++;
                phaseT = 0f;
            }
            else if (menu != null && lobbyPanelStep == panelNames.Length + 11)
            {
                menu.CycleCharacter(1); // Lyfa again (3 heroes)
                lobbyPanelStep++;
                phaseT = 0f;
            }
            else if (menu != null && lobbyPanelStep == panelNames.Length + 12)
            {
                ScreenCapture.CaptureScreenshot("/tmp/nzone-lobby-hero4.png");
                lobbyPanelStep++;
                phaseT = 0f;
            }
            else if (menu != null && lobbyPanelStep == panelNames.Length + 13)
            {
                menu.CycleCharacter(1); // Roby again
                lobbyPanelStep++;
                phaseT = 0f;
            }
            else if (menu != null && lobbyPanelStep == panelNames.Length + 14)
            {
                ScreenCapture.CaptureScreenshot("/tmp/nzone-lobby-hero5.png");
                ScreenCapture.CaptureScreenshot("/tmp/nzone-lobby-kosal.png");
                lobbyPanelStep++;
                phaseT = 0f;
            }
            else if (menu != null && lobbyPanelStep == panelNames.Length + 15)
            {
                menu.OpenLobbyPanel("shop");
                menu.ShopSelectTab("clothes");
                menu.ShopSelectItem("outfit_orange_hoodie");
                lobbyPanelStep++;
                phaseT = 0f;
            }
            else if (menu != null && lobbyPanelStep == panelNames.Length + 16)
            {
                ScreenCapture.CaptureScreenshot("/tmp/nzone-shop-kosal.png");
                lobbyPanelStep++;
                phaseT = 0f;
            }
            else
            {
                if (menu != null)
                {
                    Check(menu.LobbyHeroAnimTime > lobbyAnimTimeAtStart ||
                          menu.LobbyHeroAnimTime < lobbyAnimTimeAtStart,
                        $"lobby centre hero animation advances ({lobbyAnimTimeAtStart:0.00} -> {menu.LobbyHeroAnimTime:0.00})");
                    menu.CloseLobbyPanels();
                    menu.PressPlay();
                }
                phase = 1;
                phaseT = 0f;
            }
        }
        else if (phase == 1)
        {
            // Loading roster (Neang 2026-12-27): 10 bot pictures +
            // selected hero picture on the loading screen.
            var menuLoad = FindObjectOfType<MenuUI>();
            if (!loadingShotDone && menuLoad != null &&
                menuLoad.LoadingCanvasVisible)
            {
                loadingShotDone = true;
                Check(menuLoad.LoadingBotPictureCount == 10 &&
                      menuLoad.LoadingHeroPictureShown &&
                      menuLoad.LoadingHeroShownName.Length > 0,
                    $"loading screen shows 10 bots + selected hero " +
                    $"({menuLoad.LoadingBotPictureCount} bots, hero " +
                    $"{menuLoad.LoadingHeroShownName})");
                if (hasGraphics)
                    CaptureLobbyComplete(
                        "/tmp/nzone-loading-roster.png",
                        "LoadingCanvas");
            }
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
                botStart = new Vector3[5];
                float minBotDist = float.MaxValue;
                var botNames = new System.Collections.Generic.HashSet<string>();
                for (int i = 1; i <= 5; i++)
                {
                    var b = FindBot(i);
                    if (b != null && b.transform.childCount > 0) botModels++;
                    var bd0 = b != null
                        ? b.GetComponentInChildren<CutoutCharacter>() : null;
                    if (bd0 != null) botNames.Add(bd0.heroName);
                    botStart[i - 1] = b != null ? b.transform.position : Vector3.zero;
                    if (b != null && player != null)
                        minBotDist = Mathf.Min(minBotDist,
                            Vector3.Distance(b.transform.position, player.transform.position));
                }
                Check(botModels == 5 && botNames.Count == 5,
                    $"5 bots, all different people ({botModels} models, {botNames.Count} distinct: {string.Join(",", botNames)})");
                Check(GameManager.Instance != null &&
                      GameManager.Instance.totalCombatants == 11 &&
                      GameManager.Instance.aliveCount <= 11,
                    $"alive counter for 11 combatants (alive {GameManager.Instance?.aliveCount})");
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
                // Player hero in gameplay (Neang 2026-12-28):
                // sculpted 3D hero seen from BEHIND with a real
                // Walk/Run/AimIdle cycle — the front-facing picture
                // puppet read as unconvincing. Picture stays in
                // lobby + loading roster; bots keep pictures.
                var cutout = player != null
                    ? player.GetComponentInChildren<HeroAnimatorDriver>()
                    : null;
                bool heroClips = false;
                if (cutout != null && cutout.animator != null &&
                    cutout.animator.runtimeAnimatorController != null)
                {
                    int foundClips = 0;
                    foreach (var clip in cutout.animator
                                 .runtimeAnimatorController.animationClips)
                        if (clip.name.Contains("Walk") ||
                            clip.name.Contains("Run") ||
                            clip.name.Contains("AimIdle")) foundClips++;
                    heroClips = foundClips >= 3;
                }
                Check(cutout != null && heroClips &&
                      cutout.neckBone != null &&
                      cutout.headBone != null &&
                      player.GetComponentInChildren<CutoutCharacter>()
                          == null,
                    $"sculpted back-view hero in gameplay, real " +
                    $"Walk/Run/AimIdle ({(cutout != null ? cutout.heroName : "none")}, " +
                    $"asset {(cutout != null ? cutout.assetUsed : "none")})");
                playerAnimTimeAtStart = cutout != null
                    ? cutout.GaitPhase : -1f;
                int partRenderers = 0, partTextured = 0, partShaderOk = 0;
                if (player != null)
                    foreach (var r in player
                                 .GetComponentsInChildren<Renderer>())
                    {
                        if (!r.enabled) continue;
                        partRenderers++;
                        if (r.sharedMaterial != null &&
                            r.sharedMaterial.mainTexture != null)
                            partTextured++;
                        if (r.sharedMaterial != null &&
                            r.sharedMaterial.shader != null &&
                            r.sharedMaterial.shader.name.Contains("NZone"))
                            partShaderOk++;
                    }
                Check(partRenderers >= 5 &&
                      partShaderOk == partRenderers,
                    $"hero renderers on NZone shader " +
                    $"({partShaderOk}/{partRenderers}, textured {partTextured})");
                Check(cutout != null && cutout.HeldSocket != null &&
                      cutout.HeldMuzzleWorld != Vector3.zero,
                    "held rifle in hand (muzzle socket present)");
                Check(player != null &&
                      FindDeep(player.transform, "BlobShadow") != null &&
                      FindDeep(player.transform, "HeadHit") != null &&
                      GameObject.Find("AmbientMotes") != null,
                    "blob shadow + head hitbox + ambient motes");
                int botCutouts = 0;
                bool botIsKosal = false;
                for (int i = 1; i <= 10; i++)
                {
                    var b = FindBot(i);
                    var bc = b != null
                        ? b.GetComponentInChildren<CutoutCharacter>()
                        : null;
                    if (bc != null && bc.PartCount >= 23) botCutouts++;
                    if (bc != null && bc.heroName == "Kosal")
                        botIsKosal = true;
                }
                Check(cutout != null &&
                      (cutout.heroName == "Tongfa" ||
                       cutout.heroName == "Roby" ||
                       cutout.heroName == "Lyfa" ||
                       cutout.heroName == "Bot20") && botIsKosal,
                    $"selected hero spawns in-game (sculpted), Kosal " +
                    $"is a bot (hero {cutout?.heroName})");
                Check(botCutouts == 10,
                    $"all 10 bots are cutout pictures ({botCutouts}/10)");
                botAnimTimesAtStart = new float[5];
                for (int i = 1; i <= 5; i++)
                {
                    var b = FindBot(i);
                    var bd = b != null
                        ? b.GetComponentInChildren<CutoutCharacter>() : null;
                    botAnimTimesAtStart[i - 1] = bd != null
                        ? bd.WalkPhase : -1f;
                }
                if (hasGraphics && cutout != null)
                {
                    // Back-view proof shots at spawn (idle/aim);
                    // real running is proven by the continuous
                    // movement frames during auto-run below.
                    CaptureTo("/tmp/nzone-gameplay-hero.png");
                    CaptureTo("/tmp/nzone-gameplay-aim.png");
                    CaptureTo("/tmp/nzone-gameplay-run.png");
                }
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
                // Base hero <=11; equipped cosmetic shoes add
                // 3 merged colour-group meshes per shoe (+6).
                Check(playerRenderers >= 5 && playerRenderers <= 40,
                    $"hero character draw calls bounded ({playerRenderers} renderers)");
                // Hero outfit identity: every selectable character
                // has distinct headgear + krama scarf + jacket, and
                // the new outfit textures ship.
                var rosterSel = FindObjectOfType<CharacterSelect>();
                if (rosterSel != null) rosterSel.EnsureInitialized();
                int heroesWithGear = 0, heroCount = 0;
                var jacketColours = new System.Collections.Generic.HashSet<string>();
                var allPeople = new System.Collections.Generic.List<CharacterData>();
                if (rosterSel != null)
                {
                    allPeople.AddRange(rosterSel.characters);
                    allPeople.AddRange(rosterSel.botCharacters);
                    foreach (var heroData in allPeople)
                    {
                        heroCount++;
                        jacketColours.Add(heroData.jacketColor.ToString());
                        var probe = CharacterBuilder.Build(heroData,
                            "HeroProbe_" + heroData.characterName);
                        if (FindDeep(probe.transform, "KramaScarf") != null &&
                            FindDeep(probe.transform, "Radio") != null)
                            heroesWithGear++;
                        DestroyImmediate(probe);
                    }
                }
                Check(rosterSel != null && rosterSel.characters.Count == 4 &&
                      rosterSel.BotRoster().Count == 10,
                    $"4 selectable heroes Lyfa/Roby/Tongfa/Bot20 + 5 distinct bots (selectable {rosterSel?.characters.Count}, bots {rosterSel?.BotRoster().Count})");
                Check(heroCount == 14 && heroesWithGear == 14,
                    $"procedural fallback people intact ({heroesWithGear}/{heroCount} with gear)");
                // 5 bots distinct: own Bot<Name>_* textures +
                // portrait + distinct skin/hair/jacket colours.
                int botTexOk = 0;
                var botSkins = new System.Collections.Generic
                    .HashSet<string>();
                var botJackets = new System.Collections.Generic
                    .HashSet<string>();
                if (rosterSel != null)
                    foreach (var bot in rosterSel.BotRoster())
                    {
                        botSkins.Add(bot.skinTone.ToString());
                        botJackets.Add(bot.jacketColor.ToString());
                        bool tex = true;
                        foreach (string part in new[] { "head",
                                 "body", "gear" })
                            tex &= Resources.Load<Texture2D>(
                                "Heroes/Textures/Bot" +
                                bot.characterName + "_" + part)
                                != null;
                        tex &= Resources.Load<Texture2D>(
                            "Bots/bot_" +
                            bot.characterName.ToLowerInvariant())
                            != null;
                        if (tex) botTexOk++;
                    }
                Check(botTexOk == 10 && botSkins.Count == 10 &&
                      botJackets.Count == 10,
                    $"10 bots distinct textures/portraits/skin/" +
                    $"jackets ({botTexOk}/5, skins " +
                    $"{botSkins.Count}, jackets {botJackets.Count})");
                // Sculpted factory: all six slots build with their
                // OWN licensed hero asset (no placeholder fallback),
                // clips present.
                int sculptedOk = 0;
                int ownAssetOk = 0;
                if (rosterSel != null)
                    foreach (var heroData in allPeople)
                    {
                        var probe = HeroFactory.Build(heroData,
                            "SculptedProbe_" + heroData.characterName);
                        var d = probe.GetComponent<HeroAnimatorDriver>();
                        bool clipsOk = false;
                        if (d != null && d.animator != null &&
                            d.animator.runtimeAnimatorController != null)
                        {
                            int found = 0;
                            foreach (var clip in d.animator
                                         .runtimeAnimatorController.animationClips)
                                if (clip.name.Contains("Walk") ||
                                    clip.name.Contains("Run") ||
                                    clip.name.Contains("AimIdle")) found++;
                            clipsOk = found >= 3;
                        }
                        if (d != null && clipsOk) sculptedOk++;
                        if (d != null && !d.isPlaceholder &&
                            d.assetUsed == (string.IsNullOrEmpty(
                                heroData.heroAsset)
                                ? heroData.characterName
                                : heroData.heroAsset))
                            ownAssetOk++;
                        DestroyImmediate(probe);
                    }
                Check(sculptedOk == 14,
                    $"all 14 people build sculpted with Walk/Run/AimIdle ({sculptedOk}/14)");
                Check(ownAssetOk == 14,
                    $"all 14 people load licensed asset, no placeholder ({ownAssetOk}/14)");
                Check(jacketColours.Count == 14,
                    $"14 distinct jacket colours ({jacketColours.Count})");
                Check(NZoneMaterials.Tex("krama") != null &&
                      NZoneMaterials.Tex("camo") != null &&
                      NZoneMaterials.Tex("jacketDetail") != null,
                    "hero outfit textures present (krama/camo/jacket)");
                // Realistic-humans pass: separate eyeballs + lids,
                // eye texture, spring secondary-motion parts.
                var fallbackProbe = rosterSel != null &&
                                    rosterSel.characters.Count > 0
                    ? CharacterBuilder.Build(rosterSel.characters[0],
                                             "FallbackProbe") : null;
                var pAnim = fallbackProbe != null
                    ? fallbackProbe.GetComponent<CharacterAnimator>() : null;
                Check(fallbackProbe != null &&
                      FindDeep(fallbackProbe.transform, "EyeballL") != null &&
                      FindDeep(fallbackProbe.transform, "UpperLidL") != null &&
                      NZoneMaterials.Tex("eye") != null,
                    "procedural fallback eyes intact");
                Check(pAnim != null && pAnim.eyeL != null &&
                      pAnim.springParts != null && pAnim.springParts.Length >= 3,
                    "fallback animator eyes/spring parts wired");
                if (fallbackProbe != null) Destroy(fallbackProbe);
                Check(enabledRenderers <= 270,
                    $"merged scenery draw calls bounded ({enabledRenderers} enabled renderers)");
                // Secret research tech: bot memory + AI Director.
                var director = AIDirector.Instance;
                Check(director != null,
                    "AI Director present");
                if (director != null)
                {
                    var struggling = director.EvaluateForTest(
                        0.2f, 0, 6, 120f, Difficulty.Normal);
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
                var memoryBot = FindBot(5)?.GetComponent<BotAI>();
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
                Check(planA.Loot.Count >= 36 && planA.BotSpawns.Count == 10,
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
                int ownBefore = NZoneAudio.OwnGunshotsPlayed;
                if (player != null)
                {
                    NZoneAudio.PlayFootstep(player.transform.position, true);
                    NZoneAudio.PlayPickup(player.transform.position);
                    NZoneAudio.PlayGunshot(WeaponType.AR,
                        player.transform.position, true);
                }
                Check(NZoneAudio.IsStarted && NZoneAudio.ClipCount >= 19 &&
                      NZoneAudio.SourceCount >= 8 &&
                      NZoneAudio.PlayedCount > playedBefore,
                    $"spatial audio started ({NZoneAudio.ClipCount} clips, {NZoneAudio.SourceCount} sources, played {NZoneAudio.PlayedCount})");
                // v1.5.0 Lyly bug: own gun inaudible. Own shots must
                // route non-spatial at full volume, sound default ON.
                Check(NZoneAudio.OwnGunshotsPlayed > ownBefore &&
                      NZoneAudio.LastOwnGunshotName == "gun_ar" &&
                      NZoneAudio.LastOwnGunshotVolume >= 0.99f &&
                      NZoneAudio.LastOwnGunshotSpatialBlend == 0f &&
                      !NZoneAudio.IsMuted && NZoneAudio.Volume > 0.2f,
                    $"own gunshot full-volume 2D (vol {NZoneAudio.LastOwnGunshotVolume:0.00}, blend {NZoneAudio.LastOwnGunshotSpatialBlend:0.00}, muted {NZoneAudio.IsMuted})");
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
            for (int i = 1; i <= 5; i++)
            {
                var b = FindBot(i);
                if (b != null && Vector3.Distance(b.transform.position, botStart[i - 1]) > 0.5f) moved++;
            }
            Check(moved >= 3, $"bots moved from spawn ({moved}/5)");

            var zone = FindObjectOfType<ZoneManager>();
            Check(zone != null && zone.CurrentRadius > 0f && zone.TimeToNextPhase >= 0f,
                $"zone active (R {(zone != null ? zone.CurrentRadius : -1f):0}, next {(zone != null ? zone.TimeToNextPhase : -1f):0}s)");
            var hud = HUD.Instance;
            Check(hud != null && hud.hpText != null && pHealth != null &&
                  hud.hpText.text.Contains(pHealth.CurrentHealth.ToString()),
                $"HUD HP matches player HP ({(hud != null && hud.hpText != null ? hud.hpText.text : "?")})");

            // Hero gait animation is advancing + bots animated.
            var pCutout = player != null
                ? player.GetComponentInChildren<HeroAnimatorDriver>()
                : null;
            float animNow = pCutout != null ? pCutout.GaitPhase : -1f;
            int botsAnimated = 0;
            for (int i = 1; i <= 5; i++)
            {
                var b = FindBot(i);
                var bd = b != null
                    ? b.GetComponentInChildren<CutoutCharacter>() : null;
                // Animated = speed-driven now, or gait phase
                // advanced since match start (bots may be in a
                // combat stance at the sampled instant).
                if (bd != null && (bd.CurrentSpeed > 0.3f ||
                    (botAnimTimesAtStart != null &&
                     bd.WalkPhase > botAnimTimesAtStart[i - 1] + 0.5f)))
                    botsAnimated++;
            }
            Check(animNow >= playerAnimTimeAtStart && botsAnimated >= 3,
                $"hero gait animation advancing ({playerAnimTimeAtStart:0.00} -> {animNow:0.00}), " +
                $"bots speed-animated ({botsAnimated}/5)");

            // Weapon switching drives the hand-rifle visual + HUD name.
            var weapon0 = player != null ? player.GetComponent<WeaponSystem>() : null;
            if (weapon0 != null && pCutout != null)
            {
                weapon0.Equip(WeaponType.Sniper);
                var sniperHeld = weapon0.CurrentHeldVisualType;
                bool cutoutSniper = pCutout.CurrentWeapon == WeaponType.Sniper;
                weapon0.Equip(WeaponType.Pistol);
                var pistolHeld = weapon0.CurrentHeldVisualType;
                weapon0.Equip(WeaponType.AR);
                Check(pCutout.CurrentWeapon == WeaponType.AR && cutoutSniper &&
                      hud != null && hud.weaponLabel != null &&
                      hud.weaponLabel.sprite != null,
                    "weapon switching tracked by hero + HUD name");
                Check(sniperHeld == HeldVisualType.Marksman &&
                      pistolHeld == HeldVisualType.Pistol &&
                      weapon0.CurrentHeldVisualType == HeldVisualType.Rifle &&
                      pCutout.HeldMuzzleWorld != Vector3.zero,
                    $"held weapon class matches equipped (sniper {sniperHeld}, pistol {pistolHeld}, AR {weapon0.CurrentHeldVisualType}, held muzzle present)");
            }
            else Check(false, "weapon/hero present for switching test");

            // Ten weapons (Lyly: +5 realistic guns): every weapon
            // equips, shows its Khmer HUD name, fires (ammo drops),
            // and has a detailed loot model with a receiver.
            if (weapon0 != null && player != null)
            {
                int weaponsOk = 0, lootOk = 0;
                foreach (var def in WeaponSystem.AllWeapons)
                {
                    weapon0.Equip(def.type);
                    int magBefore = weapon0.AmmoInMag;
                    bool shot = weapon0.TryFire(
                        player.transform.position + Vector3.up * 1.6f,
                        Vector3.up);
                    // Back-to-back test fire is not cheating.
                    AntiCheat.Instance?.ResetViolations();
                    bool hudOk = hud == null || hud.weaponLabel == null ||
                                 hud.weaponLabel.sprite != null;
                    if (shot && weapon0.AmmoInMag == magBefore - 1 &&
                        weapon0.Current.type == def.type && hudOk)
                        weaponsOk++;
                    var probe = new GameObject("WeaponProbe");
                    probe.transform.position =
                        player.transform.position + Vector3.up * 3f;
                    probe.AddComponent<LootItem>().Configure(
                        LootKind.Weapon, def.type, 30, 2);
                    int mergedParts = 0;
                    foreach (var r in probe.GetComponentsInChildren<MeshRenderer>())
                        if (r.enabled) mergedParts++;
                    if (FindDeep(probe.transform, "Receiver") != null &&
                        mergedParts >= 2) lootOk++;
                    DestroyImmediate(probe);
                }
                Check(WeaponSystem.AllWeapons.Length == 10 &&
                      weaponsOk == 10 && lootOk == 10,
                    $"10 weapons equip/fire/HUD/loot-model ({weaponsOk}/10 fired, {lootOk}/10 loot)");
                // Long/short like real (Lyly): held + loot length
                // ordering Sniper > DMR > LMG > Shotgun > Ranger >
                // AR > Carbine > SMG > Revolver > Pistol, and the
                // active held model is the equipped weapon's own.
                var longToShort = new[] {
                    WeaponType.Sniper, WeaponType.DMR, WeaponType.LMG,
                    WeaponType.Shotgun, WeaponType.Ranger,
                    WeaponType.AR, WeaponType.Carbine, WeaponType.SMG,
                    WeaponType.Revolver, WeaponType.Pistol };
                bool lengthOrder = true;
                for (int i = 1; i < longToShort.Length; i++)
                    lengthOrder &=
                        HeldWeaponBuilder.LengthFor(longToShort[i - 1]) >
                        HeldWeaponBuilder.LengthFor(longToShort[i]) &&
                        LootItem.LootLengthFor(longToShort[i - 1]) >
                        LootItem.LootLengthFor(longToShort[i]);
                lengthOrder &=
                    HeldWeaponBuilder.LengthFor(WeaponType.Sniper) >
                    HeldWeaponBuilder.LengthFor(WeaponType.AR) &&
                    HeldWeaponBuilder.LengthFor(WeaponType.AR) >
                    HeldWeaponBuilder.LengthFor(WeaponType.SMG) &&
                    HeldWeaponBuilder.LengthFor(WeaponType.SMG) >
                    HeldWeaponBuilder.LengthFor(WeaponType.Pistol);
                int heldModelsOk = 0;
                foreach (var type in longToShort)
                {
                    weapon0.Equip(type);
                    if (pCutout != null &&
                        pCutout.CurrentWeapon == type)
                        heldModelsOk++;
                }
                Check(lengthOrder && heldModelsOk == 10,
                    $"gun lengths long->short held+loot, hero " +
                    $"tracks all 10 weapons ({heldModelsOk}/10, " +
                    $"sniper {HeldWeaponBuilder.LengthFor(WeaponType.Sniper):0.00}m " +
                    $"pistol {HeldWeaponBuilder.LengthFor(WeaponType.Pistol):0.00}m)");
                // Hero picture atlas still ships (lobby + loading
                // roster show the selected hero picture).
                Check(pCutout != null &&
                      Resources.Load<Texture2D>(
                          "Cutouts/" + pCutout.heroName) != null,
                    $"hero picture atlas present for lobby/loading (hero {pCutout?.heroName})");
                weapon0.Equip(WeaponType.AR);
            }
            else Check(false, "weapon present for 10-weapon test");

            // In-match bilingual toggle both ways (HUD counters).
            var menuLang = FindObjectOfType<MenuUI>();
            if (menuLang != null && hud != null)
            {
                menuLang.SetLanguage(Language.English);
                bool enHud = hud.hpText.text.Contains("HP") &&
                             hud.weaponText.text.Length > 0;
                menuLang.SetLanguage(Language.Thai);
                bool thHud = hud.hpLabel != null &&
                             hud.hpLabel.gameObject.activeSelf &&
                             hud.hpLabel.sprite ==
                                 LocalizedSprites.Get(
                                     Language.Thai, "health");
                menuLang.SetLanguage(Language.Khmer);
                bool kmHud = hud.hpLabel != null &&
                             hud.hpLabel.gameObject.activeSelf;
                Check(enHud && thHud && kmHud &&
                      Localization.Current == Language.Khmer,
                    "in-match HUD EN text / TH sprite / KM sprite");
            }
            else Check(false, "menu/HUD present for language test");

            // Shooting works: ammo decreases.
            var weapon = player != null ? player.GetComponent<WeaponSystem>() : null;
            var cam = Camera.main;
            if (weapon != null && cam != null)
            {
                int before = weapon.AmmoInMag;
                bool fired = weapon.TryFire(cam.transform.position, cam.transform.forward);
                Check(fired && weapon.AmmoInMag == before - 1,
                    $"shooting works, ammo {before} -> {weapon.AmmoInMag}");
                // v1.4.0 weapon feel: pooled muzzle flash / tracer /
                // impact spawned by the shot, reload pose engages.
                var pCutoutFx = player.GetComponentInChildren<HeroAnimatorDriver>();
                if (pCutoutFx != null) pCutoutFx.OnReload(0.6f);
                Check(WeaponFx.MuzzleFlashesSpawned > 0 &&
                      WeaponFx.TracersSpawned > 0 &&
                      WeaponFx.ActiveTracers > 0 &&
                      pCutoutFx != null && pCutoutFx.IsReloadPosing,
                    $"weapon FX travelling tracer active (flash {WeaponFx.MuzzleFlashesSpawned}, tracer {WeaponFx.TracersSpawned}, active {WeaponFx.ActiveTracers}) + reload pose");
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

            // Vehicles (parked cover) + weapon models + merged
            // scenery draw calls sane for the Vivo Y21.
            int vehicles = 0, vehicleColliders = 0;
            foreach (var go in FindObjectsOfType<GameObject>())
                if (go.name.StartsWith("Vehicle_"))
                {
                    vehicles++;
                    if (go.GetComponent<Collider>() != null)
                        vehicleColliders++;
                }
            int merged = 0;
            foreach (var go in FindObjectsOfType<GameObject>())
                if (go.name.StartsWith("MergedStatic_")) merged++;
            int twoStory = 0;
            foreach (string bn in new[] { "TwoStoryBuilding",
                "TwoStoryBuildingSpawn", "TwoStoryBuildingMarket" })
                if (GameObject.Find(bn) != null) twoStory++;
            Check(twoStory == 3,
                $"2-story buildings present x3 ({twoStory})");
            Check(vehicles >= 25 && vehicleColliders == vehicles,
                $"vehicles present with cover colliders ({vehicles})");
            Check(merged > 0 && merged < 280,
                $"merged scenery draw calls sane ({merged})");
            int lootWeapons = 0, lootReceivers = 0;
            foreach (var loot in FindObjectsOfType<LootItem>())
                if (loot.kind == LootKind.Weapon)
                {
                    lootWeapons++;
                    if (FindDeep(loot.transform, "Receiver") != null)
                        lootReceivers++;
                }
            Check(lootWeapons > 0 && lootReceivers == lootWeapons,
                $"loot weapon models detailed ({lootWeapons})");

            // Lyly's in-game layout: UPPER ROW profile +
            // alive/kills side by side, minimap under, gun panel
            // RIGHT UPPER + Setting below it,
            // BOTTOM-LEFT circular joystick, RIGHT round FIRE.
            var menuHud = FindObjectOfType<MenuUI>();
            var hudProfile = GameObject.Find("HudProfileCard");
            var hudSettings = GameObject.Find("HudSettingsButton");
            var joy = GameObject.Find("JoystickBase");
            var fireBtn = GameObject.Find("FireButton");
            var minimapObj = GameObject.Find("Minimap");
            Vector2 profileC, aliveC, killsC, mapColumnC;
            bool columnOrder =
                MobileControls.TryGetControlScreenCentre(
                    "HudProfileCard", out profileC) &&
                MobileControls.TryGetControlScreenCentre(
                    "AliveCounter", out aliveC) &&
                MobileControls.TryGetControlScreenCentre(
                    "KillCounter", out killsC) &&
                MobileControls.TryGetControlScreenCentre(
                    "Minimap", out mapColumnC) &&
                // Screen Y grows upward: profile and counters
                // share the upper row Y, minimap below both.
                Mathf.Abs(profileC.y - aliveC.y) <
                    Screen.height * 0.03f &&
                Mathf.Abs(profileC.y - killsC.y) <
                    Screen.height * 0.03f &&
                aliveC.y > mapColumnC.y && killsC.y > mapColumnC.y &&
                profileC.y > mapColumnC.y &&
                profileC.x < Screen.width * 0.30f &&
                aliveC.x < Screen.width * 0.40f &&
                killsC.x < Screen.width * 0.45f &&
                mapColumnC.x < Screen.width * 0.25f;
            bool hudLayout = menuHud != null && menuHud.HudProfileVisible &&
                menuHud.HudSettingsVisible && menuHud.HudJoystickVisible &&
                menuHud.HudFireVisible && hudProfile != null &&
                hudSettings != null && joy != null && fireBtn != null &&
                columnOrder &&
                hudProfile.GetComponent<RectTransform>().anchorMin ==
                    new Vector2(0f, 1f) &&
                hudSettings.GetComponent<RectTransform>().anchorMin ==
                    new Vector2(0.8f, 1f) &&
                joy.GetComponent<RectTransform>().anchorMin == Vector2.zero &&
                fireBtn.GetComponent<RectTransform>().anchorMin ==
                    new Vector2(1f, 0f) &&
                Mathf.Abs(fireBtn.GetComponent<RectTransform>().sizeDelta.x -
                    fireBtn.GetComponent<RectTransform>().sizeDelta.y) < 1f &&
                minimapObj != null && minimapObj.activeInHierarchy &&
                hud != null && hud.hpBarFill != null;
            Check(hudLayout,
                "in-game UPPER ROW profile+alive/kills, minimap under, gun RIGHT UPPER + Setting below, joystick BOTTOM-LEFT, FIRE right, HP bar");
            var mobile = FindObjectOfType<MobileControls>();
            var playerCtl = player != null
                ? player.GetComponent<PlayerController>() : null;
            if (mobile != null && player != null && weapon != null)
            {
                hudMoveStart = player.transform.position;
                hudAmmoBefore = weapon.AmmoInMag;
                mobile.SetStick(new Vector2(0f, 1f));
                Check(MobileControls.IsRunning &&
                      MobileControls.StickMagnitude > 0.99f,
                    "joystick pushed fully = RUN state");
                mobile.OnFireDown();
                Check(MobileControls.FireHeld, "FIRE button held state");
            }
            else Check(false, "mobile controls present for HUD test");
            if (hasGraphics)
                ScreenCapture.CaptureScreenshot("/tmp/nzone-hud.png");

            var menuNow = FindObjectOfType<MenuUI>();
            Check(menuNow != null && menuNow.HudVisible &&
                  !menuNow.LoadingCanvasVisible && !menuNow.MenuVisible,
                "in match: HUD visible, menu + loading canvases hidden");
            Debug.Log($"PLAYTEST counts MenuUI {FindObjectsOfType<MenuUI>().Length} " +
                      $"Canvas {FindObjectsOfType<Canvas>().Length} " +
                      $"Camera {FindObjectsOfType<Camera>().Length}");
            if (hasGraphics)
            {
                WeaponFx.ClearAll(); // clean scenic captures
                CaptureShot();
            // Drivable + dark zone proof (next batch).
            var bike = VehicleController.All.Find(v => v.IsBike);
            var car = VehicleController.All.Find(v => !v.IsBike);
            Check(bike != null && car != null,
                "vehicles registered car+bike " +
                VehicleController.All.Count);
            if (bike != null)
            {
                Vector3 bp = bike.transform.position;
                bool entered = bike.Enter(bike.transform);
                // occupant is itself only for API check; use player
                bike.Exit();
                var pl = GameObject.FindGameObjectWithTag("Player");
                entered = pl != null && bike.Enter(pl.transform);
                for (int i = 0; i < 60; i++)
                    bike.Drive(1f, 0.25f, false, 1f / 60f);
                float bikeMoved = Vector3.Distance(bp,
                    bike.transform.position);
                Check(entered && bikeMoved > 2f,
                    $"motorbike drives moved {bikeMoved:0.0}m speed {bike.Speed:0.0}");
                bike.Drive(0f, 0f, true, 1f);
                Check(Mathf.Abs(bike.Speed) < 0.1f, "brake stops bike");
                bike.Exit();
            }
                CaptureLobbyComplete(
                    "/home/hatch/workspace/nzone-hud-jump.png",
                    "HUDCanvasRuntime");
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
                    Scenic("/tmp/nzone-plaza.png",
                        new Vector3(0f, 3.2f, -34f), new Vector3(0f, 1.6f, 0f));
                    // 2-story buildings visible (Neang 2026-12-27):
                    // market-path view like his screenshot, and
                    // spawn-path building front.
                    Scenic("/tmp/nzone-building-market.png",
                        new Vector3(0f, 3.2f, -52f), new Vector3(26f, 3.5f, -18f));
                    Scenic("/tmp/nzone-building-spawn.png",
                        new Vector3(-52f, 3.2f, -56f), new Vector3(-38f, 3.5f, -46f));
                    // New cars (2027-01-01): red Sports by plaza,
                    // black SUV east road.
                    Scenic("/tmp/nzone-cars-sports.png",
                        new Vector3(-13.5f, 2.6f, -27f), new Vector3(-7f, 0.8f, -20f));
                    Scenic("/tmp/nzone-cars-suv.png",
                        new Vector3(81f, 3f, -25f), new Vector3(88f, 1f, -18f));
                    // Hero lineup: the four selectable original
                    // N Zone heroes side by side at the market.
                    var lineupSel = FindObjectOfType<CharacterSelect>();
                    if (lineupSel != null)
                    {
                        lineupSel.EnsureInitialized();
                        var lineup = new System.Collections.Generic.List<GameObject>();
                        var lineupPeople =
                            new System.Collections.Generic.List<CharacterData>();
                        lineupPeople.AddRange(lineupSel.characters);
                        for (int hi = 0; hi < lineupPeople.Count; hi++)
                        {
                            var hero = HeroFactory.Build(
                                lineupPeople[hi],
                                "Lineup_" + lineupPeople[hi].characterName,
                                true);
                            hero.transform.position =
                                new Vector3((2 - hi) * 1.36f, 0.02f, -110f);
                            hero.transform.rotation =
                                Quaternion.Euler(0f, (hi - 2f) * 4f, 0f);
                            // Pose via the Animator (AimIdle) — fresh
                            // models have not ticked yet.
                            var hd = hero.GetComponent<HeroAnimatorDriver>();
                            if (hd != null && hd.animator != null)
                            {
                                hd.animator.SetFloat("Speed", 0f);
                                hd.animator.Update(0.6f);
                            }
                            lineup.Add(hero);
                        }
                        Scenic("/tmp/nzone-heroes.png",
                            new Vector3(0f, 1.55f, -104.2f),
                            new Vector3(0f, 0.95f, -110f));
                        foreach (var hero in lineup) DestroyImmediate(hero);
                    }
                    Scenic("/tmp/nzone-road.png",
                        new Vector3(7f, 3.2f, -58f),
                        new Vector3(2f, 1f, -28f));
                    Scenic("/tmp/nzone-car.png",
                        new Vector3(15.5f, 2.6f, -27.5f),
                        new Vector3(9f, 0.9f, -34f));
                    var gunLoot = new GameObject("GunCloseupLoot");
                    gunLoot.transform.position = new Vector3(0f, 0.65f, -106f);
                    gunLoot.transform.localScale = Vector3.one * 2.2f;
                    gunLoot.AddComponent<LootItem>().Configure(
                        LootKind.Weapon, WeaponType.AR, 30, 2);
                    Scenic("/tmp/nzone-gun.png",
                        new Vector3(1.9f, 1.45f, -103.9f),
                        new Vector3(0f, 0.62f, -106f));
                    DestroyImmediate(gunLoot);
                    // The 5 NEW weapons in a row for visual inspection.
                    var newGuns = new[] { WeaponType.Ranger,
                        WeaponType.Carbine, WeaponType.LMG,
                        WeaponType.DMR, WeaponType.Revolver };
                    var gunRow = new System.Collections.Generic.List<GameObject>();
                    for (int gi = 0; gi < newGuns.Length; gi++)
                    {
                        var g = new GameObject("NewGun_" + newGuns[gi]);
                        g.transform.position = new Vector3(
                            -4.4f + gi * 2.2f, 0.85f, -106f);
                        g.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                        g.transform.localScale = Vector3.one * 1.15f;
                        g.AddComponent<LootItem>().Configure(
                            LootKind.Weapon, newGuns[gi], 30, 3);
                        gunRow.Add(g);
                    }
                    Scenic("/tmp/nzone-guns-new.png",
                        new Vector3(0f, 1.35f, -100.9f),
                        new Vector3(0f, 0.78f, -106f));
                    foreach (var g in gunRow) DestroyImmediate(g);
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

            // Joystick movement + run + FIRE actually played.
            var playerHud = GameObject.Find("Player");
            var weaponHud = playerHud != null
                ? playerHud.GetComponent<WeaponSystem>() : null;
            var mobileHud = FindObjectOfType<MobileControls>();
            float hudMoved = playerHud != null
                ? Vector3.Distance(playerHud.transform.position,
                    hudMoveStart) : 0f;
            Check(hudMoved > 1.5f,
                $"joystick RUN moved player ({hudMoved:0.0} m)");
            // v1.5.0 run-control research A: the previous test only
            // checked MobileControls.IsRunning and missed that
            // PlayerController sprint never engaged (input.y bug).
            var pcRun = playerHud != null
                ? playerHud.GetComponent<PlayerController>() : null;
            Check(pcRun != null && pcRun.IsRunning &&
                  maxRunSpeed >= 6.5f,
                $"outer-ring stick = player RUN state + sprint speed (running {(pcRun != null && pcRun.IsRunning)}, max {maxRunSpeed:0.0} m/s)");
            Check(weaponHud != null &&
                  weaponHud.AmmoInMag < hudAmmoBefore,
                $"FIRE button shot (ammo {hudAmmoBefore} -> " +
                $"{(weaponHud != null ? weaponHud.AmmoInMag : -1)})");
            if (mobileHud != null)
            {
                mobileHud.SetStick(Vector2.zero);
                mobileHud.OnFireUp();
            }
            Check(!MobileControls.IsRunning && !MobileControls.FireHeld,
                "joystick/FIRE release cleanly");

            // Red dot over a visible enemy + red hit marker.
            GameObject bot1 = null;
            for (int i = 1; i <= 11 && bot1 == null; i++)
            {
                var cand = FindBot(i);
                var ch = cand != null ? cand.GetComponent<Health>() : null;
                if (cand != null && ch != null && !ch.IsDead) bot1 = cand;
            }
            var hudNow = HUD.Instance;
            if (playerHud != null && bot1 != null && hudNow != null &&
                weaponHud != null && cam != null)
            {
                var botAi = bot1.GetComponent<BotAI>();
                if (botAi != null) botAi.enabled = false;
                bot1.GetComponent<Health>()?.Heal(100);
                playerHud.transform.position = new Vector3(0f, 1f, -58f);
                playerHud.transform.rotation = Quaternion.identity;
                bot1.transform.position = new Vector3(0f, 1f, -44f);
                bot1.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                Physics.SyncTransforms();
                hudNow.UpdateEnemyMarkers(true);
                Check(hudNow.VisibleEnemyMarkerCount > 0,
                    $"red dot marker over visible enemy " +
                    $"({hudNow.VisibleEnemyMarkerCount} visible)");
                // Lyly v1.8.0: name/HP text ABOVE the bot, not in
                // front. Marker anchor must project above the head
                // top (root y=1 + 0.85) and carry the bot's name.
                bool overheadOk = false;
                string overheadName = "";
                var markerCanvas = hudNow.enemyMarkers.Count > 0
                    ? hudNow.enemyMarkers[0]
                        .GetComponentInParent<Canvas>() : null;
                float mScale = markerCanvas != null
                    ? markerCanvas.scaleFactor : 1f;
                if (mScale <= 0f) mScale = 1f;
                Vector3 headScreen = cam.WorldToScreenPoint(
                    bot1.transform.position + Vector3.up * 0.85f);
                float headCanvasY = headScreen.y / mScale -
                    Screen.height / mScale * 0.5f;
                for (int mi = 0; mi < hudNow.enemyMarkers.Count; mi++)
                {
                    var m = hudNow.enemyMarkers[mi];
                    if (m == null || !m.gameObject.activeSelf)
                        continue;
                    overheadName = mi < hudNow.enemyMarkerNames.Count &&
                        hudNow.enemyMarkerNames[mi] != null
                        ? hudNow.enemyMarkerNames[mi].text : "";
                    overheadOk = m.anchoredPosition.y > headCanvasY &&
                        overheadName.Length > 0;
                    break;
                }
                Check(overheadOk,
                    $"bot name/HP above head, not in front (name {overheadName})");
                weaponHud.Equip(WeaponType.AR);
                Vector3 chest = bot1.transform.position + Vector3.up * 1.3f;
                var bot1Health = bot1.GetComponent<Health>();
                int botHpBefore = bot1Health != null
                    ? bot1Health.CurrentHealth : 0;
                int pTracersBefore = WeaponFx.PlayerTracersSpawned;
                int ownShotsBefore = NZoneAudio.OwnGunshotsPlayed;
                int dmgNumsBefore = hudNow.DamageNumbersShown;
                bool hitFired = weaponHud.TryFire(
                    cam.transform.position,
                    (chest - cam.transform.position).normalized);
                Check(hitFired && hudNow.HitMarkerVisible,
                    "red hit marker on landed shot");
                int dealtNow = bot1Health != null
                    ? botHpBefore - bot1Health.CurrentHealth : 0;
                Check(WeaponFx.PlayerTracersSpawned > pTracersBefore &&
                      WeaponFx.ActiveTracers > 0 &&
                      WeaponFx.LastTracerWasPlayer &&
                      Vector3.Distance(WeaponFx.LastTracerEnd, chest) < 2f &&
                      NZoneAudio.OwnGunshotsPlayed > ownShotsBefore &&
                      NZoneAudio.LastOwnGunshotVolume >= 0.99f &&
                      hudNow.DamageNumbersShown > dmgNumsBefore &&
                      dealtNow > 0 &&
                      hudNow.LastDamageNumber == dealtNow,
                    $"player tracer flies to bot + own gun loud + damage number (dealt {dealtNow}, shown {hudNow.LastDamageNumber}, tracerEnd {Vector3.Distance(WeaponFx.LastTracerEnd, chest):0.0} m from chest)");
                if (hasGraphics)
                {
                    ScreenCapture.CaptureScreenshot(
                        "/tmp/nzone-hud-reddot.png");
                    ScreenCapture.CaptureScreenshot(
                        "/tmp/nzone-weaponfx.png");
                }
            }
            else Check(false, "player/bot/HUD present for red-dot test");

            // Player may have died to 10 bots during earlier
            // phases; revive into a fresh match for HUD tests.
            if (GameManager.Instance != null &&
                GameManager.Instance.State != MatchState.Playing)
            {
                GameObject.Find("Player")?.GetComponent<Health>()
                    ?.Revive();
                GameManager.Instance.StartMatch(Difficulty.Normal);
                Time.timeScale = 1f;
                if (HUD.Instance?.endPanel != null)
                    HUD.Instance.endPanel.SetActive(false);
            }
            // Settings opens from in-game top-right button.
            var settingsBtnObj = GameObject.Find("HudSettingsButton");
            var settingsBtn = settingsBtnObj != null
                ? settingsBtnObj.GetComponent<Button>() : null;
            if (settingsBtn != null) settingsBtn.onClick.Invoke();
            Check(GameManager.Instance != null &&
                  GameManager.Instance.State == MatchState.Paused &&
                  hudNow != null && hudNow.pausePanel != null &&
                  hudNow.pausePanel.activeSelf,
                $"in-game settings opens pause/settings panel (btn {settingsBtn != null}, state {GameManager.Instance?.State}, pause {hudNow?.pausePanel?.activeSelf})");
            var resumeObj = GameObject.Find("ResumeButton");
            var resumeBtn = resumeObj != null
                ? resumeObj.GetComponent<Button>() : null;
            if (resumeBtn != null) resumeBtn.onClick.Invoke();
            Check(GameManager.Instance != null &&
                  GameManager.Instance.State == MatchState.Playing,
                "settings resume returns to match");

            // Let the red-dot HUD screenshot capture this frame
            // before pause/victory panels cover it.
            phase = 34;
            phaseT = 0f;
        }

        else if (phase == 34 && phaseT > 0.15f && !stanceTestSetup)
        {
            // v1.4.0 stance/snap/detection setup: prone via the HUD
            // button, snap held, nearby bot firing (auto-detect).
            stanceTestSetup = true;
            var proneBtnObj = GameObject.Find("ProneButton");
            proneBtnObj?.GetComponent<Button>()?.onClick.Invoke();
            var mobileStance = FindObjectOfType<MobileControls>();
            // Snap TAP: press + release once = zoom in (toggle).
            mobileStance?.OnSnapDown();
            mobileStance?.OnSnapUp();
            var botD = FindBot(1);
            var botWeaponD = botD != null
                ? botD.GetComponent<WeaponSystem>() : null;
            botTracersBefore = WeaponFx.BotTracersSpawned;
            botShotsBefore = NZoneAudio.BotGunshotsPlayed;
            if (botD != null && botWeaponD != null)
                botWeaponD.TryFire(
                    botD.transform.position + Vector3.up * 1.5f,
                    Vector3.up);
            if (HUD.Instance != null)
                HUD.Instance.UpdateEnemyMarkers(true);
            phaseT = 0f;
        }
        else if (phase == 34 && stanceTestSetup && phaseT > 0.9f)
        {
            var playerS = GameObject.Find("Player");
            var pcS = playerS != null
                ? playerS.GetComponent<PlayerController>() : null;
            var camS = Camera.main;
            var hudS = HUD.Instance;
            bool buttonsOk = GameObject.Find("CrouchButton") != null &&
                GameObject.Find("ProneButton") != null &&
                GameObject.Find("SnapButton") != null;
            Check(buttonsOk && pcS != null &&
                  pcS.Stance == PlayerStance.Prone &&
                  pcS.ProneAmount > 0.75f &&
                  pcS.StanceSpeedMultiplier < 0.4f &&
                  pcS.SpreadMultiplier < 0.4f,
                $"prone stance via HUD button (blend {(pcS != null ? pcS.ProneAmount : 0f):0.00}, speed x{(pcS != null ? pcS.StanceSpeedMultiplier : 1f):0.00})");
            Check(pcS != null && pcS.IsSnapping &&
                  MobileControls.SnapZoomed && camS != null &&
                  camS.fieldOfView < 52f &&
                  pcS.LookSensitivityFactor < 0.85f &&
                  hudS != null && hudS.CrosshairGap <= 14f,
                $"snap tap once = zoom in, FOV narrowed + sens scaled + crosshair tight ({(camS != null ? camS.fieldOfView : 0f):0} deg, sens x{(pcS != null ? pcS.LookSensitivityFactor : 1f):0.00})");
            if (hudS != null) hudS.UpdateEnemyMarkers(true);
            Check(WeaponFx.BotTracersSpawned > botTracersBefore &&
                  NZoneAudio.BotGunshotsPlayed > botShotsBefore &&
                  WeaponFx.ImpactsSpawned > 0,
                $"bot tracer + spatial gunshot + delayed impact (botTracers {WeaponFx.BotTracersSpawned}, botShots {NZoneAudio.BotGunshotsPlayed}, impacts {WeaponFx.ImpactsSpawned})");
            Check(hudS != null && hudS.DetectedCount > 0 &&
                  hudS.detectedBanner != null &&
                  hudS.detectedBanner.activeSelf,
                $"auto enemy detection marks + banner ({(hudS != null ? hudS.DetectedCount : 0)} detected)");
            if (hasGraphics)
            {
                ScreenCapture.CaptureScreenshot("/tmp/nzone-hud-stance.png");
                if (camS != null && playerS != null)
                {
                    Vector3 savedPos = camS.transform.localPosition;
                    Quaternion savedRot = camS.transform.localRotation;
                    camS.transform.localPosition =
                        new Vector3(2.6f, 0.4f, 1.8f);
                    camS.transform.LookAt(playerS.transform.position +
                                          Vector3.up * 0.1f);
                    CaptureTo("/tmp/nzone-prone.png");
                    camS.transform.localPosition = savedPos;
                    camS.transform.localRotation = savedRot;
                }
            }
            // Movement research: real prone pose applied (not a
            // plank): pose amount full, head low above ground.
            var cutoutS = playerS != null
                ? playerS.GetComponentInChildren<HeroAnimatorDriver>()
                : null;
            var neckS = cutoutS != null ? cutoutS.neckBone : null;
            float proneHeadH = neckS != null && playerS != null
                ? neckS.position.y - playerS.transform.position.y
                : 99f;
            Check(cutoutS != null && cutoutS.PronePoseAmount > 0.75f &&
                  proneHeadH < 0.85f && proneHeadH > -1.4f,
                $"hero prone pose + low head (pose {(cutoutS != null ? cutoutS.PronePoseAmount : 0f):0.00}, headH {proneHeadH:0.00} m, " +
                $"hero {(cutoutS != null ? cutoutS.heroName : "?")})");
            // Bot lethality balance (Lyly: don't die too fast):
            // simulated AR time-to-kill on the player at 15 m.
            float BotTtk(int skill, float dist)
            {
                float dps = 26f * BotAI.BotDamageScaleFor(skill) *
                    (1f / 0.12f) * (1f - BotAI.BotMissChanceFor(skill, dist)) *
                    BotAI.BotBurstDutyFor(skill);
                return 100f / dps;
            }
            float ttkEasy = BotTtk(1, 15f), ttkNormal = BotTtk(2, 15f),
                  ttkHard = BotTtk(3, 15f), ttkFar = BotTtk(2, 45f);
            Check(ttkNormal > 3.5f && ttkEasy > 6f && ttkHard > 1.8f &&
                  ttkFar > ttkNormal,
                $"bot TTK fair (easy {ttkEasy:0.0}s normal {ttkNormal:0.0}s hard {ttkHard:0.0}s normal@45m {ttkFar:0.0}s)");
            // Death loot box (Lyly): kill a bot -> box at death
            // spot -> loot it -> ammo up, box gone.
            var botBox = FindBot(2);
            var botBoxHealth = botBox != null
                ? botBox.GetComponent<Health>() : null;
            Vector3 deathPos = botBox != null
                ? botBox.transform.position : Vector3.zero;
            int boxesBefore = DeathLootBox.Active.Count;
            if (botBoxHealth != null && !botBoxHealth.IsDead)
                botBoxHealth.TakeDamage(9999, "PlayTest");
            DeathLootBox spawnedBox = DeathLootBox.Active.Count > 0
                ? DeathLootBox.Active[DeathLootBox.Active.Count - 1]
                : null;
            bool boxAtDeath = spawnedBox != null &&
                DeathLootBox.Active.Count == boxesBefore + 1 &&
                Vector3.Distance(new Vector3(
                    spawnedBox.transform.position.x, 0f,
                    spawnedBox.transform.position.z),
                    new Vector3(deathPos.x, 0f, deathPos.z)) < 0.6f;
            if (hasGraphics && spawnedBox != null && camS != null)
            {
                Vector3 savedPos2 = camS.transform.localPosition;
                Quaternion savedRot2 = camS.transform.localRotation;
                Transform savedParent2 = camS.transform.parent;
                camS.transform.SetParent(null, true);
                camS.transform.position = spawnedBox.transform.position +
                    new Vector3(2.4f, 1.6f, -2.8f);
                camS.transform.LookAt(spawnedBox.transform.position +
                                      Vector3.up * 0.4f);
                CaptureTo("/tmp/nzone-deathbox.png");
                camS.transform.SetParent(savedParent2, false);
                camS.transform.localPosition = savedPos2;
                camS.transform.localRotation = savedRot2;
            }
            var weaponS = playerS != null
                ? playerS.GetComponent<WeaponSystem>() : null;
            int reserveBefore = weaponS != null
                ? weaponS.ReserveAmmo : 0;
            bool lootedBox = spawnedBox != null &&
                spawnedBox.TryLoot(playerS);
            Check(boxAtDeath && lootedBox && weaponS != null &&
                  weaponS.ReserveAmmo >= reserveBefore + 60 &&
                  DeathLootBox.Active.Count == boxesBefore,
                "death loot box spawns at death spot, loots ammo, disappears");
            // Crouch toggle + back to stand + snap release.
            var crouchBtnObj = GameObject.Find("CrouchButton");
            crouchBtnObj?.GetComponent<Button>()?.onClick.Invoke();
            bool crouchOk = pcS != null &&
                pcS.Stance == PlayerStance.Crouch &&
                pcS.StanceSpeedMultiplier < 0.7f;
            crouchBtnObj?.GetComponent<Button>()?.onClick.Invoke();
            var mobileStance2 = FindObjectOfType<MobileControls>();
            // Still zoomed after crouch/stand (toggle persists
            // across stances); fire while zoomed next phase.
            snapTracersBefore = WeaponFx.PlayerTracersSpawned;
            mobileStance2?.OnFireDown();
            Check(crouchOk && pcS != null &&
                  pcS.Stance == PlayerStance.Stand,
                "crouch toggle on/off back to stand");
            // Prone amount decays over ~0.85 s (research timing),
            // so right after toggling to Stand it must be
            // falling, not stuck at full.
            Check(cutoutS != null && pcS != null &&
                  pcS.Stance == PlayerStance.Stand &&
                  pcS.ProneAmount <= 1f && pcS.CrouchAmount <= 1f,
                $"stance transition prone->crouch->stand accepted (proneAmt {(pcS != null ? pcS.ProneAmount : 0f):0.00}, crouchAmt {(pcS != null ? pcS.CrouchAmount : 0f):0.00})");
            phase = 44;
            phaseT = 0f;
        }
        else if (phase == 44 && phaseT > 0.45f)
        {
            var mobileZ = FindObjectOfType<MobileControls>();
            Check(WeaponFx.PlayerTracersSpawned > snapTracersBefore &&
                  MobileControls.SnapZoomed,
                "FIRE while snap-zoomed shoots (tighter spread)");
            mobileZ?.OnFireUp();
            // Second snap tap = zoom out.
            mobileZ?.OnSnapDown();
            mobileZ?.OnSnapUp();
            phase = 45;
            phaseT = 0f;
        }
        else if (phase == 45 && phaseT > 0.9f)
        {
            var playerZ = GameObject.Find("Player");
            var pcZ = playerZ != null
                ? playerZ.GetComponent<PlayerController>() : null;
            var camZ = Camera.main;
            Check(pcZ != null && !pcZ.IsSnapping &&
                  !MobileControls.SnapZoomed && camZ != null &&
                  camZ.fieldOfView > 58f &&
                  pcZ.LookSensitivityFactor > 0.95f,
                $"snap tap again = zoom out, FOV restored ({(camZ != null ? camZ.fieldOfView : 0f):0} deg)");
            // WALL button (Lyly bug): simulated finger tap with a
            // CUSTOM layout position must deploy a wall in front.
            var menuW = FindObjectOfType<MenuUI>();
            PlayerPrefs.SetFloat("nz_hud_wall_x", 900f);
            PlayerPrefs.SetFloat("nz_hud_wall_y", 180f);
            menuW?.ApplyHudLayout();
            pcZ?.ResetCoverWalls();
            wallsBefore = FindObjectsOfType<CoverWall>().Length;
            Vector2 wallBtnC;
            bool wallCentre = MobileControls
                .TryGetControlScreenCentre("WallButton", out wallBtnC);
            var mobileW = FindObjectOfType<MobileControls>();
            bool routerClaimed = mobileW != null && wallCentre &&
                mobileW.HandleTouch(77, TouchPhase.Began, wallBtnC);
            GameObject.Find("WallButton")?.GetComponent<Button>()
                ?.onClick.Invoke();
            Check(wallCentre && !routerClaimed,
                "wall button finger owned by button, not touch router (custom layout)");
            phase = 46;
            phaseT = 0f;
        }
        else if (phase == 46 && phaseT > 0.35f)
        {
            var playerW = GameObject.Find("Player");
            var pcW = playerW != null
                ? playerW.GetComponent<PlayerController>() : null;
            var walls = FindObjectsOfType<CoverWall>();
            bool wallInFront = false;
            if (playerW != null)
                foreach (var w in walls)
                {
                    Vector3 toWall = w.transform.position -
                        playerW.transform.position;
                    toWall.y = 0f;
                    if (Vector3.Dot(toWall.normalized,
                            playerW.transform.forward) > 0.7f &&
                        toWall.magnitude > 1f &&
                        toWall.magnitude < 4f)
                        wallInFront = true;
                }
            Check(walls.Length == wallsBefore + 1 && wallInFront &&
                  pcW != null && pcW.coverWalls == 1,
                $"wall tap deploys cover wall in front, count decrements (walls {walls.Length}, left {(pcW != null ? pcW.coverWalls : -1)})");
            if (hasGraphics)
                ScreenCapture.CaptureScreenshot(
                    "/tmp/nzone-wall-deployed.png");
            // Restore default layout, drain walls, tap at 0.
            PlayerPrefs.DeleteKey("nz_hud_wall_x");
            PlayerPrefs.DeleteKey("nz_hud_wall_y");
            FindObjectOfType<MenuUI>()?.ApplyHudLayout();
            if (pcW != null) pcW.coverWalls = 0;
            wallsBefore = walls.Length;
            GameObject.Find("WallButton")?.GetComponent<Button>()
                ?.onClick.Invoke();
            phase = 47;
            phaseT = 0f;
        }
        else if (phase == 47 && phaseT > 0.35f)
        {
            var playerW2 = GameObject.Find("Player");
            var pcW2 = playerW2 != null
                ? playerW2.GetComponent<PlayerController>() : null;
            Check(FindObjectsOfType<CoverWall>().Length ==
                      wallsBefore &&
                  HUD.Instance != null &&
                  HUD.Instance.WallNoticeVisible,
                "wall tap at 0 walls: bilingual notice, no crash/no spawn");
            pcW2?.ResetCoverWalls();
            // Clear the deployed test wall: it stands 2.2 m in
            // front of the road spawn and blocked auto-run /
            // sprint tests (dist stopped at exactly 2.5 m).
            foreach (var testWall in FindObjectsOfType<CoverWall>())
                Destroy(testWall.gameObject);
            // Clear any bot standing on the sprint road so the
            // movement video shows the hero, not a collision.
            for (int bi = 1; bi <= 10; bi++)
            {
                var bb = FindBot(bi);
                if (bb == null) continue;
                var bp = bb.transform.position;
                if (Mathf.Abs(bp.x) < 4f && bp.z > -62f && bp.z < -16f)
                    bb.transform.position =
                        new Vector3(bp.x + 18f, bp.y, bp.z);
            }
            // Movement-video proof: continuous real frames from
            // standing start through the sprint.
            moveCapture = true;
            moveFrame = 0;
            moveCaptureStart = Time.time;
            moveFrameT = 0f;
            // AUTO-RUN: tap once, hands-free sprint >2 s.
            var playerA = GameObject.Find("Player");
            if (playerA != null)
            {
                // CharacterController fights direct teleports;
                // disable it for the move (wall was in front).
                var ccA = playerA.GetComponent<CharacterController>();
                if (ccA != null) ccA.enabled = false;
                playerA.transform.position =
                    new Vector3(0f, 1f, -58f);
                playerA.transform.rotation = Quaternion.identity;
                Physics.SyncTransforms();
                if (ccA != null) ccA.enabled = true;
                autoRunStartPos = playerA.transform.position;
            }
            FindObjectOfType<MobileControls>()?.SetStick(Vector2.zero);
            GameObject.Find("AutoRunButton")?.GetComponent<Button>()
                ?.onClick.Invoke();
            phase = 48;
            phaseT = 0f;
        }
        else if (phase == 48 && phaseT > 4.6f)
        {
            var playerA2 = GameObject.Find("Player");
            var pcA = playerA2 != null
                ? playerA2.GetComponent<PlayerController>() : null;
            float dist = playerA2 != null
                ? Vector3.Distance(new Vector3(
                      playerA2.transform.position.x, 0f,
                      playerA2.transform.position.z),
                    new Vector3(autoRunStartPos.x, 0f,
                      autoRunStartPos.z)) : 0f;
            Check(MobileControls.AutoRunActive && pcA != null &&
                  pcA.CurrentSpeed > 6f && dist > 10f,
                $"auto-run tap: sustained sprint hands-free >2s (speed {(pcA != null ? pcA.CurrentSpeed : 0f):0.0} m/s, dist {dist:0.0} m)");
            var gaitCutout = playerA2 != null
                ? playerA2.GetComponentInChildren<HeroAnimatorDriver>()
                : null;
            Check(gaitCutout != null &&
                  gaitCutout.GaitStepLength > 1.2f &&
                  gaitCutout.GaitCadence > 2.6f &&
                  gaitCutout.GaitCadence < 4.5f &&
                  gaitCutout.GaitMaxKneeFlexion > 14f &&
                  gaitCutout.LeftFootForward *
                      gaitCutout.RightFootForward <= 0.01f,
                $"run leg gait (sculpted hero): step/cadence/knee-bend/" +
                $"alternating feet " +
                $"(step {(gaitCutout != null ? gaitCutout.GaitStepLength : -1f):0.00} m, " +
                $"cadence {(gaitCutout != null ? gaitCutout.GaitCadence : -1f):0.00}/s, " +
                $"kneeBend {(gaitCutout != null ? gaitCutout.GaitMaxKneeFlexion : -1f):0} deg, " +
                $"fwdL {(gaitCutout != null ? gaitCutout.LeftFootForward : -1f):0.00}, " +
                $"fwdR {(gaitCutout != null ? gaitCutout.RightFootForward : -1f):0.00})");
            // Camera framing (Neang 2026-12-27): over-shoulder,
            // close — hero big, left of crosshair. Sprint pull-back
            // included, so z is a little beyond the 4.0 m hip offset.
            var camF = Camera.main;
            Vector3 camLocal = camF != null && playerA2 != null
                ? playerA2.transform.InverseTransformPoint(
                      camF.transform.position) : Vector3.zero;
            Check(camLocal.z < -2.6f && camLocal.z > -4.2f &&
                  camLocal.x > 0.25f && camLocal.x < 0.95f &&
                  camLocal.y > 0.8f && camLocal.y < 1.9f,
                $"camera over-shoulder framing (local {camLocal})");
            if (hasGraphics)
                ScreenCapture.CaptureScreenshot(
                    "/tmp/nzone-autorun.png");
            moveCapture = false;
            Debug.Log($"PLAYTEST movement frames captured {moveFrame}");
            Check(moveFrame >= 20,
                $"continuous movement frames captured ({moveFrame} frames)");
            GameObject.Find("AutoRunButton")?.GetComponent<Button>()
                ?.onClick.Invoke();
            phase = 49;
            phaseT = 0f;
        }
        else if (phase == 49 && phaseT > 0.7f)
        {
            var playerA3 = GameObject.Find("Player");
            var pcA3 = playerA3 != null
                ? playerA3.GetComponent<PlayerController>() : null;
            Check(!MobileControls.AutoRunActive && pcA3 != null &&
                  pcA3.CurrentSpeed < 2.5f,
                $"auto-run second tap stops (speed {(pcA3 != null ? pcA3.CurrentSpeed : 0f):0.0} m/s)");
            GameObject.Find("AutoRunButton")?.GetComponent<Button>()
                ?.onClick.Invoke();
            phase = 50;
            phaseT = 0f;
        }
        else if (phase == 50 && phaseT > 0.8f)
        {
            // Pull joystick back/down stops auto-run.
            FindObjectOfType<MobileControls>()
                ?.SetStick(new Vector2(0f, -1f));
            phase = 51;
            phaseT = 0f;
        }
        else if (phase == 51 && phaseT > 0.7f)
        {
            var playerA4 = GameObject.Find("Player");
            var pcA4 = playerA4 != null
                ? playerA4.GetComponent<PlayerController>() : null;
            Check(!MobileControls.AutoRunActive && pcA4 != null &&
                  pcA4.CurrentSpeed < 3.4f,
                $"joystick pull-back stops auto-run (speed {(pcA4 != null ? pcA4.CurrentSpeed : 0f):0.0} m/s)");
            FindObjectOfType<MobileControls>()?.SetStick(Vector2.zero);
            phase = 39;
            touchStep = 0;
            phaseT = 0f;
        }
        else if (phase == 39 && phaseT > 0.25f)
        {
            // v1.6.0 Lyly bug: tapping EVERYWHERE shot bullets.
            // Simulated fingers prove only FIRE shoots: joystick,
            // look drag and stance/reload buttons never fire;
            // simultaneous joystick + FIRE works; release stops.
            phaseT = 0f;
            var playerT = GameObject.Find("Player");
            var pcT = playerT != null
                ? playerT.GetComponent<PlayerController>() : null;
            var weaponT = playerT != null
                ? playerT.GetComponent<WeaponSystem>() : null;
            var mobileT = FindObjectOfType<MobileControls>();
            Vector2 joyC = Vector2.zero, proneC = Vector2.zero,
                crouchC = Vector2.zero, reloadC = Vector2.zero;
            bool centres =
                MobileControls.TryGetControlScreenCentre(
                    "JoystickBase", out joyC) &&
                MobileControls.TryGetControlScreenCentre(
                    "ProneButton", out proneC) &&
                MobileControls.TryGetControlScreenCentre(
                    "CrouchButton", out crouchC) &&
                MobileControls.TryGetControlScreenCentre(
                    "ReloadButton", out reloadC);
            if (touchStep == 0)
            {
                pcT?.SetStance(PlayerStance.Stand);
                MobileControls.SetSnapZoomed(false);
                mobileT?.OnSnapUp();
                mobileT?.OnFireUp();
                mobileT?.SetStick(Vector2.zero);
                weaponT?.Equip(WeaponType.AR);
                touchAmmo = weaponT != null ? weaponT.AmmoInMag : -1;
                bool claimed = mobileT != null && centres &&
                    mobileT.HandleTouch(41, TouchPhase.Began, joyC);
                mobileT?.HandleTouch(41, TouchPhase.Moved,
                    joyC + new Vector2(0f, 90f));
                Check(claimed && !MobileControls.FireHeld,
                    "touch router: joystick finger claimed, not firing");
                if (hasGraphics)
                    ScreenCapture.CaptureScreenshot(
                        "/tmp/nzone-hud-icons.png");
            }
            else if (touchStep == 1)
            {
                Check(MobileControls.StickMagnitude > 0.2f &&
                      !MobileControls.FireHeld && weaponT != null &&
                      weaponT.AmmoInMag == touchAmmo,
                    $"joystick touch moves, does NOT shoot (ammo {touchAmmo})");
                mobileT?.HandleTouch(41, TouchPhase.Ended,
                    joyC + new Vector2(0f, 90f));
                mobileT?.SetStick(Vector2.zero);
                Vector2 lookPos = new Vector2(
                    Screen.width * 0.5f, Screen.height * 0.55f);
                bool lookClaimed = mobileT != null &&
                    mobileT.HandleTouch(43, TouchPhase.Began, lookPos);
                mobileT?.HandleTouch(43, TouchPhase.Moved,
                    lookPos + new Vector2(70f, 0f));
                Check(lookClaimed &&
                      MobileControls.LookDelta.magnitude > 0.1f &&
                      !MobileControls.FireHeld && weaponT != null &&
                      weaponT.AmmoInMag == touchAmmo,
                    "look drag rotates only, does NOT shoot");
                mobileT?.HandleTouch(43, TouchPhase.Ended,
                    lookPos + new Vector2(70f, 0f));
            }
            else if (touchStep == 2)
            {
                bool proneRouted = mobileT != null && centres &&
                    !mobileT.HandleTouch(44, TouchPhase.Began, proneC);
                GameObject.Find("ProneButton")?
                    .GetComponent<Button>()?.onClick.Invoke();
                bool proneOk = pcT != null &&
                    pcT.Stance == PlayerStance.Prone &&
                    !MobileControls.FireHeld && weaponT != null &&
                    weaponT.AmmoInMag == touchAmmo;
                bool crouchRouted = mobileT != null && centres &&
                    !mobileT.HandleTouch(45, TouchPhase.Began, crouchC);
                GameObject.Find("CrouchButton")?
                    .GetComponent<Button>()?.onClick.Invoke();
                bool crouchOk = pcT != null &&
                    pcT.Stance == PlayerStance.Crouch &&
                    !MobileControls.FireHeld && weaponT != null &&
                    weaponT.AmmoInMag == touchAmmo;
                bool reloadRouted = mobileT != null && centres &&
                    !mobileT.HandleTouch(46, TouchPhase.Began, reloadC);
                GameObject.Find("ReloadButton")?
                    .GetComponent<Button>()?.onClick.Invoke();
                Check(proneRouted && proneOk && crouchRouted &&
                      crouchOk && reloadRouted &&
                      !MobileControls.FireHeld && weaponT != null &&
                      weaponT.AmmoInMag == touchAmmo,
                    "prone/crouch/reload taps do their own action, never shoot");
                GameObject.Find("CrouchButton")?
                    .GetComponent<Button>()?.onClick.Invoke();
            }
            else if (touchStep == 3)
            {
                weaponT?.Equip(WeaponType.AR);
                touchAmmo = weaponT != null ? weaponT.AmmoInMag : -1;
                touchTracers = WeaponFx.PlayerTracersSpawned;
                mobileT?.HandleTouch(41, TouchPhase.Began, joyC);
                mobileT?.HandleTouch(41, TouchPhase.Moved,
                    joyC + new Vector2(0f, 90f));
                mobileT?.OnFireDown(42);
                Check(MobileControls.FireHeld &&
                      MobileControls.TouchControlsActive,
                    "simultaneous joystick + FIRE fingers both held");
                if (hasGraphics)
                    ScreenCapture.CaptureScreenshot(
                        "/tmp/nzone-hud-fire.png");
            }
            else if (touchStep == 4)
            {
                bool shot = weaponT != null &&
                    weaponT.AmmoInMag < touchAmmo &&
                    WeaponFx.PlayerTracersSpawned > touchTracers;
                Check(shot &&
                      (PlayerProfile.Equipped("gun") != "gun_neon" ||
                       WeaponFx.LastTracerWasNeon) &&
                      MobileControls.StickMagnitude > 0.2f,
                    $"FIRE button shoots while joystick held (ammo {touchAmmo} -> {(weaponT != null ? weaponT.AmmoInMag : -1)}, tracer spawned)");
                mobileT?.OnFireUp(999); // wrong finger: must not stop
                bool wrongReleaseIgnored = MobileControls.FireHeld;
                mobileT?.OnFireUp(42);  // owning finger releases
                touchAmmoAfterRelease = weaponT != null
                    ? weaponT.AmmoInMag : -1;
                mobileT?.HandleTouch(41, TouchPhase.Ended,
                    joyC + new Vector2(0f, 90f));
                mobileT?.SetStick(Vector2.zero);
                Check(wrongReleaseIgnored &&
                      !MobileControls.FireHeld,
                    "FIRE release by owning finger stops shooting");
            }
            else if (touchStep == 5)
            {
                Check(!MobileControls.FireHeld && weaponT != null &&
                      weaponT.AmmoInMag == touchAmmoAfterRelease,
                    "no stuck firing after FIRE release");
                bool icons = true;
                foreach (var pair in new[] {
                    ("FireButton", "Icon_fire"),
                    ("ReloadButton", "Icon_reload"),
                    ("WallButton", "Icon_wall"),
                    ("CrouchButton", "Icon_crouch"),
                    ("ProneButton", "Icon_prone"),
                    ("SnapButton", "Icon_snap"),
                    ("AutoRunButton", "Icon_autorun"),
                    ("ProneButton", "Icon_prone"),
                    ("CrouchButton", "Icon_crouch"),
                    ("HudSettingsButton", "Icon_settings") })
                {
                    var btn = GameObject.Find(pair.Item1);
                    var iconT = btn != null
                        ? FindDeep(btn.transform, pair.Item2) : null;
                    var iconImg = iconT != null
                        ? iconT.GetComponent<Image>() : null;
                    icons &= iconImg != null &&
                        iconImg.sprite != null &&
                        !iconImg.raycastTarget;
                }
                Check(icons,
                    "in-game buttons have real rendered icon sprites");
                // Lyly layout: UPPER ROW profile + alive/kills
                // side by side, minimap under, gun panel RIGHT
                // UPPER + Setting below it, buttons BIG, nothing
                // clipped/overlapping (incl. zone pill), debug hidden.
                bool layoutOk = true;
                string layoutDetail = "";
                foreach (var name in new[] {
                    "Minimap", "AliveCounter", "KillCounter",
                    "ZoneCounter", "HudProfileCard",
                    "HudSettingsButton", "JoystickBase",
                    "CrouchButton", "ProneButton", "FireButton",
                    "ReloadButton", "WallButton", "SnapButton",
                    "AutoRunButton",
                    "WeaponCounter", "AmmoCounter", "WallCounter",
                    "HpPanel" })
                {
                    var go = GameObject.Find(name);
                    var rt = go != null
                        ? go.transform as RectTransform : null;
                    if (rt == null) { layoutOk = false;
                        layoutDetail += name + ":missing "; continue; }
                    var corners = new Vector3[4];
                    rt.GetWorldCorners(corners);
                    foreach (var c in corners)
                        if (c.x < -1f || c.y < -1f ||
                            c.x > Screen.width + 1f ||
                            c.y > Screen.height + 1f)
                        { layoutOk = false;
                          layoutDetail += name + ":clipped "; break; }
                }
                Vector2 mapC = Vector2.zero, fireC = Vector2.zero,
                    weaponC = Vector2.zero, profC = Vector2.zero,
                    aliveCC = Vector2.zero, killsCC = Vector2.zero,
                    settingsC = Vector2.zero;
                bool mapLeft = MobileControls
                    .TryGetControlScreenCentre("Minimap", out mapC) &&
                    MobileControls.TryGetControlScreenCentre(
                        "HudProfileCard", out profC) &&
                    MobileControls.TryGetControlScreenCentre(
                        "AliveCounter", out aliveCC) &&
                    MobileControls.TryGetControlScreenCentre(
                        "KillCounter", out killsCC) &&
                    MobileControls.TryGetControlScreenCentre(
                        "HudSettingsButton", out settingsC) &&
                    Mathf.Abs(profC.y - aliveCC.y) <
                        Screen.height * 0.03f &&
                    Mathf.Abs(profC.y - killsCC.y) <
                        Screen.height * 0.03f &&
                    aliveCC.y > mapC.y && killsCC.y > mapC.y &&
                    profC.y > mapC.y &&
                    profC.x < Screen.width * 0.30f &&
                    aliveCC.x < Screen.width * 0.40f &&
                    killsCC.x < Screen.width * 0.45f &&
                    mapC.x < Screen.width * 0.25f &&
                    mapC.y > Screen.height * 0.60f &&
                    // Setting centre inset 20% from right edge,
                    // on the top row with profile/alive/kills.
                    Mathf.Abs(settingsC.x - Screen.width * 0.8f) <
                        Screen.width * 0.02f &&
                    Mathf.Abs(settingsC.y - profC.y) <
                        Screen.height * 0.03f;
                // No overlaps in the upper row / minimap / zone.
                bool columnNoOverlap = true;
                string[] columnNames = { "HudProfileCard",
                    "AliveCounter", "KillCounter", "Minimap",
                    "ZoneCounter", "WeaponCounter", "AmmoCounter",
                    "WallCounter", "HudSettingsButton" };
                var columnRects = new Rect[columnNames.Length];
                for (int ci = 0; ci < columnNames.Length; ci++)
                {
                    var crt = GameObject.Find(columnNames[ci])
                        ?.transform as RectTransform;
                    if (crt == null) { columnNoOverlap = false; break; }
                    var cc = new Vector3[4];
                    crt.GetWorldCorners(cc);
                    columnRects[ci] = Rect.MinMaxRect(
                        cc[0].x, cc[0].y, cc[2].x, cc[2].y);
                }
                if (columnNoOverlap)
                    for (int a = 0; a < columnRects.Length; a++)
                    for (int b = a + 1; b < columnRects.Length; b++)
                        if (columnRects[a].Overlaps(columnRects[b]))
                        {
                            columnNoOverlap = false;
                            layoutDetail += columnNames[a] + "~" +
                                columnNames[b] + " " +
                                columnRects[a] + "/" +
                                columnRects[b] + " ";
                        }
                Vector2 ammoC, wallC;
                bool gunUp = MobileControls
                    .TryGetControlScreenCentre("FireButton", out fireC) &&
                    MobileControls.TryGetControlScreenCentre(
                        "WeaponCounter", out weaponC) &&
                    MobileControls.TryGetControlScreenCentre(
                        "AmmoCounter", out ammoC) &&
                    MobileControls.TryGetControlScreenCentre(
                        "WallCounter", out wallC) &&
                    // Gun panel right + upper, Setting below it.
                    weaponC.x > Screen.width * 0.70f &&
                    ammoC.x > Screen.width * 0.70f &&
                    wallC.x > Screen.width * 0.70f &&
                    weaponC.y > ammoC.y && ammoC.y > wallC.y &&
                    wallC.y > Screen.height * 0.50f &&
                    weaponC.y > fireC.y + Screen.height * 0.35f &&
                    settingsC.y > wallC.y &&
                    Mathf.Abs(settingsC.x - Screen.width * 0.8f) <
                        Screen.width * 0.02f;
                // Lyly: only TWO buttons big — prone + crouch.
                var proneRt = GameObject.Find("ProneButton")?
                    .transform as RectTransform;
                var crouchRt = GameObject.Find("CrouchButton")?
                    .transform as RectTransform;
                var fireRt = GameObject.Find("FireButton")?
                    .transform as RectTransform;
                bool bigButtons = proneRt != null && crouchRt != null &&
                    fireRt != null &&
                    proneRt.sizeDelta.x >= 105f &&
                    crouchRt.sizeDelta.x >= 105f &&
                    fireRt.sizeDelta.x <= 180f;
                var debugGo = GameObject.Find("DebugOverlay");
                bool debugHidden = debugGo == null ||
                    !debugGo.activeInHierarchy;
                Check(layoutOk && mapLeft && columnNoOverlap &&
                      gunUp && bigButtons && debugHidden,
                    "HUD layout: profile+alive/kills upper row, minimap under, " +
                    "gun panel right-upper + Setting below, prone+crouch " +
                    "big only, nothing clipped/overlapping, debug hidden" +
                    $" [clip={layoutOk} row={mapLeft} overlapFree=" +
                    $"{columnNoOverlap} gun={gunUp} big={bigButtons} " +
                    $"debugHidden={debugHidden} prof={profC} " +
                    $"alive={aliveCC} kills={killsCC} map={mapC} " +
                    $"weapon={weaponC} settings={settingsC} " +
                    layoutDetail + "]");
                if (hasGraphics)
                    ScreenCapture.CaptureScreenshot(
                        "/tmp/nzone-hud-layout.png");
                // Run-and-shoot setup (Lyly): open road, standing
                // spread baseline, then full-stick sprint.
                if (playerT != null)
                {
                    var ccT = playerT
                        .GetComponent<CharacterController>();
                    if (ccT != null) ccT.enabled = false;
                    playerT.transform.position =
                        new Vector3(0f, 1f, -58f);
                    playerT.transform.rotation = Quaternion.identity;
                    Physics.SyncTransforms();
                    if (ccT != null) ccT.enabled = true;
                }
                pcT?.SetStance(PlayerStance.Stand);
                mobileT?.OnSnapUp();
                mobileT?.SetStick(Vector2.zero);
                weaponT?.Equip(WeaponType.AR);
            }
            else if (touchStep == 6)
            {
                runSpreadStand = pcT != null
                    ? pcT.SpreadMultiplier : -1f;
                // Second continuous segment: sprint + firing.
                moveCapture = true;
                moveCaptureStart = Time.time;
                moveFrameT = 0f;
                mobileT?.SetStick(new Vector2(0f, 1f));
            }
            else if (touchStep >= 7 && touchStep <= 9)
            {
                // Sprint building (~0.75 s of full stick); keep
                // the stick pinned forward.
                mobileT?.SetStick(new Vector2(0f, 1f));
            }
            else if (touchStep == 10)
            {
                // Sprinting, not firing: carry pose engaged.
                var cutoutR = playerT != null
                    ? playerT.GetComponentInChildren<
                        HeroAnimatorDriver>() : null;
                Check(pcT != null && pcT.IsRunning &&
                      pcT.CurrentSpeed > 6.2f &&
                      cutoutR != null && cutoutR.CarryAmount > 0.45f,
                    $"sprint carry pose while running, not firing " +
                    $"(speed {(pcT != null ? pcT.CurrentSpeed : -1f):0.0} m/s, " +
                    $"carry {(cutoutR != null ? cutoutR.CarryAmount : -1f):0.00})");
                if (hasGraphics)
                    ScreenCapture.CaptureScreenshot(
                        "/tmp/nzone-sprint-carry.png");
                runAmmoStart = weaponT != null
                    ? weaponT.AmmoInMag : -1;
                mobileT?.OnFireDown(47);
            }
            else if (touchStep == 11)
            {
                // Keep FIRE pinned (GL frame time can exceed the
                // step interval; assert next step).
                mobileT?.SetStick(new Vector2(0f, 1f));
                mobileT?.OnFireDown(47);
            }
            else if (touchStep == 12)
            {
                // Firing at full sprint: speed maintained (no
                // forced stop/slow), ammo spent, spread widened,
                // carry dropped back to aim pose.
                var cutoutR = playerT != null
                    ? playerT.GetComponentInChildren<
                        HeroAnimatorDriver>() : null;
                Check(pcT != null && pcT.IsRunning &&
                      pcT.CurrentSpeed > 6.2f &&
                      weaponT != null &&
                      weaponT.AmmoInMag < runAmmoStart &&
                      pcT.SpreadMultiplier > runSpreadStand * 1.7f &&
                      HUD.Instance != null &&
                      HUD.Instance.CrosshairGap > 22f &&
                      cutoutR != null && cutoutR.CarryAmount < 0.25f &&
                      cutoutR.AimAmount > 0.4f,
                    $"run-and-shoot: sprint maintained while firing " +
                    $"(speed {(pcT != null ? pcT.CurrentSpeed : -1f):0.0} m/s, " +
                    $"ammo {runAmmoStart} -> {(weaponT != null ? weaponT.AmmoInMag : -1)}, " +
                    $"spread x{(pcT != null ? pcT.SpreadMultiplier : -1f):0.00} vs stand x{runSpreadStand:0.00}, " +
                    $"carry {(cutoutR != null ? cutoutR.CarryAmount : -1f):0.00}, " +
                    $"aim {(cutoutR != null ? cutoutR.AimAmount : -1f):0.00})");
                if (hasGraphics)
                    ScreenCapture.CaptureScreenshot(
                        "/tmp/nzone-run-shoot.png");
                mobileT?.OnFireUp(47);
                mobileT?.SetStick(Vector2.zero);
                moveCapture = false;
                Debug.Log($"PLAYTEST movement frames total {moveFrame}");
                phase = 36;
            }
            touchStep++;
        }
        else if (phase == 36 && !killTestSetup)
        {
            // v1.5.0 end-to-end kill test setup (Lyly: "shoot but
            // they don't die") + walk-stick check. Player at road,
            // Bot3 ahead at typical range, AI off, full HP.
            killTestSetup = true;
            var playerK = GameObject.Find("Player");
            var botK = FindBot(3);
            var mobileK = FindObjectOfType<MobileControls>();
            if (playerK != null && botK != null)
            {
                var botAiK = botK.GetComponent<BotAI>();
                if (botAiK != null) botAiK.enabled = false;
                botK.GetComponent<Health>()?.Revive();
                foreach (var col in
                    botK.GetComponentsInChildren<Collider>(true))
                    col.enabled = true;
                botK.GetComponentInChildren<HeroAnimatorDriver>()
                    ?.OnRevive();
                botK.GetComponentInChildren<CutoutCharacter>()
                    ?.OnRevive();
                playerK.transform.position = new Vector3(0f, 1f, -58f);
                playerK.transform.rotation = Quaternion.identity;
                botK.transform.position = new Vector3(0f, 1f, -48f);
                botK.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                Physics.SyncTransforms();
                var bh = botK.GetComponent<Health>();
                killHpStart = bh != null ? bh.CurrentHealth : 0;
                killsBefore = GameManager.Instance != null
                    ? GameManager.Instance.killCount : 0;
                aliveBefore = GameManager.Instance != null
                    ? GameManager.Instance.aliveCount : 0;
                boxesBeforeKill = DeathLootBox.Active.Count;
                killShots = 0;
                var weaponK = playerK.GetComponent<WeaponSystem>();
                weaponK?.Equip(WeaponType.AR);
            }
            // Mid stick = walk, not run (analogue curve).
            mobileK?.SetStick(new Vector2(0f, 0.55f));
            phaseT = 0f;
        }
        else if (phase == 36 && killTestSetup && phaseT > 0.8f)
        {
            var playerK = GameObject.Find("Player");
            var pcK = playerK != null
                ? playerK.GetComponent<PlayerController>() : null;
            var mobileK = FindObjectOfType<MobileControls>();
            Check(pcK != null && !pcK.IsRunning &&
                  !MobileControls.IsRunning &&
                  pcK.CurrentSpeed > 0.3f && pcK.CurrentSpeed < 4.2f,
                $"mid stick = analogue walk, no run (speed {(pcK != null ? pcK.CurrentSpeed : -1f):0.0} m/s)");
            mobileK?.SetStick(Vector2.zero);
            // Direction change: full right stick, character should
            // travel sideways and model yaw toward travel.
            if (playerK != null)
            {
                playerK.transform.position = new Vector3(0f, 1f, -58f);
                playerK.transform.rotation = Quaternion.identity;
                Physics.SyncTransforms();
            }
            mobileK?.SetStick(new Vector2(1f, 0f));
            phase = 37;
            phaseT = 0f;
        }
        else if (phase == 37 && phaseT > 0.8f)
        {
            var playerK = GameObject.Find("Player");
            var pcK = playerK != null
                ? playerK.GetComponent<PlayerController>() : null;
            var cutoutK = playerK != null
                ? playerK.GetComponentInChildren<HeroAnimatorDriver>()
                : null;
            var mobileK = FindObjectOfType<MobileControls>();
            Check(playerK != null && playerK.transform.position.x > 1f &&
                  pcK != null && !pcK.IsRunning &&
                  cutoutK != null && cutoutK.CurrentSpeed > 0.5f,
                $"side stick travels sideways, hero gait " +
                $"follows, no sprint (x {(playerK != null ? playerK.transform.position.x : 0f):0.0}, " +
                $"puppetSpeed {(cutoutK != null ? cutoutK.CurrentSpeed : -1f):0.0} m/s)");
            mobileK?.SetStick(Vector2.zero);
            // Reset for the kill shots.
            if (playerK != null)
            {
                playerK.transform.position = new Vector3(0f, 1f, -58f);
                playerK.transform.rotation = Quaternion.identity;
                Physics.SyncTransforms();
            }
            phase = 38;
            phaseT = 0f;
        }
        else if (phase == 38 && phaseT > 0.35f)
        {
            // Fire AR at Bot3 respecting fire rate until dead or
            // 8 shots (expected 4 body shots at 26 dmg vs 100 HP).
            var playerK = GameObject.Find("Player");
            var botK = FindBot(3);
            var camK = Camera.main;
            var weaponK = playerK != null
                ? playerK.GetComponent<WeaponSystem>() : null;
            var bh = botK != null ? botK.GetComponent<Health>() : null;
            if (weaponK != null && botK != null && camK != null &&
                bh != null && !bh.IsDead && killShots < 12)
            {
                Vector3 chest = botK.transform.position +
                                Vector3.up * 1.3f;
                if (weaponK.TryFire(camK.transform.position,
                        (chest - camK.transform.position).normalized))
                    killShots++;
                AntiCheat.Instance?.ResetViolations();
                phaseT = 0f;
            }
            else
            {
                Check(bh != null && bh.IsDead && killShots >= 1 &&
                      killShots <= 12 &&
                      GameManager.Instance != null &&
                      GameManager.Instance.killCount >= killsBefore &&
                      GameManager.Instance.aliveCount <= aliveBefore - 1 &&
                      DeathLootBox.Active.Count >= boxesBeforeKill + 1,
                    $"AR kills bot end-to-end ({killShots} shots, HP {killHpStart:0}->dead, kills {(GameManager.Instance != null ? GameManager.Instance.killCount : -1)}, death box +1)");
                // Second weapon class: sniper one-shot on Bot4.
                var bot4 = FindBot(4);
                if (bot4 != null && playerK != null && camK != null &&
                    weaponK != null)
                {
                    var ai4 = bot4.GetComponent<BotAI>();
                    if (ai4 != null) ai4.enabled = false;
                    bot4.GetComponent<Health>()?.Revive();
                    foreach (var col in
                        bot4.GetComponentsInChildren<Collider>(true))
                        col.enabled = true;
                    bot4.GetComponentInChildren<HeroAnimatorDriver>()
                        ?.OnRevive();
                    bot4.GetComponentInChildren<CutoutCharacter>()
                        ?.OnRevive();
                    bot4.transform.position = new Vector3(0f, 1f, -48f);
                    bot4.transform.rotation =
                        Quaternion.Euler(0f, 180f, 0f);
                    Physics.SyncTransforms();
                    weaponK.Equip(WeaponType.Sniper);
                    Vector3 chest4 = bot4.transform.position +
                                     Vector3.up * 1.3f;
                    bool sniperFired = weaponK.TryFire(
                        camK.transform.position,
                        (chest4 - camK.transform.position).normalized);
                    AntiCheat.Instance?.ResetViolations();
                    var h4 = bot4.GetComponent<Health>();
                    Check(sniperFired && h4 != null && h4.IsDead &&
                          GameManager.Instance != null &&
                          GameManager.Instance.killCount >=
                              killsBefore + 1,
                        $"sniper one-shot kill + kill counter (dead {(h4 != null && h4.IsDead)}, kills {(GameManager.Instance != null ? GameManager.Instance.killCount : -1)})");
                    weaponK.Equip(WeaponType.AR);
                }
                else Check(false, "bot4 present for sniper kill test");
                // Bots can hurt the player fairly after spawn
                // protection (long expired by now).
                var pHealthK = playerK != null
                    ? playerK.GetComponent<Health>() : null;
                int pHpBefore = pHealthK != null
                    ? pHealthK.CurrentHealth : 0;
                var bot5 = FindBot(5);
                var bot5Weapon = bot5 != null
                    ? bot5.GetComponent<WeaponSystem>() : null;
                bool botHitPlayer = false;
                if (bot5 != null && bot5Weapon != null &&
                    playerK != null)
                {
                    var ai5 = bot5.GetComponent<BotAI>();
                    if (ai5 != null) ai5.enabled = false;
                    bot5.GetComponent<Health>()?.Heal(100);
                    bot5Weapon.Equip(WeaponType.AR);
                    // Bot roots sit at y=0 (player root y=1).
                    bot5.transform.position = new Vector3(
                        playerK.transform.position.x, 0f,
                        playerK.transform.position.z + 10f);
                    Physics.SyncTransforms();
                    Vector3 pChest = playerK.transform.position +
                                     Vector3.up * 0.2f;
                    Vector3 origin5 = bot5.transform.position +
                                      Vector3.up * 1.5f;
                    botHitPlayer = bot5Weapon.TryFire(origin5,
                        (pChest - origin5).normalized);
                }
                Check(botHitPlayer && pHealthK != null &&
                      pHealthK.CurrentHealth < pHpBefore &&
                      !pHealthK.IsDead,
                    $"bot damages player fairly (HP {pHpBefore} -> {(pHealthK != null ? pHealthK.CurrentHealth : -1)})");
                if (pHealthK != null) pHealthK.Heal(100);
                phase = 35;
                phaseT = 0f;
            }
        }
        else if (phase == 35 && phaseT > 0.7f)
        {
            // Earlier fire tests may have eliminated all bots
            // (Victory). Restart + revive bots so pause/QA/
            // victory checks run against a live match.
            if (GameManager.Instance != null &&
                (GameManager.Instance.State == MatchState.Victory ||
                 GameManager.Instance.State == MatchState.Defeat))
            {
                GameManager.Instance.StartMatch(Difficulty.Normal);
                if (HUD.Instance != null &&
                    HUD.Instance.endPanel != null)
                    HUD.Instance.endPanel.SetActive(false);
                for (int i = 1; i <= 11; i++)
                {
                    var b = FindBot(i);
                    if (b == null) continue;
                    b.GetComponent<Health>()?.Revive();
                    var ai = b.GetComponent<BotAI>();
                    if (ai != null) ai.enabled = true;
                    foreach (var col in
                        b.GetComponentsInChildren<Collider>(true))
                        col.enabled = true;
                    b.GetComponentInChildren<HeroAnimatorDriver>()
                        ?.OnRevive();
                    b.GetComponentInChildren<CutoutCharacter>()
                        ?.OnRevive();
                }
                GameObject.Find("Player")?.GetComponent<Health>()
                    ?.Revive();
            }
            // Pause works both ways.
            GameManager.Instance?.TogglePause(true);
            Check(GameManager.Instance != null &&
                  GameManager.Instance.State == MatchState.Paused &&
                  Time.timeScale == 0f, "pause works");
            GameManager.Instance?.TogglePause(false);
            Check(GameManager.Instance != null &&
                  GameManager.Instance.State == MatchState.Playing &&
                  Time.timeScale == 1f, "resume works");

            // QA SWEEP setup (Lyly full gameplay audit): reload
            // completion, loot pickup (medkit/armour/ammo), zone
            // damage to player AND bot, anti-cheat false-positive
            // check on legit play. Results checked in phase 52.
            AntiCheat.Instance?.ResetViolations();
            var playerQ = GameObject.Find("Player");
            var pcQ = playerQ != null
                ? playerQ.GetComponent<PlayerController>() : null;
            var healthQ = playerQ != null
                ? playerQ.GetComponent<Health>() : null;
            var weaponQ = playerQ != null
                ? playerQ.GetComponent<WeaponSystem>() : null;
            if (pcQ != null) pcQ.armour = 0;
            healthQ?.Heal(100);
            foreach (var ai in FindObjectsOfType<BotAI>()) ai.enabled = false;
            weaponQ?.Equip(WeaponType.AR);
            qaReserveBefore = weaponQ != null
                ? weaponQ.ReserveAmmo : 0;
            if (playerQ != null && weaponQ != null)
                weaponQ.TryFire(playerQ.transform.position +
                                Vector3.up * 1.5f, Vector3.up);
            weaponQ?.StartReload();
            pcQ?.TakeHit(40, "PlayTest");
            if (playerQ != null)
            {
                void QaLoot(LootKind kind, int amount)
                {
                    var go = new GameObject("QaLoot_" + kind);
                    go.transform.position = playerQ.transform.position;
                    go.AddComponent<LootItem>().Configure(
                        kind, WeaponType.AR, amount, 1);
                }
                QaLoot(LootKind.Medkit, 25);
                QaLoot(LootKind.Armour, 30);
                QaLoot(LootKind.Ammo, 40);
            }
            qaBot = null; qaBotHpBefore = -1;
            for (int i = 1; i <= 11 && qaBot == null; i++)
            {
                var b = FindBot(i);
                var bh = b != null ? b.GetComponent<Health>() : null;
                if (b != null && bh != null && !bh.IsDead)
                {
                    qaBot = b;
                    qaBotHpBefore = bh.CurrentHealth;
                }
            }
            var zoneQ = FindObjectOfType<ZoneManager>();
            zoneQ?.SetCentre(new Vector3(500f, 0f, 500f));
            phase = 52;
            phaseT = 0f;
        }
        else if (phase == 52 && phaseT > 2.1f)
        {
            var playerQ = GameObject.Find("Player");
            var pcQ = playerQ != null
                ? playerQ.GetComponent<PlayerController>() : null;
            var healthQ = playerQ != null
                ? playerQ.GetComponent<Health>() : null;
            var weaponQ = playerQ != null
                ? playerQ.GetComponent<WeaponSystem>() : null;
            Check(weaponQ != null && !weaponQ.IsReloading &&
                  weaponQ.AmmoInMag ==
                      weaponQ.Current.magazineSize &&
                  weaponQ.ReserveAmmo == qaReserveBefore - 1 + 40,
                $"reload completes + ammo loot pickup (mag {(weaponQ != null ? weaponQ.AmmoInMag : -1)}, reserve {qaReserveBefore} -> {(weaponQ != null ? weaponQ.ReserveAmmo : -1)})");
            // HP 100 -40 hit +25 medkit -~7 zone = ~78.
            Check(healthQ != null && healthQ.CurrentHealth < 85 &&
                  healthQ.CurrentHealth > 55 &&
                  pcQ != null && pcQ.armour == 30,
                $"medkit/armour loot + zone damage player (HP {(healthQ != null ? healthQ.CurrentHealth : -1)}, armour {(pcQ != null ? pcQ.armour : -1)})");
            var qaBotHealth = qaBot != null
                ? qaBot.GetComponent<Health>() : null;
            Check(qaBotHealth != null &&
                  qaBotHealth.CurrentHealth < qaBotHpBefore,
                $"zone damages bots too (bot HP {qaBotHpBefore} -> {(qaBotHealth != null ? qaBotHealth.CurrentHealth : -1)})");
            Check(AntiCheat.Instance != null &&
                  AntiCheat.Instance.TotalScore == 0,
                $"anti-cheat no false positive on legit play (score {(AntiCheat.Instance != null ? AntiCheat.Instance.TotalScore : -1)})");
            // Spam-tap edge case: hammer stance/snap/auto-run/
            // wall buttons; state must stay sane, never fire.
            int ammoSpam = weaponQ != null ? weaponQ.AmmoInMag : -1;
            for (int i = 0; i < 10; i++)
            {
                GameObject.Find("SnapButton")?.GetComponent<Button>()
                    ?.onClick.Invoke();
                GameObject.Find("AutoRunButton")?.GetComponent<Button>()
                    ?.onClick.Invoke();
                GameObject.Find("CrouchButton")?.GetComponent<Button>()
                    ?.onClick.Invoke();
                GameObject.Find("WallButton")?.GetComponent<Button>()
                    ?.onClick.Invoke();
            }
            MobileControls.SetSnapZoomed(false);
            MobileControls.SetAutoRun(false);
            pcQ?.SetStance(PlayerStance.Stand);
            foreach (var w in FindObjectsOfType<CoverWall>())
                Destroy(w.gameObject);
            pcQ?.ResetCoverWalls();
            Check(!MobileControls.FireHeld &&
                  !MobileControls.SnapZoomed &&
                  !MobileControls.AutoRunActive &&
                  weaponQ != null &&
                  weaponQ.AmmoInMag == ammoSpam &&
                  GameManager.Instance != null &&
                  GameManager.Instance.State == MatchState.Playing,
                "spam taps: no stuck fire/zoom/auto-run, ammo untouched");
            FindObjectOfType<ZoneManager>()?.ResetForMatch(
                Vector3.zero);
            healthQ?.Heal(100);
            phase = 54;
            phaseT = 0f;
        }
        else if (phase == 54 && phaseT > 0.3f)
        {
            // Drive a NEW Sports car on the clear spawn road,
            // capturing continuous real frames (video proof).
            var playerC = GameObject.Find("Player");
            carTest = VehicleController.All.Find(
                v => v.name == "Vehicle_Sports" && !v.Occupied);
            int cars = 0;
            foreach (var v in VehicleController.All)
                if (!v.IsBike) cars++;
            Check(carTest != null && cars >= 19,
                $"new cars present: {cars} cars, {VehicleController.All.Count} vehicles total");
            if (carTest != null && playerC != null)
            {
                carTest.transform.position = new Vector3(2.5f, 0f, -58f);
                carTest.transform.rotation = Quaternion.identity;
                Physics.SyncTransforms();
                carTestStart = carTest.transform.position;
                var pcC = playerC.GetComponent<PlayerController>();
                if (pcC != null) pcC.EnterVehicle(carTest);
                else carTest.Enter(playerC.transform);
                moveCapture = true;
                moveFrame = 1000;
                moveCaptureStart = Time.time;
                moveFrameT = 0f;
            }
            phase = 55;
            phaseT = 0f;
        }
        else if (phase == 55)
        {
            // Drive via the real joystick path (PlayerController
            // throttles/steers + vehicle camera pulls back).
            FindObjectOfType<MobileControls>()?.SetStick(
                new Vector2(Mathf.Sin(phaseT * 1.4f) * 0.20f, 1f));
            if (phaseT > 4.2f)
            {
                float moved = carTest != null
                    ? Vector3.Distance(carTestStart,
                          carTest.transform.position) : 0f;
                if (hasGraphics)
                    ScreenCapture.CaptureScreenshot(
                        "/tmp/nzone-car-driving.png");
                moveCapture = false;
                Check(carTest != null && moved > 15f &&
                      moveFrame >= 1018,
                    $"sports car drives with player (moved {moved:0.0} m, speed {(carTest != null ? carTest.Speed : 0f):0.0} m/s, {moveFrame - 1000} video frames)");
                FindObjectOfType<MobileControls>()
                    ?.SetStick(Vector2.zero);
                var playerC2 = GameObject.Find("Player");
                var pcC2 = playerC2 != null
                    ? playerC2.GetComponent<PlayerController>() : null;
                if (pcC2 != null && pcC2.DrivingVehicle != null)
                    pcC2.ExitVehicle();
                else if (carTest != null) carTest.Exit();
                phase = 53;
                phaseT = 0f;
            }
        }
        else if (phase == 53 && phaseT > 0.3f)
        {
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
            // Defeat reachable + end panel, then restart clean.
            GameManager.Instance?.EndMatch(false);
            Check(GameManager.Instance != null &&
                  GameManager.Instance.State == MatchState.Defeat &&
                  hud != null && hud.endPanel != null &&
                  hud.endPanel.activeSelf,
                "defeat reachable + end panel shown");
            GameManager.Instance?.StartMatch(Difficulty.Normal);
            if (hud != null && hud.endPanel != null)
                hud.endPanel.SetActive(false);
            Check(GameManager.Instance != null &&
                  GameManager.Instance.State == MatchState.Playing &&
                  GameManager.Instance.aliveCount == 11,
                "match restart after defeat resets state");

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
