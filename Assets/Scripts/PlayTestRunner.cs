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
    float playerAnimTimeAtStart = -1f;
    float lobbyAnimTimeAtStart = -1f;
    int lobbyPanelStep;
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
        if (cachedPc == null)
        {
            var pl = GameObject.Find("Player");
            if (pl != null) cachedPc = pl.GetComponent<PlayerController>();
        }
        if (cachedPc != null && cachedPc.IsRunning)
            maxRunSpeed = Mathf.Max(maxRunSpeed, cachedPc.CurrentSpeed);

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
            var inviteBtn = GameObject.Find("InviteFriendsButton");
            bool topLayout = profileBtn != null && shopBtn != null &&
                settingsBtn != null &&
                profileBtn.GetComponent<RectTransform>().anchorMin.y > 0.9f &&
                shopBtn.GetComponent<RectTransform>().anchorMin.y > 0.9f &&
                settingsBtn.GetComponent<RectTransform>().anchorMin.y > 0.9f;
            bool bottomInvite = inviteBtn != null &&
                inviteBtn.GetComponent<RectTransform>().anchorMin.y < 0.1f;
            Check(menu != null && menu.LobbyProfileVisible &&
                  menu.LobbyShopVisible && menu.LobbySettingsVisible &&
                  topLayout,
                "lobby TOP has profile + shop + setting");
            Check(menu != null && menu.LobbyInviteVisible && bottomInvite,
                "lobby BOTTOM has invite friends");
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
            // v1.5.0: shop cards fully inside the panel (overflow fix).
            bool shopInside = false;
            if (menu != null)
            {
                menu.OpenLobbyPanel("shop");
                var shopPanel = GameObject.Find("shop");
                if (shopPanel != null)
                {
                    var pr = shopPanel.GetComponent<RectTransform>();
                    shopInside = true;
                    int cards = 0;
                    foreach (Transform child in shopPanel.transform)
                    {
                        if (!child.name.StartsWith("ShopCard_")) continue;
                        cards++;
                        var cr = child.GetComponent<RectTransform>();
                        shopInside &=
                            Mathf.Abs(cr.anchoredPosition.x) +
                                cr.sizeDelta.x * 0.5f <=
                                pr.sizeDelta.x * 0.5f + 0.5f &&
                            Mathf.Abs(cr.anchoredPosition.y) +
                                cr.sizeDelta.y * 0.5f <=
                                pr.sizeDelta.y * 0.5f + 0.5f;
                    }
                    shopInside &= cards == 21;
                }
                menu.CloseLobbyPanels();
            }
            Check(shopInside, "shop panel cards fully inside panel");
            // ---- v1.9.0 screens: shop tabs/economy, profile,
            // settings persistence, invite, HUD layout editor ----
            if (menu != null)
            {
                // Shop: Lyly's tabs (coins/diamonds/clothes/shoes/free).
                menu.OpenLobbyPanel("shop");
                var tabCounts = new System.Collections.Generic.
                    Dictionary<string, int>();
                foreach (string tab in new[] { "coins", "gems",
                         "clothes", "shoes", "free" })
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
                      tabCounts["clothes"] == 9 &&
                      tabCounts["shoes"] == 4,
                    $"shop tabs coins4/gems4/clothes9/shoes4/free " +
                    $"({tabCounts["coins"]}/{tabCounts["gems"]}/" +
                    $"{tabCounts["clothes"]}/{tabCounts["shoes"]})");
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
                // Watch-ad buttons: honest notice, no fake reward.
                menu.ShopSelectTab("free");
                int adCoinsBefore = PlayerProfile.AdCoinsToday;
                int adGemsBefore = PlayerProfile.AdGemsToday;
                menu.ShopWatchAd("coins");
                bool adCoinsOk = menu.ShopNoticeKey == "shop_notice" &&
                    PlayerProfile.Coins == coinsBefore &&
                    PlayerProfile.AdCoinsToday == adCoinsBefore;
                menu.ShopWatchAd("gems");
                Check(adCoinsOk && menu.ShopNoticeKey == "shop_notice" &&
                      PlayerProfile.Gems == gemsBefore &&
                      PlayerProfile.AdGemsToday == adGemsBefore,
                    "watch-ad coins/diamonds: coming-soon, no fake reward");
                // Insufficient gems for gold shoes (fresh item).
                PlayerPrefs.DeleteKey("nzone_owned_shoes_gold");
                int gemsSeed = PlayerProfile.Gems;
                if (gemsSeed >= 25)
                    PlayerPrefs.SetInt("nzone_gems", 0);
                menu.ShopSelectTab("shoes");
                menu.ShopSelectItem("shoes_gold");
                menu.ShopPressAction();
                Check(menu.ShopNoticeKey == "not_enough_gems" &&
                      !PlayerProfile.Owns("shoes_gold"),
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
                PlayerProfile.GrantOwned("shoes_teal");
                menu.ShopSelectTab("shoes");
                menu.ShopSelectItem("shoes_teal");
                menu.ShopPressAction();
                Check(PlayerProfile.Equipped("shoes") == "shoes_teal",
                    "owned shoes equip into shoes slot");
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
                Check(Mathf.Abs(fireReset.centre.x - 1156f) < 0.5f &&
                      Mathf.Abs(fireReset.centre.y - 136f) < 0.5f &&
                      Mathf.Abs(fireReset.scale - 1f) < 0.01f &&
                      !PlayerPrefs.HasKey("nz_hud_fire_s"),
                    "HUD editor reset restores Lyly default layout");
                menu.CloseLobbyPanels();
            }
            bool lobbyIcons = true;
            foreach (var pair in new[] {
                ("ShopButton", "Icon_shop"),
                ("SettingsButton", "Icon_settings"),
                ("FriendsButton", "Icon_friends"),
                ("MailButton", "Icon_mail"),
                ("WardrobeButton", "Icon_wardrobe"),
                ("PresetButton", "Icon_preset"),
                ("InviteFriendsButton", "Icon_invite") })
            {
                var btn = GameObject.Find(pair.Item1);
                var iconT = btn != null
                    ? FindDeep(btn.transform, pair.Item2) : null;
                var iconImg = iconT != null
                    ? iconT.GetComponent<Image>() : null;
                lobbyIcons &= iconImg != null &&
                    iconImg.sprite != null && !iconImg.raycastTarget;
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
                    menu.OpenLobbyPanelName == "shop", "opens shop");
                menu.CloseLobbyPanels();
                Audit("GemsButton", Press("GemsButton") &&
                    menu.OpenLobbyPanelName == "shop", "opens shop");
                menu.CloseLobbyPanels();
                Audit("ShopButton", Press("ShopButton") &&
                    menu.OpenLobbyPanelName == "shop", "opens shop");
                menu.CloseLobbyPanels();
                Audit("SettingsButton", Press("SettingsButton") &&
                    menu.OpenLobbyPanelName == "settings", "opens setting");
                menu.CloseLobbyPanels();
                Audit("FriendsButton", Press("FriendsButton") &&
                    menu.OpenLobbyPanelName == "invite", "opens invite");
                menu.CloseLobbyPanels();
                Audit("MailButton", Press("MailButton") &&
                    menu.OpenLobbyPanelName == "invite", "opens invite");
                menu.CloseLobbyPanels();
                Audit("InviteFriendsButton",
                    Press("InviteFriendsButton") &&
                    menu.OpenLobbyPanelName == "invite", "opens invite");
                menu.CloseLobbyPanels();
                Audit("WardrobeButton", Press("WardrobeButton") &&
                    menu.OpenLobbyPanelName == "shop", "opens shop clothes");
                menu.CloseLobbyPanels();
                Audit("PresetButton", Press("PresetButton") &&
                    menu.OpenLobbyPanelName == "settings",
                    "opens setting");
                menu.CloseLobbyPanels();
                Audit("EventBanner", Press("EventBanner") &&
                    menu.OpenLobbyPanelName == "shop", "opens shop");
                menu.CloseLobbyPanels();
                Audit("MissionsCard", Press("MissionsCard") &&
                    menu.OpenLobbyPanelName == "profile",
                    "opens profile");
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
                // Language toggle there and back.
                var langBefore = Localization.Current;
                bool langFlip = Press("LangButton") &&
                    Localization.Current != langBefore;
                bool langBack = Press("LangButton") &&
                    Localization.Current == langBefore;
                Audit("LangButton", langFlip && langBack,
                    "toggles language and back");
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
                bool sLangFlip = Press("SettingLangButton") &&
                    Localization.Current != langBefore;
                bool sLangBack = Press("SettingLangButton") &&
                    Localization.Current == langBefore;
                Audit("SettingLangButton", sLangFlip && sLangBack,
                    "language toggles and back");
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
                         "clothes", "shoes", "free" })
                    Audit("ShopTab_" + tab,
                        Press("ShopTab_" + tab) &&
                        menu.ShopCurrentTab == tab, "tab switches");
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
                Audit("WatchAdCoinsButton",
                    Press("WatchAdCoinsButton") &&
                    menu.ShopNoticeKey == "shop_notice",
                    "coming-soon notice");
                Audit("WatchAdGemsButton",
                    Press("WatchAdGemsButton") &&
                    menu.ShopNoticeKey == "shop_notice",
                    "coming-soon notice");
                Audit("CloseButton(shop)", Press("CloseButton") &&
                    menu.OpenLobbyPanelName.Length == 0, "closes shop");
                // Invite: per-friend, copy, join, create.
                Press("InviteFriendsButton");
                Audit("InviteFriend_Maly", Press("InviteFriend_Maly") &&
                    menu.InviteNoticeKey == "invite_notice",
                    "coming-soon notice");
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

            // Bilingual completeness audit: every localization key
            // has English + Khmer text and a pre-shaped Khmer sprite
            // (except "title" — N ZONE is Latin in both languages).
            int keyCount = 0, keysOk = 0, spritesOk = 0;
            foreach (var key in Localization.Keys)
            {
                keyCount++;
                if (Localization.HasEnglish(key) && Localization.HasKhmer(key))
                    keysOk++;
                if (key == "title" || KhmerSprites.Exists(key)) spritesOk++;
            }
            string[] charKeys = { "char_sokha", "char_vannak", "char_dara",
                "char_rith", "char_maly", "char_piseth" };
            int charSprites = 0;
            foreach (var key in charKeys)
                if (KhmerSprites.Exists(key)) charSprites++;
            Check(keysOk == keyCount && spritesOk == keyCount &&
                  charSprites == charKeys.Length,
                $"bilingual keys complete ({keysOk}/{keyCount} EN+KM, " +
                $"{spritesOk}/{keyCount} Khmer sprites, " +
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
                    "loading", "reload", "step_start", "profile", "shop",
                    "settings", "invite_friends", "close", "coming_soon", "run", "quit",
                    "quality", "language", "item_sokha_gold" };
                int kmVisible = 0;
                foreach (var key in khmerLabels)
                    if (menu.LabelSpriteVisible(key)) kmVisible++;
                Check(kmVisible == khmerLabels.Length &&
                      menu.LabelSpriteVisible(menu.SoundLabelKey) &&
                      menu.LabelSpriteVisible(menu.VibrateLabelKey),
                    $"Khmer sprites on all menu/HUD/pause/loading labels " +
                    $"({kmVisible}/{khmerLabels.Length} + sound/vibrate)");
                menu.ToggleLanguage();
                int enVisible = 0;
                foreach (var key in khmerLabels)
                    if (menu.LabelTextVisible(key)) enVisible++;
                Check(Localization.Current == Language.English &&
                      menu.PlayLabelTextVisible &&
                      enVisible == khmerLabels.Length &&
                      menu.LabelTextVisible(menu.SoundLabelKey) &&
                      menu.LabelTextVisible(menu.VibrateLabelKey),
                    $"English text on all labels after toggle " +
                    $"({enVisible}/{khmerLabels.Length} + sound/vibrate)");
                // Persistence: the choice survives a prefs reload
                // (what a restart does).
                Localization.ReloadFromPrefs();
                Check(Localization.Current == Language.English,
                    "language choice persists (PlayerPrefs)");
                menu.ToggleLanguage();
                Localization.ReloadFromPrefs();
                menu.RefreshAllLabels();
                Check(Localization.Current == Language.Khmer &&
                      menu.PlayLabelSpriteVisible,
                    "Khmer restored + persisted after toggling back");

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

                // Difficulty select sticks.
                menu.SelectDifficulty(Difficulty.Easy);
                Check(menu.SelectedDifficulty == Difficulty.Easy, "difficulty Easy selectable");
                menu.SelectDifficulty(Difficulty.Normal);
                Check(menu.SelectedDifficulty == Difficulty.Normal, "difficulty Normal selectable");
            }

            if (hasGraphics)
            {
                // Tour the new lobby panels for screenshots, then Play.
                phase = 5;
                phaseT = 0f;
                lobbyPanelStep = 0;
            }
            else
            {
                if (menu != null) menu.PressPlay();
                phase = 1;
                phaseT = 0f;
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
                     lobbyPanelStep < panelNames.Length + 5)
            {
                string[] shopTabs = { "coins", "gems", "clothes",
                    "shoes", "free" };
                string tab = shopTabs[lobbyPanelStep - panelNames.Length];
                menu.OpenLobbyPanel("shop");
                menu.ShopSelectTab(tab);
                ScreenCapture.CaptureScreenshot(
                    "/tmp/nzone-shop-" + tab + ".png");
                lobbyPanelStep++;
                phaseT = 0f;
            }
            else if (menu != null && lobbyPanelStep == panelNames.Length + 5)
            {
                menu.CloseLobbyPanels();
                ScreenCapture.CaptureScreenshot("/tmp/nzone-lobby-ui.png");
                lobbyPanelStep++;
                phaseT = 0f;
            }
            else if (menu != null && lobbyPanelStep == panelNames.Length + 6)
            {
                menu.CycleCharacter(1); // Vannak in the lobby
                lobbyPanelStep++;
                phaseT = 0f;
            }
            else if (menu != null && lobbyPanelStep == panelNames.Length + 7)
            {
                // ScreenCapture is async: wait a step before cycling
                // so each file shows the intended hero.
                ScreenCapture.CaptureScreenshot("/tmp/nzone-lobby-hero2.png");
                lobbyPanelStep++;
                phaseT = 0f;
            }
            else if (menu != null && lobbyPanelStep == panelNames.Length + 8)
            {
                menu.CycleCharacter(1); // Dara in the lobby
                lobbyPanelStep++;
                phaseT = 0f;
            }
            else if (menu != null && lobbyPanelStep == panelNames.Length + 9)
            {
                ScreenCapture.CaptureScreenshot("/tmp/nzone-lobby-hero3.png");
                lobbyPanelStep++;
                phaseT = 0f;
            }
            else if (menu != null && lobbyPanelStep == panelNames.Length + 10)
            {
                menu.CycleCharacter(1); // Rith, fourth selectable hero
                lobbyPanelStep++;
                phaseT = 0f;
            }
            else if (menu != null && lobbyPanelStep == panelNames.Length + 11)
            {
                ScreenCapture.CaptureScreenshot("/tmp/nzone-lobby-hero4.png");
                lobbyPanelStep++;
                phaseT = 0f;
            }
            else if (menu != null && lobbyPanelStep == panelNames.Length + 12)
            {
                menu.CycleCharacter(1); // back to Sokha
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
                        ? b.GetComponentInChildren<HeroAnimatorDriver>() : null;
                    if (bd0 != null) botNames.Add(bd0.heroName);
                    botStart[i - 1] = b != null ? b.transform.position : Vector3.zero;
                    if (b != null && player != null)
                        minBotDist = Mathf.Min(minBotDist,
                            Vector3.Distance(b.transform.position, player.transform.position));
                }
                Check(botModels == 5 && botNames.Count == 5,
                    $"5 bots, all different people ({botModels} models, {botNames.Count} distinct: {string.Join(",", botNames)})");
                Check(GameManager.Instance != null &&
                      GameManager.Instance.totalCombatants == 6 &&
                      GameManager.Instance.aliveCount <= 6,
                    $"alive counter for 6 combatants (alive {GameManager.Instance?.aliveCount})");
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
                // Sculpted hero: driver + Animator blend tree, skinned
                // mesh on the NZone shader with textures, hand-bone
                // rifle, blob shadow, LODGroup.
                var driver = player != null
                    ? player.GetComponentInChildren<HeroAnimatorDriver>() : null;
                var heroAnimator = driver != null ? driver.animator : null;
                bool hasSpeedParam = false;
                if (heroAnimator != null)
                    foreach (var param in heroAnimator.parameters)
                        if (param.name == "Speed") hasSpeedParam = true;
                Check(driver != null && heroAnimator != null &&
                      heroAnimator.runtimeAnimatorController != null &&
                      hasSpeedParam && driver.handBone != null,
                    $"player is sculpted hero ({(driver != null ? driver.heroName + " <- " + driver.assetUsed : "none")}, " +
                    $"Animator Speed blend, hand bone {(driver != null && driver.handBone != null ? driver.handBone.name : "missing")})");
                if (heroAnimator != null)
                    playerAnimTimeAtStart =
                        heroAnimator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                var smr = player != null
                    ? player.GetComponentInChildren<SkinnedMeshRenderer>() : null;
                int heroMats = 0, heroMatsOk = 0, heroTextured = 0;
                if (smr != null)
                    foreach (var m in smr.sharedMaterials)
                    {
                        heroMats++;
                        if (m != null && m.shader != null &&
                            m.shader.name.Contains("NZone")) heroMatsOk++;
                        if (m != null && m.mainTexture != null) heroTextured++;
                    }
                // Round 3: featured heroes hide the tactical _gear
                // submesh (invisible material, no texture), so 2 of
                // 3 materials are textured (head + body atlases).
                Check(smr != null && heroMats >= 3 &&
                      heroMatsOk == heroMats && heroTextured >= 2,
                    $"sculpted mesh on NZone shader, textured ({heroTextured} textured / {heroMats} materials)");
                // Hero's own rifle is skinned to the hand bone (IK
                // grip baked in); procedural fallback parents to it.
                var rifleRenderer = driver != null && driver.rifle != null
                    ? driver.rifle.GetComponentInChildren<Renderer>() : null;
                Check(driver != null && driver.rifle != null &&
                      driver.handBone != null &&
                      (driver.rifle.transform.IsChildOf(driver.handBone) ||
                       (rifleRenderer != null && rifleRenderer.enabled)),
                    "rifle held in hand (hero rifle skinned / hand-parented)");
                Check(player != null &&
                      FindDeep(player.transform, "BlobShadow") != null &&
                      player.GetComponentInChildren<LODGroup>() != null,
                    "blob shadow + LODGroup present");
                // v1.4.0: krama geometry on the licensed hero, blob
                // shadow in every LOD, ambient motes in the world.
                var lodGroup = player != null
                    ? player.GetComponentInChildren<LODGroup>() : null;
                bool blobEveryLod = lodGroup != null;
                if (lodGroup != null)
                    foreach (var lod in lodGroup.GetLODs())
                    {
                        bool hasBlob = false;
                        foreach (var r in lod.renderers)
                            if (r != null && r.name == "BlobShadow")
                                hasBlob = true;
                        if (!hasBlob) blobEveryLod = false;
                    }
                Check(driver != null && driver.krama != null &&
                      FindDeep(player.transform, "KramaWrap") != null &&
                      blobEveryLod &&
                      GameObject.Find("AmbientMotes") != null,
                    "v1.4.0 krama geometry + blob every LOD + ambient motes");
                int botDrivers = 0;
                for (int i = 1; i <= 5; i++)
                {
                    var b = FindBot(i);
                    if (b != null &&
                        b.GetComponentInChildren<HeroAnimatorDriver>() != null)
                        botDrivers++;
                }
                Check(botDrivers == 5,
                    $"all 5 bots are sculpted heroes ({botDrivers}/5)");
                botAnimTimesAtStart = new float[5];
                for (int i = 1; i <= 5; i++)
                {
                    var b = FindBot(i);
                    var bd = b != null
                        ? b.GetComponentInChildren<HeroAnimatorDriver>() : null;
                    botAnimTimesAtStart[i - 1] = bd != null && bd.animator != null
                        ? bd.animator.GetCurrentAnimatorStateInfo(0).normalizedTime
                        : -1f;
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
                Check(playerRenderers >= 3 && playerRenderers <= 17,
                    $"sculpted character draw calls bounded ({playerRenderers} renderers)");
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
                        if (FindDeep(probe.transform, "Headgear") != null &&
                            FindDeep(probe.transform, "KramaScarf") != null &&
                            FindDeep(probe.transform, "Radio") != null)
                            heroesWithGear++;
                        DestroyImmediate(probe);
                    }
                }
                Check(rosterSel != null && rosterSel.characters.Count == 4 &&
                      rosterSel.botCharacters.Count == 2 &&
                      rosterSel.BotRoster().Count == 5,
                    $"4 selectable heroes + 5 distinct bots (selectable {rosterSel?.characters.Count}, bots {rosterSel?.BotRoster().Count})");
                Check(heroCount == 6 && heroesWithGear == 6,
                    $"procedural fallback people intact ({heroesWithGear}/{heroCount} with gear)");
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
                            d.assetUsed == heroData.characterName)
                            ownAssetOk++;
                        DestroyImmediate(probe);
                    }
                Check(sculptedOk == 6,
                    $"all 6 people build sculpted with Walk/Run/AimIdle ({sculptedOk}/6)");
                Check(ownAssetOk == 6,
                    $"all 6 people load their own licensed asset, no placeholder ({ownAssetOk}/6)");
                Check(jacketColours.Count == 6,
                    $"6 distinct jacket colours ({jacketColours.Count})");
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
                Check(enabledRenderers <= 232,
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
                Check(planA.Loot.Count >= 36 && planA.BotSpawns.Count == 5,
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

            // Sculpted animation is advancing + bots are animated.
            var pDriver = player != null
                ? player.GetComponentInChildren<HeroAnimatorDriver>() : null;
            float animNow = pDriver != null && pDriver.animator != null
                ? pDriver.animator.GetCurrentAnimatorStateInfo(0).normalizedTime
                : -1f;
            int botsAnimated = 0;
            for (int i = 1; i <= 5; i++)
            {
                var b = FindBot(i);
                var bd = b != null
                    ? b.GetComponentInChildren<HeroAnimatorDriver>() : null;
                // Animated = speed-driven now, or clip time advanced
                // since match start (bots may be in a combat stance
                // at the sampled instant on slow GL frames).
                if (bd != null && (bd.CurrentSpeed > 0.3f ||
                    (botAnimTimesAtStart != null && bd.animator != null &&
                     bd.animator.GetCurrentAnimatorStateInfo(0).normalizedTime >
                     botAnimTimesAtStart[i - 1] + 0.5f))) botsAnimated++;
            }
            Check(animNow > playerAnimTimeAtStart && botsAnimated >= 3,
                $"hero animation advancing ({playerAnimTimeAtStart:0.00} -> {animNow:0.00}), " +
                $"bots speed-animated ({botsAnimated}/5)");

            // Weapon switching drives the hand-rifle visual + HUD name.
            var weapon0 = player != null ? player.GetComponent<WeaponSystem>() : null;
            if (weapon0 != null && pDriver != null && pDriver.rifle != null)
            {
                weapon0.Equip(WeaponType.Sniper);
                float sniperLen = pDriver.rifle.transform.localScale.z;
                var sniperHeld = weapon0.CurrentHeldVisualType;
                weapon0.Equip(WeaponType.Pistol);
                var pistolHeld = weapon0.CurrentHeldVisualType;
                weapon0.Equip(WeaponType.AR);
                float arLen = pDriver.rifle.transform.localScale.z;
                Check(pDriver.CurrentWeapon == WeaponType.AR &&
                      sniperLen > arLen &&
                      hud != null && hud.weaponLabel != null &&
                      hud.weaponLabel.sprite != null,
                    $"weapon switching visual + HUD name (sniper {sniperLen:0.00} > AR {arLen:0.00})");
                Check(sniperHeld == HeldVisualType.Marksman &&
                      pistolHeld == HeldVisualType.Pistol &&
                      weapon0.CurrentHeldVisualType == HeldVisualType.Rifle &&
                      pDriver.HeldVisualCalibrated &&
                      pDriver.HeldVisualVisible,
                    $"held weapon model matches equipped (sniper {sniperHeld}, pistol {pistolHeld}, AR {weapon0.CurrentHeldVisualType}, calibrated {pDriver.HeldVisualCalibrated})");
            }
            else Check(false, "weapon/driver present for switching test");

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
                weapon0.Equip(WeaponType.AR);
            }
            else Check(false, "weapon present for 10-weapon test");

            // In-match bilingual toggle both ways (HUD counters).
            var menuLang = FindObjectOfType<MenuUI>();
            if (menuLang != null && hud != null)
            {
                menuLang.ToggleLanguage(); // -> English
                bool enHud = hud.hpText.text.Contains("HP") &&
                             hud.weaponText.text.Length > 0;
                menuLang.ToggleLanguage(); // -> Khmer
                bool kmHud = hud.hpLabel != null &&
                             hud.hpLabel.gameObject.activeSelf;
                Check(enHud && kmHud &&
                      Localization.Current == Language.Khmer,
                    "in-match HUD toggles English <-> Khmer");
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
                var pDriverFx = player.GetComponentInChildren<HeroAnimatorDriver>();
                if (pDriverFx != null) pDriverFx.OnReload(0.6f);
                Check(WeaponFx.MuzzleFlashesSpawned > 0 &&
                      WeaponFx.TracersSpawned > 0 &&
                      WeaponFx.ActiveTracers > 0 &&
                      pDriverFx != null && pDriverFx.IsReloadPosing,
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
            Check(vehicles >= 8 && vehicleColliders == vehicles,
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

            // Lyly's in-game layout: TOP profile + settings,
            // BOTTOM-LEFT circular joystick, RIGHT round FIRE.
            var menuHud = FindObjectOfType<MenuUI>();
            var hudProfile = GameObject.Find("HudProfileCard");
            var hudSettings = GameObject.Find("HudSettingsButton");
            var joy = GameObject.Find("JoystickBase");
            var fireBtn = GameObject.Find("FireButton");
            var minimapObj = GameObject.Find("Minimap");
            bool hudLayout = menuHud != null && menuHud.HudProfileVisible &&
                menuHud.HudSettingsVisible && menuHud.HudJoystickVisible &&
                menuHud.HudFireVisible && hudProfile != null &&
                hudSettings != null && joy != null && fireBtn != null &&
                hudProfile.GetComponent<RectTransform>().anchorMin ==
                    new Vector2(1f, 1f) &&
                hudSettings.GetComponent<RectTransform>().anchorMin ==
                    new Vector2(1f, 1f) &&
                joy.GetComponent<RectTransform>().anchorMin == Vector2.zero &&
                fireBtn.GetComponent<RectTransform>().anchorMin ==
                    new Vector2(1f, 0f) &&
                Mathf.Abs(fireBtn.GetComponent<RectTransform>().sizeDelta.x -
                    fireBtn.GetComponent<RectTransform>().sizeDelta.y) < 1f &&
                minimapObj != null && minimapObj.activeInHierarchy &&
                hud != null && hud.hpBarFill != null;
            Check(hudLayout,
                "in-game TOP profile+settings, BOTTOM-LEFT joystick, RIGHT round FIRE, minimap + HP bar");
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
                                new Vector3(2.04f - hi * 1.36f, 0.02f, -110f);
                            hero.transform.rotation =
                                Quaternion.Euler(0f, (hi - 1.5f) * 4f, 0f);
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
                            new Vector3(0f, 1.55f, -105.0f),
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

            // Settings opens from in-game top-right button.
            var settingsBtnObj = GameObject.Find("HudSettingsButton");
            var settingsBtn = settingsBtnObj != null
                ? settingsBtnObj.GetComponent<Button>() : null;
            if (settingsBtn != null) settingsBtn.onClick.Invoke();
            Check(GameManager.Instance != null &&
                  GameManager.Instance.State == MatchState.Paused &&
                  hudNow != null && hudNow.pausePanel != null &&
                  hudNow.pausePanel.activeSelf,
                "in-game settings opens pause/settings panel");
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
            mobileStance?.OnSnapDown();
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
            Check(pcS != null && pcS.IsSnapping && camS != null &&
                  camS.fieldOfView < 52f,
                $"snap aim held, FOV zoomed ({(camS != null ? camS.fieldOfView : 0f):0} deg)");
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
            mobileStance2?.OnSnapUp();
            Check(crouchOk && pcS != null &&
                  pcS.Stance == PlayerStance.Stand,
                "crouch toggle on/off back to stand");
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
                Check(shot && MobileControls.StickMagnitude > 0.2f,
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
                // v1.8.0 Lyly layout: minimap LEFT, gun panel UP,
                // buttons BIG, nothing clipped at screen edges,
                // debug line hidden in normal play.
                bool layoutOk = true;
                string layoutDetail = "";
                foreach (var name in new[] {
                    "Minimap", "AliveCounter", "KillCounter",
                    "ZoneCounter", "HudProfileCard",
                    "HudSettingsButton", "JoystickBase",
                    "CrouchButton", "ProneButton", "FireButton",
                    "ReloadButton", "WallButton", "SnapButton",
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
                Vector2 mapC, fireC, weaponC;
                bool mapLeft = MobileControls
                    .TryGetControlScreenCentre("Minimap", out mapC) &&
                    mapC.x < Screen.width * 0.25f &&
                    mapC.y > Screen.height * 0.70f;
                bool gunUp = MobileControls
                    .TryGetControlScreenCentre("FireButton", out fireC) &&
                    MobileControls.TryGetControlScreenCentre(
                        "WeaponCounter", out weaponC) &&
                    weaponC.y > fireC.y + Screen.height * 0.35f &&
                    weaponC.x > Screen.width * 0.70f;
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
                Check(layoutOk && mapLeft && gunUp && bigButtons &&
                      debugHidden,
                    "v1.8.0 HUD layout: minimap left, gun panel up, " +
                    "prone+crouch big only, nothing clipped, debug hidden" +
                    (layoutDetail.Length > 0
                        ? " [" + layoutDetail + "]" : ""));
                if (hasGraphics)
                    ScreenCapture.CaptureScreenshot(
                        "/tmp/nzone-hud-layout.png");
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
                botK.GetComponent<Health>()?.Heal(100);
                playerK.transform.position = new Vector3(0f, 1f, -58f);
                playerK.transform.rotation = Quaternion.identity;
                botK.transform.position = new Vector3(-8f, 1f, -44f);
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
            var driverK = playerK != null
                ? playerK.GetComponentInChildren<HeroAnimatorDriver>()
                : null;
            var mobileK = FindObjectOfType<MobileControls>();
            Check(playerK != null && playerK.transform.position.x > 1f &&
                  pcK != null && !pcK.IsRunning &&
                  driverK != null &&
                  Mathf.Abs(driverK.ModelYawOffset) > 30f,
                $"side stick travels sideways, model faces travel, no sprint (x {(playerK != null ? playerK.transform.position.x : 0f):0.0}, yawOffset {(driverK != null ? driverK.ModelYawOffset : 0f):0} deg)");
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
                bh != null && !bh.IsDead && killShots < 8)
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
                      killShots <= 6 &&
                      GameManager.Instance != null &&
                      GameManager.Instance.killCount == killsBefore + 1 &&
                      GameManager.Instance.aliveCount == aliveBefore - 1 &&
                      DeathLootBox.Active.Count == boxesBeforeKill + 1,
                    $"AR kills bot end-to-end ({killShots} shots, HP {killHpStart:0}->dead, kills {(GameManager.Instance != null ? GameManager.Instance.killCount : -1)}, death box +1)");
                // Second weapon class: sniper one-shot on Bot4.
                var bot4 = FindBot(4);
                if (bot4 != null && playerK != null && camK != null &&
                    weaponK != null)
                {
                    var ai4 = bot4.GetComponent<BotAI>();
                    if (ai4 != null) ai4.enabled = false;
                    bot4.GetComponent<Health>()?.Heal(100);
                    bot4.transform.position = new Vector3(8f, 1f, -44f);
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
                          GameManager.Instance.killCount ==
                              killsBefore + 2,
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
