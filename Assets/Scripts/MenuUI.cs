// N Zone — MenuUI.cs
// Builds the whole UI at runtime (the Phnom scene has no Canvas, no
// buttons and no EventSystem): main menu with character select and
// difficulty, loading screen with progress + error display, in-game
// HUD (HP, ammo, alive, kills, zone, joystick, fire / wall / reload
// buttons, pause), pause panel and victory/defeat panel. Also wires
// the built controls into HUD and MobileControls, whose references
// were never assigned in the scene.
//
// Built from GameBootstrap.Awake so the menu is on the FIRST frame —
// nothing heavy runs before it. Pressing Play shows the loading
// screen while GameBootstrap builds the map/characters across frames,
// reporting progress per step. If a setup step throws, the error is
// shown on the loading screen (screenshot-able) with Continue/Menu
// buttons instead of hanging forever.
//
// Localized text: legacy UI Text cannot shape Khmer/Thai and has
// no CJK/Vietnamese glyphs, so every non-English label is a
// pre-shaped sprite (see LocalizedSprites). English uses normal
// Text. Six languages via the language picker (EN/KM/VI/TH/ID/ZH).
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MenuUI : MonoBehaviour
{
    public bool MenuVisible => menuCanvas != null && menuCanvas.activeSelf;
    public bool HudVisible => hudCanvas != null && hudCanvas.activeSelf;
    public bool LoadingCanvasVisible =>
        loadingCanvas != null && loadingCanvas.activeSelf;
    public bool IsLoading => loading;
    public float LoadingProgress => progressValue;
    public int LoadingErrorCount => loadingErrorCount;
    public bool PlayLabelSpriteVisible =>
        playLabel?.Image != null && playLabel.Image.gameObject.activeSelf;
    public bool PlayLabelTextVisible =>
        playLabel?.Text != null && playLabel.Text.gameObject.activeSelf;
    public Difficulty SelectedDifficulty => selectedDifficulty;
    // Play-test accessors for the bilingual audit.
    public bool LabelSpriteVisible(string key)
    {
        foreach (var l in labels)
            if (l.Key == key)
                return l.Image != null && l.Image.gameObject.activeSelf &&
                       l.Image.sprite != null;
        return false;
    }
    public bool LabelTextVisible(string key)
    {
        foreach (var l in labels)
            if (l.Key == key)
                return l.Text != null && l.Text.gameObject.activeSelf &&
                       l.Text.text == Localization.GetEnglish(key);
        return false;
    }
    public string SoundLabelKey =>
        soundLabels.Count > 0 ? soundLabels[0].Key : "";
    public string VibrateLabelKey =>
        vibrateLabels.Count > 0 ? vibrateLabels[0].Key : "";
    public bool LobbyReady { get; private set; }
    public void SetLobbyTimeForTest(float t) { lobbyTime = t; }
    public string LobbyHeroName { get; private set; } = "";
    public bool LobbyBackdropPresent =>
        lobbyStage != null &&
        lobbyStage.transform.Find("LobbyBgImage") != null;
    public bool LobbyProfileVisible => profileButton != null &&
        profileButton.gameObject.activeInHierarchy;
    public bool LobbyShopVisible => shopButton != null &&
        shopButton.gameObject.activeInHierarchy;
    public bool LobbySettingsVisible => settingsButton != null &&
        settingsButton.gameObject.activeInHierarchy;
    public bool LobbyInviteVisible => inviteButton != null &&
        inviteButton.gameObject.activeInHierarchy;
    public string OpenLobbyPanelName => openPanelName;
    public bool LobbyHeroAnimated => lobbyPic != null;
    public float LobbyHeroAnimTime => lobbyTime;
    public bool HudProfileVisible => hudProfileCard != null &&
        hudProfileCard.activeInHierarchy;
    public bool HudSettingsVisible => hudSettingsButton != null &&
        hudSettingsButton.gameObject.activeInHierarchy;
    public bool HudJoystickVisible => hudJoystick != null &&
        hudJoystick.activeInHierarchy;
    public bool HudFireVisible => hudFireButton != null &&
        hudFireButton.activeInHierarchy;
    public string StepLabelKey => stepLabel?.Key ?? "";
    public bool LoadingErrorVisible =>
        errorTitle != null && errorTitle.activeSelf;
    public string SelectedCharacterName =>
        characterSelect != null && characterSelect.Selected != null
            ? characterSelect.Selected.characterName : "";

    GameBootstrap bootstrap;
    CharacterSelect characterSelect;
    GameObject menuCanvas;
    GameObject hudCanvas;
    GameObject loadingCanvas;
    // Loading roster (Neang 2026-12-27): the 10 bots + the hero
    // the player selected, shown while the match loads.
    Image loadingHeroImage;
    Text loadingHeroName;
    readonly List<Image> loadingBotImages = new List<Image>();
    readonly List<Text> loadingBotNames = new List<Text>();
    public int LoadingBotPictureCount
    {
        get
        {
            int n = 0;
            foreach (var img in loadingBotImages)
                if (img != null && img.sprite != null) n++;
            return n;
        }
    }
    public bool LoadingHeroPictureShown =>
        loadingHeroImage != null && loadingHeroImage.sprite != null;
    public string LoadingHeroShownName =>
        loadingHeroName != null ? loadingHeroName.text : "";
    Text progressText;
    RectTransform loadingFill;
    LocalizedLabel tipLabel;
    float tipTimer;
    int tipIndex;
    Text errorText;
    Text debugText;
    float debugTimer;
    Transform debugPlayer;
    Health debugHealth;
    Renderer debugGroundRenderer;
    string debugShader = "none";
    int debugRendererCount;
    float debugSlowTimer;
    GameObject errorTitle;
    Button continueButton;
    Button menuButton;
    bool loading;
    float progressValue;
    string progressStep = "";
    float lastProgressTime;
    int loadingErrorCount;
    LocalizedLabel charLabel;
    LocalizedLabel playLabel;
    Button[] difficultyButtons;
    Difficulty selectedDifficulty = Difficulty.ProPlus;
    int selectedCharIndex;
    Button langButton;
    Button soundToggleButton;
    Button vibrateToggleButton;
    readonly List<LocalizedLabel> soundLabels = new List<LocalizedLabel>();
    readonly List<LocalizedLabel> vibrateLabels = new List<LocalizedLabel>();
    Button lobbySoundButton;
    Button lobbyVibrateButton;
    GameObject lobbyStage;
    GameObject lobbyHero;
    HeroAnimatorDriver lobbyHeroDriver;
    float lobbyTime;
    // Hero light + animation (Neang 2026-12-16): glow halo,
    // rotating rings, sparkles, idle bob, switch transition.
    Transform lobbyPic;
    Material lobbyPicMat;
    Material lobbyGlowMat;
    Material lobbyHaloMat;
    Material lobbyMuzzleMat;
    // Hero-attached light (Neang correction 2026-12-16): rim
    // silhouette + highlight sweep ON the hero, contact shadow.
    Transform lobbyRim;
    Material lobbyRimMat;
    Transform lobbySweep;
    Material lobbySweepMat;
    Transform lobbyShadow;
    Material lobbyShadowMat;
    Texture2D lobbyPicTex;
    float lobbyPicW = 1f;
    // Layered gun overlay: hand holds gun, raises + shoots.
    Transform lobbyGunPivot;
    Material lobbyGunMat;
    Material lobbyFlashMat;
    Transform lobbyShell;
    Material lobbyShellMat;
    Transform lobbyRing;
    Transform lobbyRing2;
    float heroSwitchT = 1f;
    readonly List<Transform> lobbySparkles = new List<Transform>();
    readonly List<Vector3> lobbySparkleBase = new List<Vector3>();
    Button profileButton;
    Button shopButton;
    Button settingsButton;
    Button inviteButton;
    Image profileAvatar;
    Text profileAvatarText;
    Text profileLevelText;
    Text profileCoinsText;
    Text profileGemsText;
    LocalizedLabel profileHeroLabel;
    readonly Dictionary<string, GameObject> lobbyPanels =
        new Dictionary<string, GameObject>();
    readonly Dictionary<string, GameObject> lobbyPanelCards =
        new Dictionary<string, GameObject>();
    string openPanelName = "";
    RectTransform openPanelCard;
    CanvasGroup openPanelGroup;
    Image openPanelDimImage;
    Vector2 openPanelBasePos;
    float panelAnimT = 1f;
    Button[] qualityButtons;
    int selectedQuality;
    // v1.9.0 full-screen panels state.
    Text lobbyNameText;
    Image lobbyXpFill;
    readonly List<Image> heroDots = new List<Image>();
    readonly List<Image> heroPortraits = new List<Image>();
    readonly List<Image> heroPictures = new List<Image>();
    readonly List<GameObject> heroSelectedMarks =
        new List<GameObject>();
    static readonly Dictionary<string, Sprite> heroPicCache =
        new Dictionary<string, Sprite>();

    // Lyly's own hero pictures (sent 2026-12-14) as lobby
    // portrait cards + profile avatar. Cropped portraits in
    // Resources/hero_<name>.jpg (+ _face for the avatar).
    static Sprite HeroPicture(string resource)
    {
        if (heroPicCache.TryGetValue(resource, out var hit))
            return hit;
        var tex = Resources.Load<Texture2D>(resource);
        Sprite spr = tex == null ? null : Sprite.Create(tex,
            new Rect(0f, 0f, tex.width, tex.height),
            new Vector2(0.5f, 0.5f));
        heroPicCache[resource] = spr;
        return spr;
    }
    // Profile
    InputField profileNameInput;
    Text profileLevelValueText;
    Image profileXpFill;
    Text profileXpText;
    readonly Dictionary<string, Text> profileStatValues =
        new Dictionary<string, Text>();
    LocalizedLabel profileFavHeroLabel;
    readonly List<(string key, Image badge, LocalizedLabel state)>
        achievementBadges =
            new List<(string, Image, LocalizedLabel)>();
    // Settings
    Slider soundVolumeSlider;
    Slider musicVolumeSlider;
    Slider sensitivitySlider;
    Text soundVolumeValue;
    Text musicVolumeValue;
    Text sensitivityValue;
    Button fpsToggleButton;
    LocalizedLabel fpsToggleLabel;
    LocalizedLabel lobbySoundLabel;
    LocalizedLabel lobbyVibrateLabel;
    bool shopNoticeVisible;
    bool inviteNoticeVisible;
    // Shop
    sealed class ShopItem
    {
        public string Id, Key, Slot, Icon, Tab;
        // Currency: "coins" / "gems" = local balance purchase;
        // "usd" = real-money pack (UI only until store accounts
        // + IAP SDK exist — button shows coming-soon notice).
        public string Currency;
        public int Price;
        public string PriceText;
        public int Amount; // pack contents
        public Color Tint;
        public string Hero; // outfit target hero ("" = all/none)
        // Jacket = main colour, Scarf = accent colour (shirts,
        // hats, hair, pants, krama all use this pair).
        public Color Jacket, Scarf, Shoes;
        public string BadgeKey; // featured/popular/best_value/""
        // Wave-2 variety fields.
        public string Style;    // hat/shirt style name ("" = plain)
        public string Picture;  // Resources picture (gun cards)
        public bool Pattern;    // camo pattern (shirt/pants)
        public bool Cargo;      // cargo pockets (pants)
        public bool Shorts;     // shorts look (pants)
        public float HairScale = 1f; // hair volume variation
        public Color Sole, Stripe;   // shoe colour groups
        public bool Glow;       // emissive shoe sole (gem item)
        // Style-reference outfit sets: full-set pieces.
        public Color PantsColor;
        public string SetHat;   // "cap" or ""
        public bool SetPonytail;
    }
    readonly List<ShopItem> shopItems = new List<ShopItem>();
    readonly Dictionary<string, Button> shopCards =
        new Dictionary<string, Button>();
    readonly Dictionary<string, LocalizedLabel> shopCardStates =
        new Dictionary<string, LocalizedLabel>();
    string shopSelectedId = "";
    Text shopCoinsText;
    Text shopGemsText;
    Text currencyCoinsText;
    Text currencyGemsText;
    Text currencyAdCoinsLimitText;
    Text currencyAdGemsLimitText;
    Button currencyFreeCoinsButton;
    Button currencyFreeGemsButton;
    GameObject currencyPackPanel;
    LocalizedLabel currencyPackTitle;
    LocalizedLabel currencyNotice;
    bool currencyNoticeVisible;
    readonly List<(Button btn, LocalizedLabel label, Text price)>
        currencyPackButtons =
            new List<(Button, LocalizedLabel, Text)>();
    string currencyPackKind = "coins";
    GameObject langPickerCanvas;
    GameObject langPickerPanel;
    readonly Dictionary<Language, Button> langPickerButtons =
        new Dictionary<Language, Button>();
    GameObject shopDetailIcon;
    LocalizedLabel shopDetailName;
    Text shopDetailPrice;
    Button shopActionButton;
    LocalizedLabel shopActionLabel;
    LocalizedLabel shopNoticeLabel;
    string shopTab = "coins";
    // Wave-2 grid paging: clothes tab holds 49 items, shoes 12;
    // 12 cards per page (3x4) keeps every card inside the panel
    // on the Y21 instead of overflowing/scrolling under the
    // detail preview.
    const int ShopPageSize = 12;
    int shopPage;
    Button shopPagePrevButton;
    Button shopPageNextButton;
    Text shopPageText;
    readonly Dictionary<string, Button> shopTabButtons =
        new Dictionary<string, Button>();
    // Merged lobby entry (Neang 2026-12-16): Wardrobe / Shop /
    // Inventory are ONE lobby button; these are the section tabs
    // inside the shared panel.
    readonly Dictionary<string, Button> shopSectionButtons =
        new Dictionary<string, Button>();
    GameObject shopFreePanel;
    Text shopAdCoinsLimitText;
    Text shopAdGemsLimitText;
    LocalizedLabel shopDetailBadge;
    // Mail / Invite / Friends (merged, Neang 2026-12-16)
    readonly Dictionary<string, Button> socialTabButtons =
        new Dictionary<string, Button>();
    readonly Dictionary<string, GameObject> socialPages =
        new Dictionary<string, GameObject>();
    string socialTab = "mail";
    public string SocialCurrentTab => socialTab;
    Text inviteRoomCodeText;
    InputField inviteJoinInput;
    LocalizedLabel inviteNoticeLabel;
    // Invite rewards panel (Neang 2026-12-16): share download
    // link, one-time +500 download bonus, simulated rewarded
    // ads (no ad SDK in N Zone yet) 50 coins x20/day,
    // 10 gems x10/day, daily counters in PlayerProfile.
    Button inviteRewardsButton;
    Button inviteClaimButton;
    Button inviteAdCoinsButton;
    Button inviteAdGemsButton;
    Text inviteAdCoinsCountText;
    Text inviteAdGemsCountText;
    LocalizedLabel inviteClaimLabel;
    LocalizedLabel inviteRewardsNotice;
    GameObject simAdOverlay;
    Text simAdCountdownText;
    bool simAdRunning;
    Sprite customAvatarSprite;
    // Replace with the real Play Store / download page link
    // when N Zone is published; shared by Invite Friends.
    public const string GameDownloadUrl =
        "https://github.com/lylyneang/n-zone";
    Text fpsText;
    float fpsEma;
    float fpsTimer;
    LocalizedLabel stepLabel;
    string lastStepKey = "";
    WeaponSystem playerWeapon;
    Image profilePanelAvatar;
    Text profilePanelAvatarText;
    Image hudProfileAvatar;
    Text hudProfileAvatarText;
    GameObject hudProfileCard;
    Button hudSettingsButton;
    GameObject hudJoystick;
    GameObject hudFireButton;
    GameObject hudDriveButton;
    GameObject hudBrakeButton;
    Text hudDriveLabel;
    Image hudFireImage;
    RectTransform hudFireRect;
    Image hudCrouchImage, hudProneImage, hudSnapImage, hudAutoRunImage;
    PlayerController hudPlayer;
    int lastHudStance = -1;
    bool lastHudSnapping;
    bool lastHudAutoRun;
    bool lastHudFireHeld;
    bool hudFireVisualKnown;
    Button[] hudQualityButtons;
    static Sprite circleSprite;
    static Sprite ringSprite;
    static readonly Dictionary<string, Sprite> fancyCache =
        new Dictionary<string, Sprite>();
    readonly List<Transform> lobbyMotes = new List<Transform>();
    readonly List<Vector3> lobbyMoteBase = new List<Vector3>();
    readonly List<LocalizedLabel> labels = new List<LocalizedLabel>();

    // Unity 2022.3 removed Arial.ttf as a built-in font; the legacy
    // runtime font is LegacyRuntime.ttf (Arial.ttf throws).
    static Font cachedFont;
    Font Font => cachedFont != null ? cachedFont :
        (cachedFont = Resources.GetBuiltinResource<Font>(
            "LegacyRuntime.ttf"));
    // Deep teal-slate panels + gold accent (v1.3.0 beauty pass);
    // translucent so the Phnom scenery glows through the menu.
    // Neon lobby theme (Lyly): deep navy/purple + cyan/violet/
    // magenta on EVERY panel/screen. Single source: NZoneTheme.
    static readonly Color PanelDark = NZoneTheme.Navy;
    static readonly Color ButtonDark = new Color(0.07f, 0.08f, 0.28f, 0.94f);
    static readonly Color ButtonGreen = NZoneTheme.CyanDeep;
    static readonly Color ButtonRed = new Color(0.72f, 0.16f, 0.42f, 0.94f);
    static readonly Color AccentGold = NZoneTheme.Cyan;
    static readonly Color PlayTop = new Color(0.35f, 0.25f, 0.95f, 1f);
    static readonly Color PlayBottom = new Color(0.10f, 0.55f, 0.85f, 1f);
    static readonly Color TealTop = new Color(0.05f, 0.62f, 0.72f, 1f);
    static readonly Color TealBottom = new Color(0.03f, 0.28f, 0.48f, 1f);
    static readonly Color SlateTop = new Color(0.13f, 0.12f, 0.42f, 0.96f);
    static readonly Color SlateBottom = new Color(0.04f, 0.04f, 0.20f, 0.96f);
    static readonly Color InviteTop = new Color(0.78f, 0.30f, 0.92f, 1f);
    static readonly Color InviteBottom = new Color(0.42f, 0.12f, 0.72f, 1f);
    static readonly Color ShopTop = new Color(0.48f, 0.25f, 0.95f, 1f);
    static readonly Color ShopBottom = new Color(0.16f, 0.08f, 0.52f, 1f);
    static readonly Color GoldTrim = new Color(0.20f, 0.92f, 0.98f, 0.95f);
    static readonly Color SoftTrim = new Color(0.72f, 0.55f, 1.00f, 0.45f);

    // A label that is either English Text or a pre-shaped Khmer
    // sprite, depending on the current language.
    sealed class LocalizedLabel
    {
        public string Key;
        public string EnglishText;
        public Text Text;
        public Image Image;
        public Vector2 Size;
        public float ImageHeight;

        public void SetKey(string key, string englishText = null)
        {
            Key = key;
            EnglishText = englishText;
            Refresh();
        }

        public void Refresh()
        {
            // Non-English: pre-shaped sprite for the CURRENT
            // language, resized to fit the container (long VI/ID
            // strings shrink instead of clipping). English: Text.
            if (Image != null)
                Image.sprite = LocalizedSprites.GetCurrent(Key);
            bool sprite = Localization.Current != Language.English &&
                          Image != null && Image.sprite != null;
            if (Image != null)
            {
                Image.gameObject.SetActive(sprite);
                if (sprite && ImageHeight > 0f)
                {
                    float aspect = Image.sprite.rect.width /
                                   Image.sprite.rect.height;
                    float maxW = Size.x;
                    var parentRt = Image.transform.parent != null
                        ? Image.transform.parent
                            .GetComponent<RectTransform>() : null;
                    if (parentRt != null && parentRt.sizeDelta.x > 0f)
                        maxW = Mathf.Min(maxW, parentRt.sizeDelta.x);
                    float w = Mathf.Min(ImageHeight * aspect, maxW);
                    var rt = Image.GetComponent<RectTransform>();
                    if (rt != null)
                        rt.sizeDelta = new Vector2(w, w / aspect);
                }
            }
            if (Text != null)
            {
                Text.gameObject.SetActive(!sprite);
                if (!sprite)
                    Text.text = EnglishText ??
                                Localization.GetEnglish(Key);
            }
        }
    }

    public void Build(GameBootstrap boot)
    {
        bootstrap = boot;
        characterSelect = FindObjectOfType<CharacterSelect>();
        // Menu builds from GameBootstrap.Awake, before CharacterSelect's
        // Start — make sure the roster exists so labels are correct.
        characterSelect?.EnsureInitialized();
        if (characterSelect != null)
        {
            string savedHero = PlayerPrefs.GetString(
                "nzone_selected_hero", "");
            selectedCharIndex = characterSelect.characters.FindIndex(
                d => d.characterName == savedHero);
            if (selectedCharIndex < 0) selectedCharIndex = 0;
            characterSelect.Select(selectedCharIndex);
            // Migrate old saved hero (Sokha/Kosal/...) to Lyfa.
            PlayerPrefs.SetString("nzone_selected_hero",
                characterSelect.Selected.characterName);
            PlayerPrefs.Save();
        }
        if (FindObjectOfType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }
        // Each section guarded: even if HUD/loading construction hit
        // a problem, the menu itself must still appear.
        PlayerProfile.EnsureWelcomeGrant();
        AdManager.Ensure();
        try { BuildMenu(); BuildLobbyPanels(); StyleRoundedPass(menuCanvas); }
        catch (Exception e) { Debug.LogException(e); }
        try { BuildLanguagePicker(); }
        catch (Exception e) { Debug.LogException(e); }
        try { ApplyEquippedCosmetics(false); }
        catch (Exception e) { Debug.LogException(e); }
        try { BuildHUD(); ApplyHudLayout();
              if (hudCanvas != null) hudCanvas.SetActive(false); }
        catch (Exception e) { Debug.LogException(e); }
        try { BuildLoading(); StyleRoundedPass(loadingCanvas);
              if (loadingCanvas != null) loadingCanvas.SetActive(false); }
        catch (Exception e) { Debug.LogException(e); }
        RefreshAllLabels();
        // Replay from the end screen: jump straight into a new
        // match at the same difficulty (loading screen shows).
        if (PlayerPrefs.GetInt("nzone_autostart", 0) == 1)
        {
            PlayerPrefs.SetInt("nzone_autostart", 0);
            PlayerPrefs.Save();
            selectedDifficulty = (Difficulty)Mathf.Clamp(
                PlayerPrefs.GetInt("nzone_autostart_diff", 1), 0, 3);
            StartCoroutine(AutoStartMatch());
        }
        // Lobby 3D stage loads AFTER the UI's first frames so the
        // lobby UI is on screen immediately even on the Vivo Y21.
        StartCoroutine(BuildLobbyStage());
    }

    System.Collections.IEnumerator AutoStartMatch()
    {
        yield return null;
        yield return null;
        PressPlay();
    }

    void Update()
    {
        UpdatePanelAnimation();
        UpdateBannerVisibility();
        UpdateDebugOverlay();
        if (fpsText != null)
        {
            bool showFps = FpsDisplayOn && hudCanvas != null &&
                           hudCanvas.activeSelf;
            if (fpsText.transform.parent.gameObject.activeSelf != showFps)
                fpsText.transform.parent.gameObject.SetActive(showFps);
            if (showFps && Time.unscaledDeltaTime > 0f)
            {
                float inst = 1f / Time.unscaledDeltaTime;
                fpsEma = fpsEma <= 0f ? inst
                    : Mathf.Lerp(fpsEma, inst, 0.05f);
                fpsTimer -= Time.unscaledDeltaTime;
                if (fpsTimer <= 0f)
                {
                    fpsTimer = 0.25f;
                    fpsText.text = "FPS " + Mathf.RoundToInt(fpsEma);
                }
            }
        }
        if (MenuVisible && lobbyHero != null)
        {
            // Slow turntable sway: hero stays mostly facing camera.
            lobbyTime += Time.unscaledDeltaTime;
            lobbyHero.transform.localRotation = Quaternion.Euler(
                0f, 198f + Mathf.Sin(lobbyTime * 0.25f) * 9f, 0f);
            // Centre hero picture: idle bob + breathing scale,
            // switch pop-in, pulsing glow, rotating rings,
            // rising sparkles. Cheap: a few quads, no lights.
            float pulse = 0.5f + 0.5f * Mathf.Sin(lobbyTime * 2.2f);
            if (lobbyPic != null)
            {
                heroSwitchT = Mathf.Min(1f,
                    heroSwitchT + Time.unscaledDeltaTime * 2.6f);
                float ease = 1f - Mathf.Pow(1f - heroSwitchT, 3f);
                // Human idle (Neang: like a real person): slow
                // breathing ~4 s, weight-shift sway, micro
                // body movement. Cutout is one picture, so this
                // is layered transform motion, not joint anim.
                float breath = Mathf.Sin(lobbyTime * 1.57f);
                float sway = Mathf.Sin(lobbyTime * 0.45f);
                float micro = Mathf.Sin(lobbyTime * 0.9f + 1.3f);
                // Raise-gun cycle 5.5 s, natural timing:
                // anticipation dip, smooth raise, hold with
                // micro tremor, slower lower.
                float cyc = lobbyTime % 5.5f;
                float raise;
                if (cyc < 1.4f) raise = 0f;
                else if (cyc < 1.7f)
                    raise = -0.12f * Mathf.Sin((cyc - 1.4f) / 0.3f * Mathf.PI);
                else if (cyc < 2.6f)
                {
                    float t = (cyc - 1.7f) / 0.9f;
                    raise = t * t * (3f - 2f * t);
                }
                else if (cyc < 4.0f)
                    raise = 1f + Mathf.Sin(lobbyTime * 7f) * 0.008f;
                else if (cyc < 5.1f)
                {
                    float t = (cyc - 4.0f) / 1.1f;
                    raise = 1f - t * t * (3f - 2f * t);
                }
                else raise = 0f;
                float hx = (1f - ease) * 0.55f + sway * 0.022f
                    - raise * 0.035f;
                float hy = 1.06f + breath * 0.012f + raise * 0.065f;
                lobbyPic.localPosition = new Vector3(hx, hy, 3.10f);
                lobbyPic.localRotation = Quaternion.Euler(0f,
                    sway * 1.2f, sway * 0.7f + micro * 0.25f + raise * 5f);
                if (lobbyMuzzleMat != null)
                    lobbyMuzzleMat.color = new Color(1f, 0.85f, 0.45f,
                        Mathf.Max(0f, raise) * (0.45f + pulse * 0.3f));
                // Breathing chest: taller + slightly narrower
                // on inhale, like a real torso.
                float sc = (0.82f + 0.18f * ease)
                    * (1f + Mathf.Max(0f, raise) * 0.025f);
                lobbyPic.localScale = new Vector3(
                    sc * (1f - breath * 0.006f),
                    sc * (1f + breath * 0.010f), 1f);
                if (lobbyPicMat != null)
                    lobbyPicMat.color = new Color(1f, 1f, 1f, ease);
                // Rim light follows hero with slight lag (depth).
                if (lobbyRim != null)
                {
                    lobbyRim.localPosition = new Vector3(
                        hx + sway * 0.010f, hy + 0.008f, 3.13f);
                    lobbyRim.localRotation = lobbyPic.localRotation;
                    float rs = sc * 1.025f;
                    lobbyRim.localScale = new Vector3(
                        rs * (1f - breath * 0.006f),
                        rs * (1f + breath * 0.010f), 1f);
                    if (lobbyRimMat != null)
                        lobbyRimMat.color = new Color(1.4f, 2.6f, 3.0f,
                            ease * (0.35f + pulse * 0.18f
                                + Mathf.Max(0f, raise) * 0.15f));
                }
                // Highlight sweep across the body every ~6 s.
                if (lobbySweep != null)
                {
                    float st = (lobbyTime % 6f) / 6f;
                    float sx = Mathf.Lerp(-0.75f, 0.75f, st);
                    lobbySweep.localPosition =
                        new Vector3(hx + sx, hy, 3.04f);
                    if (lobbySweepMat != null)
                        lobbySweepMat.color = new Color(0.75f, 0.95f, 1f,
                            ease * 0.20f * Mathf.Sin(st * Mathf.PI));
                }
                // Contact shadow shrinks as hero lifts.
                if (lobbyShadow != null)
                {
                    float lift = Mathf.Max(0f, raise);
                    lobbyShadow.localPosition =
                        new Vector3(hx, 0.045f, 3.06f);
                    lobbyShadow.localScale = Vector3.one
                        * (1f - lift * 0.12f);
                    if (lobbyShadowMat != null)
                        lobbyShadowMat.color = new Color(0f, 0f, 0.05f,
                            ease * (0.55f - lift * 0.15f));
                }
                // Gun overlay: shoulder pivot raises the gun,
                // fires 3 shots in the hold (flash, recoil
                // kick, shell eject), then lowers.
                if (lobbyGunPivot != null)
                {
                    float r01 = Mathf.Clamp01(raise);
                    float shot = 0f;
                    foreach (float st0 in new[] { 2.85f, 3.25f, 3.65f })
                    {
                        float dt = cyc - st0;
                        if (dt >= 0f && dt < 0.22f)
                            shot = Mathf.Max(shot, 1f - dt / 0.22f);
                    }
                    lobbyGunPivot.localPosition = new Vector3(
                        hx + 0.20f - shot * 0.035f,
                        hy - 0.02f + r01 * 0.30f + shot * 0.012f, 3.03f);
                    lobbyGunPivot.localRotation = Quaternion.Euler(
                        0f, 0f, Mathf.Lerp(-52f, -4f, r01)
                        + shot * 4f + sway * 0.7f);
                    if (lobbyGunMat != null)
                        lobbyGunMat.color = new Color(1f, 1f, 1f,
                            0f); // overlay hidden: hand cannot move in cutout
                    if (lobbyFlashMat != null)
                        lobbyFlashMat.color = new Color(1f, 0.75f, 0.3f,
                            shot * 0.95f);
                    if (lobbyShell != null)
                    {
                        float dt = cyc - 3.25f;
                        bool flying = dt >= 0f && dt < 0.55f;
                        lobbyShell.localPosition = new Vector3(
                            hx + 0.30f + dt * 0.55f,
                            hy + 0.40f + dt * 0.75f - dt * dt * 2.4f,
                            3.02f);
                        lobbyShell.localRotation = Quaternion.Euler(
                            0f, 0f, dt * 540f);
                        if (lobbyShellMat != null)
                            lobbyShellMat.color = new Color(1f, 0.8f, 0.3f,
                                flying ? 1f : 0f);
                    }
                }
            }
            if (lobbyRing != null)
                lobbyRing.localRotation =
                    Quaternion.Euler(0f, lobbyTime * 36f, 0f);
            if (lobbyRing2 != null)
                lobbyRing2.localRotation =
                    Quaternion.Euler(0f, -lobbyTime * 24f, 0f);
            // Drifting golden motes (fireflies/dust) around the hero.
            for (int i = 0; i < lobbyMotes.Count; i++)
            {
                if (lobbyMotes[i] == null) continue;
                Vector3 b = lobbyMoteBase[i];
                float ph = lobbyTime * 0.35f + i * 1.7f;
                lobbyMotes[i].localPosition = b + new Vector3(
                    Mathf.Sin(ph) * 0.35f,
                    Mathf.Sin(ph * 1.4f + 1f) * 0.22f,
                    Mathf.Cos(ph * 0.8f) * 0.25f);
            }
        }
        // Reloading indicator follows the player's weapon state.
        if (hudCanvas != null && hudCanvas.activeSelf && HUD.Instance != null)
        {
            if (playerWeapon == null)
            {
                var player = GameObject.Find("Player");
                playerWeapon = player != null
                    ? player.GetComponent<WeaponSystem>() : null;
            }
            HUD.Instance.SetReloading(playerWeapon != null &&
                                      playerWeapon.IsReloading);
            if (hudPlayer == null)
            {
                var pObj = GameObject.Find("Player");
                hudPlayer = pObj != null
                    ? pObj.GetComponent<PlayerController>() : null;
            }
            if (hudPlayer != null &&
                ((int)hudPlayer.Stance != lastHudStance ||
                 hudPlayer.IsSnapping != lastHudSnapping ||
                 MobileControls.AutoRunActive != lastHudAutoRun))
            {
                lastHudStance = (int)hudPlayer.Stance;
                lastHudSnapping = hudPlayer.IsSnapping;
                lastHudAutoRun = MobileControls.AutoRunActive;
                if (hudAutoRunImage != null)
                    hudAutoRunImage.color =
                        MobileControls.AutoRunActive
                        ? AccentGold
                        : new Color(0.10f, 0.55f, 0.32f, 0.94f);
                if (hudCrouchImage != null)
                    hudCrouchImage.color =
                        hudPlayer.Stance == PlayerStance.Crouch
                        ? AccentGold
                        : new Color(0.08f, 0.48f, 0.50f, 0.94f);
                if (hudProneImage != null)
                    hudProneImage.color =
                        hudPlayer.Stance == PlayerStance.Prone
                        ? AccentGold
                        : new Color(0.38f, 0.30f, 0.72f, 0.94f);
                if (hudSnapImage != null)
                    hudSnapImage.color = hudPlayer.IsSnapping
                        ? new Color(1f, 0.30f, 0.12f, 0.98f)
                        : new Color(0.92f, 0.58f, 0.10f, 0.94f);
            }
            if (hudDriveButton != null && hudPlayer != null)
            {
                bool showDrive = hudPlayer.NearVehicle;
                if (hudDriveButton.activeSelf != showDrive)
                    hudDriveButton.SetActive(showDrive);
                if (hudBrakeButton != null &&
                    hudBrakeButton.activeSelf !=
                        (hudPlayer.DrivingVehicle != null))
                    hudBrakeButton.SetActive(
                        hudPlayer.DrivingVehicle != null);
                if (hudDriveLabel != null)
                    hudDriveLabel.text = hudPlayer.DrivingVehicle != null
                        ? "EXIT" : "DRIVE";
            }
            if (hudFireButton != null && hudFireRect != null)
            {
                bool fireHeld = MobileControls.FireHeld;
                float target = hudFireUserScale *
                               (fireHeld ? 0.92f : 1f);
                float cur = hudFireRect.localScale.x;
                if (Mathf.Abs(cur - target) > 0.001f)
                {
                    float next = Mathf.Lerp(cur, target,
                        1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
                    hudFireRect.localScale = new Vector3(next, next, 1f);
                }
                if (hudFireImage != null &&
                    (!hudFireVisualKnown || fireHeld != lastHudFireHeld))
                {
                    hudFireVisualKnown = true;
                    lastHudFireHeld = fireHeld;
                    hudFireImage.color = fireHeld
                        ? new Color(1f, 0.42f, 0.16f, 0.98f) : ButtonRed;
                }
            }
        }
        if (!loading || progressText == null) return;
        // Animated dots prove the main thread is alive; the stall
        // timer shows how long the current step has been running, so
        // a screenshot pinpoints where loading stopped.
        string dots = new string('.', 1 + (int)(Time.realtimeSinceStartup * 2f) % 3);
        float stall = Time.realtimeSinceStartup - lastProgressTime;
        // Step name is a localized label (Khmer sprite / English
        // text); the progress line itself is just % + stall seconds.
        string stepKey = "step_" + (progressStep.StartsWith("bot") ||
                                    progressStep == "roster" ? "bots" :
                                    progressStep == "seed" ? "start" :
                                    progressStep);
        if (stepLabel != null && stepKey != lastStepKey &&
            Localization.HasEnglish(stepKey))
        {
            lastStepKey = stepKey;
            stepLabel.SetKey(stepKey);
        }
        progressText.text = $"{Mathf.RoundToInt(progressValue * 100f)}%" +
            (stall > 3f ? $"  ({stall:0}s)" : "");
        if (loadingFill != null)
        {
            float w = 760f * Mathf.Clamp01(progressValue);
            loadingFill.sizeDelta = new Vector2(w, 22f);
            loadingFill.anchoredPosition = new Vector2(-380f + w * 0.5f, 0f);
        }
        tipTimer += Time.unscaledDeltaTime;
        if (tipTimer > 4f && tipLabel != null)
        {
            tipTimer = 0f;
            tipIndex = (tipIndex + 1) % 3;
            tipLabel.SetKey("tip" + (tipIndex + 1));
        }
    }

    // Diagnostics line (camera/player position, HP, enabled
    // renderer count, ground shader, smoothed fps). Hidden in
    // normal play since v1.8.0 — Lyly's screenshot showed it, and
    // its 2 s FindObjectsOfType<Renderer> scan over ~11.8k mostly
    // disabled merged-static originals could itself hitch a frame
    // (the "fps 4" sample was one instantaneous frame). Enable
    // only via -nzonedebug or PlayerPrefs "nzone_debug_overlay"=1.
    public static bool DebugOverlayEnabled
    {
        get
        {
            if (PlayerPrefs.GetInt("nzone_debug_overlay", 0) == 1)
                return true;
            foreach (var arg in System.Environment.GetCommandLineArgs())
                if (arg == "-nzonedebug") return true;
            return false;
        }
    }
    float debugFpsEma;
    void UpdateDebugOverlay()
    {
        if (debugText == null || !debugText.gameObject.activeSelf ||
            hudCanvas == null || !hudCanvas.activeSelf) return;
        if (Time.unscaledDeltaTime > 0f)
        {
            float inst = 1f / Time.unscaledDeltaTime;
            debugFpsEma = debugFpsEma <= 0f ? inst
                : Mathf.Lerp(debugFpsEma, inst, 0.05f);
        }
        debugTimer -= Time.unscaledDeltaTime;
        if (debugTimer > 0f) return;
        debugTimer = 0.5f;
        if (debugPlayer == null)
        {
            var player = GameObject.Find("Player");
            debugPlayer = player != null ? player.transform : null;
            debugHealth = player != null
                ? player.GetComponent<Health>() : null;
        }
        debugSlowTimer -= 0.5f;
        if (debugSlowTimer <= 0f)
        {
            debugSlowTimer = 2f;
            if (debugGroundRenderer == null)
            {
                var ground = GameObject.Find("Ground");
                debugGroundRenderer = ground != null
                    ? ground.GetComponent<Renderer>() : null;
            }
            debugShader = debugGroundRenderer != null &&
                debugGroundRenderer.sharedMaterial != null &&
                debugGroundRenderer.sharedMaterial.shader != null
                ? debugGroundRenderer.sharedMaterial.shader.name : "none";
            debugRendererCount = 0;
            foreach (var r in FindObjectsOfType<Renderer>())
                if (r.enabled) debugRendererCount++;
        }
        var cam = Camera.main;
        float fps = debugFpsEma;
        debugText.text =
            $"cam {(cam != null ? cam.transform.position.ToString("0.0") : "?")} " +
            $"py {(debugPlayer != null ? debugPlayer.position.y : 0f):0.00} " +
            $"hp {(debugHealth != null ? debugHealth.CurrentHealth : -1)} " +
            $"rend {debugRendererCount} shader {debugShader} fps {fps:0}";
    }

    void SetProgress(float value, string step)
    {
        progressValue = value;
        progressStep = step;
        lastProgressTime = Time.realtimeSinceStartup;
    }

    // Neon loading screen (Neang design 2026-12-16): purple/cyan
    // city art background, code UI on top — real progress bar,
    // percent, current step and a rotating gameplay tip.
    void BuildLoading()
    {
        loadingCanvas = MakeCanvas("LoadingCanvas", 30);
        var bgTex = Resources.Load<Texture2D>("loading_bg");
        var loadBg = MakePanel(loadingCanvas, "Background",
            new Color(0.05f, 0.03f, 0.14f, 1f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400f, 800f));
        if (bgTex != null)
        {
            var img = loadBg.GetComponent<Image>();
            img.sprite = Sprite.Create(bgTex,
                new Rect(0, 0, bgTex.width, bgTex.height),
                new Vector2(0.5f, 0.5f));
            img.color = Color.white;
            img.preserveAspect = false;
        }
        loadBg.GetComponent<Image>().raycastTarget = false;
        var shade = MakePanel(loadingCanvas, "LoadingShade",
            new Color(0.02f, 0.01f, 0.08f, 0.35f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400f, 800f));
        shade.GetComponent<Image>().raycastTarget = false;
        MakeText(loadingCanvas, "Title", "N ZONE", 44,
            new Color(0.55f, 0.97f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -52f), new Vector2(700f, 70f));
        BuildLoadingRoster();
        // Tip card bottom-left.
        var tipCard = MakePanel(loadingCanvas, "TipCard",
            new Color(0.04f, 0.03f, 0.16f, 0.82f),
            new Vector2(0f, 0f), new Vector2(238f, 168f),
            new Vector2(430f, 104f));
        StyleRounded(tipCard.GetComponent<Image>(),
            new Color(0.10f, 0.06f, 0.30f, 0.88f),
            new Color(0.03f, 0.02f, 0.14f, 0.88f), GoldTrim);
        tipCard.GetComponent<Image>().raycastTarget = false;
        MakeLocalizedLabel(tipCard, "TipTitle", "tip", 24,
            new Color(0.55f, 0.97f, 1f), new Vector2(0.5f, 0.5f),
            new Vector2(-150f, 28f), new Vector2(120f, 40f), 32f);
        tipLabel = MakeLocalizedLabel(tipCard, "TipText", "tip1", 21,
            Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -18f), new Vector2(404f, 52f), 34f);
        // Bottom progress bar.
        var barCard = MakePanel(loadingCanvas, "LoadingBarCard",
            new Color(0.04f, 0.03f, 0.16f, 0.88f),
            new Vector2(0.5f, 0f), new Vector2(0f, 62f),
            new Vector2(1180f, 104f));
        StyleRounded(barCard.GetComponent<Image>(),
            new Color(0.12f, 0.06f, 0.34f, 0.92f),
            new Color(0.03f, 0.02f, 0.16f, 0.92f), GoldTrim);
        barCard.GetComponent<Image>().raycastTarget = false;
        MakeLocalizedLabel(barCard, "LoadingLabel", "loading", 26,
            new Color(0.55f, 0.97f, 1f), new Vector2(0.5f, 0.5f),
            new Vector2(-478f, 14f), new Vector2(200f, 44f), 36f);
        var track = MakePanel(barCard, "LoadingTrack",
            new Color(0.05f, 0.04f, 0.20f, 0.95f),
            new Vector2(0.5f, 0.5f), new Vector2(30f, 14f),
            new Vector2(760f, 22f));
        track.GetComponent<Image>().raycastTarget = false;
        var fill = MakePanel(track, "LoadingFill",
            new Color(0.25f, 0.90f, 1f, 1f),
            new Vector2(0.5f, 0.5f), new Vector2(-380f, 0f),
            new Vector2(0f, 22f));
        fill.GetComponent<Image>().raycastTarget = false;
        loadingFill = fill.GetComponent<RectTransform>();
        progressText = MakeText(barCard, "ProgressText", "0%", 34,
            Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(492f, 14f), new Vector2(150f, 48f));
        stepLabel = MakeLocalizedLabel(barCard, "StepLabel", "step_start",
            20, new Color(0.80f, 0.75f, 1f), new Vector2(0.5f, 0.5f),
            new Vector2(30f, -30f), new Vector2(700f, 36f), 28f);
        var errLabel = MakeLocalizedLabel(loadingCanvas, "ErrorTitle", "error", 30,
            new Color(1f, 0.45f, 0.4f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(500f, 48f), 40f);
        errorTitle = errLabel.Text.transform.parent.gameObject;
        errorText = MakeText(loadingCanvas, "ErrorText", "", 22,
            new Color(1f, 0.6f, 0.55f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(1050f, 110f));
        continueButton = MakeLocalizedButton(loadingCanvas, "ContinueButton", "continue",
            30, ButtonGreen, new Vector2(0.5f, 0.5f), new Vector2(-175f, -130f),
            new Vector2(300f, 80f), ProceedToMatch, 48f);
        menuButton = MakeLocalizedButton(loadingCanvas, "MenuButton", "menu",
            30, ButtonDark, new Vector2(0.5f, 0.5f), new Vector2(175f, -130f),
            new Vector2(300f, 80f), BackToMenu, 44f);
        ShowLoadingError(null);
    }

    // Loading roster: selected hero big in the centre, the 10
    // bots in framed cards, 5 left + 5 right (Neang 2026-12-27:
    // "ពេលដល់ផ្ទាំង loading ត្រូវបង្ហាញ ១០ បត នេះ នឹង hero
    // ដែលយើងបានជ្រើសរើស"). Pictures are the same hero/bot
    // images used in gameplay (cutout parts) and the lobby.
    void BuildLoadingRoster()
    {
        var center = new Vector2(0.5f, 0.5f);
        for (int i = 0; i < 10; i++)
        {
            int side = i < 5 ? -1 : 1;
            int slot = i % 5;
            float x = side * (138f + slot * 103f);
            var card = MakePanel(loadingCanvas, "LoadingBotCard" + i,
                new Color(0.05f, 0.03f, 0.18f, 0.85f), center,
                new Vector2(x, 62f), new Vector2(96f, 320f));
            StyleRounded(card.GetComponent<Image>(),
                new Color(0.13f, 0.07f, 0.36f, 0.92f),
                new Color(0.03f, 0.02f, 0.16f, 0.92f),
                new Color(0.45f, 0.30f, 0.95f, 0.95f));
            card.GetComponent<Image>().raycastTarget = false;
            var pic = MakePanel(card, "Picture", Color.white, center,
                new Vector2(0f, 14f), new Vector2(88f, 284f));
            var picImg = pic.GetComponent<Image>();
            picImg.preserveAspect = false;
            picImg.raycastTarget = false;
            loadingBotImages.Add(picImg);
            var label = MakeText(card, "Name", "", 17,
                new Color(0.80f, 0.85f, 1f), center,
                new Vector2(0f, -146f), new Vector2(92f, 26f));
            loadingBotNames.Add(label);
        }
        var heroCard = MakePanel(loadingCanvas, "LoadingHeroCard",
            new Color(0.08f, 0.05f, 0.24f, 0.90f), center,
            new Vector2(0f, 52f), new Vector2(176f, 440f));
        StyleRounded(heroCard.GetComponent<Image>(),
            new Color(0.20f, 0.10f, 0.48f, 0.95f),
            new Color(0.04f, 0.02f, 0.20f, 0.95f),
            new Color(1f, 0.82f, 0.25f, 1f));
        heroCard.GetComponent<Image>().raycastTarget = false;
        var heroPic = MakePanel(heroCard, "Picture", Color.white, center,
            new Vector2(0f, 16f), new Vector2(166f, 396f));
        loadingHeroImage = heroPic.GetComponent<Image>();
        loadingHeroImage.preserveAspect = true;
        loadingHeroImage.raycastTarget = false;
        loadingHeroName = MakeText(heroCard, "Name", "", 27,
            new Color(1f, 0.85f, 0.35f), center,
            new Vector2(0f, -198f), new Vector2(170f, 38f));
        RefreshLoadingRoster();
    }

    // Fills the roster with the currently selected hero + the
    // 10-bot roster. Called when Play is pressed (selection may
    // have changed since the screen was built).
    public void RefreshLoadingRoster()
    {
        if (characterSelect != null) characterSelect.EnsureInitialized();
        string heroName = characterSelect != null &&
                          characterSelect.Selected != null
            ? characterSelect.Selected.characterName : "Lyfa";
        string heroRes = "hero_" + heroName.ToLowerInvariant() + "_full";
        if (loadingHeroImage != null)
            loadingHeroImage.sprite = HeroPicture(heroRes)
                ?? HeroPicture("hero_lyfa_full");
        if (loadingHeroName != null)
            loadingHeroName.text = DisplayName(heroName);
        var bots = characterSelect != null
            ? characterSelect.BotRoster()
            : new List<CharacterData>();
        for (int i = 0; i < loadingBotImages.Count; i++)
        {
            string botName = i < bots.Count ? bots[i].characterName : "";
            if (loadingBotImages[i] != null)
                loadingBotImages[i].sprite = botName.Length > 0
                    ? HeroPicture("Bots/bot_" + botName.ToLowerInvariant())
                    : null;
            if (i < loadingBotNames.Count && loadingBotNames[i] != null)
                loadingBotNames[i].text = botName;
        }
    }

    // Screenshot/test hook: show the loading screen at a progress.
    public void ShowLoadingForShot(float progress)
    {
        if (menuCanvas != null) menuCanvas.SetActive(false);
        if (loadingCanvas != null) loadingCanvas.SetActive(true);
        loading = true;
        RefreshLoadingRoster();
        SetProgress(progress, "bots");
    }

    void ShowLoadingError(string message)
    {
        bool show = !string.IsNullOrEmpty(message);
        if (errorTitle != null) errorTitle.SetActive(show);
        if (errorText != null)
        {
            errorText.gameObject.SetActive(show);
            errorText.text = show ? message : "";
        }
        if (continueButton != null) continueButton.gameObject.SetActive(show);
        if (menuButton != null) menuButton.gameObject.SetActive(show);
    }

    void BackToMenu()
    {
        loading = false;
        if (loadingCanvas != null) loadingCanvas.SetActive(false);
        if (menuCanvas != null) menuCanvas.SetActive(true);
        StartCoroutine(BuildLobbyStage());
    }

    // ---------- helpers ----------

    GameObject MakeCanvas(string name, int sortOrder)
    {
        var go = new GameObject(name);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortOrder;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        return go;
    }

    static RectTransform Rect(GameObject go, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var rt = go.GetComponent<RectTransform>();
        if (rt == null) rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    GameObject MakePanel(GameObject parent, string name, Color color, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        Rect(go, anchor, pos, size);
        var img = go.AddComponent<Image>();
        img.color = color;
        return go;
    }

    static Sprite MakeRadialSprite(bool ring)
    {
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = (x + 0.5f) / n * 2f - 1f;
            float dy = (y + 0.5f) / n * 2f - 1f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float a = ring
                ? Mathf.Clamp01((0.055f - Mathf.Abs(r - 0.90f)) / 0.055f)
                : Mathf.Clamp01((1f - r) / 0.035f);
            px[y * n + x] = new Color32(255, 255, 255,
                (byte)Mathf.RoundToInt(a * 255f));
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n),
            new Vector2(0.5f, 0.5f), 100f);
    }

    GameObject MakeCircle(GameObject parent, string name, Color color,
                          Vector2 anchor, Vector2 pos, Vector2 size,
                          bool ring = false)
    {
        var go = MakePanel(parent, name, color, anchor, pos, size);
        var img = go.GetComponent<Image>();
        if (ring)
        {
            if (ringSprite == null) ringSprite = MakeRadialSprite(true);
            img.sprite = ringSprite;
        }
        else
        {
            if (circleSprite == null) circleSprite = MakeRadialSprite(false);
            img.sprite = circleSprite;
        }
        img.preserveAspect = true;
        return go;
    }

    // Rounded-corner vertical-gradient sprite with a baked border
    // and top highlight (Lyly: "ជ្រុងដាក់អោយកោង" — rounded
    // corners). 96px source, 9-sliced with a 28px border so any
    // panel/button size keeps clean corners. Cached per palette.
    static Sprite RoundedGradient(Color top, Color bottom, Color border)
    {
        string key = top + "|" + bottom + "|" + border;
        if (fancyCache.TryGetValue(key, out var cached)) return cached;
        const int n = 96;
        const float radius = 26f;
        const float borderW = 3f;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float fx = x + 0.5f, fy = y + 0.5f;
            // Signed distance to the rounded rect (negative inside).
            float dx = Mathf.Max(Mathf.Abs(fx - n / 2f) - (n / 2f - radius), 0f);
            float dy = Mathf.Max(Mathf.Abs(fy - n / 2f) - (n / 2f - radius), 0f);
            float dist = Mathf.Sqrt(dx * dx + dy * dy) - radius;
            float alpha = Mathf.Clamp01(0.5f - dist);
            Color c = Color.Lerp(bottom, top, fy / n);
            // Soft top highlight sheen.
            c = Color.Lerp(c, Color.white,
                Mathf.Clamp01((fy / n - 0.78f) / 0.22f) * 0.16f);
            // Border ring just inside the edge.
            float ring = Mathf.Clamp01(1f - Mathf.Abs(dist + borderW) / borderW);
            c = Color.Lerp(c, border, ring * 0.9f);
            c.a *= alpha;
            px[y * n + x] = c;
        }
        tex.SetPixels32(px);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;
        var sprite = Sprite.Create(tex, new Rect(0, 0, n, n),
            new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
            new Vector4(28f, 28f, 28f, 28f));
        fancyCache[key] = sprite;
        return sprite;
    }

    static void StyleRounded(Image img, Color top, Color bottom, Color border)
    {
        if (img == null) return;
        img.sprite = RoundedGradient(top, bottom, border);
        img.type = Image.Type.Sliced;
        img.color = Color.white;
    }

    static void StyleRounded(Button btn, Color top, Color bottom, Color border)
    {
        if (btn == null) return;
        StyleRounded(btn.GetComponent<Image>(), top, bottom, border);
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
        colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
        colors.selectedColor = Color.white;
        colors.fadeDuration = 0.08f;
        btn.colors = colors;
    }

    // Gradient pair derived from a flat base colour (for generic
    // panels/cards): lighter top, deeper bottom, soft trim.
    static void StyleRounded(Image img, Color baseColor, Color border)
    {
        Color top = Color.Lerp(baseColor, Color.white, 0.16f);
        Color bottom = Color.Lerp(baseColor, Color.black, 0.22f);
        top.a = bottom.a = baseColor.a;
        StyleRounded(img, top, bottom, border);
    }

    Text MakeText(GameObject parent, string name, string text, int fontSize, Color color,
        Vector2 anchor, Vector2 pos, Vector2 size, TextAnchor align = TextAnchor.MiddleCenter)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        Rect(go, anchor, pos, size);
        var t = go.AddComponent<Text>();
        t.font = Font;
        t.fontSize = fontSize;
        t.color = color;
        t.text = text;
        t.alignment = align;
        t.raycastTarget = false;
        return t;
    }

    Button MakeButton(GameObject parent, string name, string label, int fontSize, Color color,
        Vector2 anchor, Vector2 pos, Vector2 size, UnityAction onClick)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        Rect(go, anchor, pos, size);
        var img = go.AddComponent<Image>();
        img.color = color;
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        if (onClick != null) btn.onClick.AddListener(onClick);
        MakeText(go, "Label", label, fontSize, Color.white,
            new Vector2(0.5f, 0.5f), Vector2.zero, size, TextAnchor.MiddleCenter);
        return btn;
    }

    // Static label: English Text or pre-shaped Khmer sprite.
    LocalizedLabel MakeLocalizedLabel(GameObject parent, string name, string key,
        int fontSize, Color color, Vector2 anchor, Vector2 pos, Vector2 size,
        float imageHeight, string englishText = null)
    {
        var container = new GameObject(name);
        container.transform.SetParent(parent.transform, false);
        Rect(container, anchor, pos, size);

        var textGO = new GameObject("Text");
        textGO.transform.SetParent(container.transform, false);
        var trt = textGO.AddComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero;
        trt.offsetMax = Vector2.zero;
        var text = textGO.AddComponent<Text>();
        text.font = Font;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;

        var imageGO = new GameObject("KhmerImage");
        imageGO.transform.SetParent(container.transform, false);
        var image = imageGO.AddComponent<Image>();
        image.sprite = LocalizedSprites.GetCurrent(key);
        image.color = color;
        image.preserveAspect = true;
        image.raycastTarget = false;
        float aspect = image.sprite != null
            ? image.sprite.rect.width / image.sprite.rect.height : 1f;
        float w = Mathf.Min(imageHeight * aspect, size.x);
        float h = w / aspect;
        Rect(imageGO, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w, h));

        var label = new LocalizedLabel
        {
            Key = key,
            EnglishText = englishText,
            Text = text,
            Image = image,
            Size = size,
            ImageHeight = imageHeight,
        };
        labels.Add(label);
        label.Refresh();
        return label;
    }

    Button MakeLocalizedButton(GameObject parent, string name, string key,
        int fontSize, Color color, Vector2 anchor, Vector2 pos, Vector2 size,
        UnityAction onClick, float imageHeight)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        Rect(go, anchor, pos, size);
        var img = go.AddComponent<Image>();
        img.color = color;
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        if (onClick != null) btn.onClick.AddListener(onClick);
        MakeLocalizedLabel(go, "Label", key, fontSize, Color.white,
            new Vector2(0.5f, 0.5f), Vector2.zero, size, imageHeight);
        return btn;
    }

    // HUD counter: Khmer label sprite + Latin-digit value (or full
    // English text when the sprite is hidden), laid out horizontally.
    (Image label, Text value) MakeCounter(GameObject parent, string name, string key,
        int fontSize, float labelHeight, Vector2 anchor, Vector2 pivot, Vector2 pos,
        TextAnchor align)
    {
        var container = new GameObject(name);
        container.transform.SetParent(parent.transform, false);
        var rt = container.AddComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        var pill = container.AddComponent<Image>();
        pill.color = new Color(0.02f, 0.08f, 0.10f, 0.55f);
        pill.raycastTarget = false;
        StyleRounded(pill, new Color(0.06f, 0.16f, 0.20f, 0.62f),
            new Color(0.02f, 0.07f, 0.10f, 0.62f),
            new Color(1f, 0.80f, 0.42f, 0.30f));
        var layout = container.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(10, 10, 3, 3);
        layout.spacing = 2f;
        layout.childAlignment = align;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        var fitter = container.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        // Height fixed explicitly: Text preferred height made
        // pills 56u tall and stacked counters overlapped.
        fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
        rt.sizeDelta = new Vector2(0f, labelHeight + 6f);

        var labelGO = new GameObject("KhmerLabel");
        labelGO.transform.SetParent(container.transform, false);
        var label = labelGO.AddComponent<Image>();
        label.sprite = LocalizedSprites.GetCurrent(key);
        label.color = Color.white;
        label.preserveAspect = true;
        label.raycastTarget = false;
        float aspect = label.sprite != null
            ? label.sprite.rect.width / label.sprite.rect.height : 1f;
        var le = labelGO.AddComponent<LayoutElement>();
        le.preferredHeight = labelHeight;
        le.preferredWidth = labelHeight * aspect;

        var valueGO = new GameObject("Value");
        valueGO.transform.SetParent(container.transform, false);
        var value = valueGO.AddComponent<Text>();
        // Cap value height at the label height: Text's default
        // preferred height (~56u) made every counter pill taller
        // than its stack spacing, so gun-panel pills overlapped.
        var valueLe = valueGO.AddComponent<LayoutElement>();
        valueLe.preferredHeight = labelHeight;
        value.font = Font;
        value.fontSize = fontSize;
        value.color = Color.white;
        value.alignment = TextAnchor.MiddleLeft;
        value.raycastTarget = false;
        return (label, value);
    }

    // One rounded-ish bar/dot of a drawn HUD pictogram. Font glyphs
    // for crouch/prone/snap rendered as crude letters, so those
    // buttons use tiny white shapes instead (raycast off).
    GameObject MakeIconPart(GameObject parent, string name, Color color,
        Vector2 pos, Vector2 size, float rotation = 0f, bool circle = false)
    {
        var go = circle
            ? MakeCircle(parent, name, color, new Vector2(0.5f, 0.5f),
                pos, size)
            : MakePanel(parent, name, color, new Vector2(0.5f, 0.5f),
                pos, size);
        go.GetComponent<Image>().raycastTarget = false;
        if (rotation != 0f)
            go.transform.localRotation = Quaternion.Euler(0f, 0f, rotation);
        return go;
    }


    // Original drawn pictogram (Lyly: buttons must have real
    // pictures). Built from raycast-off shapes so it can never
    // steal a touch from its button — only FIRE shoots.
    GameObject MakePictogram(GameObject parent, string kind,
                             Vector2 pos, float scale = 1f)
    {
        var root = new GameObject("Icon_" + kind);
        root.transform.SetParent(parent.transform, false);
        Rect(root, new Vector2(0.5f, 0.5f), pos, Vector2.one);
        Color w = Color.white;
        Color gold = AccentGold;
        Color dark = new Color(0.05f, 0.10f, 0.12f, 1f);
        void Part(string n, Color c, float x, float y, float sx,
                  float sy, float rot = 0f, bool circle = false) =>
            MakeIconPart(root, n, c,
                new Vector2(x * scale, y * scale),
                new Vector2(sx * scale, sy * scale), rot, circle);
        switch (kind)
        {
            case "fire": // rifle + muzzle flash + bullet
                Part("Stock", w, -24, 2, 20, 9, -12);
                Part("Receiver", w, -4, 6, 34, 11);
                Part("Barrel", w, 24, 8, 24, 6);
                Part("Sight", gold, 2, 16, 14, 6);
                Part("Grip", w, -10, -7, 8, 18, 18);
                Part("Magazine", gold, 8, -8, 9, 20, -14);
                Part("Flash", gold, 42, 8, 13, 13, 45);
                Part("Bullet", gold, 54, 8, 14, 6);
                break;
            case "reload": // magazine + circular arrow
                Part("Magazine", w, -4, -2, 17, 38, -14);
                Part("MagTop", gold, 1, 18, 20, 8, -14);
                Part("Bullet1", gold, -12, 24, 6, 13, -14);
                Part("Bullet2", gold, -2, 26, 6, 13, -14);
                Part("ArcTop", gold, 14, 20, 22, 6, -28);
                Part("ArcRight", gold, 25, 2, 6, 24, 12);
                Part("ArrowHead", gold, 20, -14, 13, 13, 45);
                break;
            case "settings": // gear: teeth + ring + hub
                for (int i = 0; i < 8; i++)
                {
                    float a = i * 45f * Mathf.Deg2Rad;
                    Part("GearTooth", w, Mathf.Cos(a) * 17f,
                        Mathf.Sin(a) * 17f, 10, 10, i * 45f);
                }
                Part("GearRing", w, 0, 0, 34, 34, 0, true);
                Part("GearHole", dark, 0, 0, 17, 17, 0, true);
                Part("GearHub", gold, 0, 0, 8, 8, 0, true);
                break;
            case "shop": // shopping bag + handle + coin
                Part("Bag", w, 0, -6, 34, 32);
                Part("BagStripe", gold, 0, 4, 34, 7);
                Part("HandleL", w, -9, 15, 5, 15);
                Part("HandleR", w, 9, 15, 5, 15);
                Part("HandleTop", w, 0, 22, 23, 5);
                Part("Coin", gold, 0, -10, 15, 15, 0, true);
                break;
            case "invite": // two people + plus
            case "friends":
                Part("HeadA", w, -11, 12, 17, 17, 0, true);
                Part("BodyA", w, -11, -9, 27, 22, 0, true);
                Part("HeadB", gold, 13, 9, 14, 14, 0, true);
                Part("BodyB", gold, 13, -10, 22, 19, 0, true);
                Part("PlusV", w, 27, 20, 5, 16);
                Part("PlusH", w, 27, 20, 16, 5);
                break;
            case "mail": // envelope + flap
                Part("Envelope", w, 0, 0, 42, 29);
                Part("FlapL", gold, -11, 7, 25, 5, -28);
                Part("FlapR", gold, 11, 7, 25, 5, 28);
                break;
            case "wardrobe": // shirt
                Part("ShirtBody", w, 0, -5, 30, 34);
                Part("SleeveL", w, -20, 8, 17, 12, 32);
                Part("SleeveR", w, 20, 8, 17, 12, -32);
                Part("Collar", gold, 0, 13, 17, 17, 0, true);
                Part("Stripe", gold, 0, -8, 30, 6);
                break;
            case "preset": // adjustment sliders
                Part("Slider1", w, 0, 15, 42, 5);
                Part("Slider2", w, 0, 0, 42, 5);
                Part("Slider3", w, 0, -15, 42, 5);
                Part("Knob1", gold, -10, 15, 13, 13, 0, true);
                Part("Knob2", gold, 12, 0, 13, 13, 0, true);
                Part("Knob3", gold, -3, -15, 13, 13, 0, true);
                break;
        }
        return root;
    }


    // Real rendered button picture (v1.7.0): Lyly rejected the
    // flat drawn pictograms ("ប៊ូតុង មិនដូចពិតសោះ" — buttons
    // don't look real at all). Icons are now renders of the
    // actual game subjects (heroes in prone/crouch stance, the
    // detailed rifle, built 3D props) baked to sprites under
    // Resources/ButtonIcons by IconRenderRunner +
    // Tools/finish_button_icons.py. Raycast off, so a picture
    // can never steal a touch — only FIRE shoots. Falls back
    // to the drawn pictogram if a sprite is ever missing.
    static readonly System.Collections.Generic.Dictionary<string, Sprite>
        buttonIconCache =
            new System.Collections.Generic.Dictionary<string, Sprite>();

    GameObject MakeRealIcon(GameObject parent, string kind,
                            Vector2 pos, float size)
    {
        if (!buttonIconCache.TryGetValue(kind, out var sprite))
        {
            var tex = Resources.Load<Texture2D>(
                "ButtonIcons/icon_" + kind);
            sprite = tex != null
                ? Sprite.Create(tex,
                    new Rect(0, 0, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f), 100f)
                : null;
            buttonIconCache[kind] = sprite;
        }
        if (sprite == null)
            return MakePictogram(parent, kind, pos, size / 72f);
        var go = new GameObject("Icon_" + kind);
        go.transform.SetParent(parent.transform, false);
        Rect(go, new Vector2(0.5f, 0.5f), pos,
             new Vector2(size, size));
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        return go;
    }

    // ---------- main menu ----------

    // Lobby layout (Lyly reference style language, original
    // N Zone design): TOP profile + coins/gems + N ZONE title +
    // friends/mail/shop/settings/language icons, event banner
    // top-left, CENTRE animated hero on the glowing-arch stage
    // with cycling arrows + name pill, BOTTOM-LEFT wardrobe/
    // preset/invite, BOTTOM-RIGHT missions + mode/difficulty
    // card + big gold PLAY. UI builds instantly on the first
    // frame; the 3D stage is deferred behind it.
    void BuildMenu()
    {
        menuCanvas = MakeCanvas("MenuCanvas", 20);
        selectedQuality = Mathf.Clamp(
            PlayerPrefs.GetInt("nzone_quality", 0), 0, 1);
        ApplyQuality(selectedQuality, true);

        // Translucent dusk chrome with rounded gradient panels;
        // centre stays open for the hero and the golden vista.
        var topBar = MakePanel(menuCanvas, "TopBar",
            new Color(0.02f, 0.08f, 0.11f, 0.52f),
            new Vector2(0.5f, 1f), new Vector2(0f, -42f), new Vector2(2000f, 84f));
        topBar.GetComponent<Image>().raycastTarget = false;
        StyleRounded(topBar.GetComponent<Image>(),
            new Color(0.05f, 0.14f, 0.18f, 0.72f),
            new Color(0.01f, 0.05f, 0.08f, 0.60f),
            new Color(1f, 0.80f, 0.42f, 0.55f));
        MakePanel(menuCanvas, "TopAccent", AccentGold,
            new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(2000f, 3f))
            .GetComponent<Image>().raycastTarget = false;
        // Soft golden halo framing the centre hero (overlay ring;
        // very light so it lifts the hero without fogging it).
        MakeCircle(menuCanvas, "HeroHalo",
            new Color(1f, 0.78f, 0.42f, 0.16f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, 18f),
            new Vector2(520f, 520f), true)
            .GetComponent<Image>().raycastTarget = false;
        var bottomShade = MakePanel(menuCanvas, "BottomShade",
            new Color(0.015f, 0.06f, 0.08f, 0.42f),
            new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(2000f, 92f));
        bottomShade.GetComponent<Image>().raycastTarget = false;
        StyleRounded(bottomShade.GetComponent<Image>(),
            new Color(0.02f, 0.07f, 0.10f, 0.34f),
            new Color(0.01f, 0.04f, 0.07f, 0.66f),
            new Color(1f, 0.80f, 0.42f, 0.35f));

        // TOP-LEFT: profile card (avatar, name, level).
        profileButton = MakePanelButton(menuCanvas, "ProfileButton",
            ButtonDark, new Vector2(0f, 1f), new Vector2(148f, -42f),
            new Vector2(280f, 68f), () => OpenLobbyPanel("profile"));
        StyleRounded(profileButton, SlateTop, SlateBottom, GoldTrim);
        var avatarFrame = MakePanel(profileButton.gameObject, "AvatarFrame",
            AccentGold, new Vector2(0f, 0.5f), new Vector2(42f, 0f),
            new Vector2(64f, 64f));
        StyleRounded(avatarFrame.GetComponent<Image>(),
            new Color(1f, 0.84f, 0.45f), new Color(0.85f, 0.55f, 0.16f),
            GoldTrim);
        profileAvatar = MakePanel(avatarFrame, "Avatar",
            new Color(0.17f, 0.32f, 0.54f, 1f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56f, 56f))
            .GetComponent<Image>();
        StyleRounded(profileAvatar, new Color(0.20f, 0.38f, 0.62f),
            new Color(0.10f, 0.20f, 0.38f), SoftTrim);
        profileAvatarText = MakeText(avatarFrame, "AvatarLetter", "S", 32,
            Color.white, new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(56f, 56f));
        lobbyNameText = MakeText(profileButton.gameObject, "ProfileName",
            PlayerProfile.PlayerName, 27,
            Color.white, new Vector2(0f, 0.5f), new Vector2(132f, 16f),
            new Vector2(104f, 36f), TextAnchor.MiddleLeft);
        MakeLocalizedLabel(profileButton.gameObject, "ProfileLabel", "profile",
            18, AccentGold, new Vector2(0f, 0.5f), new Vector2(138f, -11f),
            new Vector2(120f, 32f), 30f);
        profileLevelText = MakeText(profileButton.gameObject, "ProfileLevel",
            "Lv. 1", 20, AccentGold, new Vector2(1f, 0.5f),
            new Vector2(-40f, 8f), new Vector2(72f, 34f));
        var lobbyXpBg = MakePanel(profileButton.gameObject, "LobbyXpBar",
            new Color(0f, 0f, 0f, 0.45f), new Vector2(0.5f, 0f),
            new Vector2(0f, 7f), new Vector2(252f, 8f));
        lobbyXpBg.GetComponent<Image>().raycastTarget = false;
        var lobbyXpGo = MakePanel(profileButton.gameObject, "LobbyXpFill",
            AccentGold, new Vector2(0f, 0f), new Vector2(16f, 7f),
            new Vector2(4f, 6f));
        lobbyXpFill = lobbyXpGo.GetComponent<Image>();
        lobbyXpFill.raycastTarget = false;

        // Currency counters (display values; tap opens the shop).
        var coinsBtn = MakePanelButton(menuCanvas, "CoinsButton",
            ButtonDark, new Vector2(0f, 1f), new Vector2(368f, -42f),
            new Vector2(144f, 52f), () => OpenLobbyPanel("currency"));
        StyleRounded(coinsBtn, SlateTop, SlateBottom, GoldTrim);
        MakeCircle(coinsBtn.gameObject, "CoinDot", AccentGold,
            new Vector2(0f, 0.5f), new Vector2(26f, 0f),
            new Vector2(26f, 26f)).GetComponent<Image>().raycastTarget = false;
        MakeText(coinsBtn.gameObject, "CoinMark", "C", 17,
            new Color(0.35f, 0.20f, 0.02f), new Vector2(0f, 0.5f),
            new Vector2(26f, 0f), new Vector2(26f, 26f));
        profileCoinsText = MakeText(coinsBtn.gameObject, "CoinsValue",
            "0", 22, Color.white, new Vector2(0f, 0.5f),
            new Vector2(78f, 0f), new Vector2(62f, 34f),
            TextAnchor.MiddleLeft);
        MakeText(coinsBtn.gameObject, "CoinsPlus", "+", 24, AccentGold,
            new Vector2(1f, 0.5f), new Vector2(-16f, 0f),
            new Vector2(28f, 34f));
        var gemsBtn = MakePanelButton(menuCanvas, "GemsButton",
            ButtonDark, new Vector2(0f, 1f), new Vector2(516f, -42f),
            new Vector2(132f, 52f), () => OpenLobbyPanel("currency"));
        StyleRounded(gemsBtn, SlateTop, SlateBottom,
            new Color(0.45f, 0.85f, 1f, 0.9f));
        MakeText(gemsBtn.gameObject, "GemMark", "◆", 24,
            new Color(0.35f, 0.80f, 1f), new Vector2(0f, 0.5f),
            new Vector2(26f, 0f), new Vector2(30f, 34f));
        profileGemsText = MakeText(gemsBtn.gameObject, "GemsValue",
            "0", 22, Color.white, new Vector2(0f, 0.5f),
            new Vector2(72f, 0f), new Vector2(56f, 34f),
            TextAnchor.MiddleLeft);
        MakeText(gemsBtn.gameObject, "GemsPlus", "+", 24,
            new Color(0.45f, 0.85f, 1f), new Vector2(1f, 0.5f),
            new Vector2(-16f, 0f), new Vector2(28f, 34f));

        // N ZONE title CENTRE top (Neang 2026-12-17).
        // At 1280 reference: title box 510..770, clear of
        // profile card (ends x=288) and coins pill (starts
        // x=778). Subtitle narrowed to 250 so it also
        // clears the coins pill.
        MakeText(menuCanvas, "TitleShadow", "N ZONE", 42,
            new Color(0f, 0f, 0f, 0.55f),
            new Vector2(0.5f, 1f), new Vector2(3f, -31f), new Vector2(260f, 54f));
        MakeText(menuCanvas, "TitleGlow", "N ZONE", 42,
            new Color(0.98f, 0.62f, 0.18f, 0.45f),
            new Vector2(0.5f, 1f), new Vector2(0f, -25f), new Vector2(260f, 54f));
        MakeText(menuCanvas, "Title", "N ZONE", 42,
            new Color(1f, 0.96f, 0.88f),
            new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(260f, 54f));
        MakeLocalizedLabel(menuCanvas, "Subtitle", "subtitle", 17, AccentGold,
            new Vector2(0.5f, 1f), new Vector2(0f, -66f),
            new Vector2(250f, 30f), 26f);

        // TOP-RIGHT: shop (moved to left column below),
        // settings beside the language switch (Neang
        // 2026-12-16). Mail/Invite/Friends merged bottom-left.
        shopButton = MakeLocalizedButton(menuCanvas, "ShopButton",
            "shop_bag", 25, ButtonDark, new Vector2(0f, 0f),
            new Vector2(164f, 48f), new Vector2(312f, 72f),
            () => OpenLobbyPanel("shop"), 40f);
        StyleRounded(shopButton, ShopTop, ShopBottom, GoldTrim);
        MakeRealIcon(shopButton.gameObject, "shop",
            new Vector2(-126f, 0f), 62f);
        settingsButton = MakeIconTopButton("SettingsButton", "settings", "⚙",
            -152f, () => OpenLobbyPanel("settings"));
        StyleRounded(settingsButton, SlateTop, SlateBottom, SoftTrim);
        langButton = MakeLocalizedButton(menuCanvas, "LangButton", "lang", 20,
            ButtonDark, new Vector2(1f, 1f), new Vector2(-50f, -42f),
            new Vector2(92f, 64f), OpenLanguagePicker, 31f);
        StyleRounded(langButton, TealTop, TealBottom, SoftTrim);

        // Invite button under Profile (Neang 2026-12-16;
        // New Player banner deleted). Top of the left column.
        inviteRewardsButton = MakeLocalizedButton(menuCanvas,
            "InviteRewardsButton", "invite", 25, InviteBottom,
            new Vector2(0f, 1f), new Vector2(138f, -118f),
            new Vector2(252f, 64f),
            () => OpenLobbyPanel("invite_rewards"), 40f);
        StyleRounded(inviteRewardsButton, InviteTop, InviteBottom,
            GoldTrim);
        MakeRealIcon(inviteRewardsButton.gameObject, "invite",
            new Vector2(-88f, 0f), 48f);

        // CENTRE hero identity + cycling arrows flanking the hero.
        var heroPill = MakePanel(menuCanvas, "HeroNamePill",
            new Color(0.015f, 0.07f, 0.09f, 0.66f),
            new Vector2(0.5f, 0f), new Vector2(0f, 118f),
            new Vector2(350f, 58f));
        heroPill.GetComponent<Image>().raycastTarget = false;
        StyleRounded(heroPill.GetComponent<Image>(),
            new Color(0.06f, 0.16f, 0.20f, 0.78f),
            new Color(0.02f, 0.07f, 0.10f, 0.78f), GoldTrim);
        MakeLocalizedLabel(menuCanvas, "CharLabel", "select", 15,
            new Color(0.82f, 0.94f, 0.96f),
            new Vector2(0.5f, 0f), new Vector2(0f, 134f),
            new Vector2(330f, 24f), 20f);
        charLabel = MakeLocalizedLabel(menuCanvas, "CharName", "char_lyfa", 28,
            AccentGold, new Vector2(0.5f, 0f), new Vector2(0f, 104f),
            new Vector2(330f, 42f), 37f);
        heroDots.Clear();
        int heroCount = characterSelect != null
            ? characterSelect.characters.Count : 5;
        for (int i = 0; i < heroCount; i++)
        {
            var dot = MakeCircle(menuCanvas, "HeroDot" + i,
                new Color(1f, 1f, 1f, 0.35f), new Vector2(0.5f, 0f),
                new Vector2((i - (heroCount - 1) * 0.5f) * 36f, 72f),
                new Vector2(14f, 14f));
            dot.GetComponent<Image>().raycastTarget = false;
            heroDots.Add(dot.GetComponent<Image>());
        }
        var prevBtn = MakeButton(menuCanvas, "CharPrev", "‹", 44, ButtonDark,
            new Vector2(0.5f, 0.5f), new Vector2(-262f, -24f),
            new Vector2(58f, 84f), () => CycleCharacter(-1));
        StyleRounded(prevBtn,
            new Color(0.10f, 0.22f, 0.28f, 0.82f),
            new Color(0.03f, 0.09f, 0.13f, 0.82f), GoldTrim);
        var nextBtn = MakeButton(menuCanvas, "CharNext", "›", 44, ButtonDark,
            new Vector2(0.5f, 0.5f), new Vector2(262f, -24f),
            new Vector2(58f, 84f), () => CycleCharacter(1));
        StyleRounded(nextBtn,
            new Color(0.10f, 0.22f, 0.28f, 0.82f),
            new Color(0.03f, 0.09f, 0.13f, 0.82f), GoldTrim);

        // BOTTOM-LEFT: preset shortcut above invite. (Wardrobe /
        // Shop / Inventory merged into the single ShopButton in
        // the left column — same shared panel, section tabs
        // inside; Neang 2026-12-16.)
        // Organize/Wardrobe (PresetButton) removed (Neang 2026-12-16).
        inviteButton = MakeLocalizedButton(menuCanvas, "SocialButton",
            "mail_friends", 25, InviteBottom,
            new Vector2(0f, 0f), new Vector2(164f, 48f),
            new Vector2(312f, 72f), () => OpenLobbyPanel("invite"), 42f);
        StyleRounded(inviteButton, InviteTop, InviteBottom, GoldTrim);
        MakeRealIcon(inviteButton.gameObject, "mail",
            new Vector2(-126f, 0f), 62f);
        MakeCircle(inviteButton.gameObject, "MailDot",
            new Color(0.92f, 0.30f, 0.22f), new Vector2(1f, 1f),
            new Vector2(-10f, -10f), new Vector2(16f, 16f))
            .GetComponent<Image>().raycastTarget = false;

        // Daily Mission card deleted (Neang 2026-12-16).

        // Difficulty on the RIGHT above PLAY (Neang 2026-12-16);
        // bottom-left holds the merged SocialButton instead.
        var diffCard = MakePanel(menuCanvas, "DifficultyCard",
            new Color(0.05f, 0.14f, 0.20f, 0.92f),
            new Vector2(1f, 0f), new Vector2(-182f, 298f),
            new Vector2(348f, 84f));
        diffCard.GetComponent<Image>().raycastTarget = false;
        StyleRounded(diffCard.GetComponent<Image>(),
            new Color(0.16f, 0.30f, 0.62f, 0.94f),
            new Color(0.08f, 0.14f, 0.38f, 0.94f), GoldTrim);
        MakeLocalizedLabel(diffCard, "DifficultyLabel", "difficulty",
            17, new Color(0.85f, 0.90f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -19f), new Vector2(200f, 30f), 27f);
        difficultyButtons = new Button[4];
        difficultyButtons[0] = MakeLocalizedButton(diffCard, "DiffEasy", "easy",
            18, ButtonDark, new Vector2(0.5f, 0.5f), new Vector2(-126f, -16f),
            new Vector2(80f, 42f), () => SelectDifficulty(Difficulty.Easy), 28f);
        difficultyButtons[1] = MakeLocalizedButton(diffCard, "DiffNormal", "normal",
            18, ButtonDark, new Vector2(0.5f, 0.5f), new Vector2(-42f, -16f),
            new Vector2(84f, 42f), () => SelectDifficulty(Difficulty.Normal), 28f);
        difficultyButtons[2] = MakeLocalizedButton(diffCard, "DiffHard", "hard",
            18, ButtonDark, new Vector2(0.5f, 0.5f), new Vector2(42f, -16f),
            new Vector2(80f, 42f), () => SelectDifficulty(Difficulty.Hard), 28f);
        difficultyButtons[3] = MakeButton(diffCard, "DiffProPlus", "PRO+",
            20, ButtonDark, new Vector2(0.5f, 0.5f), new Vector2(126f, -16f),
            new Vector2(80f, 42f), () => SelectDifficulty(Difficulty.ProPlus));
        UpdateDifficultyButtons();

        var playBtn = MakeLocalizedButton(menuCanvas, "PlayButton", "play", 48,
            PlayBottom, new Vector2(1f, 0f), new Vector2(-182f, 52f),
            new Vector2(348f, 88f), PressPlay, 50f);
        StyleRounded(playBtn, PlayTop, PlayBottom,
            new Color(1f, 0.92f, 0.62f, 1f));
        playLabel = labels[labels.Count - 1];
        // Dark label on the gold PLAY button for readability.
        if (playLabel.Text != null)
            playLabel.Text.color = new Color(0.20f, 0.10f, 0.02f);
        if (playLabel.Image != null)
            playLabel.Image.color = new Color(0.20f, 0.10f, 0.02f);
        // Lyly lobby layout reference: profile top-left, balances
        // top-right, tool columns left/right, hero portraits +
        // PLAY bottom bar. Existing buttons moved, none dead.
        void Move(string name, Vector2 anchor, Vector2 pos,
                  Vector2 size)
        {
            var t = menuCanvas.transform.Find(name);
            if (t == null) return;
            var rt = t.GetComponent<RectTransform>();
            rt.anchorMin = anchor; rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }
        Move("CoinsButton", new Vector2(1f, 1f),
            new Vector2(-430f, -42f), new Vector2(144f, 52f));
        Move("GemsButton", new Vector2(1f, 1f),
            new Vector2(-282f, -42f), new Vector2(132f, 52f));
        // Settings in the TOP row next to the language switch
        // (Neang 2026-12-16), not the right column.
        Move("SettingsButton", new Vector2(1f, 1f),
            new Vector2(-142f, -42f), new Vector2(76f, 64f));
        // Lyly: "ប៊ូតុង ត្រូវរៀបចំអោយទំហំដូចគ្នា" — every
        // left/right menu button IDENTICAL size (252x64),
        // aligned columns, even spacing, like the reference.
        var colSize = new Vector2(252f, 64f);
        float[] rowY = { 174f, 96f, 18f, -60f }; // down a bit more (Neang 2026-12-17)
        string[] leftCol = { "InviteRewardsButton", "ShopButton",
            "SocialButton" };
        for (int i = 0; i < leftCol.Length; i++)
            Move(leftCol[i], new Vector2(0f, 0.5f),
                new Vector2(138f, rowY[i]), colSize);
        // Daily Mission bottom-left where ModeCard was
        // (ModeCard deleted, Neang 2026-12-16).
        // Refit button contents to the uniform size: icon left,
        // label centred in the remaining space.
        void Refit(string btnName)
        {
            var t = menuCanvas.transform.Find(btnName);
            if (t == null) return;
            foreach (Transform child in t)
            {
                var rt = child.GetComponent<RectTransform>();
                if (rt == null) continue;
                if (child.name.StartsWith("Icon_"))
                {
                    rt.anchorMin = rt.anchorMax =
                        new Vector2(0.5f, 0.5f);
                    rt.anchoredPosition = new Vector2(-88f, 0f);
                    rt.sizeDelta = new Vector2(48f, 48f);
                }
                else if (child.name == "Label")
                {
                    rt.anchorMin = rt.anchorMax =
                        new Vector2(0.5f, 0.5f);
                    rt.anchoredPosition = new Vector2(22f, 0f);
                    rt.sizeDelta = new Vector2(180f, 44f);
                    var kh = child.Find("KhmerImage");
                    var khImg = kh != null
                        ? kh.GetComponent<Image>() : null;
                    if (khImg != null && khImg.sprite != null)
                    {
                        float aspect = khImg.sprite.rect.width /
                                       khImg.sprite.rect.height;
                        float w = Mathf.Min(176f, 36f * aspect);
                        kh.GetComponent<RectTransform>().sizeDelta =
                            new Vector2(w, w / aspect);
                    }
                }
            }
        }
        foreach (var n in new[] { "InviteRewardsButton",
                     "ShopButton", "SocialButton" })
            Refit(n);
        // Neang 2026-12-16: bottom 4 hero cards REMOVED.
        // Centre hero stays; hero selection via ‹ › arrows
        // flanking the hero. Banner strip reserved at the
        // very bottom (126 units, bottom-centre flush).
        heroPortraits.Clear();
        heroPictures.Clear();
        heroSelectedMarks.Clear();
        Move("PlayButton", new Vector2(1f, 0f),
            new Vector2(-158f, 192f), new Vector2(300f, 96f));
        var playT = menuCanvas.transform.Find("PlayButton");
        if (playT != null) playT.SetAsLastSibling();
        // Hero name pill + dots just above the banner strip,
        // down a bit more (Neang 2026-12-17): pill bottom
        // 148, dots 138 — still above the 126 banner strip.
        Move("HeroNamePill", new Vector2(0.5f, 0f),
            new Vector2(0f, 176f), new Vector2(350f, 56f));
        Move("CharLabel", new Vector2(0.5f, 0f),
            new Vector2(0f, 191f), new Vector2(330f, 26f));
        Move("CharName", new Vector2(0.5f, 0f),
            new Vector2(0f, 163f), new Vector2(330f, 38f));
        for (int i = 0; i < heroDots.Count; i++)
            if (heroDots[i] != null)
            {
                var rt = heroDots[i].GetComponent<RectTransform>();
                rt.anchoredPosition = new Vector2(
                    rt.anchoredPosition.x, 138f);
            }
        RefreshProfile();
    }

    public void SelectHero(int index)
    {
        if (characterSelect == null ||
            characterSelect.characters.Count == 0) return;
        selectedCharIndex = Mathf.Clamp(index, 0,
            characterSelect.characters.Count - 1);
        characterSelect.Select(selectedCharIndex);
        PlayerPrefs.SetString("nzone_selected_hero",
            characterSelect.Selected.characterName);
        PlayerPrefs.Save();
        bootstrap?.RebuildPlayerModel();
        if (MenuVisible && lobbyStage != null) BuildLobbyHero();
        RefreshCharName();
    }

    Button MakePanelButton(GameObject parent, string name, Color color,
        Vector2 anchor, Vector2 pos, Vector2 size, UnityAction onClick)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        Rect(go, anchor, pos, size);
        var img = go.AddComponent<Image>();
        img.color = color;
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        if (onClick != null) btn.onClick.AddListener(onClick);
        return btn;
    }

    Button MakeTopButton(string name, string key, string icon, Vector2 pos,
        Color color, UnityAction onClick)
    {
        var btn = MakePanelButton(menuCanvas, name, color,
            new Vector2(1f, 1f), pos, new Vector2(118f, 64f), onClick);
        MakeText(btn.gameObject, "Icon", icon, 26, AccentGold,
            new Vector2(0.5f, 1f), new Vector2(0f, -17f),
            new Vector2(64f, 32f));
        MakeLocalizedLabel(btn.gameObject, "Label", key, 18, Color.white,
            new Vector2(0.5f, 0f), new Vector2(0f, 16f),
            new Vector2(112f, 30f), 25f);
        return btn;
    }

    // Compact top-right icon button: pictogram over a small
    // bilingual label (reference lobby chrome, original design).
    Button MakeIconTopButton(string name, string key, string icon,
        float xFromRight, UnityAction onClick)
    {
        var btn = MakePanelButton(menuCanvas, name, ButtonDark,
            new Vector2(1f, 1f), new Vector2(xFromRight, -42f),
            new Vector2(76f, 64f), onClick);
        MakeRealIcon(btn.gameObject, key, new Vector2(0f, 13f),
            48f);
        MakeLocalizedLabel(btn.gameObject, "Label", key, 16, Color.white,
            new Vector2(0.5f, 0f), new Vector2(0f, 14f),
            new Vector2(74f, 26f), 24f);
        return btn;
    }

    // ---------- lobby panels: profile / shop / settings / invite ----------

    void BuildLobbyPanels()
    {
        BuildProfilePanel();
        BuildShopPanel();
        BuildSettingsPanel();
        BuildInvitePanel();
        BuildInviteRewardsPanel();
        BuildCurrencyPanel();
        BuildControlsPanel();
        CloseLobbyPanels();
    }

    GameObject MakeLobbyPanel(string name, string titleKey)
    {
        var dim = MakePanel(menuCanvas, name + "Dim",
            new Color(0.10f, 0.06f, 0.30f, 0.82f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(2000f, 1200f));
        // Lyly neon city background, dimmed, behind every panel.
        var bgTex = Resources.Load<Texture2D>("lobby_bg");
        if (bgTex != null)
        {
            var dimImg = dim.GetComponent<Image>();
            dimImg.sprite = Sprite.Create(bgTex,
                new Rect(0f, 0f, bgTex.width, bgTex.height),
                new Vector2(0.5f, 0.5f));
            dimImg.color = new Color(0.45f, 0.40f, 0.75f, 0.92f);
            dimImg.preserveAspect = false;
        }
        var panel = MakePanel(dim, name,
            new Color(0.025f, 0.10f, 0.13f, 0.98f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1120f, 620f));
        // Lyly "មានពណ៌" (colourful): each panel its own harmonious
        // accent hue — profile teal, shop amber, settings violet,
        // invite coral — rounded gradient + gold trim.
        Color pTop, pBottom;
        switch (name)
        {
            case "shop":
                pTop = new Color(0.20f, 0.08f, 0.44f, 0.98f);
                pBottom = new Color(0.05f, 0.03f, 0.20f, 0.98f); break;
            case "settings":
                pTop = new Color(0.10f, 0.10f, 0.42f, 0.98f);
                pBottom = new Color(0.03f, 0.03f, 0.18f, 0.98f); break;
            case "invite":
                pTop = new Color(0.34f, 0.10f, 0.48f, 0.98f);
                pBottom = new Color(0.10f, 0.04f, 0.26f, 0.98f); break;
            default: // profile navy/cyan
                pTop = new Color(0.05f, 0.16f, 0.40f, 0.98f);
                pBottom = new Color(0.02f, 0.04f, 0.18f, 0.98f); break;
        }
        StyleRounded(panel.GetComponent<Image>(), pTop, pBottom, GoldTrim);
        // Accent header band under the title.
        var band = MakePanel(panel, "PanelAccentBand", AccentGold,
            new Vector2(0.5f, 1f), new Vector2(0f, -86f),
            new Vector2(1010f, 5f));
        StyleRounded(band.GetComponent<Image>(),
            new Color(1f, 0.82f, 0.40f), new Color(0.92f, 0.55f, 0.14f),
            new Color(0f, 0f, 0f, 0f));
        MakeLocalizedLabel(panel, "PanelTitle", titleKey, 36, Color.white,
            new Vector2(0.5f, 1f), new Vector2(-36f, -48f),
            new Vector2(560f, 60f), 47f);
        // Real rendered icon beside the title (v1.9.0).
        string titleIcon = name == "shop" ? "shop" :
            name == "settings" || name == "controls" ? "settings" :
            name == "invite" || name == "invite_rewards"
                ? "invite" : "wardrobe";
        MakeRealIcon(panel, titleIcon, new Vector2(-492f, 268f), 58f); // clear of gold band (Neang 2026-12-17)
        var closeBtn = MakeLocalizedButton(panel, "CloseButton", "close", 22,
            ButtonRed, new Vector2(1f, 1f), new Vector2(-84f, -48f),
            new Vector2(124f, 54f), CloseLobbyPanels, 34f);
        StyleRounded(closeBtn, new Color(0.92f, 0.38f, 0.24f),
            new Color(0.70f, 0.18f, 0.12f), GoldTrim);
        // CanvasGroup drives the cheap open animation (fade +
        // scale + slide, unscaled time); input stays enabled.
        var group = panel.AddComponent<CanvasGroup>();
        group.alpha = 1f;
        group.interactable = true;
        group.blocksRaycasts = true;
        lobbyPanels[name] = dim;
        lobbyPanelCards[name] = panel;
        dim.SetActive(false);
        return panel;
    }

    // ---------- shared panel helpers (v1.9.0) ----------

    InputField MakeInputField(GameObject parent, string name,
        string initial, string placeholder, Vector2 anchor,
        Vector2 pos, Vector2 size, int fontSize = 26)
    {
        var go = MakePanel(parent, name,
            new Color(0.02f, 0.07f, 0.10f, 0.95f), anchor, pos, size);
        StyleRounded(go.GetComponent<Image>(),
            new Color(0.08f, 0.18f, 0.24f, 0.98f),
            new Color(0.02f, 0.07f, 0.10f, 0.98f), GoldTrim);
        var text = MakeText(go, "Text", initial, fontSize, Color.white,
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(size.x - 28f, size.y));
        var ph = MakeText(go, "Placeholder", placeholder, fontSize,
            new Color(1f, 1f, 1f, 0.38f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(size.x - 28f, size.y));
        var input = go.AddComponent<InputField>();
        input.textComponent = text;
        input.placeholder = ph;
        input.text = initial;
        input.characterLimit = 24;
        return input;
    }

    Slider MakeSlider(GameObject parent, string name, Vector2 anchor,
        Vector2 pos, Vector2 size, float min, float max, float value,
        UnityAction<float> onChanged)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        Rect(go, anchor, pos, size);
        var bg = MakePanel(go, "Background",
            new Color(0.02f, 0.06f, 0.09f, 0.95f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(size.x, 18f));
        StyleRounded(bg.GetComponent<Image>(),
            new Color(0.10f, 0.20f, 0.28f), new Color(0.03f, 0.08f, 0.12f),
            SoftTrim);
        var fillArea = new GameObject("Fill Area");
        fillArea.transform.SetParent(go.transform, false);
        var fart = fillArea.AddComponent<RectTransform>();
        fart.anchorMin = new Vector2(0f, 0.5f);
        fart.anchorMax = new Vector2(1f, 0.5f);
        fart.offsetMin = new Vector2(8f, -7f);
        fart.offsetMax = new Vector2(-8f, 7f);
        var fill = MakePanel(fillArea, "Fill", AccentGold,
            new Vector2(0f, 0.5f), Vector2.zero, new Vector2(10f, 14f));
        var fillRt = fill.GetComponent<RectTransform>();
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = new Vector2(0f, 1f);
        fillRt.pivot = new Vector2(0f, 0.5f);
        fillRt.offsetMin = Vector2.zero;
        fillRt.offsetMax = Vector2.zero;
        StyleRounded(fill.GetComponent<Image>(),
            new Color(0.25f, 0.85f, 1f), new Color(0.45f, 0.25f, 0.95f),
            GoldTrim);
        fill.GetComponent<Image>().raycastTarget = false;
        var handleArea = new GameObject("Handle Slide Area");
        handleArea.transform.SetParent(go.transform, false);
        var hart = handleArea.AddComponent<RectTransform>();
        hart.anchorMin = Vector2.zero;
        hart.anchorMax = Vector2.one;
        hart.offsetMin = new Vector2(18f, 0f);
        hart.offsetMax = new Vector2(-18f, 0f);
        var handle = MakeCircle(handleArea, "Handle", Color.white,
            new Vector2(0f, 0.5f), Vector2.zero, new Vector2(38f, 38f));
        var handleImg = handle.GetComponent<Image>();
        handleImg.color = new Color(0.65f, 0.95f, 1f);
        var slider = go.AddComponent<Slider>();
        slider.minValue = min;
        slider.maxValue = max;
        slider.value = value;
        slider.fillRect = fillRt;
        slider.handleRect = handle.GetComponent<RectTransform>();
        slider.targetGraphic = handleImg;
        slider.direction = Slider.Direction.LeftToRight;
        if (onChanged != null)
            slider.onValueChanged.AddListener(onChanged);
        return slider;
    }

    GameObject MakeRowCard(GameObject parent, string name, Vector2 pos,
        Vector2 size, Color top, Color bottom)
    {
        var card = MakePanel(parent, name, top,
            new Vector2(0.5f, 0.5f), pos, size);
        card.GetComponent<Image>().raycastTarget = false;
        StyleRounded(card.GetComponent<Image>(), top, bottom, SoftTrim);
        return card;
    }

    void MakeKramaStrip(GameObject parent, Vector2 anchor, Vector2 pos,
        Vector2 size)
    {
        // Original krama check strip: alternating red/white checks.
        int cols = Mathf.Max(4, Mathf.RoundToInt(size.x / 18f));
        float w = size.x / cols;
        for (int i = 0; i < cols; i++)
        {
            var cell = MakePanel(parent, "KramaCheck",
                i % 2 == 0 ? new Color(0.72f, 0.18f, 0.16f)
                           : new Color(0.96f, 0.92f, 0.84f),
                anchor,
                new Vector2(pos.x - size.x * 0.5f + w * (i + 0.5f), pos.y),
                new Vector2(w - 1f, size.y));
            cell.GetComponent<Image>().raycastTarget = false;
        }
    }

    (GameObject pill, Text value) MakeBalancePill(GameObject parent,
        string name, bool gems, Vector2 anchor, Vector2 pos)
    {
        var pill = MakePanel(parent, name,
            new Color(0.03f, 0.10f, 0.14f, 0.96f), anchor, pos,
            new Vector2(210f, 54f));
        pill.GetComponent<Image>().raycastTarget = false;
        StyleRounded(pill.GetComponent<Image>(), SlateTop, SlateBottom,
            gems ? new Color(0.45f, 0.85f, 1f, 0.95f) : GoldTrim);
        MakeRealIcon(pill, gems ? "gems" : "coins",
            new Vector2(-72f, 0f), 52f);
        var value = MakeText(pill, "Value", "0", 26, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(28f, 0f),
            new Vector2(120f, 40f), TextAnchor.MiddleLeft);
        return (pill, value);
    }

    // ---------- Profile screen ----------

    void BuildProfilePanel()
    {
        var panel = MakeLobbyPanel("profile", "profile");
        // Left identity card.
        var left = MakeRowCard(panel, "ProfileCard",
            new Vector2(-375f, -62f), new Vector2(330f, 504f),
            new Color(0.05f, 0.28f, 0.34f, 0.98f),
            new Color(0.02f, 0.13f, 0.18f, 0.98f));
        MakeKramaStrip(panel, new Vector2(0.5f, 0.5f),
            new Vector2(-375f, 178f), new Vector2(300f, 16f));
        var frame = MakePanel(panel, "ProfileAvatarFrame", AccentGold,
            new Vector2(0.5f, 0.5f), new Vector2(-375f, 92f),
            new Vector2(150f, 150f));
        StyleRounded(frame.GetComponent<Image>(),
            new Color(1f, 0.84f, 0.45f), new Color(0.85f, 0.55f, 0.16f),
            GoldTrim);
        var avatar = MakePanel(frame, "ProfileAvatar",
            new Color(0.17f, 0.32f, 0.54f, 1f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(136f, 136f));
        profilePanelAvatar = avatar.GetComponent<Image>();
        profilePanelAvatarText = MakeText(avatar, "ProfileAvatarLetter",
            "S", 68, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(136f, 136f));
        MakeRealIcon(panel, "wardrobe", new Vector2(-300f, 38f), 62f);
        MakeLocalizedLabel(panel, "EditNameLabel", "edit_name", 18,
            AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(-375f, -2f), new Vector2(260f, 30f), 25f);
        profileNameInput = MakeInputField(panel, "ProfileNameInput",
            PlayerProfile.PlayerName, "Lyly", new Vector2(0.5f, 0.5f),
            new Vector2(-375f, -42f), new Vector2(270f, 52f), 27);
        profileNameInput.onEndEdit.AddListener(SaveProfileName);
        MakeLocalizedLabel(panel, "ProfileLevelLabel", "level", 22,
            AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(-445f, -88f), new Vector2(120f, 38f), 30f);
        profileLevelValueText = MakeText(panel, "ProfileLevelValue", "1",
            30, Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(-360f, -88f), new Vector2(60f, 42f),
            TextAnchor.MiddleLeft);
        profileXpText = MakeText(panel, "ProfileXpText", "0 / 300 XP",
            18, new Color(0.85f, 0.94f, 0.96f), new Vector2(0.5f, 0.5f),
            new Vector2(-285f, -88f), new Vector2(130f, 34f),
            TextAnchor.MiddleRight);
        var xpBg = MakePanel(panel, "ProfileXpBar",
            new Color(0f, 0f, 0f, 0.50f), new Vector2(0.5f, 0.5f),
            new Vector2(-375f, -118f), new Vector2(270f, 16f));
        xpBg.GetComponent<Image>().raycastTarget = false;
        StyleRounded(xpBg.GetComponent<Image>(),
            new Color(0.08f, 0.16f, 0.20f), new Color(0.03f, 0.08f, 0.11f),
            SoftTrim);
        var xpFillGo = MakePanel(panel, "ProfileXpFill", AccentGold,
            new Vector2(0.5f, 0.5f), new Vector2(-510f, -118f),
            new Vector2(4f, 12f));
        profileXpFill = xpFillGo.GetComponent<Image>();
        profileXpFill.raycastTarget = false;
        StyleRounded(profileXpFill, new Color(1f, 0.82f, 0.38f),
            new Color(0.92f, 0.52f, 0.12f), GoldTrim);
        MakeLocalizedLabel(panel, "FavouriteHeroLabel", "favourite_hero",
            20, new Color(0.82f, 0.94f, 0.96f), new Vector2(0.5f, 0.5f),
            new Vector2(-375f, -140f), new Vector2(290f, 34f), 28f);
        profileFavHeroLabel = MakeLocalizedLabel(panel, "ProfileFavHero",
            "char_lyfa", 27, AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(-375f, -172f), new Vector2(290f, 44f), 37f);
        var coins = MakeBalancePill(panel, "ProfileCoinsPill", false,
            new Vector2(0.5f, 0.5f), new Vector2(-455f, -212f));
        var gems = MakeBalancePill(panel, "ProfileGemsPill", true,
            new Vector2(0.5f, 0.5f), new Vector2(-295f, -212f));
        foreach (var pill in new[] { coins.pill, gems.pill })
        {
            pill.GetComponent<RectTransform>().sizeDelta =
                new Vector2(152f, 46f);
            foreach (Transform child in pill.transform)
            {
                var crt = child.GetComponent<RectTransform>();
                if (crt == null) continue;
                crt.anchoredPosition = new Vector2(
                    child.name.Contains("Icon") ? -48f : 16f, 0f);
            }
        }
        profileStatValues["coins"] = coins.value;
        profileStatValues["gems"] = gems.value;
        // Avatar choice: preset hero faces, fixed across hero
        // switches, saved. Phone-photo upload needs native
        // gallery plugin (not in this batch).
        MakeText(panel, "AvatarChoiceLabel", "AVATAR", 17,
            AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(-375f, -244f), new Vector2(200f, 26f));
        string[] avatarNames = { "lyfa", "roby", "tongfa", "bot20" };
        for (int i = 0; i < avatarNames.Length; i++)
        {
            string avName = avatarNames[i];
            var ab = MakeButton(panel, "AvatarPick_" + avName, "",
                16, ButtonDark, new Vector2(0.5f, 0.5f),
                new Vector2(-375f + (i - 1.5f) * 64f, -280f),
                new Vector2(54f, 54f), () =>
                {
                    PlayerPrefs.SetString("nzone_avatar", avName);
                    PlayerPrefs.Save();
                    RefreshProfile();
                });
            var aimg = ab.GetComponent<Image>();
            var aface = HeroPicture("hero_" + avName + "_face");
            if (aface != null)
            {
                aimg.sprite = aface;
                aimg.color = Color.white;
                aimg.preserveAspect = false;
            }
        }

        // Right: real stats (2x2) + achievements.
        MakeStat(panel, "matches", new Vector2(-35f, 128f));
        MakeStat(panel, "wins", new Vector2(315f, 128f));
        MakeStat(panel, "kills", new Vector2(-35f, -12f));
        MakeStat(panel, "best", new Vector2(315f, -12f));
        MakeLocalizedLabel(panel, "AchievementsLabel", "achievements",
            26, AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(140f, -102f), new Vector2(420f, 44f), 36f);
        string[] achKeys = { "ach_first_win", "ach_kills10",
            "ach_matches5", "ach_champion" };
        Color[] achCols = { new Color(0.95f, 0.62f, 0.16f),
            new Color(0.85f, 0.30f, 0.22f), new Color(0.10f, 0.58f, 0.55f),
            new Color(0.48f, 0.30f, 0.72f) };
        for (int i = 0; i < achKeys.Length; i++)
        {
            float x = -100f + i * 175f;
            var card = MakeRowCard(panel, "Achievement_" + achKeys[i],
                new Vector2(x, -198f), new Vector2(160f, 140f),
                Color.Lerp(achCols[i], Color.black, 0.45f),
                Color.Lerp(achCols[i], Color.black, 0.72f));
            var badge = MakeCircle(panel, "AchBadge_" + achKeys[i],
                achCols[i], new Vector2(0.5f, 0.5f),
                new Vector2(x, -158f), new Vector2(62f, 62f));
            badge.GetComponent<Image>().raycastTarget = false;
            MakeText(panel, "AchStar_" + achKeys[i], "★", 36,
                Color.white, new Vector2(0.5f, 0.5f),
                new Vector2(x, -158f), new Vector2(62f, 62f));
            MakeLocalizedLabel(panel, "AchLabel_" + achKeys[i],
                achKeys[i], 19, Color.white, new Vector2(0.5f, 0.5f),
                new Vector2(x, -208f), new Vector2(154f, 36f), 27f);
            var state = MakeLocalizedLabel(panel,
                "AchState_" + achKeys[i], "locked", 17, AccentGold,
                new Vector2(0.5f, 0.5f), new Vector2(x, -242f),
                new Vector2(154f, 30f), 24f);
            achievementBadges.Add((achKeys[i],
                badge.GetComponent<Image>(), state));
        }
        // Upload avatar photo from the phone gallery
        // (Neang 2026-12-16).
        var uploadBtn = MakeLocalizedButton(panel,
            "UploadPhotoButton", "upload_photo", 23, ButtonDark,
            new Vector2(0.5f, 0.5f), new Vector2(140f, -284f),
            new Vector2(420f, 48f), PickAvatarPhoto, 32f);
        StyleRounded(uploadBtn, InviteTop, InviteBottom, GoldTrim);
        EnsureAvatarPicker();
    }

    void EnsureAvatarPicker()
    {
        if (GameObject.Find("AvatarPicker") != null) return;
        var go = new GameObject("AvatarPicker");
        go.AddComponent<AvatarPickerBridge>().Menu = this;
        DontDestroyOnLoad(go);
    }

    // Gallery picker via NZoneActivity.pickAvatarImage
    // (Android). Other platforms: no picker, honest notice
    // through the profile panel staying unchanged.
    public void PickAvatarPhoto()
    {
        EnsureAvatarPicker();
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var unityPlayer = new AndroidJavaClass(
                "com.unity3d.player.UnityPlayer"))
            using (var activity = unityPlayer
                .GetStatic<AndroidJavaObject>("currentActivity"))
                activity.Call("pickAvatarImage");
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[N Zone] avatar picker failed: " +
                e.Message);
        }
#endif
    }

    // Picked photo path from Android ("" = cancelled).
    // Centre-crop square, save locally, use as avatar.
    public void OnCustomAvatarPicked(string path)
    {
        if (string.IsNullOrEmpty(path) ||
            !System.IO.File.Exists(path)) return;
        var tex = new Texture2D(2, 2);
        if (!tex.LoadImage(System.IO.File.ReadAllBytes(path)))
            return;
        var rt = RenderTexture.GetTemporary(256, 256, 0);
        float aspect = (float)tex.width / tex.height;
        Vector2 scale = aspect > 1f
            ? new Vector2(1f / aspect, 1f)
            : new Vector2(1f, aspect);
        Vector2 offset = (Vector2.one - scale) * 0.5f;
        Graphics.Blit(tex, rt, scale, offset);
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var square = new Texture2D(256, 256,
            TextureFormat.RGB24, false);
        square.ReadPixels(new Rect(0, 0, 256, 256), 0, 0);
        square.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        System.IO.File.WriteAllBytes(
            System.IO.Path.Combine(
                Application.persistentDataPath,
                "nzone_avatar.png"), square.EncodeToPNG());
        customAvatarSprite = Sprite.Create(square,
            new Rect(0, 0, 256, 256), new Vector2(0.5f, 0.5f));
        PlayerPrefs.SetString("nzone_avatar", "custom");
        PlayerPrefs.Save();
        RefreshProfile();
    }

    Sprite CustomAvatarSprite()
    {
        if (customAvatarSprite != null) return customAvatarSprite;
        string path = System.IO.Path.Combine(
            Application.persistentDataPath, "nzone_avatar.png");
        if (!System.IO.File.Exists(path)) return null;
        var tex = new Texture2D(2, 2);
        if (!tex.LoadImage(System.IO.File.ReadAllBytes(path)))
            return null;
        customAvatarSprite = Sprite.Create(tex,
            new Rect(0, 0, tex.width, tex.height),
            new Vector2(0.5f, 0.5f));
        return customAvatarSprite;
    }

    void MakeStat(GameObject panel, string key, Vector2 pos)
    {
        var stat = MakeRowCard(panel, "Stat_" + key, pos,
            new Vector2(330f, 118f),
            new Color(0.08f, 0.34f, 0.38f, 0.98f),
            new Color(0.03f, 0.17f, 0.21f, 0.98f));
        var value = MakeText(panel, "StatValue_" + key, "0", 44,
            Color.white, new Vector2(0.5f, 0.5f),
            pos + new Vector2(0f, 20f), new Vector2(300f, 56f));
        profileStatValues[key] = value;
        MakeLocalizedLabel(panel, "StatLabel_" + key, key, 22,
            AccentGold, new Vector2(0.5f, 0.5f),
            pos + new Vector2(0f, -32f), new Vector2(300f, 40f), 31f);
    }

    public void SaveProfileName(string name)
    {
        PlayerProfile.PlayerName = name;
        if (profileNameInput != null)
            profileNameInput.text = PlayerProfile.PlayerName;
        RefreshProfile();
    }

    void RefreshProfilePanel()
    {
        if (profileNameInput != null &&
            !profileNameInput.isFocused)
            profileNameInput.text = PlayerProfile.PlayerName;
        if (profileLevelValueText != null)
            profileLevelValueText.text = PlayerProfile.Level.ToString();
        if (profileXpText != null)
            profileXpText.text =
                $"{PlayerProfile.Xp % PlayerProfile.XpPerLevel} / " +
                $"{PlayerProfile.XpPerLevel} XP";
        if (profileXpFill != null)
        {
            float w = Mathf.Max(4f, 262f * PlayerProfile.LevelProgress);
            var rt = profileXpFill.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(w, 12f);
            rt.anchoredPosition = new Vector2(-510f + w * 0.5f, -118f);
        }
        void SetStat(string key, string value)
        {
            if (profileStatValues.TryGetValue(key, out var t) && t != null)
                t.text = value;
        }
        SetStat("matches", PlayerProfile.Matches.ToString());
        SetStat("wins", PlayerProfile.Wins.ToString());
        SetStat("kills", PlayerProfile.TotalKills.ToString());
        SetStat("best", PlayerProfile.BestPlacement == 0
            ? "-" : "#" + PlayerProfile.BestPlacement);
        SetStat("coins", PlayerProfile.Coins.ToString());
        SetStat("gems", PlayerProfile.Gems.ToString());
        // Favourite hero by matches started (selected hero if none).
        if (profileFavHeroLabel != null && characterSelect != null)
        {
            CharacterData fav = characterSelect.Selected;
            int bestPlays = -1;
            foreach (var d in characterSelect.characters)
            {
                int plays = PlayerProfile.HeroPlays(d.characterName);
                if (plays > bestPlays) { bestPlays = plays; fav = d; }
            }
            if (fav != null)
                profileFavHeroLabel.SetKey(
                    "char_" + fav.characterName.ToLowerInvariant(),
                    DisplayName(fav.characterName) + "  •  " +
                    (fav.gender == Gender.Male ? "Male" : "Female"));
        }
        foreach (var (key, badge, state) in achievementBadges)
        {
            bool unlocked = key == "ach_first_win" ? PlayerProfile.AchFirstWin
                : key == "ach_kills10" ? PlayerProfile.AchKills10
                : key == "ach_matches5" ? PlayerProfile.AchMatches5
                : PlayerProfile.AchChampion;
            if (badge != null)
            {
                var c = badge.color;
                c.a = unlocked ? 1f : 0.35f;
                badge.color = c;
            }
            state?.SetKey(unlocked ? "owned" : "locked");
        }
    }

    // ---------- Settings screen ----------

    void BuildSettingsPanel()
    {
        var panel = MakeLobbyPanel("settings", "settings");
        Color rowTop = new Color(0.30f, 0.20f, 0.52f, 0.96f);
        Color rowBottom = new Color(0.14f, 0.09f, 0.28f, 0.96f);
        float[] rows = { 152f, 66f, -20f, -106f };
        // Left column: sliders + language.
        string[] sliderKeys = { "sound_volume", "music_volume",
            "sensitivity" };
        for (int i = 0; i < 3; i++)
        {
            float y = rows[i];
            MakeRowCard(panel, "SettingRow_" + sliderKeys[i],
                new Vector2(-282f, y), new Vector2(512f, 74f),
                rowTop, rowBottom);
            MakeLocalizedLabel(panel, "SettingLabel_" + sliderKeys[i],
                sliderKeys[i], 23, Color.white, new Vector2(0.5f, 0.5f),
                new Vector2(-420f, y), new Vector2(210f, 44f), 32f);
        }
        soundVolumeSlider = MakeSlider(panel, "SoundVolumeSlider",
            new Vector2(0.5f, 0.5f), new Vector2(-228f, rows[0]),
            new Vector2(200f, 44f), 0f, 1f, NZoneAudio.Volume,
            v => { NZoneAudio.SetVolume(v); RefreshSettingsUI(); });
        soundVolumeValue = MakeText(panel, "SoundVolumeValue", "100%",
            21, AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(-62f, rows[0]), new Vector2(70f, 36f));
        musicVolumeSlider = MakeSlider(panel, "MusicVolumeSlider",
            new Vector2(0.5f, 0.5f), new Vector2(-228f, rows[1]),
            new Vector2(200f, 44f), 0f, 1f, NZoneAudio.MusicVolume,
            v =>
            {
                NZoneAudio.SetMusicVolume(v);
                // Preview: start audio on the user's own drag.
                if (v > 0.01f) NZoneAudio.EnsureStarted();
                RefreshSettingsUI();
            });
        musicVolumeValue = MakeText(panel, "MusicVolumeValue", "60%",
            21, AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(-62f, rows[1]), new Vector2(70f, 36f));
        sensitivitySlider = MakeSlider(panel, "SensitivitySlider",
            new Vector2(0.5f, 0.5f), new Vector2(-228f, rows[2]),
            new Vector2(200f, 44f), 0.5f, 2f,
            PlayerController.AimSensitivity,
            v => { PlayerController.AimSensitivity = v;
                   RefreshSettingsUI(); });
        sensitivityValue = MakeText(panel, "SensitivityValue", "1.0x",
            21, AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(-62f, rows[2]), new Vector2(70f, 36f));
        MakeRowCard(panel, "SettingRow_language",
            new Vector2(-282f, rows[3]), new Vector2(512f, 74f),
            rowTop, rowBottom);
        MakeLocalizedLabel(panel, "LanguageLabel", "language", 23,
            Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(-420f, rows[3]), new Vector2(210f, 44f), 32f);
        var langBtn = MakeLocalizedButton(panel, "SettingLangButton",
            "lang", 24, ButtonDark, new Vector2(0.5f, 0.5f),
            new Vector2(-175f, rows[3]), new Vector2(260f, 56f),
            OpenLanguagePicker, 38f);
        StyleRounded(langBtn, TealTop, TealBottom, GoldTrim);

        // Right column: toggles + quality.
        string[] toggleKeys = { "sound_volume", "vibration",
            "fps_display" };
        // Sound toggle reuses sound_on/off labels on its button;
        // row label uses the volume wording's sibling "sound_on"
        // family via a dedicated row label below.
        for (int i = 0; i < 3; i++)
        {
            float y = rows[i];
            MakeRowCard(panel, "SettingToggleRow_" + i,
                new Vector2(282f, y), new Vector2(512f, 74f),
                rowTop, rowBottom);
        }
        MakeLocalizedLabel(panel, "SoundToggleLabel", "sound_volume", 23,
            Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(150f, rows[0]), new Vector2(210f, 44f), 32f);
        MakeLocalizedLabel(panel, "VibrationLabel", "vibration", 23,
            Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(150f, rows[1]), new Vector2(210f, 44f), 32f);
        MakeLocalizedLabel(panel, "FpsLabel", "fps_display", 23,
            Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(150f, rows[2]), new Vector2(210f, 44f), 32f);
        lobbySoundButton = MakeLocalizedButton(panel,
            "SettingSoundButton", "on", 24, ButtonDark,
            new Vector2(0.5f, 0.5f), new Vector2(395f, rows[0]),
            new Vector2(220f, 56f), ToggleSound, 38f);
        lobbySoundLabel = labels[labels.Count - 1];
        lobbyVibrateButton = MakeLocalizedButton(panel,
            "SettingVibrateButton", "on", 24, ButtonDark,
            new Vector2(0.5f, 0.5f), new Vector2(395f, rows[1]),
            new Vector2(220f, 56f), ToggleVibrate, 38f);
        lobbyVibrateLabel = labels[labels.Count - 1];
        fpsToggleButton = MakeLocalizedButton(panel, "SettingFpsButton",
            "off", 24, ButtonDark, new Vector2(0.5f, 0.5f),
            new Vector2(395f, rows[2]), new Vector2(220f, 56f),
            ToggleFpsDisplay, 38f);
        fpsToggleLabel = labels[labels.Count - 1];
        MakeRowCard(panel, "SettingRow_quality",
            new Vector2(282f, rows[3]), new Vector2(512f, 74f),
            rowTop, rowBottom);
        MakeLocalizedLabel(panel, "QualityLabel", "quality", 23,
            Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(150f, rows[3]), new Vector2(210f, 44f), 32f);
        qualityButtons = new Button[2];
        qualityButtons[0] = MakeLocalizedButton(panel, "QualityLowButton",
            "quality_low", 23, ButtonDark, new Vector2(0.5f, 0.5f),
            new Vector2(322f, rows[3]), new Vector2(140f, 56f),
            () => SelectQuality(0), 36f);
        qualityButtons[1] = MakeLocalizedButton(panel,
            "QualityMediumButton", "quality_medium", 23, ButtonDark,
            new Vector2(0.5f, 0.5f), new Vector2(468f, rows[3]),
            new Vector2(140f, 56f), () => SelectQuality(1), 36f);
        // Lyly: ប៊ូតុងបញ្ជា (Control Buttons) opens the HUD
        // layout editor (drag/resize in-game buttons).
        var controlsBtn = MakeLocalizedButton(panel,
            "ControlButtonsButton", "control_buttons", 27, PlayBottom,
            new Vector2(0.5f, 0.5f), new Vector2(24f, -198f),
            new Vector2(560f, 68f), OpenHudEditor, 42f);
        StyleRounded(controlsBtn, PlayTop, PlayBottom, GoldTrim);
        MakeRealIcon(controlsBtn.gameObject, "preset",
            new Vector2(-238f, 0f), 58f);
        var controlsLabel = labels[labels.Count - 1];
        if (controlsLabel.Text != null)
            controlsLabel.Text.color = new Color(0.20f, 0.10f, 0.02f);
        if (controlsLabel.Image != null)
            controlsLabel.Image.color = new Color(0.20f, 0.10f, 0.02f);
        MakeText(panel, "SettingsVersion", "N ZONE  v1.10.0", 17,
            new Color(0.80f, 0.88f, 0.92f, 0.75f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -262f),
            new Vector2(400f, 30f));
        UpdateQualityButtons();
        RefreshSettingsUI();
    }

    public static bool FpsDisplayOn =>
        PlayerPrefs.GetInt("nz_show_fps", 0) == 1;

    public void ToggleFpsDisplay()
    {
        PlayerPrefs.SetInt("nz_show_fps", FpsDisplayOn ? 0 : 1);
        PlayerPrefs.Save();
        RefreshSettingsUI();
    }

    void RefreshSettingsUI()
    {
        if (soundVolumeSlider != null)
            soundVolumeSlider.SetValueWithoutNotify(NZoneAudio.Volume);
        if (musicVolumeSlider != null)
            musicVolumeSlider.SetValueWithoutNotify(
                NZoneAudio.MusicVolume);
        if (sensitivitySlider != null)
            sensitivitySlider.SetValueWithoutNotify(
                PlayerController.AimSensitivity);
        if (soundVolumeValue != null)
            soundVolumeValue.text =
                Mathf.RoundToInt(NZoneAudio.Volume * 100f) + "%";
        if (musicVolumeValue != null)
            musicVolumeValue.text =
                Mathf.RoundToInt(NZoneAudio.MusicVolume * 100f) + "%";
        if (sensitivityValue != null)
            sensitivityValue.text =
                PlayerController.AimSensitivity.ToString("0.0") + "x";
        if (fpsToggleLabel != null)
            fpsToggleLabel.SetKey(FpsDisplayOn ? "on" : "off");
        StyleToggleButton(fpsToggleButton, FpsDisplayOn);
        RefreshToggleLabels();
    }

    // ---------- Shop screen ----------
    // Lyly: buy coins, buy diamonds, buy clothes, shoes, watch
    // ads for coins, watch ads for diamonds. UI complete now;
    // real-money IAP + rewarded-ad SDK activate later (store
    // accounts needed) — those buttons show a coming-soon notice
    // and never fake a reward. Clothes/shoes buy with the local
    // coin/gem balance and visibly restyle the hero when equipped.

    void DefineShopItems()
    {
        if (shopItems.Count > 0) return;
        void Add(ShopItem item) => shopItems.Add(item);
        // Wave-2 catalogue helpers (MANY and DIFFERENT — Lyly).
        // Card tint follows the main colour, lifted for black
        // items so the card never reads as a hole.
        Color CardTint(Color main) =>
            Color.Lerp(main, Color.white, main.maxColorComponent < 0.25f
                ? 0.35f : 0.08f);
        void Shirt(string id, string key, int price, Color main,
                   Color accent, string style,
                   string currency = "coins", bool pattern = false,
                   string badge = "") =>
            Add(new ShopItem { Id = id, Key = key, Tab = "clothes",
                Slot = "jacket", Icon = "clothes", Currency = currency,
                Price = price, Tint = CardTint(main), Jacket = main,
                Scarf = accent, Style = style, Pattern = pattern,
                BadgeKey = badge });
        void Pants(string id, string key, int price, Color main,
                   Color accent, bool pattern = false,
                   bool cargo = false, bool shorts = false,
                   string badge = "") =>
            Add(new ShopItem { Id = id, Key = key, Tab = "clothes",
                Slot = "pants", Icon = "pants", Currency = "coins",
                Price = price, Tint = CardTint(main), Jacket = main,
                Scarf = accent, Pattern = pattern, Cargo = cargo,
                Shorts = shorts, BadgeKey = badge });
        void Hat(string id, string key, int price, string style,
                 Color main, Color accent, string badge = "") =>
            Add(new ShopItem { Id = id, Key = key, Tab = "clothes",
                Slot = "hat", Icon = "hat", Currency = "coins",
                Price = price, Tint = CardTint(main), Jacket = main,
                Scarf = accent, Style = style, BadgeKey = badge });
        void Hair(string id, string key, int price, Color main,
                  Color streak, float scale,
                  string currency = "coins", string badge = "") =>
            Add(new ShopItem { Id = id, Key = key, Tab = "clothes",
                Slot = "hair", Icon = "hair", Currency = currency,
                Price = price, Tint = CardTint(main), Jacket = main,
                Scarf = streak, HairScale = scale, BadgeKey = badge });
        void GunSkinItem(GunSkinDef skin, int price,
                         string currency = "coins",
                         string badge = "") =>
            Add(new ShopItem { Id = skin.Id, Key = skin.Key,
                Tab = "guns", Slot = GunSkins.Slot, Icon = "fire",
                Currency = currency, Price = price,
                Tint = skin.CardTint, Style = skin.Id,
                Picture = "GunCards/" + skin.Id,
                BadgeKey = badge });
        void Shoe(string id, string key, int price, Color upper,
                  Color sole, Color stripe,
                  string currency = "coins", bool glow = false,
                  string badge = "") =>
            Add(new ShopItem { Id = id, Key = key, Tab = "shoes",
                Slot = "shoes", Icon = "shoes", Currency = currency,
                Price = price, Tint = CardTint(upper), Shoes = upper,
                Sole = sole, Stripe = stripe, Glow = glow,
                Picture = "ShoeCards/" + id,
                BadgeKey = badge });
        // Coin packs (real money, UI only for now).
        Add(new ShopItem { Id = "pack_coins_100", Key = "pack_coins_100",
            Tab = "coins", Slot = "pack", Icon = "coins",
            Currency = "usd", PriceText = "$0.99", Amount = 100,
            Tint = new Color(0.95f, 0.72f, 0.25f) });
        Add(new ShopItem { Id = "pack_coins_550", Key = "pack_coins_550",
            Tab = "coins", Slot = "pack", Icon = "coins",
            Currency = "usd", PriceText = "$4.99", Amount = 550,
            BadgeKey = "popular",
            Tint = new Color(0.98f, 0.62f, 0.16f) });
        Add(new ShopItem { Id = "pack_coins_1200",
            Key = "pack_coins_1200", Tab = "coins", Slot = "pack",
            Icon = "coins", Currency = "usd", PriceText = "$9.99",
            Amount = 1200, Tint = new Color(0.92f, 0.52f, 0.14f) });
        Add(new ShopItem { Id = "pack_coins_3000",
            Key = "pack_coins_3000", Tab = "coins", Slot = "pack",
            Icon = "coins", Currency = "usd", PriceText = "$19.99",
            Amount = 3000, BadgeKey = "best_value",
            Tint = new Color(0.85f, 0.42f, 0.12f) });
        // Diamond packs (real money, UI only for now).
        Add(new ShopItem { Id = "pack_gems_10", Key = "pack_gems_10",
            Tab = "gems", Slot = "pack", Icon = "gems",
            Currency = "usd", PriceText = "$0.99", Amount = 10,
            Tint = new Color(0.35f, 0.80f, 1f) });
        Add(new ShopItem { Id = "pack_gems_60", Key = "pack_gems_60",
            Tab = "gems", Slot = "pack", Icon = "gems",
            Currency = "usd", PriceText = "$4.99", Amount = 60,
            BadgeKey = "popular",
            Tint = new Color(0.25f, 0.68f, 0.98f) });
        Add(new ShopItem { Id = "pack_gems_140", Key = "pack_gems_140",
            Tab = "gems", Slot = "pack", Icon = "gems",
            Currency = "usd", PriceText = "$9.99", Amount = 140,
            Tint = new Color(0.18f, 0.56f, 0.94f) });
        Add(new ShopItem { Id = "pack_gems_360", Key = "pack_gems_360",
            Tab = "gems", Slot = "pack", Icon = "gems",
            Currency = "usd", PriceText = "$19.99", Amount = 360,
            BadgeKey = "best_value",
            Tint = new Color(0.42f, 0.36f, 0.92f) });
        // Clothes: hero outfits, jackets, krama colours.
        // Lyly style-reference sets (original N Zone designs,
        // style language only): full outfit + pants + shoes,
        // olive adds matching cap, denim adds high ponytail.
        Add(new ShopItem { Id = "outfit_orange_hoodie",
            Key = "item_orange_hoodie_set", Tab = "clothes",
            Slot = "outfit", Icon = "clothes", Currency = "coins",
            Price = 650, Hero = "", BadgeKey = "featured",
            Style = "orange_hoodie", Cargo = true,
            Tint = new Color(0.95f, 0.45f, 0.10f),
            Jacket = new Color(0.92f, 0.42f, 0.08f),
            Scarf = new Color(0.08f, 0.08f, 0.10f),
            PantsColor = new Color(0.42f, 0.44f, 0.47f),
            Shoes = new Color(0.09f, 0.09f, 0.11f),
            Sole = new Color(0.16f, 0.16f, 0.18f),
            Stripe = new Color(0.95f, 0.45f, 0.10f) });
        Add(new ShopItem { Id = "outfit_olive_military",
            Key = "item_olive_military_set", Tab = "clothes",
            Slot = "outfit", Icon = "clothes", Currency = "coins",
            Price = 700, Hero = "", BadgeKey = "featured",
            Style = "olive_military", Cargo = true, SetHat = "cap",
            Tint = new Color(0.38f, 0.45f, 0.26f),
            Jacket = new Color(0.32f, 0.38f, 0.22f),
            Scarf = new Color(0.08f, 0.09f, 0.10f),
            PantsColor = new Color(0.10f, 0.11f, 0.12f),
            Shoes = new Color(0.13f, 0.12f, 0.10f),
            Sole = new Color(0.08f, 0.08f, 0.08f),
            Stripe = new Color(0.32f, 0.38f, 0.22f) });
        Add(new ShopItem { Id = "outfit_denim_jacket",
            Key = "item_denim_jacket_set", Tab = "clothes",
            Slot = "outfit", Icon = "clothes", Currency = "coins",
            Price = 700, Hero = "", BadgeKey = "popular",
            Style = "denim_jacket", Cargo = true,
            SetPonytail = true,
            Tint = new Color(0.22f, 0.42f, 0.68f),
            Jacket = new Color(0.18f, 0.38f, 0.62f),
            Scarf = new Color(0.08f, 0.08f, 0.10f),
            PantsColor = new Color(0.10f, 0.10f, 0.12f),
            Shoes = new Color(0.09f, 0.09f, 0.11f),
            Sole = new Color(0.07f, 0.07f, 0.08f),
            Stripe = new Color(0.30f, 0.34f, 0.40f) });
        Add(new ShopItem { Id = "jacket_blue", Key = "item_jacket_blue",
            Tab = "clothes", Slot = "jacket", Icon = "clothes",
            Currency = "coins", Price = 250,
            Tint = new Color(0.22f, 0.48f, 0.78f),
            Jacket = new Color(0.18f, 0.42f, 0.72f),
            Scarf = new Color(0.85f, 0.30f, 0.20f) });
        Add(new ShopItem { Id = "jacket_green", Key = "item_jacket_green",
            Tab = "clothes", Slot = "jacket", Icon = "clothes",
            Currency = "coins", Price = 250,
            Tint = new Color(0.28f, 0.62f, 0.38f),
            Jacket = new Color(0.22f, 0.52f, 0.32f),
            Scarf = new Color(0.92f, 0.72f, 0.30f) });
        // Wave-2 shirts (jacket slot, 12 total with the two
        // above): distinct primary/accent + hoodie/tee/techwear
        // geometry flavour.
        Shirt("shirt_denim", "item_shirt_denim", 280,
            new Color(0.16f, 0.30f, 0.52f),
            new Color(0.85f, 0.55f, 0.20f), "jacket");
        Shirt("shirt_olive", "item_shirt_olive", 280,
            new Color(0.36f, 0.42f, 0.24f),
            new Color(0.90f, 0.82f, 0.60f), "jacket");
        Shirt("shirt_crimson_hoodie", "item_shirt_crimson", 320,
            new Color(0.58f, 0.14f, 0.20f),
            new Color(0.92f, 0.72f, 0.30f), "hoodie",
            badge: "popular");
        Shirt("shirt_amber_hoodie", "item_shirt_amber", 320,
            new Color(0.85f, 0.55f, 0.16f),
            new Color(0.16f, 0.30f, 0.52f), "hoodie");
        Shirt("shirt_violet", "item_shirt_violet", 300,
            new Color(0.42f, 0.24f, 0.68f),
            new Color(0.10f, 0.80f, 0.72f), "jacket");
        Shirt("shirt_teal", "item_shirt_teal", 300,
            new Color(0.08f, 0.52f, 0.52f),
            new Color(0.95f, 0.62f, 0.20f), "jacket");
        Shirt("shirt_white_tee", "item_shirt_white_tee", 220,
            new Color(0.93f, 0.93f, 0.90f),
            new Color(0.82f, 0.24f, 0.20f), "tee");
        Shirt("shirt_black_tech", "item_shirt_black_tech", 20,
            new Color(0.07f, 0.08f, 0.10f),
            new Color(0f, 0.82f, 0.95f), "techwear",
            currency: "gems", badge: "featured");
        Shirt("shirt_pink_tee", "item_shirt_pink_tee", 240,
            new Color(0.92f, 0.52f, 0.66f),
            new Color(0.98f, 0.95f, 0.92f), "tee");
        Shirt("shirt_camo", "item_shirt_camo", 400,
            new Color(0.32f, 0.40f, 0.26f),
            new Color(0.55f, 0.48f, 0.32f), "jacket",
            pattern: true);
        // Wave-2 pants (new pants slot, 9).
        Pants("pants_indigo", "item_pants_indigo", 280,
            new Color(0.14f, 0.24f, 0.48f),
            new Color(0.85f, 0.55f, 0.20f));
        Pants("pants_black", "item_pants_black", 280,
            new Color(0.10f, 0.10f, 0.12f),
            new Color(0.75f, 0.78f, 0.82f));
        Pants("pants_khaki", "item_pants_khaki", 260,
            new Color(0.66f, 0.58f, 0.42f),
            new Color(0.40f, 0.32f, 0.20f));
        Pants("pants_olive_cargo", "item_pants_cargo", 340,
            new Color(0.34f, 0.40f, 0.24f),
            new Color(0.90f, 0.82f, 0.60f), cargo: true,
            badge: "popular");
        Pants("pants_grey", "item_pants_grey", 260,
            new Color(0.48f, 0.50f, 0.54f),
            new Color(0.16f, 0.18f, 0.22f));
        Pants("pants_white", "item_pants_white", 300,
            new Color(0.92f, 0.92f, 0.90f),
            new Color(0.82f, 0.24f, 0.20f));
        Pants("pants_red_stripe", "item_pants_red_stripe", 320,
            new Color(0.12f, 0.12f, 0.16f),
            new Color(0.88f, 0.18f, 0.16f));
        Pants("pants_camo", "item_pants_camo", 400,
            new Color(0.32f, 0.40f, 0.26f),
            new Color(0.55f, 0.48f, 0.32f), pattern: true);
        Pants("pants_shorts", "item_pants_shorts", 220,
            new Color(0.18f, 0.38f, 0.66f),
            new Color(0.95f, 0.72f, 0.25f), shorts: true);
        // Wave-2 hats (new hat slot, 13).
        Hat("hat_cap_red", "item_hat_cap_red", 200, "cap",
            new Color(0.82f, 0.20f, 0.16f),
            new Color(0.98f, 0.95f, 0.90f));
        Hat("hat_cap_blue", "item_hat_cap_blue", 200, "cap",
            new Color(0.16f, 0.38f, 0.72f),
            new Color(0.95f, 0.72f, 0.25f));
        Hat("hat_cap_black", "item_hat_cap_black", 200, "cap",
            new Color(0.09f, 0.09f, 0.11f),
            new Color(0.88f, 0.20f, 0.16f));
        Hat("hat_cap_white", "item_hat_cap_white", 200, "cap",
            new Color(0.94f, 0.94f, 0.92f),
            new Color(0.16f, 0.38f, 0.72f));
        Hat("hat_cap_back_black", "item_hat_cap_back", 240,
            "cap_back", new Color(0.12f, 0.13f, 0.16f),
            new Color(0.82f, 0.24f, 0.20f), badge: "popular");
        Hat("hat_bucket_khaki", "item_hat_bucket_khaki", 260,
            "bucket", new Color(0.62f, 0.55f, 0.40f),
            new Color(0.40f, 0.32f, 0.20f));
        Hat("hat_bucket_black", "item_hat_bucket_black", 260,
            "bucket", new Color(0.10f, 0.10f, 0.12f),
            new Color(0.95f, 0.72f, 0.25f));
        Hat("hat_band_crimson", "item_hat_band_crimson", 180,
            "headband", new Color(0.62f, 0.14f, 0.20f),
            new Color(0.98f, 0.90f, 0.78f));
        Hat("hat_band_teal", "item_hat_band_teal", 180,
            "headband", new Color(0.08f, 0.58f, 0.56f),
            new Color(0.98f, 0.90f, 0.78f));
        Hat("hat_krama_red", "item_hat_krama_red", 300,
            "krama_wrap", new Color(0.78f, 0.20f, 0.16f),
            new Color(0.98f, 0.92f, 0.82f), badge: "featured");
        Hat("hat_krama_gold", "item_hat_krama_gold", 300,
            "krama_wrap", new Color(0.88f, 0.64f, 0.18f),
            new Color(0.62f, 0.16f, 0.14f));
        Hat("hat_krama_teal", "item_hat_krama_teal", 300,
            "krama_wrap", new Color(0.10f, 0.56f, 0.54f),
            new Color(0.98f, 0.92f, 0.82f));
        Hat("hat_boonie", "item_hat_boonie", 320, "boonie",
            new Color(0.36f, 0.42f, 0.26f),
            new Color(0.78f, 0.52f, 0.20f));
        // Wave-2 hair colours (new hair slot, 7).
        Hair("hair_black", "item_hair_black", 200,
            new Color(0.06f, 0.05f, 0.05f),
            new Color(0.22f, 0.18f, 0.16f), 0.96f);
        Hair("hair_brown", "item_hair_brown", 200,
            new Color(0.32f, 0.20f, 0.12f),
            new Color(0.52f, 0.36f, 0.22f), 1.0f);
        Hair("hair_auburn", "item_hair_auburn", 260,
            new Color(0.48f, 0.20f, 0.10f),
            new Color(0.72f, 0.38f, 0.18f), 1.04f);
        Hair("hair_blonde", "item_hair_blonde", 300,
            new Color(0.82f, 0.64f, 0.34f),
            new Color(0.95f, 0.82f, 0.52f), 1.06f);
        Hair("hair_violet", "item_hair_violet", 350,
            new Color(0.42f, 0.20f, 0.72f),
            new Color(0.72f, 0.42f, 0.98f), 1.08f,
            badge: "popular");
        Hair("hair_teal_streak", "item_hair_teal", 350,
            new Color(0.08f, 0.10f, 0.14f),
            new Color(0.05f, 0.85f, 0.78f), 1.05f);
        Hair("hair_silver", "item_hair_silver", 15,
            new Color(0.78f, 0.80f, 0.84f),
            new Color(0.95f, 0.96f, 0.98f), 0.94f,
            currency: "gems", badge: "featured");
        Add(new ShopItem { Id = "krama_red", Key = "item_krama_red",
            Tab = "clothes", Slot = "krama", Icon = "wardrobe",
            Currency = "coins", Price = 150,
            Tint = new Color(0.82f, 0.24f, 0.20f),
            Scarf = new Color(0.78f, 0.20f, 0.16f) });
        Add(new ShopItem { Id = "krama_gold", Key = "item_krama_gold",
            Tab = "clothes", Slot = "krama", Icon = "wardrobe",
            Currency = "coins", Price = 150,
            Tint = new Color(0.95f, 0.72f, 0.25f),
            Scarf = new Color(0.90f, 0.66f, 0.20f) });
        Add(new ShopItem { Id = "krama_teal", Key = "item_krama_teal",
            Tab = "clothes", Slot = "krama", Icon = "wardrobe",
            Currency = "coins", Price = 150,
            Tint = new Color(0.12f, 0.62f, 0.60f),
            Scarf = new Color(0.10f, 0.58f, 0.56f) });
        // Neang 2026-12-16: 5 new picture shoe pairs only
        // (old shoe art removed from shop).
        Shoe("shoes_future_black", "item_shoes_future_black", 350,
            new Color(0.09f, 0.09f, 0.12f),
            new Color(0.15f, 0.15f, 0.20f),
            new Color(0.10f, 0.85f, 0.95f), badge: "popular");
        Shoe("shoes_white_violet", "item_shoes_white_violet", 380,
            new Color(0.94f, 0.94f, 0.96f),
            new Color(0.52f, 0.30f, 0.85f),
            new Color(0.70f, 0.45f, 0.95f));
        Shoe("shoes_orange_future", "item_shoes_orange_future", 400,
            new Color(0.92f, 0.48f, 0.12f),
            new Color(0.12f, 0.12f, 0.14f),
            new Color(0.98f, 0.70f, 0.20f));
        Shoe("shoes_red_tactical", "item_shoes_red_tactical", 420,
            new Color(0.80f, 0.18f, 0.16f),
            new Color(0.12f, 0.12f, 0.14f),
            new Color(0.95f, 0.80f, 0.30f), badge: "featured");
        Shoe("shoes_teal_khmer", "item_shoes_teal_khmer", 30,
            new Color(0.08f, 0.62f, 0.60f),
            new Color(0.95f, 0.72f, 0.25f),
            new Color(0.98f, 0.82f, 0.35f),
            currency: "gems", badge: "best_value");
        // Wave-3 gun skins (new Guns tab, slot "gun", 8): the
        // equipped skin recolours held + loot guns (GunSkins).
        // Neang 2026-12-16: old gun pictures deleted from shop;
        // only his 7 new guns remain.
        GunSkinItem(GunSkins.ById("gun_orange_rifle"), 550);
        GunSkinItem(GunSkins.ById("gun_red_shotgun"), 600);
        GunSkinItem(GunSkins.ById("gun_teal_smg"), 650,
            badge: "popular");
        GunSkinItem(GunSkins.ById("gun_violet_rifle"), 700);
        GunSkinItem(GunSkins.ById("gun_blue_sniper"), 800);
        GunSkinItem(GunSkins.ById("gun_dragon_sniper"), 80,
            currency: "gems", badge: "featured");
        GunSkinItem(GunSkins.ById("gun_khmer_rifle"), 90,
            currency: "gems", badge: "best_value");
    }

    void BuildShopPanel()
    {
        DefineShopItems();
        var panel = MakeLobbyPanel("shop", "shop_bag");
        // Top row (Neang 2026-12-17, circled on screenshot):
        // coins top-left corner, title centre, gems top-right
        // corner; Close drops below the gems pill, clear of
        // the tabs. Shop title icon hidden (coins take corner).
        var titleRt = panel.transform.Find("PanelTitle")
            ?.GetComponent<RectTransform>();
        if (titleRt != null)
        {
            titleRt.anchoredPosition = new Vector2(0f, -48f);
            titleRt.sizeDelta = new Vector2(380f, 60f);
        }
        var titleIcon = panel.transform.Find("Icon_shop");
        if (titleIcon != null) titleIcon.gameObject.SetActive(false);
        var closeRt = panel.transform.Find("CloseButton")
            ?.GetComponent<RectTransform>();
        if (closeRt != null)
            closeRt.anchoredPosition = new Vector2(-84f, -115f);
        var coins = MakeBalancePill(panel, "ShopCoinsPill", false,
            new Vector2(0.5f, 0.5f), new Vector2(-425f, 262f));
        shopCoinsText = coins.value;
        var gems = MakeBalancePill(panel, "ShopGemsPill", true,
            new Vector2(0.5f, 0.5f), new Vector2(425f, 262f));
        shopGemsText = gems.value;
        // Tapping a balance pill opens the coin/gem panel.
        foreach (var pill in new[] { coins.pill, gems.pill })
        {
            pill.GetComponent<Image>().raycastTarget = true;
            var pb = pill.AddComponent<Button>();
            pb.onClick.AddListener(
                () => OpenLobbyPanel("currency"));
        }
        // Neang 2026-12-16: duplicate Wardrobe/Shop/Inventory
        // section row removed — category tabs only.
        // Neang 2026-12-17: Bag/Inventory tab deleted too;
        // owned items still show/equip in their category tab.
        // Tabs: coins / diamonds / clothes / shoes / guns / free
        string[] tabs = { "coins", "gems", "clothes", "shoes",
            "guns", "free" };
        string[] tabKeys = { "shop_coins_tab", "shop_gems_tab",
            "shop_clothes_tab", "shop_shoes_tab", "shop_guns_tab",
            "shop_free_tab" };
        string[] tabIcons = { "coins", "gems", "clothes", "shoes",
            "fire", "ad" };
        for (int i = 0; i < tabs.Length; i++)
        {
            string tab = tabs[i];
            float x = -440f + i * 176f;
            var btn = MakeLocalizedButton(panel, "ShopTab_" + tab,
                tabKeys[i], 20, ButtonDark, new Vector2(0.5f, 0.5f),
                new Vector2(x, 136f), new Vector2(168f, 50f),
                () => ShopSelectTab(tab), 29f);
            var tabLabel = labels[labels.Count - 1];
            var tabLabelRt = tabLabel.Text.transform.parent
                .GetComponent<RectTransform>();
            if (tabLabelRt != null)
            {
                // Label box right of the icon, inside the tab
                // (was full-width shifted +24: text clipped).
                tabLabelRt.anchoredPosition = new Vector2(20f, 0f);
                tabLabelRt.sizeDelta = new Vector2(122f, 44f);
            }
            MakeRealIcon(btn.gameObject, tabIcons[i],
                new Vector2(-62f, 0f), 34f);
            shopTabButtons[tab] = btn;
        }
        // Item cards (all tabs; filtered by ShopSelectTab).
        foreach (var item in shopItems)
        {
            var captured = item;
            var card = MakePanelButton(panel, "ShopCard_" + item.Id,
                ButtonDark, new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(205f, 132f),
                () => ShopSelectItem(captured.Id));
            StyleRounded(card,
                Color.Lerp(item.Tint, Color.black, 0.42f),
                Color.Lerp(item.Tint, Color.black, 0.70f), SoftTrim);
            var picTex = string.IsNullOrEmpty(item.Picture)
                ? null : Resources.Load<Texture2D>(item.Picture);
            GameObject icon;
            if (picTex != null)
            {
                icon = MakePanel(card.gameObject, "GunPicture",
                    Color.white, new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 30f), new Vector2(190f, 78f));
                var pi = icon.GetComponent<Image>();
                pi.sprite = Sprite.Create(picTex,
                    new Rect(0, 0, picTex.width, picTex.height),
                    new Vector2(0.5f, 0.5f), 100f);
                pi.preserveAspect = true;
                pi.raycastTarget = false;
            }
            else
            {
                icon = MakeRealIcon(card.gameObject, item.Icon,
                    new Vector2(0f, 30f), 84f);
                var iconImg = icon.GetComponent<Image>();
                if (iconImg != null && item.Slot != "pack")
                    iconImg.color = Color.Lerp(Color.white, item.Tint,
                        item.Slot == "gun" ? 0.60f
                        : item.Slot == "hat" || item.Slot == "hair" ||
                        item.Slot == "pants" ? 0.45f : 0.35f);
            }
            MakeLocalizedLabel(card.gameObject, "ShopItemName", item.Key,
                19, Color.white, new Vector2(0.5f, 0.5f),
                new Vector2(0f, -26f), new Vector2(198f, 38f), 27f);
            MakeText(card.gameObject, "ShopItemPrice",
                ShopPriceText(item), 20, AccentGold,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -54f),
                new Vector2(198f, 34f));
            if (!string.IsNullOrEmpty(item.BadgeKey))
            {
                var badge = MakePanel(card.gameObject, "ShopBadge",
                    AccentGold, new Vector2(0f, 1f),
                    new Vector2(58f, -16f), new Vector2(104f, 30f));
                badge.GetComponent<Image>().raycastTarget = false;
                StyleRounded(badge.GetComponent<Image>(),
                    new Color(1f, 0.82f, 0.38f),
                    new Color(0.92f, 0.52f, 0.12f), GoldTrim);
                var bl = MakeLocalizedLabel(badge, "ShopBadgeLabel",
                    item.BadgeKey, 15, new Color(0.25f, 0.12f, 0.02f),
                    new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(100f, 28f), 21f);
                if (bl.Text != null)
                    bl.Text.color = new Color(0.25f, 0.12f, 0.02f);
                if (bl.Image != null)
                    bl.Image.color = new Color(0.25f, 0.12f, 0.02f);
            }
            var state = MakeLocalizedLabel(card.gameObject, "ShopState",
                "coming_soon", 15, new Color(0.85f, 0.95f, 0.96f),
                new Vector2(1f, 1f), new Vector2(-52f, -16f),
                new Vector2(100f, 28f), 21f);
            shopCards[item.Id] = card;
            shopCardStates[item.Id] = state;
        }
        // Detail / preview panel (right).
        var detail = MakeRowCard(panel, "ShopDetail",
            new Vector2(355f, -95f), new Vector2(330f, 400f),
            new Color(0.34f, 0.20f, 0.06f, 0.98f),
            new Color(0.16f, 0.09f, 0.03f, 0.98f));
        shopDetailIcon = MakeRealIcon(panel, "coins",
            new Vector2(355f, 48f), 190f);
        shopDetailBadge = MakeLocalizedLabel(panel, "ShopDetailBadge",
            "featured", 20, AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(355f, -58f), new Vector2(300f, 36f), 28f);
        shopDetailName = MakeLocalizedLabel(panel, "ShopDetailName",
            "pack_coins_100", 27, Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(355f, -96f), new Vector2(316f, 48f), 38f);
        shopDetailPrice = MakeText(panel, "ShopDetailPrice", "$0.99",
            30, AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(355f, -140f), new Vector2(316f, 46f));
        shopActionButton = MakeLocalizedButton(panel, "ShopActionButton",
            "buy", 27, PlayBottom, new Vector2(0.5f, 0.5f),
            new Vector2(355f, -198f), new Vector2(268f, 62f),
            ShopPressAction, 42f);
        StyleRounded(shopActionButton, PlayTop, PlayBottom, GoldTrim);
        shopActionLabel = labels[labels.Count - 1];
        if (shopActionLabel.Text != null)
            shopActionLabel.Text.color = new Color(0.20f, 0.10f, 0.02f);
        if (shopActionLabel.Image != null)
            shopActionLabel.Image.color = new Color(0.20f, 0.10f, 0.02f);
        shopNoticeLabel = MakeLocalizedLabel(panel, "ShopNotice",
            "shop_notice", 18, new Color(1f, 0.88f, 0.70f),
            new Vector2(0.5f, 0.5f), new Vector2(355f, -256f),
            new Vector2(316f, 52f), 25f);
        shopNoticeLabel.Text.gameObject.SetActive(false);
        shopNoticeLabel.Image.gameObject.SetActive(false);

        // Free tab: watch ads for coins / diamonds.
        shopFreePanel = new GameObject("ShopFreePanel");
        shopFreePanel.transform.SetParent(panel.transform, false);
        Rect(shopFreePanel, new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(1120f, 620f));
        MakeFreeAdCard(shopFreePanel, true, -282f,
            out shopAdCoinsLimitText);
        MakeFreeAdCard(shopFreePanel, false, 282f,
            out shopAdGemsLimitText);
        shopFreePanel.SetActive(false);

        // Grid paging (wave-2: 49 clothes / 12 shoes). Prev/next
        // + "page / pages" under the card grid; hidden on tabs
        // that fit on one page, so there are no dead buttons.
        shopPagePrevButton = MakeButton(panel, "ShopPagePrevButton",
            "<", 30, ButtonDark, new Vector2(0.5f, 0.5f),
            new Vector2(-452f, -282f), new Vector2(72f, 40f),
            () => ShopSetPage(shopPage - 1));
        StyleRounded(shopPagePrevButton, SlateTop, SlateBottom,
                     SoftTrim);
        shopPageText = MakeText(panel, "ShopPageText", "1 / 1", 22,
            AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(-177f, -282f), new Vector2(160f, 40f));
        shopPageNextButton = MakeButton(panel, "ShopPageNextButton",
            ">", 30, ButtonDark, new Vector2(0.5f, 0.5f),
            new Vector2(98f, -282f), new Vector2(72f, 40f),
            () => ShopSetPage(shopPage + 1));
        StyleRounded(shopPageNextButton, SlateTop, SlateBottom,
                     SoftTrim);

        ShopSelectTab("coins");
    }

    void MakeFreeAdCard(GameObject parent, bool coins, float x,
        out Text limitText)
    {
        var card = MakeRowCard(parent,
            coins ? "FreeCoinsCard" : "FreeGemsCard",
            new Vector2(x, -95f), new Vector2(512f, 400f),
            coins ? new Color(0.42f, 0.26f, 0.06f, 0.98f)
                  : new Color(0.08f, 0.28f, 0.48f, 0.98f),
            coins ? new Color(0.20f, 0.11f, 0.03f, 0.98f)
                  : new Color(0.04f, 0.13f, 0.26f, 0.98f));
        MakeRealIcon(parent, "ad", new Vector2(x, 48f), 190f);
        MakeRealIcon(parent, coins ? "coins" : "gems",
            new Vector2(x + 150f, 118f), 96f);
        MakeLocalizedLabel(parent,
            coins ? "FreeCoinsTitle" : "FreeGemsTitle",
            coins ? "watch_ad_coins" : "watch_ad_gems", 27,
            Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(x, -72f), new Vector2(492f, 52f), 38f);
        MakeLocalizedLabel(parent,
            coins ? "FreeCoinsDaily" : "FreeGemsDaily", "daily_limit",
            20, AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(x - 80f, -122f), new Vector2(240f, 38f), 28f);
        limitText = MakeText(parent,
            coins ? "FreeCoinsLimit" : "FreeGemsLimit", "0 / 5", 24,
            Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(x + 120f, -122f), new Vector2(150f, 40f));
        var btn = MakeLocalizedButton(parent,
            coins ? "WatchAdCoinsButton" : "WatchAdGemsButton",
            coins ? "watch_ad_coins" : "watch_ad_gems", 24, PlayBottom,
            new Vector2(0.5f, 0.5f), new Vector2(x, -198f),
            new Vector2(420f, 64f),
            () => ShopWatchAd(coins ? "coins" : "gems"), 36f);
        StyleRounded(btn, PlayTop, PlayBottom, GoldTrim);
        var bl = labels[labels.Count - 1];
        if (bl.Text != null) bl.Text.color = new Color(0.20f, 0.10f, 0.02f);
        if (bl.Image != null)
            bl.Image.color = new Color(0.20f, 0.10f, 0.02f);
    }

    static string ShopPriceText(ShopItem item)
    {
        if (item.Currency == "usd") return item.PriceText;
        return item.Currency == "gems"
            ? "◆ " + item.Price : "● " + item.Price;
    }

    public string ShopCurrentTab => shopTab;
    public string ShopSelectedId => shopSelectedId;
    public string ShopNoticeKey => shopNoticeLabel?.Key ?? "";

    public void ShopSelectTab(string tab)
    {
        shopTab = tab;
        string section = tab == "inventory" ? "inventory"
            : tab == "clothes" || tab == "shoes" ? "wardrobe"
            : "shop";
        foreach (var pair in shopSectionButtons)
        {
            if (pair.Key == section)
                StyleRounded(pair.Value, PlayTop, PlayBottom, GoldTrim);
            else
                StyleRounded(pair.Value, SlateTop, SlateBottom, SoftTrim);
        }
        foreach (var pair in shopTabButtons)
        {
            if (pair.Key == tab)
                StyleRounded(pair.Value, PlayTop, PlayBottom, GoldTrim);
            else
                StyleRounded(pair.Value, SlateTop, SlateBottom, SoftTrim);
        }
        bool free = tab == "free";
        if (shopFreePanel != null) shopFreePanel.SetActive(free);
        shopPage = 0;
        ShopItem first = LayoutShopGrid();
        // Paging controls only when the tab needs them.
        bool paged = !free && ShopPageCount > 1;
        if (shopPagePrevButton != null)
            shopPagePrevButton.gameObject.SetActive(paged);
        if (shopPageNextButton != null)
            shopPageNextButton.gameObject.SetActive(paged);
        if (shopPageText != null)
            shopPageText.gameObject.SetActive(paged);
        // Detail panel hidden on the free tab.
        foreach (string n in new[] { "ShopDetail", "ShopDetailName",
                     "ShopDetailPrice", "ShopActionButton",
                     "ShopDetailBadge" })
        {
            var t = lobbyPanelCards.TryGetValue("shop", out var shopPanel)
                ? shopPanel.transform.Find(n) : null;
            if (t != null) t.gameObject.SetActive(!free && first != null);
        }
        if (shopDetailIcon != null)
            shopDetailIcon.SetActive(!free && first != null);
        if (shopNoticeLabel != null)
        {
            // Notice moves under the free cards on the free tab.
            var noticeParent = shopNoticeLabel.Text.transform.parent;
            noticeParent.GetComponent<RectTransform>().anchoredPosition =
                free ? new Vector2(300f, 192f)
                     : new Vector2(355f, -256f);
        }
        if (!free && first != null) ShopSelectItem(first.Id);
        RefreshShop();
    }

    // Catalogue counts for tests/UI (wave-3: coins 4, gems 4,
    // clothes 49, shoes 12, guns 8 = 77 items; slots outfit 5,
    // jacket 12, pants 9, hat 13, hair 7, krama 3, shoes 12,
    // gun 8, pack 8).
    public int ShopItemCount(string tab)
    {
        DefineShopItems();
        int n = 0;
        foreach (var item in shopItems)
            if (tab == "inventory"
                    ? item.Slot != "pack" && PlayerProfile.Owns(item.Id)
                    : item.Tab == tab) n++;
        return n;
    }

    public int ShopSlotCount(string slot)
    {
        DefineShopItems();
        int n = 0;
        foreach (var item in shopItems)
            if (item.Slot == slot) n++;
        return n;
    }

    public int ShopPage => shopPage;
    public int ShopPageCount => Mathf.Max(1,
        (ShopItemCount(shopTab) + ShopPageSize - 1) / ShopPageSize);

    public void ShopSetPage(int page)
    {
        shopPage = Mathf.Clamp(page, 0, ShopPageCount - 1);
        LayoutShopGrid();
        RefreshShop();
    }

    // Lay out the current tab's current page (12 cards, 3x4
    // compact for clothes/shoes; big cards for the 4-pack tabs);
    // hide every other card. Returns the tab's first item.
    ShopItem LayoutShopGrid()
    {
        bool free = shopTab == "free";
        shopPage = Mathf.Clamp(shopPage, 0, ShopPageCount - 1);
        int index = 0;
        ShopItem first = null;
        foreach (var item in shopItems)
        {
            bool inTab = !free && (shopTab == "inventory"
                ? item.Slot != "pack" && PlayerProfile.Owns(item.Id)
                : item.Tab == shopTab);
            bool show = inTab &&
                index / ShopPageSize == shopPage;
            if (shopCards.TryGetValue(item.Id, out var card) &&
                card != null)
            {
                card.gameObject.SetActive(show);
                if (show)
                {
                    int slot = index % ShopPageSize;
                    int col = slot % 3, row = slot / 3;
                    bool compact = shopTab == "clothes" ||
                                   shopTab == "shoes" ||
                                   shopTab == "guns" ||
                                   shopTab == "inventory";
                    card.transform.localScale = compact
                        ? new Vector3(0.92f, 0.66f, 1f) : Vector3.one;
                    card.GetComponent<RectTransform>().anchoredPosition =
                        new Vector2(-397f + col * 220f,
                            compact ? 64f - row * 92f
                                    : 45f - row * 140f);
                }
            }
            if (inTab)
            {
                if (first == null) first = item;
                index++;
            }
        }
        if (shopPageText != null)
            shopPageText.text =
                $"{shopPage + 1} / {ShopPageCount}";
        if (shopPagePrevButton != null)
            shopPagePrevButton.interactable = shopPage > 0;
        if (shopPageNextButton != null)
            shopPageNextButton.interactable =
                shopPage < ShopPageCount - 1;
        return first;
    }

    public void ShopSelectItem(string id)
    {
        shopSelectedId = id;
        // Jump to the page holding the selected card so the
        // selection is always visible in the grid.
        int index = 0;
        foreach (var item in shopItems)
        {
            if (shopTab == "inventory"
                    ? item.Slot == "pack" || !PlayerProfile.Owns(item.Id)
                    : item.Tab != shopTab) continue;
            if (item.Id == id)
            {
                if (index / ShopPageSize != shopPage)
                {
                    shopPage = index / ShopPageSize;
                    LayoutShopGrid();
                }
                break;
            }
            index++;
        }
        RefreshShop();
    }

    ShopItem SelectedShopItem()
    {
        foreach (var item in shopItems)
            if (item.Id == shopSelectedId) return item;
        return null;
    }

    void ShowShopNotice(string key)
    {
        if (shopNoticeLabel == null) return;
        shopNoticeVisible = true;
        shopNoticeLabel.SetKey(key);
        shopNoticeLabel.Refresh();
    }

    void ApplyNoticeVisibility()
    {
        if (shopNoticeLabel != null && !shopNoticeVisible)
        {
            shopNoticeLabel.Text.gameObject.SetActive(false);
            shopNoticeLabel.Image.gameObject.SetActive(false);
        }
        if (inviteNoticeLabel != null && !inviteNoticeVisible)
        {
            inviteNoticeLabel.Text.gameObject.SetActive(false);
            inviteNoticeLabel.Image.gameObject.SetActive(false);
        }
        ApplyCurrencyNoticeVisibility();
    }

    public void ShopPressAction()
    {
        var item = SelectedShopItem();
        if (item == null) return;
        // Real-money packs: UI only until store accounts + IAP
        // SDK exist. Never fake a purchase.
        if (item.Currency == "usd")
        {
            ShowShopNotice("shop_notice");
            return;
        }
        if (PlayerProfile.Owns(item.Id))
        {
            // Pressing the already-equipped item unequips it,
            // restoring the hero's default look for that slot
            // (default headgear/hair/pants return).
            bool already = PlayerProfile.Equipped(item.Slot) ==
                           item.Id;
            PlayerProfile.SetEquipped(item.Slot,
                already ? "" : item.Id);
            ApplyEquippedCosmetics(true);
            ShowShopNotice(already ? "unequipped" : "equipped");
            RefreshShop();
            return;
        }
        bool paid = item.Currency == "gems"
            ? PlayerProfile.SpendGems(item.Price)
            : PlayerProfile.SpendCoins(item.Price);
        if (!paid)
        {
            ShowShopNotice(item.Currency == "gems"
                ? "not_enough_gems" : "not_enough_coins");
            return;
        }
        PlayerProfile.GrantOwned(item.Id);
        PlayerProfile.SetEquipped(item.Slot, item.Id);
        ApplyEquippedCosmetics(true);
        ShowShopNotice("equipped");
        RefreshShop();
        RefreshProfile();
    }

    public void ShopWatchAd(string kind) => WatchAdReward(kind);

    void RefreshShop()
    {
        if (shopCoinsText != null)
            shopCoinsText.text = PlayerProfile.Coins.ToString();
        if (shopGemsText != null)
            shopGemsText.text = PlayerProfile.Gems.ToString();
        if (shopAdCoinsLimitText != null)
            shopAdCoinsLimitText.text =
                $"{PlayerProfile.AdCoinsToday} / " +
                $"{PlayerProfile.AdCoinsDailyLimit}";
        if (shopAdGemsLimitText != null)
            shopAdGemsLimitText.text =
                $"{PlayerProfile.AdGemsToday} / " +
                $"{PlayerProfile.AdGemsDailyLimit}";
        foreach (var item in shopItems)
        {
            if (shopCards.TryGetValue(item.Id, out var card) &&
                card != null)
            {
                bool selected = item.Id == shopSelectedId;
                StyleRounded(card,
                    Color.Lerp(item.Tint, Color.black, 0.42f),
                    Color.Lerp(item.Tint, Color.black, 0.70f),
                    selected ? GoldTrim : SoftTrim);
            }
            if (shopCardStates.TryGetValue(item.Id, out var state))
            {
                string key = item.Currency == "usd" ? "coming_soon"
                    : PlayerProfile.Equipped(item.Slot) == item.Id
                        ? "equipped"
                    : PlayerProfile.Owns(item.Id) ? "owned" : "buy";
                state.SetKey(key);
            }
        }
        var sel = SelectedShopItem();
        if (sel == null) return;
        if (shopDetailIcon != null)
        {
            // Swap the preview picture for the selected item.
            var parent = shopDetailIcon.transform.parent;
            Destroy(shopDetailIcon);
            var selPic = string.IsNullOrEmpty(sel.Picture)
                ? null : Resources.Load<Texture2D>(sel.Picture);
            if (selPic != null)
            {
                shopDetailIcon = MakePanel(parent.gameObject,
                    "GunDetailPicture", Color.white,
                    new Vector2(0.5f, 0.5f), new Vector2(355f, 48f),
                    new Vector2(310f, 150f));
                var pi = shopDetailIcon.GetComponent<Image>();
                pi.sprite = Sprite.Create(selPic,
                    new Rect(0, 0, selPic.width, selPic.height),
                    new Vector2(0.5f, 0.5f), 100f);
                pi.preserveAspect = true;
                pi.raycastTarget = false;
            }
            else
            {
                shopDetailIcon = MakeRealIcon(parent.gameObject,
                    sel.Icon, new Vector2(355f, 48f), 190f);
                var img = shopDetailIcon.GetComponent<Image>();
                if (img != null && sel.Slot != "pack")
                    img.color = Color.Lerp(Color.white, sel.Tint,
                        sel.Slot == "gun" ? 0.60f
                        : sel.Slot == "hat" || sel.Slot == "hair" ||
                        sel.Slot == "pants" ? 0.45f : 0.35f);
            }
            shopDetailIcon.SetActive(shopTab != "free");
        }
        shopDetailName?.SetKey(sel.Key);
        if (shopDetailBadge != null)
        {
            bool hasBadge = !string.IsNullOrEmpty(sel.BadgeKey);
            shopDetailBadge.Text.transform.parent.gameObject
                .SetActive(hasBadge && shopTab != "free");
            if (hasBadge) shopDetailBadge.SetKey(sel.BadgeKey);
        }
        if (shopDetailPrice != null)
            shopDetailPrice.text = ShopPriceText(sel);
        if (shopActionLabel != null)
        {
            string key = sel.Currency == "usd" ? "buy"
                : PlayerProfile.Equipped(sel.Slot) == sel.Id
                    ? "equipped"
                : PlayerProfile.Owns(sel.Id) ? "equip" : "buy";
            shopActionLabel.SetKey(key);
        }
    }

    // Apply locally equipped cosmetics (outfit/jacket/krama/
    // hat/hair/pants/shoes) to the selectable heroes so the
    // lobby hero (and player model) visibly changes. Ownership
    // and equip slots persist in PlayerProfile (PlayerPrefs).
    // Kosal rule: generic outfit/jacket/krama/shoes never wash
    // out his neon signature, but an explicitly equipped hat,
    // hair colour or pants DO apply to him (glowing torso and
    // signature shoes stay) — the player chose those pieces.
    readonly Dictionary<string, (Color jacket, Color scarf, Color shoe,
        Color boot, Color hair, Color pants)> heroOriginalColours =
        new Dictionary<string, (Color, Color, Color, Color, Color,
            Color)>();

    public void ApplyEquippedCosmetics(bool rebuild)
    {
        DefineShopItems();
        if (characterSelect == null) return;
        characterSelect.EnsureInitialized();
        ShopItem FindEquipped(string slot)
        {
            string id = PlayerProfile.Equipped(slot);
            foreach (var item in shopItems)
                if (item.Id == id) return item;
            return null;
        }
        var outfit = FindEquipped("outfit");
        var jacket = FindEquipped("jacket");
        var krama = FindEquipped("krama");
        var shoes = FindEquipped("shoes");
        var hat = FindEquipped("hat");
        var hair = FindEquipped("hair");
        var pants = FindEquipped("pants");
        foreach (var d in characterSelect.characters)
        {
            if (!heroOriginalColours.TryGetValue(d.characterName,
                    out var orig))
            {
                orig = (d.jacketColor, d.scarfColor, d.shoeColor,
                        d.bootColor, d.hairColor, d.pantsColor);
                heroOriginalColours[d.characterName] = orig;
            }
            d.jacketColor = orig.jacket;
            d.scarfColor = orig.scarf;
            d.shoeColor = orig.shoe;
            d.bootColor = orig.boot;
            d.hairColor = orig.hair;
            d.pantsColor = orig.pants;
            d.useCosmeticColors = false;
            d.useCosmeticShoes = false;
            d.useCosmeticHair = false;
            d.useCosmeticHat = false;
            d.cosmeticHat = CosmeticHat.None;
            d.useCosmeticPants = false;
            d.cosmeticShirtStyle = CosmeticShirtStyle.Default;
            d.cosmeticPrimaryCamo = false;
            d.cosmeticPantsCamo = false;
            d.cosmeticShorts = false;
            d.cosmeticCargo = false;
            d.cosmeticShoeGlow = false;
            d.cosmeticOutfitStyle = "";
            d.cosmeticHighPonytail = false;
            // Explicit hat/hair/pants apply to every hero,
            // including Kosal (see rule above).
            if (hat != null)
            {
                d.useCosmeticHat = true;
                d.cosmeticHat = hat.Style == "cap"
                    ? CosmeticHat.CapForward
                    : hat.Style == "cap_back"
                        ? CosmeticHat.CapBackward
                    : hat.Style == "bucket" ? CosmeticHat.Bucket
                    : hat.Style == "headband"
                        ? CosmeticHat.Headband
                    : hat.Style == "krama_wrap"
                        ? CosmeticHat.KramaWrap
                    : CosmeticHat.Boonie;
                d.cosmeticHatColor = hat.Jacket;
                d.cosmeticHatAccent = hat.Scarf;
            }
            if (hair != null)
            {
                d.useCosmeticHair = true;
                d.cosmeticHairColor = hair.Jacket;
                d.cosmeticHairStreak = hair.Scarf;
                d.cosmeticHairScale = hair.HairScale;
                d.hairColor = hair.Jacket;
            }
            if (pants != null)
            {
                d.useCosmeticPants = true;
                d.cosmeticPantsColor = pants.Jacket;
                d.cosmeticPantsAccent = pants.Scarf;
                d.cosmeticPantsCamo = pants.Pattern;
                d.cosmeticShorts = pants.Shorts;
                d.cosmeticCargo = pants.Cargo;
                d.pantsColor = pants.Jacket;
            }
            if (d.neonTechwear) continue; // signature outfit stays
            Color primary = orig.jacket;
            Color accent = orig.scarf;
            bool coloured = false;
            if (jacket != null)
            {
                primary = jacket.Jacket;
                accent = jacket.Scarf;
                coloured = true;
                d.cosmeticShirtStyle = jacket.Style == "hoodie"
                    ? CosmeticShirtStyle.Hoodie
                    : jacket.Style == "tee"
                        ? CosmeticShirtStyle.Tee
                    : jacket.Style == "techwear"
                        ? CosmeticShirtStyle.Techwear
                    : CosmeticShirtStyle.Default;
                d.cosmeticPrimaryCamo = jacket.Pattern;
            }
            if (outfit != null &&
                (outfit.Hero == d.characterName ||
                 string.IsNullOrEmpty(outfit.Hero)))
            {
                primary = outfit.Jacket;
                accent = outfit.Scarf;
                coloured = true;
                d.cosmeticShirtStyle =
                    outfit.Style == "orange_hoodie"
                        ? CosmeticShirtStyle.Hoodie
                        : CosmeticShirtStyle.Default;
                d.cosmeticPrimaryCamo = false;
                d.cosmeticOutfitStyle = outfit.Style ?? "";
                d.cosmeticHighPonytail = outfit.SetPonytail;
                // Full set: pants/shoes/cap unless the player
                // explicitly equipped separate pieces.
                if (pants == null && outfit.Cargo)
                {
                    d.useCosmeticPants = true;
                    d.cosmeticPantsColor = outfit.PantsColor;
                    d.cosmeticPantsAccent = outfit.Scarf;
                    d.cosmeticCargo = true;
                    d.pantsColor = outfit.PantsColor;
                }
                if (hat == null && outfit.SetHat == "cap")
                {
                    d.useCosmeticHat = true;
                    d.cosmeticHat = CosmeticHat.CapForward;
                    d.cosmeticHatColor = outfit.Jacket;
                    d.cosmeticHatAccent = outfit.Scarf;
                }
            }
            if (outfit == null &&
                !string.IsNullOrEmpty(d.defaultOutfitStyle))
            {
                // Lyfa/Roby/Tongfa signature set by default.
                if (jacket == null)
                {
                    primary = orig.jacket;
                    accent = new Color(0.08f, 0.08f, 0.10f);
                    coloured = true;
                    d.cosmeticOutfitStyle = d.defaultOutfitStyle;
                    d.cosmeticShirtStyle =
                        d.defaultOutfitStyle == "orange_hoodie"
                            ? CosmeticShirtStyle.Hoodie
                            : CosmeticShirtStyle.Default;
                    d.cosmeticHighPonytail =
                        d.defaultOutfitStyle == "denim_jacket";
                }
                if (pants == null)
                {
                    d.useCosmeticPants = true;
                    d.cosmeticPantsColor = d.defaultPantsColor;
                    d.cosmeticPantsAccent =
                        new Color(0.08f, 0.08f, 0.10f);
                    d.cosmeticCargo = true;
                    d.pantsColor = d.defaultPantsColor;
                }
                if (hat == null &&
                    d.defaultOutfitStyle == "olive_military")
                {
                    d.useCosmeticHat = true;
                    d.cosmeticHat = CosmeticHat.CapForward;
                    d.cosmeticHatColor = orig.jacket;
                    d.cosmeticHatAccent =
                        new Color(0.08f, 0.08f, 0.10f);
                }
                if (shoes == null)
                {
                    d.useCosmeticShoes = true;
                    d.cosmeticShoeColor = d.defaultShoeColor;
                    d.cosmeticShoeSole =
                        new Color(0.12f, 0.12f, 0.14f);
                    d.cosmeticShoeStripe = orig.jacket;
                    d.shoeColor = d.defaultShoeColor;
                    d.bootColor = d.defaultShoeColor;
                }
            }
            if (krama != null)
            {
                accent = krama.Scarf;
                coloured = true;
            }
            if (coloured)
            {
                d.useCosmeticColors = true;
                d.cosmeticPrimary = primary;
                d.cosmeticAccent = accent;
                d.jacketColor = primary;
                d.scarfColor = accent;
            }
            if (shoes == null && outfit != null &&
                string.IsNullOrEmpty(outfit.Hero) && outfit.Cargo)
            {
                d.useCosmeticShoes = true;
                d.cosmeticShoeColor = outfit.Shoes;
                d.cosmeticShoeSole = outfit.Sole;
                d.cosmeticShoeStripe = outfit.Stripe;
                d.shoeColor = outfit.Shoes;
                d.bootColor = outfit.Shoes;
            }
            if (shoes != null)
            {
                d.useCosmeticShoes = true;
                d.cosmeticShoeColor = shoes.Shoes;
                d.cosmeticShoeSole = shoes.Sole;
                d.cosmeticShoeStripe = shoes.Stripe;
                d.cosmeticShoeGlow = shoes.Glow;
                d.shoeColor = shoes.Shoes;
                d.bootColor = shoes.Shoes;
            }
        }
        if (rebuild)
        {
            if (MenuVisible && lobbyStage != null) BuildLobbyHero();
            bootstrap?.RebuildPlayerModel();
            RefreshProfile();
        }
    }

    // ---------- Invite rewards screen ----------

    // Neang 2026-12-16: Invite button under Profile. Invite
    // friends = share the game download link; download bonus
    // +500 coins once; Watch Ads +50 coins (20/day) and
    // +10 gems (10/day). No ad SDK in N Zone yet, so the ad
    // is a clearly-labelled simulated countdown; counters
    // and limits are real and persist per day.

    // Coin/gem panel (Neang 2026-12-16): tapping the coin or
    // gem counter shows ONLY the two balances, with Buy Coins,
    // Buy Gems and Free Coin Watch Ads below.
    void BuildCurrencyPanel()
    {
        // Two-card form (Neang 2026-12-16, screenshot form):
        // brown coin card + blue gem card side by side, each
        // with play-button ad image, reward text, daily limit
        // count and big buttons below (Watch Ads + Buy).
        var panel = MakeLobbyPanel("currency", "balance");
        var coins = MakeBalancePill(panel, "CurrencyCoinsPill",
            false, new Vector2(0.5f, 0.5f),
            new Vector2(-282f, 182f));
        currencyCoinsText = coins.value;
        var gems = MakeBalancePill(panel, "CurrencyGemsPill",
            true, new Vector2(0.5f, 0.5f),
            new Vector2(282f, 182f));
        currencyGemsText = gems.value;
        MakeCurrencyCard(panel, true, -282f,
            out currencyAdCoinsLimitText);
        MakeCurrencyCard(panel, false, 282f,
            out currencyAdGemsLimitText);
        BuildCurrencyPackPanel(panel);
    }

    // Buy Coins / Buy Gems INSIDE the currency panel (Neang: do
    // not jump to the Shop panel). Pack list overlays the two
    // cards; tapping a pack shows the honest coming-soon notice
    // (no IAP/store account yet — never fake a purchase).
    void BuildCurrencyPackPanel(GameObject panel)
    {
        currencyPackPanel = MakePanel(panel, "CurrencyPackPanel",
            new Color(0.03f, 0.04f, 0.16f, 0.98f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -40f),
            new Vector2(1040f, 500f));
        currencyPackTitle = MakeLocalizedLabel(currencyPackPanel,
            "CurrencyPackTitle", "buy_coins", 30, AccentGold,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 205f),
            new Vector2(700f, 52f), 42f);
        for (int i = 0; i < 4; i++)
        {
            int index = i;
            float x = -390f + i * 260f;
            var btn = MakeLocalizedButton(currencyPackPanel,
                "CurrencyPackButton" + i, "pack_coins_100", 24,
                ButtonDark, new Vector2(0.5f, 0.5f),
                new Vector2(x, 60f), new Vector2(240f, 170f),
                () => CurrencyBuyPack(index), 36f);
            StyleRounded(btn, ShopTop, ShopBottom, GoldTrim);
            var label = labels[labels.Count - 1];
            label.Text.transform.parent.GetComponent<RectTransform>()
                .anchoredPosition = new Vector2(0f, 42f);
            MakeRealIcon(btn.gameObject, "coins",
                new Vector2(0f, -38f), 72f);
            var price = MakeText(btn.gameObject, "CurrencyPackPrice",
                "$0.99", 26, AccentGold, new Vector2(0.5f, 0.5f),
                new Vector2(0f, -68f), new Vector2(220f, 40f));
            currencyPackButtons.Add((btn, label, price));
        }
        currencyNotice = MakeLocalizedLabel(currencyPackPanel,
            "CurrencyNotice", "shop_notice", 21,
            new Color(1f, 0.88f, 0.70f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -78f), new Vector2(980f, 44f), 32f);
        currencyNotice.Text.gameObject.SetActive(false);
        currencyNotice.Image.gameObject.SetActive(false);
        var backBtn = MakeLocalizedButton(currencyPackPanel,
            "CurrencyPackBackButton", "back", 24, ButtonDark,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -185f),
            new Vector2(300f, 62f),
            () => currencyPackPanel.SetActive(false), 36f);
        StyleRounded(backBtn, SlateTop, SlateBottom, SoftTrim);
        currencyPackPanel.SetActive(false);
    }

    public void OpenCurrencyPacks(string kind)
    {
        currencyPackKind = kind;
        currencyNoticeVisible = false;
        if (currencyPackTitle != null)
            currencyPackTitle.SetKey(
                kind == "gems" ? "buy_gems" : "buy_coins");
        string[] keys = kind == "gems"
            ? new[] { "pack_gems_10", "pack_gems_60",
                      "pack_gems_140", "pack_gems_360" }
            : new[] { "pack_coins_100", "pack_coins_550",
                      "pack_coins_1200", "pack_coins_3000" };
        string[] prices = { "$0.99", "$4.99", "$9.99", "$19.99" };
        for (int i = 0; i < currencyPackButtons.Count; i++)
        {
            currencyPackButtons[i].label.SetKey(keys[i]);
            currencyPackButtons[i].price.text = prices[i];
        }
        ApplyCurrencyNoticeVisibility();
        if (currencyPackPanel != null)
        {
            currencyPackPanel.SetActive(true);
            currencyPackPanel.transform.SetAsLastSibling();
        }
    }

    public bool CurrencyPackPanelOpen =>
        currencyPackPanel != null && currencyPackPanel.activeSelf;
    public string CurrencyPackKind => currencyPackKind;

    public void CurrencyBuyPack(int index)
    {
        // Real-money packs: UI only until store accounts + IAP
        // SDK exist. Honest notice inside this panel.
        ShowCurrencyNotice("shop_notice");
    }

    void ShowCurrencyNotice(string key)
    {
        if (currencyNotice == null) return;
        currencyNoticeVisible = true;
        currencyNotice.SetKey(key);
        ApplyCurrencyNoticeVisibility();
    }

    void ApplyCurrencyNoticeVisibility()
    {
        if (currencyNotice == null) return;
        bool sprite = Localization.Current != Language.English &&
                      currencyNotice.Image.sprite != null;
        currencyNotice.Text.gameObject.SetActive(
            currencyNoticeVisible && !sprite);
        currencyNotice.Image.gameObject.SetActive(
            currencyNoticeVisible && sprite);
    }

    void MakeCurrencyCard(GameObject parent, bool coins, float x,
        out Text limitText)
    {
        MakeRowCard(parent,
            coins ? "CurrencyCoinsCard" : "CurrencyGemsCard",
            new Vector2(x, -82f), new Vector2(512f, 420f),
            coins ? new Color(0.42f, 0.26f, 0.06f, 0.98f)
                  : new Color(0.08f, 0.28f, 0.48f, 0.98f),
            coins ? new Color(0.20f, 0.11f, 0.03f, 0.98f)
                  : new Color(0.04f, 0.13f, 0.26f, 0.98f));
        MakeRealIcon(parent, "ad", new Vector2(x, 38f), 180f);
        MakeRealIcon(parent, coins ? "coins" : "gems",
            new Vector2(x + 150f, 104f), 92f);
        MakeLocalizedLabel(parent,
            coins ? "CurrencyCoinsReward" : "CurrencyGemsReward",
            coins ? "watch_ad_coins" : "watch_ad_gems10", 27,
            Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(x, -82f), new Vector2(492f, 52f), 38f);
        MakeLocalizedLabel(parent,
            coins ? "CurrencyCoinsDaily" : "CurrencyGemsDaily",
            "daily_limit", 20, AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(x - 80f, -128f), new Vector2(240f, 38f), 28f);
        limitText = MakeText(parent,
            coins ? "CurrencyCoinsLimit" : "CurrencyGemsLimit",
            "0 / 20", 24, Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(x + 120f, -128f), new Vector2(150f, 40f));
        var freeBtn = MakeLocalizedButton(parent,
            coins ? "CurrencyFreeCoinsButton"
                  : "CurrencyFreeGemsButton",
            coins ? "watch_ad_coins" : "watch_ad_gems10", 24,
            PlayBottom, new Vector2(0.5f, 0.5f),
            new Vector2(x, -188f), new Vector2(420f, 60f),
            () => WatchAdReward(coins ? "coins" : "gems"), 36f);
        if (coins) currencyFreeCoinsButton = freeBtn;
        else currencyFreeGemsButton = freeBtn;
        StyleRounded(freeBtn,
            new Color(0.20f, 0.45f, 0.95f, 1f),
            new Color(0.08f, 0.22f, 0.72f, 1f), GoldTrim);
        var buyBtn = MakeLocalizedButton(parent,
            coins ? "CurrencyBuyCoinsButton"
                  : "CurrencyBuyGemsButton",
            coins ? "buy_coins" : "buy_gems", 24, ButtonDark,
            new Vector2(0.5f, 0.5f), new Vector2(x, -256f),
            new Vector2(420f, 56f),
            () => OpenCurrencyPacks(coins ? "coins" : "gems"), 36f);
        if (coins)
            StyleRounded(buyBtn,
                new Color(0.85f, 0.55f, 0.14f, 1f),
                new Color(0.55f, 0.30f, 0.06f, 1f), GoldTrim);
        else
            StyleRounded(buyBtn,
                new Color(0.16f, 0.42f, 0.78f, 1f),
                new Color(0.06f, 0.18f, 0.48f, 1f), GoldTrim);
        MakeRealIcon(buyBtn.gameObject, coins ? "coins" : "gems",
            new Vector2(-178f, 0f), 46f);
    }

    void RefreshCurrencyPanel()
    {
        if (currencyCoinsText != null)
            currencyCoinsText.text =
                PlayerProfile.Coins.ToString();
        if (currencyGemsText != null)
            currencyGemsText.text =
                PlayerProfile.Gems.ToString();
        if (currencyAdCoinsLimitText != null)
            currencyAdCoinsLimitText.text =
                PlayerProfile.AdCoinsToday + " / " +
                PlayerProfile.AdCoinsDailyLimit;
        if (currencyAdGemsLimitText != null)
            currencyAdGemsLimitText.text =
                PlayerProfile.AdGemsToday + " / " +
                PlayerProfile.AdGemsDailyLimit;
        if (currencyFreeCoinsButton != null)
            currencyFreeCoinsButton.interactable = !simAdRunning &&
                PlayerProfile.AdCoinsToday <
                    PlayerProfile.AdCoinsDailyLimit;
        if (currencyFreeGemsButton != null)
            currencyFreeGemsButton.interactable = !simAdRunning &&
                PlayerProfile.AdGemsToday <
                    PlayerProfile.AdGemsDailyLimit;
        ApplyCurrencyNoticeVisibility();
        RefreshProfile();
    }

    void BuildInviteRewardsPanel()
    {
        // Two-big-card form (Neang 2026-12-16): brown coin
        // card + blue gem card, play-button ad image, reward,
        // daily limit count, big blue button. Share/claim row
        // stays compact on top.
        var panel = MakeLobbyPanel("invite_rewards", "invite");
        MakeLocalizedLabel(panel, "InviteDownloadLabel",
            "invite_download", 26, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 196f),
            new Vector2(900f, 44f), 36f);
        var shareBtn = MakeLocalizedButton(panel,
            "ShareDownloadButton", "share_link", 23, InviteBottom,
            new Vector2(0.5f, 0.5f), new Vector2(-282f, 140f),
            new Vector2(512f, 56f), InviteShareDownload, 33f);
        StyleRounded(shareBtn, InviteTop, InviteBottom, GoldTrim);
        inviteClaimButton = MakeLocalizedButton(panel,
            "ClaimDownloadBonusButton", "download_bonus", 23,
            ButtonDark, new Vector2(0.5f, 0.5f),
            new Vector2(282f, 140f), new Vector2(512f, 56f),
            InviteClaimDownloadBonus, 33f);
        StyleRounded(inviteClaimButton,
            new Color(0.85f, 0.55f, 0.14f, 1f),
            new Color(0.55f, 0.30f, 0.06f, 1f), GoldTrim);
        inviteClaimLabel = MakeLocalizedLabel(panel,
            "ClaimDownloadBonusState", "claim", 20, AccentGold,
            new Vector2(0.5f, 0.5f), new Vector2(282f, 102f),
            new Vector2(300f, 34f), 28f);
        MakeInviteAdCard(panel, true, -282f);
        MakeInviteAdCard(panel, false, 282f);
        inviteRewardsNotice = MakeLocalizedLabel(panel,
            "InviteRewardsNotice", "limit_reached", 21,
            AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(-282f, 102f), new Vector2(500f, 34f), 30f);
        inviteRewardsNotice.Text.gameObject.SetActive(false);
        inviteRewardsNotice.Image.gameObject.SetActive(false);
        // Simulated ad overlay (test ad until a real SDK).
        // Overlay lives on the menu canvas (not inside one panel)
        // so Watch Ads works from currency / invite / shop alike.
        simAdOverlay = MakePanel(menuCanvas, "SimAdOverlay",
            new Color(0.01f, 0.02f, 0.08f, 0.96f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(1280f, 720f));
        MakeLocalizedLabel(simAdOverlay, "SimAdLabel", "ad_test",
            28, Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(0f, 70f), new Vector2(900f, 50f), 38f);
        simAdCountdownText = MakeText(simAdOverlay,
            "SimAdCountdown", "3", 90, AccentGold,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -40f),
            new Vector2(300f, 120f));
        simAdOverlay.SetActive(false);
    }

    void MakeInviteAdCard(GameObject parent, bool coins, float x)
    {
        MakeRowCard(parent,
            coins ? "InviteCoinsCard" : "InviteGemsCard",
            new Vector2(x, -108f), new Vector2(512f, 368f),
            coins ? new Color(0.42f, 0.26f, 0.06f, 0.98f)
                  : new Color(0.08f, 0.28f, 0.48f, 0.98f),
            coins ? new Color(0.20f, 0.11f, 0.03f, 0.98f)
                  : new Color(0.04f, 0.13f, 0.26f, 0.98f));
        MakeRealIcon(parent, "ad", new Vector2(x, 8f), 160f);
        MakeRealIcon(parent, coins ? "coins" : "gems",
            new Vector2(x + 140f, 66f), 84f);
        MakeLocalizedLabel(parent,
            coins ? "InviteCoinsReward" : "InviteGemsReward",
            coins ? "watch_ad_coins" : "watch_ad_gems10", 27,
            Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(x, -104f), new Vector2(492f, 52f), 38f);
        MakeLocalizedLabel(parent,
            coins ? "InviteCoinsDaily" : "InviteGemsDaily",
            "daily_limit", 20, AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(x - 80f, -150f), new Vector2(240f, 38f), 28f);
        var count = MakeText(parent,
            coins ? "InviteAdCoinsCount" : "InviteAdGemsCount",
            coins ? "0 / 20" : "0 / 10", 24, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(x + 120f, -150f),
            new Vector2(150f, 40f));
        var btn = MakeLocalizedButton(parent,
            coins ? "InviteWatchAdCoinsButton"
                  : "InviteWatchAdGemsButton",
            coins ? "watch_ad_coins" : "watch_ad_gems10", 24,
            PlayBottom, new Vector2(0.5f, 0.5f),
            new Vector2(x, -228f), new Vector2(420f, 64f),
            () => InviteWatchAd(coins ? "coins" : "gems"), 36f);
        StyleRounded(btn,
            new Color(0.20f, 0.45f, 0.95f, 1f),
            new Color(0.08f, 0.22f, 0.72f, 1f), GoldTrim);
        if (coins)
        {
            inviteAdCoinsButton = btn;
            inviteAdCoinsCountText = count;
        }
        else
        {
            inviteAdGemsButton = btn;
            inviteAdGemsCountText = count;
        }
    }

    void RefreshInviteRewardsPanel()
    {
        if (inviteAdCoinsCountText != null)
            inviteAdCoinsCountText.text =
                PlayerProfile.AdCoinsToday + " / " +
                PlayerProfile.AdCoinsDailyLimit;
        if (inviteAdGemsCountText != null)
            inviteAdGemsCountText.text =
                PlayerProfile.AdGemsToday + " / " +
                PlayerProfile.AdGemsDailyLimit;
        if (inviteAdCoinsButton != null)
            inviteAdCoinsButton.interactable = !simAdRunning &&
                PlayerProfile.AdCoinsToday <
                    PlayerProfile.AdCoinsDailyLimit;
        if (inviteAdGemsButton != null)
            inviteAdGemsButton.interactable = !simAdRunning &&
                PlayerProfile.AdGemsToday <
                    PlayerProfile.AdGemsDailyLimit;
        if (inviteClaimButton != null)
            inviteClaimButton.interactable =
                !PlayerProfile.DownloadBonusClaimed;
        if (inviteClaimLabel != null)
            inviteClaimLabel.SetKey(
                PlayerProfile.DownloadBonusClaimed
                    ? "claimed" : "claim");
        RefreshProfile();
    }

    void ShowInviteRewardsNotice(string key)
    {
        if (inviteRewardsNotice == null) return;
        inviteRewardsNotice.SetKey(key);
        bool sprite = Localization.Current != Language.English &&
                      inviteRewardsNotice.Image.sprite != null;
        inviteRewardsNotice.Text.gameObject.SetActive(!sprite);
        inviteRewardsNotice.Image.gameObject.SetActive(sprite);
    }

    public void InviteClaimDownloadBonus()
    {
        if (PlayerProfile.ClaimDownloadBonus())
            ShowInviteRewardsNotice("claimed");
        RefreshInviteRewardsPanel();
    }

    // Invite friends: Android share sheet with the game
    // download link (copy to clipboard elsewhere).
    public void InviteShareDownload()
    {
        string text = "N ZONE - download and play with me: " +
            GameDownloadUrl;
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var unityPlayer = new AndroidJavaClass(
                "com.unity3d.player.UnityPlayer"))
            using (var activity = unityPlayer
                .GetStatic<AndroidJavaObject>("currentActivity"))
            using (var intent = new AndroidJavaObject(
                "android.content.Intent"))
            {
                intent.Call<AndroidJavaObject>("setAction",
                    "android.intent.action.SEND");
                intent.Call<AndroidJavaObject>("setType",
                    "text/plain");
                intent.Call<AndroidJavaObject>("putExtra",
                    "android.intent.extra.TEXT", text);
                using (var chooser = new AndroidJavaClass(
                    "android.content.Intent").CallStatic<
                    AndroidJavaObject>("createChooser", intent,
                    "N ZONE"))
                    activity.Call("startActivity", chooser);
            }
            return;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[N Zone] share failed: " +
                e.Message);
        }
#endif
        GUIUtility.systemCopyBuffer = text;
        ShowInviteRewardsNotice("copied");
    }

    public void InviteWatchAd(string kind) => WatchAdReward(kind);

    // One rewarded flow for currency / invite / shop panels.
    // Real Unity Ads rewarded when a Game ID is set and an ad is
    // loaded; otherwise the clearly-labelled simulated test ad
    // (current state: N Zone has no Game ID yet — see AdManager).
    // Reward only on completion; daily limits always enforced.
    public void WatchAdReward(string kind)
    {
        if (simAdRunning) return;
        int today = kind == "gems" ? PlayerProfile.AdGemsToday
                                   : PlayerProfile.AdCoinsToday;
        int limit = kind == "gems"
            ? PlayerProfile.AdGemsDailyLimit
            : PlayerProfile.AdCoinsDailyLimit;
        if (today >= limit)
        {
            ShowInviteRewardsNotice("limit_reached");
            ShowCurrencyNotice("limit_reached");
            ShowShopNotice("limit_reached");
            RefreshAdPanels();
            return;
        }
        if (AdManager.Ensure().ShowRewarded(ok =>
            {
                if (ok) GrantAdReward(kind);
                RefreshAdPanels();
            }))
            return;
        StartCoroutine(SimulatedAd(kind));
    }

    void GrantAdReward(string kind)
    {
        if (PlayerProfile.RecordAdWatch(kind))
        {
            if (kind == "gems") PlayerProfile.AddGems(10);
            else PlayerProfile.AddCoins(50);
        }
        RefreshAdPanels();
    }

    void RefreshAdPanels()
    {
        RefreshInviteRewardsPanel();
        RefreshCurrencyPanel();
        RefreshShop();
    }

    IEnumerator SimulatedAd(string kind)
    {
        simAdRunning = true;
        RefreshAdPanels();
        if (simAdOverlay != null)
        {
            simAdOverlay.SetActive(true);
            simAdOverlay.transform.SetAsLastSibling();
        }
        for (int i = 3; i >= 1; i--)
        {
            if (simAdCountdownText != null)
                simAdCountdownText.text = i.ToString();
            yield return new WaitForSecondsRealtime(1f);
        }
        if (simAdOverlay != null) simAdOverlay.SetActive(false);
        simAdRunning = false;
        GrantAdReward(kind);
    }

    // ---------- Invite Friends screen ----------

    // Merged panel (Neang 2026-12-16): Mail / Invite Friends /
    // Friends were three lobby buttons opening the same
    // panel — now ONE SocialButton bottom-left, tabs inside.
    void BuildInvitePanel()
    {
        var panel = MakeLobbyPanel("invite", "mail_friends");
        string[] tabs = { "mail", "invite", "friends" };
        string[] tabKeys = { "mail", "invite_friends",
            "friends" };
        string[] tabIcons = { "mail", "invite", "friends" };
        for (int i = 0; i < tabs.Length; i++)
        {
            string tab = tabs[i];
            var tbtn = MakeLocalizedButton(panel,
                "SocialTab_" + tab, tabKeys[i], 21, ButtonDark,
                new Vector2(0.5f, 0.5f),
                new Vector2(-340f + i * 340f, 192f),
                new Vector2(320f, 52f),
                () => SelectSocialTab(tab), 32f);
            var tLabel = labels[labels.Count - 1];
            var tLabelRt = tLabel.Text.transform.parent
                .GetComponent<RectTransform>();
            if (tLabelRt != null)
                tLabelRt.anchoredPosition += new Vector2(18f, 0f);
            MakeRealIcon(tbtn.gameObject, tabIcons[i],
                new Vector2(-132f, 0f), 44f);
            socialTabButtons[tab] = tbtn;
            var page = new GameObject("SocialPage_" + tab);
            page.transform.SetParent(panel.transform, false);
            Rect(page, new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(1120f, 620f));
            socialPages[tab] = page;
        }
        var invitePage = socialPages["invite"];
        var friendsPage = socialPages["friends"];
        var mailPage = socialPages["mail"];

        // --- Friends tab: friend list (sample entries, clearly
        // a preview until online multiplayer exists). ---
        MakeRowCard(friendsPage, "FriendsCard",
            new Vector2(0f, -65f), new Vector2(760f, 440f),
            new Color(0.42f, 0.18f, 0.12f, 0.98f),
            new Color(0.20f, 0.08f, 0.06f, 0.98f));
        MakeLocalizedLabel(friendsPage, "FriendsTitle", "friends",
            27, Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(-230f, 125f), new Vector2(260f, 46f), 37f);
        MakeLocalizedLabel(friendsPage, "FriendsSample",
            "sample_friends", 17, AccentGold,
            new Vector2(0.5f, 0.5f), new Vector2(180f, 125f),
            new Vector2(300f, 34f), 24f);
        string[] names = { "Maly", "Piseth", "Chantrea", "Sovann",
            "Kunthea" };
        int[] levels = { 12, 9, 7, 15, 5 };
        bool[] online = { true, true, false, true, false };
        Color[] cols = { new Color(0.48f, 0.30f, 0.72f),
            new Color(0.16f, 0.42f, 0.62f),
            new Color(0.78f, 0.36f, 0.42f),
            new Color(0.22f, 0.58f, 0.38f),
            new Color(0.85f, 0.55f, 0.18f) };
        for (int i = 0; i < names.Length; i++)
        {
            float y = 70f - i * 78f;
            string friendName = names[i];
            MakeRowCard(friendsPage, "FriendRow_" + friendName,
                new Vector2(0f, y), new Vector2(700f, 68f),
                new Color(0.30f, 0.13f, 0.10f, 0.96f),
                new Color(0.15f, 0.06f, 0.05f, 0.96f));
            var av = MakeCircle(friendsPage,
                "FriendAvatar_" + friendName, cols[i],
                new Vector2(0.5f, 0.5f), new Vector2(-300f, y),
                new Vector2(52f, 52f));
            av.GetComponent<Image>().raycastTarget = false;
            MakeText(friendsPage, "FriendInitial_" + friendName,
                friendName.Substring(0, 1), 26, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(-300f, y),
                new Vector2(52f, 52f));
            var dot = MakeCircle(friendsPage,
                "FriendDot_" + friendName,
                online[i] ? new Color(0.25f, 0.90f, 0.45f)
                          : AccentGold,
                new Vector2(0.5f, 0.5f),
                new Vector2(-277f, y - 20f), new Vector2(16f, 16f));
            dot.GetComponent<Image>().raycastTarget = false;
            MakeText(friendsPage, "FriendName_" + friendName,
                friendName, 25, Color.white,
                new Vector2(0.5f, 0.5f),
                new Vector2(-160f, y + 13f), new Vector2(220f, 36f),
                TextAnchor.MiddleLeft);
            MakeText(friendsPage, "FriendLevel_" + friendName,
                "Lv. " + levels[i], 18, AccentGold,
                new Vector2(0.5f, 0.5f),
                new Vector2(-215f, y - 18f), new Vector2(110f, 30f),
                TextAnchor.MiddleLeft);
            MakeLocalizedLabel(friendsPage,
                "FriendStatus_" + friendName,
                online[i] ? "online" : "in_lobby", 17,
                new Color(0.85f, 0.95f, 0.90f),
                new Vector2(0.5f, 0.5f),
                new Vector2(-90f, y - 18f), new Vector2(170f, 30f),
                23f);
            var inviteBtn = MakeLocalizedButton(friendsPage,
                "InviteFriend_" + friendName, "invite_friends", 19,
                InviteBottom, new Vector2(0.5f, 0.5f),
                new Vector2(245f, y), new Vector2(170f, 50f),
                () => InviteFriend(friendName), 28f);
            StyleRounded(inviteBtn, InviteTop, InviteBottom,
                GoldTrim);
        }

        // --- Invite tab: room code / copy / join / create (UI
        // ready for networking; honest coming-soon today). ---
        MakeRowCard(invitePage, "RoomCard", new Vector2(0f, -65f),
            new Vector2(760f, 440f),
            new Color(0.36f, 0.15f, 0.20f, 0.98f),
            new Color(0.17f, 0.07f, 0.10f, 0.98f));
        MakeRealIcon(invitePage, "invite", new Vector2(0f, 92f),
            104f);
        MakeLocalizedLabel(invitePage, "RoomCodeLabel",
            "room_code", 23, AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(0f, 20f), new Vector2(300f, 40f), 32f);
        inviteRoomCodeText = MakeText(invitePage, "RoomCodeValue",
            PlayerProfile.RoomCode, 44, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(-70f, -32f),
            new Vector2(300f, 60f));
        var copyBtn = MakeLocalizedButton(invitePage,
            "CopyCodeButton", "copy", 22, ButtonDark,
            new Vector2(0.5f, 0.5f), new Vector2(190f, -32f),
            new Vector2(140f, 54f), InviteCopyCode, 32f);
        StyleRounded(copyBtn, TealTop, TealBottom, GoldTrim);
        inviteJoinInput = MakeInputField(invitePage,
            "JoinCodeInput", "", "NZ-XXXXX",
            new Vector2(0.5f, 0.5f), new Vector2(-70f, -105f),
            new Vector2(320f, 56f), 26);
        var joinBtn = MakeLocalizedButton(invitePage,
            "JoinRoomButton", "join", 24, ButtonDark,
            new Vector2(0.5f, 0.5f), new Vector2(190f, -105f),
            new Vector2(140f, 56f), InviteJoin, 34f);
        StyleRounded(joinBtn, TealTop, TealBottom, GoldTrim);
        var createBtn = MakeLocalizedButton(invitePage,
            "CreateRoomButton", "create_room", 26, InviteBottom,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -178f),
            new Vector2(460f, 64f), InviteCreateRoom, 38f);
        StyleRounded(createBtn, InviteTop, InviteBottom, GoldTrim);
        MakeLocalizedLabel(invitePage, "InviteBody", "invite_body",
            20, new Color(0.95f, 0.90f, 0.85f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -232f),
            new Vector2(560f, 38f), 28f);
        inviteNoticeLabel = MakeLocalizedLabel(invitePage,
            "InviteNotice", "invite_notice", 20, AccentGold,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -268f),
            new Vector2(560f, 40f), 28f);
        inviteNoticeLabel.Text.gameObject.SetActive(false);
        inviteNoticeLabel.Image.gameObject.SetActive(false);

        // --- Mail tab: inbox (honest empty state until
        // online mail exists). ---
        MakeRowCard(mailPage, "MailCard", new Vector2(0f, -65f),
            new Vector2(760f, 440f),
            new Color(0.16f, 0.30f, 0.52f, 0.98f),
            new Color(0.07f, 0.14f, 0.30f, 0.98f));
        MakeRealIcon(mailPage, "mail", new Vector2(0f, 70f), 130f);
        MakeLocalizedLabel(mailPage, "MailTitle", "mail", 30,
            Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -25f), new Vector2(420f, 52f), 40f);
        MakeLocalizedLabel(mailPage, "MailEmpty", "no_mail", 24,
            AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -95f), new Vector2(560f, 46f), 34f);
        MakeLocalizedLabel(mailPage, "MailSoon", "coming_soon",
            20, new Color(0.85f, 0.92f, 1f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -155f),
            new Vector2(460f, 40f), 28f);
        SelectSocialTab("mail");
    }

    public void SelectSocialTab(string tab)
    {
        socialTab = tab;
        foreach (var pair in socialPages)
            if (pair.Value != null)
                pair.Value.SetActive(pair.Key == tab);
        foreach (var pair in socialTabButtons)
        {
            if (pair.Key == tab)
                StyleRounded(pair.Value, PlayTop, PlayBottom,
                    GoldTrim);
            else
                StyleRounded(pair.Value, SlateTop, SlateBottom,
                    SoftTrim);
        }
        RefreshProfile();
    }

    public string InviteNoticeKey => inviteNoticeLabel?.Key ?? "";

    void ShowInviteNotice(string key)
    {
        if (inviteNoticeLabel == null) return;
        inviteNoticeVisible = true;
        inviteNoticeLabel.SetKey(key);
        inviteNoticeLabel.Refresh();
    }

    public void InviteFriend(string friendName) =>
        ShowInviteNotice("invite_notice");

    public void InviteCreateRoom() => ShowInviteNotice("invite_notice");

    public void InviteJoin() => ShowInviteNotice("invite_notice");

    public void InviteCopyCode()
    {
        GUIUtility.systemCopyBuffer = PlayerProfile.RoomCode;
        ShowInviteNotice("copied");
    }

    void RefreshInvitePanel()
    {
        if (inviteRoomCodeText != null)
            inviteRoomCodeText.text = PlayerProfile.RoomCode;
    }


    // ---------- HUD layout editor (ប៊ូតុងបញ្ជា) ----------
    // Lyly: Setting -> Control Buttons opens a panel showing the
    // in-game HUD; drag buttons to move, slider to resize, Save /
    // Reset / Back. Layout persists per button (centre + scale in
    // 1280x720 canvas units) and applies to the real match HUD;
    // touch targets are the actual button rects, and the joystick
    // capture zone follows its custom home/scale (MobileControls).
    sealed class HudControlDef
    {
        public string Id, ObjectName, LabelKey, Icon;
        public Color Colour;
        public Vector2 DefaultCentre;
        public float DefaultSize;
    }
    static readonly HudControlDef[] HudControlDefs =
    {
        new HudControlDef { Id = "minimap", ObjectName = "Minimap",
            LabelKey = "minimap", Icon = "preset",
            Colour = new Color(0.16f, 0.42f, 0.30f, 0.95f),
            DefaultCentre = new Vector2(111f, 521f), DefaultSize = 190f },
        // Neang 2026-12-27: Setting "មួយកន្លែង លើ ស្តាំ ឃ្លាតពី
        // អេក្រង់20%" — one fixed place, top row, centre inset
        // 20% of screen width from the right edge. NOT in the
        // draggable editor any more; a saved drag position had
        // pushed it off the top of his 20:9 phone screen.
        new HudControlDef { Id = "joystick",
            ObjectName = "JoystickBase", LabelKey = "joystick",
            Icon = "preset", Colour = new Color(0.10f, 0.30f, 0.36f, 0.95f),
            DefaultCentre = new Vector2(146f, 146f), DefaultSize = 184f },
        new HudControlDef { Id = "prone", ObjectName = "ProneButton",
            LabelKey = "prone", Icon = "prone",
            Colour = new Color(0.38f, 0.30f, 0.72f, 0.95f),
            DefaultCentre = new Vector2(315f, 225f), DefaultSize = 112f },
        new HudControlDef { Id = "crouch", ObjectName = "CrouchButton",
            LabelKey = "crouch", Icon = "crouch",
            Colour = new Color(0.08f, 0.48f, 0.50f, 0.95f),
            DefaultCentre = new Vector2(315f, 95f), DefaultSize = 112f },
        new HudControlDef { Id = "autorun",
            ObjectName = "AutoRunButton", LabelKey = "auto_run",
            Icon = "autorun",
            Colour = new Color(0.10f, 0.55f, 0.32f, 0.95f),
            DefaultCentre = new Vector2(430f, 150f), DefaultSize = 88f },
        new HudControlDef { Id = "snap", ObjectName = "SnapButton",
            LabelKey = "snap", Icon = "snap",
            Colour = new Color(0.92f, 0.58f, 0.10f, 0.95f),
            DefaultCentre = new Vector2(1022f, 342f), DefaultSize = 88f },
        new HudControlDef { Id = "reload", ObjectName = "ReloadButton",
            LabelKey = "reload", Icon = "reload", Colour = ButtonDark,
            DefaultCentre = new Vector2(1008f, 218f), DefaultSize = 82f },
        new HudControlDef { Id = "wall", ObjectName = "WallButton",
            LabelKey = "wall", Icon = "wall", Colour = ButtonDark,
            DefaultCentre = new Vector2(988f, 102f), DefaultSize = 82f },
        new HudControlDef { Id = "fire", ObjectName = "FireButton",
            LabelKey = "fire", Icon = "fire", Colour = ButtonRed,
            DefaultCentre = new Vector2(1156f, 136f), DefaultSize = 164f },
    };
    readonly Dictionary<string, RectTransform> hudControlRects =
        new Dictionary<string, RectTransform>();
    readonly Dictionary<string, Vector2> hudControlAnchors =
        new Dictionary<string, Vector2>();
    readonly Dictionary<string, (Vector2 centre, float scale)>
        hudLayoutDraft =
            new Dictionary<string, (Vector2, float)>();
    readonly Dictionary<string, GameObject> hudEditorPreviews =
        new Dictionary<string, GameObject>();
    string hudEditorSelected = "fire";
    Slider hudEditorSizeSlider;
    Text hudEditorSizeValue;
    LocalizedLabel hudEditorSelectedLabel;
    float hudFireUserScale = 1f;
    const float HudPreviewScale = 0.594f; // 760/1280
    static readonly Vector2 HudPreviewCentre = new Vector2(-150f, -35f);

    static (Vector2 centre, float scale) SavedHudLayout(
        HudControlDef def)
    {
        float x = PlayerPrefs.GetFloat("nz_hud_" + def.Id + "_x",
            def.DefaultCentre.x);
        float y = PlayerPrefs.GetFloat("nz_hud_" + def.Id + "_y",
            def.DefaultCentre.y);
        float s = PlayerPrefs.GetFloat("nz_hud_" + def.Id + "_s", 1f);
        return (new Vector2(
            Mathf.Clamp(x, 30f, 1250f), Mathf.Clamp(y, 30f, 690f)),
            Mathf.Clamp(s, 0.6f, 1.6f));
    }

    void RegisterHudControls()
    {
        hudControlRects.Clear();
        hudControlAnchors.Clear();
        if (hudCanvas == null) return;
        foreach (var def in HudControlDefs)
        {
            var t = hudCanvas.transform.Find(def.ObjectName);
            var rt = t != null ? t.GetComponent<RectTransform>() : null;
            if (rt == null) continue;
            hudControlRects[def.Id] = rt;
            hudControlAnchors[def.Id] = rt.anchorMin;
        }
    }

    public void ApplyHudLayout()
    {
        if (hudControlRects.Count == 0) RegisterHudControls();
        foreach (var def in HudControlDefs)
        {
            if (!hudControlRects.TryGetValue(def.Id, out var rt) ||
                rt == null) continue;
            var (centre, scale) = SavedHudLayout(def);
            Vector2 anchor = hudControlAnchors.TryGetValue(def.Id,
                out var a) ? a : Vector2.zero;
            rt.anchoredPosition = centre -
                new Vector2(anchor.x * 1280f, anchor.y * 720f);
            rt.localScale = new Vector3(scale, scale, 1f);
            if (def.Id == "fire") hudFireUserScale = scale;
            if (def.Id == "joystick")
            {
                var mobile = FindObjectOfType<MobileControls>();
                mobile?.ApplyLayoutHome(rt.anchoredPosition, scale);
            }
        }
    }

    public (Vector2 centre, float scale) HudLayoutOf(string id)
    {
        foreach (var def in HudControlDefs)
            if (def.Id == id) return SavedHudLayout(def);
        return (Vector2.zero, 1f);
    }

    void BuildControlsPanel()
    {
        var panel = MakeLobbyPanel("controls", "control_buttons");
        // Dimmed game-like preview stage (sky, hills, ground,
        // houses, crosshair) so the layout reads in context.
        var stage = MakePanel(panel, "HudEditorStage",
            new Color(0.45f, 0.72f, 0.92f, 1f),
            new Vector2(0.5f, 0.5f), HudPreviewCentre,
            new Vector2(760f, 427f));
        stage.GetComponent<Image>().raycastTarget = false;
        StyleRounded(stage.GetComponent<Image>(),
            new Color(0.55f, 0.80f, 0.95f), new Color(0.30f, 0.55f, 0.72f),
            GoldTrim);
        var ground = MakePanel(panel, "HudEditorGround",
            new Color(0.32f, 0.55f, 0.30f, 1f),
            new Vector2(0.5f, 0.5f),
            HudPreviewCentre + new Vector2(0f, -150f),
            new Vector2(748f, 120f));
        ground.GetComponent<Image>().raycastTarget = false;
        foreach (var hill in new[] {
            new Vector3(-260f, -95f, 240f), new Vector3(30f, -85f, 300f),
            new Vector3(290f, -100f, 210f) })
        {
            var h = MakeCircle(panel, "HudEditorHill",
                new Color(0.25f, 0.50f, 0.34f, 0.85f),
                new Vector2(0.5f, 0.5f),
                HudPreviewCentre + new Vector2(hill.x, hill.y),
                new Vector2(hill.z, hill.z * 0.55f));
            h.GetComponent<Image>().raycastTarget = false;
        }
        foreach (var house in new[] {
            new Vector2(-210f, -128f), new Vector2(150f, -138f) })
        {
            var b = MakePanel(panel, "HudEditorHouse",
                new Color(0.55f, 0.38f, 0.24f, 0.95f),
                new Vector2(0.5f, 0.5f), HudPreviewCentre + house,
                new Vector2(86f, 54f));
            b.GetComponent<Image>().raycastTarget = false;
            var roof = MakePanel(panel, "HudEditorRoof",
                new Color(0.72f, 0.30f, 0.18f, 0.95f),
                new Vector2(0.5f, 0.5f),
                HudPreviewCentre + house + new Vector2(0f, 36f),
                new Vector2(100f, 22f));
            roof.GetComponent<Image>().raycastTarget = false;
            roof.transform.localRotation = Quaternion.Euler(0f, 0f, 4f);
        }
        var shade = MakePanel(panel, "HudEditorShade",
            new Color(0.01f, 0.04f, 0.07f, 0.28f),
            new Vector2(0.5f, 0.5f), HudPreviewCentre,
            new Vector2(760f, 427f));
        shade.GetComponent<Image>().raycastTarget = false;
        MakeText(panel, "HudEditorCrosshair", "+", 34,
            new Color(1f, 1f, 1f, 0.85f), new Vector2(0.5f, 0.5f),
            HudPreviewCentre, new Vector2(44f, 44f));
        MakeLocalizedLabel(panel, "HudEditorHint", "drag_hint", 19,
            Color.white, new Vector2(0.5f, 0.5f),
            HudPreviewCentre + new Vector2(0f, 192f),
            new Vector2(560f, 36f), 26f);

        // Draggable preview buttons (real icons + labels).
        foreach (var def in HudControlDefs)
        {
            var captured = def;
            float size = def.DefaultSize * HudPreviewScale;
            var go = MakeCircle(panel, "HudEditor_" + def.Id,
                def.Colour, new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(size, size));
            var ring = MakeCircle(go, "SelectedRing", AccentGold,
                new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(size + 20f, size + 20f), true);
            ring.GetComponent<Image>().raycastTarget = false;
            ring.SetActive(false);
            if (def.Id == "joystick")
            {
                MakeCircle(go, "JoyKnob",
                    new Color(0.92f, 0.96f, 0.97f, 0.85f),
                    new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(size * 0.42f, size * 0.42f))
                    .GetComponent<Image>().raycastTarget = false;
            }
            else if (def.Id == "minimap")
            {
                MakeCircle(go, "MapLand",
                    new Color(0.35f, 0.62f, 0.34f, 0.9f),
                    new Vector2(0.5f, 0.5f), new Vector2(-8f, 6f),
                    new Vector2(size * 0.72f, size * 0.72f))
                    .GetComponent<Image>().raycastTarget = false;
                MakeCircle(go, "MapDot", AccentGold,
                    new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(12f, 12f))
                    .GetComponent<Image>().raycastTarget = false;
            }
            else
            {
                MakeRealIcon(go, def.Icon,
                    new Vector2(0f, size * 0.10f), size * 0.82f);
            }
            MakeLocalizedLabel(go, "Label", def.LabelKey,
                Mathf.Max(12, Mathf.RoundToInt(size * 0.17f)),
                Color.white, new Vector2(0.5f, 0.5f),
                new Vector2(0f, -size * 0.34f),
                new Vector2(size * 1.15f, 26f), size * 0.20f);
            var trigger = go.AddComponent<EventTrigger>();
            var down = new EventTrigger.Entry
                { eventID = EventTriggerType.PointerDown };
            down.callback.AddListener(e =>
                HudEditorSelect(captured.Id));
            trigger.triggers.Add(down);
            var drag = new EventTrigger.Entry
                { eventID = EventTriggerType.Drag };
            drag.callback.AddListener(e =>
            {
                var ped = (PointerEventData)e;
                float canvasScale = menuCanvas != null
                    ? menuCanvas.GetComponent<Canvas>().scaleFactor
                    : 1f;
                HudEditorDragSelected(
                    ped.delta / Mathf.Max(0.01f, canvasScale) /
                    HudPreviewScale);
            });
            trigger.triggers.Add(drag);
            hudEditorPreviews[def.Id] = go;
        }

        // Right column: selected button + size slider + actions.
        MakeRowCard(panel, "HudEditorSide", new Vector2(405f, -35f),
            new Vector2(290f, 450f),
            new Color(0.30f, 0.20f, 0.52f, 0.98f),
            new Color(0.14f, 0.09f, 0.28f, 0.98f));
        MakeLocalizedLabel(panel, "HudEditorSelectedTitle",
            "selected_button", 20, AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(405f, 150f), new Vector2(270f, 38f), 28f);
        hudEditorSelectedLabel = MakeLocalizedLabel(panel,
            "HudEditorSelected", "fire", 30, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(405f, 104f),
            new Vector2(270f, 50f), 40f);
        MakeLocalizedLabel(panel, "HudEditorSizeLabel", "button_size",
            22, Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(405f, 48f), new Vector2(270f, 40f), 30f);
        hudEditorSizeSlider = MakeSlider(panel, "HudEditorSizeSlider",
            new Vector2(0.5f, 0.5f), new Vector2(405f, 2f),
            new Vector2(240f, 44f), 0.6f, 1.6f, 1f,
            v => HudEditorSetSelectedScale(v));
        hudEditorSizeValue = MakeText(panel, "HudEditorSizeValue",
            "100%", 24, AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(405f, -42f), new Vector2(160f, 38f));
        var minus = MakeButton(panel, "HudEditorMinus", "-", 34,
            ButtonDark, new Vector2(0.5f, 0.5f),
            new Vector2(335f, -42f), new Vector2(56f, 48f),
            () => HudEditorSetSelectedScale(
                DraftScale(hudEditorSelected) - 0.1f));
        StyleRounded(minus, SlateTop, SlateBottom, SoftTrim);
        var plus = MakeButton(panel, "HudEditorPlus", "+", 34,
            ButtonDark, new Vector2(0.5f, 0.5f),
            new Vector2(475f, -42f), new Vector2(56f, 48f),
            () => HudEditorSetSelectedScale(
                DraftScale(hudEditorSelected) + 0.1f));
        StyleRounded(plus, SlateTop, SlateBottom, SoftTrim);
        var saveBtn = MakeLocalizedButton(panel, "HudEditorSave",
            "save", 26, PlayBottom, new Vector2(0.5f, 0.5f),
            new Vector2(405f, -128f), new Vector2(260f, 62f),
            HudEditorSave, 38f);
        StyleRounded(saveBtn, PlayTop, PlayBottom, GoldTrim);
        var resetBtn = MakeLocalizedButton(panel, "HudEditorReset",
            "reset_default", 23, ButtonDark, new Vector2(0.5f, 0.5f),
            new Vector2(405f, -202f), new Vector2(260f, 56f),
            HudEditorReset, 34f);
        StyleRounded(resetBtn, SlateTop, SlateBottom, SoftTrim);
        var backBtn = MakeLocalizedButton(panel, "HudEditorBack",
            "back", 23, ButtonDark, new Vector2(0.5f, 0.5f),
            new Vector2(405f, -268f), new Vector2(260f, 52f),
            () => OpenLobbyPanel("settings"), 34f);
        StyleRounded(backBtn, TealTop, TealBottom, SoftTrim);
        RefreshHudEditorDraft();
    }

    float DraftScale(string id) =>
        hudLayoutDraft.TryGetValue(id, out var d) ? d.scale : 1f;

    void RefreshHudEditorDraft()
    {
        hudLayoutDraft.Clear();
        foreach (var def in HudControlDefs)
            hudLayoutDraft[def.Id] = SavedHudLayout(def);
        RefreshHudEditorPreview();
    }

    void RefreshHudEditorPreview()
    {
        foreach (var def in HudControlDefs)
        {
            if (!hudEditorPreviews.TryGetValue(def.Id, out var go) ||
                go == null) continue;
            if (!hudLayoutDraft.TryGetValue(def.Id, out var draft))
                draft = (def.DefaultCentre, 1f);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = HudPreviewCentre +
                (draft.centre - new Vector2(640f, 360f)) *
                HudPreviewScale;
            rt.localScale = new Vector3(draft.scale, draft.scale, 1f);
            var ring = go.transform.Find("SelectedRing");
            if (ring != null)
                ring.gameObject.SetActive(def.Id == hudEditorSelected);
        }
        foreach (var def in HudControlDefs)
            if (def.Id == hudEditorSelected)
                hudEditorSelectedLabel?.SetKey(def.LabelKey);
        float scale = DraftScale(hudEditorSelected);
        hudEditorSizeSlider?.SetValueWithoutNotify(scale);
        if (hudEditorSizeValue != null)
            hudEditorSizeValue.text =
                Mathf.RoundToInt(scale * 100f) + "%";
    }

    public string HudEditorSelected => hudEditorSelected;

    public void OpenHudEditor()
    {
        RefreshHudEditorDraft();
        OpenLobbyPanel("controls");
        RefreshHudEditorPreview();
    }

    public void HudEditorSelect(string id)
    {
        hudEditorSelected = id;
        RefreshHudEditorPreview();
    }

    // Drag in HUD canvas units (1280x720 space).
    public void HudEditorDragSelected(Vector2 deltaHudUnits)
    {
        if (!hudLayoutDraft.TryGetValue(hudEditorSelected,
                out var draft)) return;
        Vector2 centre = draft.centre + deltaHudUnits;
        centre.x = Mathf.Clamp(centre.x, 30f, 1250f);
        centre.y = Mathf.Clamp(centre.y, 30f, 690f);
        hudLayoutDraft[hudEditorSelected] = (centre, draft.scale);
        RefreshHudEditorPreview();
    }

    public void HudEditorSetSelectedScale(float scale)
    {
        if (!hudLayoutDraft.TryGetValue(hudEditorSelected,
                out var draft)) return;
        hudLayoutDraft[hudEditorSelected] =
            (draft.centre, Mathf.Clamp(scale, 0.6f, 1.6f));
        RefreshHudEditorPreview();
    }

    public void HudEditorSave()
    {
        foreach (var def in HudControlDefs)
        {
            if (!hudLayoutDraft.TryGetValue(def.Id, out var draft))
                continue;
            PlayerPrefs.SetFloat("nz_hud_" + def.Id + "_x",
                draft.centre.x);
            PlayerPrefs.SetFloat("nz_hud_" + def.Id + "_y",
                draft.centre.y);
            PlayerPrefs.SetFloat("nz_hud_" + def.Id + "_s",
                draft.scale);
        }
        PlayerPrefs.Save();
        ApplyHudLayout();
        OpenLobbyPanel("settings");
    }

    public void HudEditorReset()
    {
        foreach (var def in HudControlDefs)
        {
            PlayerPrefs.DeleteKey("nz_hud_" + def.Id + "_x");
            PlayerPrefs.DeleteKey("nz_hud_" + def.Id + "_y");
            PlayerPrefs.DeleteKey("nz_hud_" + def.Id + "_s");
        }
        PlayerPrefs.Save();
        ApplyHudLayout();
        RefreshHudEditorDraft();
    }

    // Rounded-corner pass over a canvas subtree: every plain
    // rectangular Image (buttons, cards, stat boxes) becomes a
    // rounded gradient; sprites/labels/circles/dims are untouched.
    void StyleRoundedPass(GameObject root)
    {
        foreach (var img in root.GetComponentsInChildren<Image>(true))
        {
            string n = img.gameObject.name;
            if (img.sprite != null) continue;          // already styled / label / circle
            if (n.EndsWith("Dim") || n.Contains("Vignette") ||
                n.Contains("Accent") || n.Contains("Bar") ||
                n.Contains("Tick") || n.Contains("Dot") ||
                n.Contains("Ring") || n == "EndPanel" ||
                n == "PausePanel" || n == "Background") continue;
            var rt = img.GetComponent<RectTransform>();
            if (rt == null || rt.sizeDelta.x < 40f || rt.sizeDelta.y < 24f)
                continue;
            if (rt.sizeDelta.x > 1200f) continue;     // full-screen layers
            Color baseColor = img.color;
            var btn = img.GetComponent<Button>();
            if (btn != null)
            {
                // Keep each button's hue, add gradient + trim.
                Color top = Color.Lerp(baseColor, Color.white, 0.20f);
                Color bottom = Color.Lerp(baseColor, Color.black, 0.24f);
                top.a = bottom.a = Mathf.Max(baseColor.a, 0.92f);
                StyleRounded(btn, top, bottom,
                    baseColor.g > 0.5f || baseColor.r > 0.7f
                        ? GoldTrim : SoftTrim);
            }
            else
            {
                StyleRounded(img, baseColor,
                    new Color(1f, 0.80f, 0.42f, 0.28f));
            }
        }
    }

    public void OpenLobbyPanel(string name)
    {
        CloseLobbyPanels();
        if (lobbyPanels.TryGetValue(name, out var panel))
        {
            panel.SetActive(true);
            openPanelName = name;
            if (lobbyPanelCards.TryGetValue(name, out var card) &&
                card != null)
            {
                openPanelCard = card.GetComponent<RectTransform>();
                openPanelGroup = card.GetComponent<CanvasGroup>();
                openPanelDimImage = panel.GetComponent<Image>();
                openPanelBasePos = openPanelCard != null
                    ? openPanelCard.anchoredPosition : Vector2.zero;
                panelAnimT = 0f;
                // Starts near-visible (readable in an immediate
                // screenshot), then settles over ~0.22 s.
                ApplyPanelAnimation(0f);
            }
            RefreshProfile();
            if (name == "profile") RefreshProfilePanel();
            else if (name == "settings") RefreshSettingsUI();
            else if (name == "shop") RefreshShop();
            else if (name == "invite") RefreshInvitePanel();
            else if (name == "invite_rewards")
                RefreshInviteRewardsPanel();
            else if (name == "currency")
                RefreshCurrencyPanel();
            else if (name == "controls") RefreshHudEditorPreview();
            RefreshAllLabels();
        }
    }

    void ApplyPanelAnimation(float t)
    {
        if (openPanelCard == null) return;
        float e = 1f - Mathf.Pow(1f - t, 3f); // ease-out cubic
        float scale = 0.965f + 0.035f * e;
        openPanelCard.localScale = new Vector3(scale, scale, 1f);
        openPanelCard.anchoredPosition = openPanelBasePos +
            new Vector2(0f, -12f * (1f - e));
        if (openPanelGroup != null)
            openPanelGroup.alpha = 0.84f + 0.16f * e;
        if (openPanelDimImage != null)
        {
            var c = openPanelDimImage.color;
            c.a = 0.42f + 0.16f * e;
            openPanelDimImage.color = c;
        }
    }

    void UpdatePanelAnimation()
    {
        if (openPanelCard == null || panelAnimT >= 1f) return;
        panelAnimT = Mathf.Min(1f,
            panelAnimT + Time.unscaledDeltaTime / 0.22f);
        ApplyPanelAnimation(panelAnimT);
    }

    public void CloseLobbyPanels()
    {
        // Reset any in-flight animation so the next open (and any
        // immediate screenshot) starts from a clean state.
        if (openPanelCard != null)
        {
            openPanelCard.localScale = Vector3.one;
            openPanelCard.anchoredPosition = openPanelBasePos;
        }
        if (openPanelGroup != null) openPanelGroup.alpha = 1f;
        if (openPanelDimImage != null)
        {
            var c = openPanelDimImage.color;
            c.a = 0.58f;
            openPanelDimImage.color = c;
        }
        openPanelCard = null;
        openPanelGroup = null;
        openPanelDimImage = null;
        panelAnimT = 1f;
        foreach (var panel in lobbyPanels.Values)
            if (panel != null) panel.SetActive(false);
        openPanelName = "";
    }

    public bool LobbyPanelOpen(string name) =>
        openPanelName == name &&
        lobbyPanels.TryGetValue(name, out var panel) &&
        panel != null && panel.activeSelf;

    void SelectQuality(int quality)
    {
        selectedQuality = Mathf.Clamp(quality, 0, 1);
        PlayerPrefs.SetInt("nzone_quality", selectedQuality);
        PlayerPrefs.Save();
        ApplyQuality(selectedQuality, true);
        UpdateQualityButtons();
    }

    void ApplyQuality(int quality, bool applyLevel)
    {
        // Low keeps the proven Very Low profile; Medium uses the Low
        // asset profile with shadows still disabled for the Y21.
        if (applyLevel)
            QualitySettings.SetQualityLevel(quality == 0 ? 0 : 1, true);
        QualitySettings.shadows = ShadowQuality.Disable;
        QualitySettings.shadowDistance = 0f;
        QualitySettings.pixelLightCount = 1;
        QualitySettings.antiAliasing = 0;
        QualitySettings.lodBias = quality == 0 ? 0.8f : 1.0f;
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 60;
    }

    void UpdateQualityButtons()
    {
        StyleQualityPair(qualityButtons);
        StyleQualityPair(hudQualityButtons);
    }

    void StyleQualityPair(Button[] pair)
    {
        if (pair == null) return;
        for (int i = 0; i < pair.Length; i++)
        {
            if (pair[i] == null) continue;
            if (i == selectedQuality)
                StyleRounded(pair[i], TealTop, TealBottom, GoldTrim);
            else
                StyleRounded(pair[i], SlateTop, SlateBottom, SoftTrim);
        }
    }

    // ---------- lobby 3D stage (deferred, never blocks UI) ----------

    IEnumerator BuildLobbyStage()
    {
        // Let the lobby UI render first.
        yield return null;
        yield return null;
        if (!MenuVisible) yield break;
        var player = GameObject.Find("Player");
        if (player == null) yield break;
        // Face the stage squarely (normal launch could start
        // yawed away, leaving only sky behind the lobby UI).
        player.transform.rotation = Quaternion.identity;
        lobbyStage = new GameObject("LobbyStage");
        Vector3 origin = player.transform.position;
        origin.y = 0f;
        lobbyStage.transform.position = origin;
        // Lobby camera framing (restored on Play).
        var cam = Camera.main;
        if (cam != null && cam.transform.parent == player.transform)
        {
            // Low, slightly heroic lobby framing: hero large in
            // frame, vista and sunset layered behind.
            cam.transform.localPosition = new Vector3(0f, 0.30f, -0.18f);
            cam.transform.localRotation = Quaternion.Euler(5f, 0f, 0f);
            cam.backgroundColor = new Color(0.03f, 0.04f, 0.16f, 1f);
        }
        BuildLobbyHero();
        yield return null;
        BuildLobbyBackdropA();
        yield return null;
        // Neon city picture replaces old vista backdrop B.
        LobbyReady = true;
    }

    void BuildLobbyHero()
    {
        if (lobbyStage == null || characterSelect == null ||
            characterSelect.Selected == null) return;
        // Immediate: deferred Destroy left the previous hero
        // visible for a frame in front of the Bot20 picture.
        if (lobbyHero != null) DestroyImmediate(lobbyHero);
        var data = characterSelect.Selected;
        lobbyHero = HeroFactory.Build(data, "LobbyHero_" + data.characterName, true);
        lobbyHero.transform.SetParent(lobbyStage.transform, false);
        // Hero large centre-stage in front of the glowing arch.
        lobbyHero.transform.localPosition = new Vector3(0f, 0.02f, 3.10f);
        lobbyHero.transform.localRotation = Quaternion.Euler(0f, 194f, 0f);
        lobbyHero.transform.localScale = Vector3.one * 1.18f; // beauty2: hero bigger centre-stage
        // Golden-hour grade + stronger portrait fill on the lobby
        // hero only (cloned materials; gameplay heroes untouched).
        var warmMats = new Dictionary<Material, Material>();
        foreach (var rend in lobbyHero.GetComponentsInChildren<Renderer>(true))
        {
            var mats = rend.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || !mats[i].HasProperty("_Warmth"))
                    continue;
                if (!warmMats.TryGetValue(mats[i], out var clone))
                {
                    clone = new Material(mats[i]);
                    clone.SetFloat("_Warmth", 0.95f);
                    if (clone.HasProperty("_Fill"))
                        // Stronger portrait fill = rim-light feel
                        // against the arch glow (no real lights).
                        clone.SetFloat("_Fill",
                            Mathf.Min(clone.GetFloat("_Fill") + 0.42f, 0.62f));
                    warmMats[mats[i]] = clone;
                }
                mats[i] = clone;
            }
            rend.sharedMaterials = mats;
        }
        // TRIAL: Bot 20 realistic full-body picture centre-stage
        // in the lobby (3D body hidden here only; gameplay model
        // unchanged). Other heroes keep their 3D lobby model.
        var oldPic = lobbyStage.transform.Find("Bot20LobbyPicture");
        if (oldPic != null) DestroyImmediate(oldPic.gameObject);
        // All 4 heroes: realistic full-body picture centre-stage
        // (Neang 2026-12-16: Bots 8/9/10 pictures, names kept).
        {

            // Fully deactivate: renderer.enabled=false alone left
            // the 3D model visible in front of the picture.
            lobbyHero.SetActive(false);
            var picTex = Resources.Load<Texture2D>("hero_" + data.characterName.ToLowerInvariant() + "_full");
            if (picTex != null)
            {
                var quad = new GameObject("Bot20LobbyPicture");
                quad.transform.SetParent(lobbyStage.transform, false);
                quad.transform.localPosition = new Vector3(0f, 1.06f, 3.10f);
                quad.transform.localRotation = Quaternion.identity;
                quad.AddComponent<MeshFilter>().sharedMesh =
                    MeshGen.Quad(2.12f * picTex.width / picTex.height, 2.12f);
                var qr = quad.AddComponent<MeshRenderer>();
                var template = Resources.Load<Material>("NZoneTransparent");
                if (template != null)
                {
                    var mat = new Material(template)
                        { name = "Bot20LobbyPictureMat", color = Color.white };
                    mat.mainTexture = picTex;
                    qr.sharedMaterial = mat;
                }
                qr.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
                qr.receiveShadows = false;
                lobbyPic = quad.transform;
                lobbyPicMat = qr.sharedMaterial;
                lobbyPicTex = picTex;
                lobbyPicW = 2.12f * picTex.width / picTex.height;
                heroSwitchT = 0f; // pop-in on hero switch
            }
        }
        BuildHeroLight();
        LobbyHeroName = data.characterName;
        lobbyHeroDriver = lobbyHero.GetComponent<HeroAnimatorDriver>();
        if (lobbyHeroDriver != null && lobbyHeroDriver.animator != null)
            lobbyHeroDriver.animator.SetFloat("Speed", 0f); // AimIdle
    }

    // Light ON the hero (Neang correction 2026-12-16: not in
    // the background): rim silhouette following the cutout
    // shape, a soft highlight sweep across the body, contact
    // shadow under the feet. No background halo/glow/sparkles.
    void BuildHeroLight()
    {
        if (lobbyStage == null) return;
        foreach (string n in new[] { "HeroGlow", "HeroHalo",
                 "HeroRing", "HeroRing2", "HeroMuzzleGlow",
                 "HeroRim", "HeroSweep", "HeroShadow",
                 "HeroGunPivot", "HeroShell" })
        {
            var old = lobbyStage.transform.Find(n);
            if (old != null) DestroyImmediate(old.gameObject);
        }
        foreach (var sp in lobbySparkles)
            if (sp != null) DestroyImmediate(sp.gameObject);
        lobbySparkles.Clear();
        lobbySparkleBase.Clear();
        lobbyGlowMat = null;
        lobbyHaloMat = null;
        // Rim: same cutout texture, slightly larger, cyan tint,
        // just behind the hero -> edge light follows silhouette.
        if (lobbyPicTex != null)
        {
            var rim = new GameObject("HeroRim");
            rim.transform.SetParent(lobbyStage.transform, false);
            rim.transform.localPosition = new Vector3(0f, 1.06f, 3.13f);
            rim.AddComponent<MeshFilter>().sharedMesh =
                MeshGen.Quad(lobbyPicW, 2.12f);
            var rr = rim.AddComponent<MeshRenderer>();
            var template = Resources.Load<Material>("NZoneTransparent");
            if (template != null)
            {
                var mat = new Material(template)
                    { name = "HeroRimMat",
                      color = new Color(0.35f, 0.9f, 1f, 0.55f) };
                mat.mainTexture = lobbyPicTex;
                rr.sharedMaterial = mat;
                lobbyRimMat = mat;
            }
            rr.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            rr.receiveShadows = false;
            lobbyRim = rim.transform;
        }
        // Highlight sweep: narrow soft light band passing over
        // the hero body (in front of the cutout).
        var sweep = LobbyPart("HeroSweep", MeshGen.Quad(0.55f, 2.3f),
            new Vector3(-0.7f, 1.06f, 3.04f), Vector3.one, "sunGlow",
            new Color(0.75f, 0.95f, 1f, 0f),
            NZMatKind.Transparent, Quaternion.Euler(0f, 180f, 12f));
        var sr = sweep.GetComponent<MeshRenderer>();
        sr.sharedMaterial = new Material(sr.sharedMaterial);
        lobbySweepMat = sr.sharedMaterial;
        lobbySweep = sweep.transform;
        // Contact shadow: dark soft ellipse at the feet.
        var shadow = LobbyPart("HeroShadow", MeshGen.Quad(1.15f, 0.30f),
            new Vector3(0f, 0.045f, 3.06f), Vector3.one, "sunGlow",
            new Color(0f, 0f, 0.05f, 0.55f),
            NZMatKind.Transparent, Quaternion.Euler(0f, 180f, 0f));
        var shr = shadow.GetComponent<MeshRenderer>();
        shr.sharedMaterial = new Material(shr.sharedMaterial);
        lobbyShadowMat = shr.sharedMaterial;
        lobbyShadow = shadow.transform;
        var muzzle = LobbyPart("HeroMuzzleGlow",
            MeshGen.Quad(0.85f, 0.85f),
            new Vector3(0.58f, 0.95f, 3.02f), Vector3.one, "sunGlow",
            new Color(1f, 0.85f, 0.45f, 0f),
            NZMatKind.Transparent, Quaternion.Euler(0f, 180f, 0f));
        var mr = muzzle.GetComponent<MeshRenderer>();
        mr.sharedMaterial = new Material(mr.sharedMaterial);
        lobbyMuzzleMat = mr.sharedMaterial;
        // Gun overlay pivoting at the shoulder: raises with
        // the hero, muzzle flash + recoil + shell when firing.
        var pivot = new GameObject("HeroGunPivot");
        pivot.transform.SetParent(lobbyStage.transform, false);
        pivot.transform.localPosition = new Vector3(0.16f, 1.42f, 3.03f);
        lobbyGunPivot = pivot.transform;
        var gunTex = Resources.Load<Texture2D>("GunCards/gun_orange_rifle");
        if (gunTex != null)
        {
            var gun = new GameObject("HeroGun");
            gun.transform.SetParent(pivot.transform, false);
            gun.transform.localPosition = new Vector3(0.34f, 0f, 0f);
            gun.AddComponent<MeshFilter>().sharedMesh =
                MeshGen.Quad(0.85f, 0.85f * gunTex.height / gunTex.width);
            var grr = gun.AddComponent<MeshRenderer>();
            var template = Resources.Load<Material>("NZoneTransparent");
            if (template != null)
            {
                var mat = new Material(template)
                    { name = "HeroGunMat",
                      color = new Color(1f, 1f, 1f, 0f) };
                mat.mainTexture = gunTex;
                grr.sharedMaterial = mat;
                lobbyGunMat = mat;
            }
            grr.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            grr.receiveShadows = false;
            // Muzzle flash at barrel tip.
            var flash = new GameObject("HeroFlash");
            flash.transform.SetParent(pivot.transform, false);
            flash.transform.localPosition = new Vector3(0.28f, -0.34f, -0.01f);
            flash.AddComponent<MeshFilter>().sharedMesh =
                MeshGen.Quad(0.42f, 0.42f);
            var fr = flash.AddComponent<MeshRenderer>();
            NZoneMaterials.Apply(flash, "sunGlow",
                new Color(1f, 0.75f, 0.3f, 0f), Vector2.one,
                NZMatKind.Transparent, 1f);
            fr.sharedMaterial = new Material(fr.sharedMaterial);
            lobbyFlashMat = fr.sharedMaterial;
            fr.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            fr.receiveShadows = false;
        }
        // Ejected shell casing.
        var shell = LobbyPart("HeroShell", MeshGen.Quad(0.045f, 0.02f),
            new Vector3(0.3f, 1.45f, 3.02f), Vector3.one, "fabric",
            new Color(1f, 0.8f, 0.3f, 0f),
            NZMatKind.Transparent, Quaternion.Euler(0f, 180f, 0f));
        var shr2 = shell.GetComponent<MeshRenderer>();
        shr2.sharedMaterial = new Material(shr2.sharedMaterial);
        lobbyShellMat = shr2.sharedMaterial;
        lobbyShell = shell.transform;
        var ring = LobbyPart("HeroRing",
            MeshGen.Torus(0.85f, 0.035f),
            new Vector3(0f, 0.07f, 3.10f), Vector3.one, "fabric",
            new Color(0.30f, 0.85f, 1.0f));
        lobbyRing = ring.transform;
        var ring2 = LobbyPart("HeroRing2",
            MeshGen.Torus(1.08f, 0.022f),
            new Vector3(0f, 0.05f, 3.10f), Vector3.one, "fabric",
            new Color(0.65f, 0.35f, 0.95f));
        lobbyRing2 = ring2.transform;
    }

    GameObject LobbyPart(string name, Mesh mesh, Vector3 pos, Vector3 scale,
                         string tex, Color c, NZMatKind kind = NZMatKind.Diffuse,
                         Quaternion? rot = null, Vector2? tiling = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(lobbyStage.transform, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        if (rot.HasValue) go.transform.localRotation = rot.Value;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var rend = go.AddComponent<MeshRenderer>();
        NZoneMaterials.Apply(go, tex, c, tiling ?? Vector2.one, kind, 1f);
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        return go;
    }

    void BuildLobbyBackdropA()
    {
        // Lyly (2026-12-14): "រូបភាព background ហេតុអ្វីអ្នកមិនដាក់ចូល"
        // — her neon city picture must BE the lobby background,
        // full-screen and clearly visible. The old build buried
        // it behind a 3D arch/plaza/towers/ground and lit it with
        // the diffuse shader, so it read as a dim smudge. Now:
        // the picture alone, unlit, sized to cover the camera
        // frustum exactly (cover-crop UVs for any aspect), hero
        // standing on its glowing ring. No 3D backdrop geometry.
        var bgTex = Resources.Load<Texture2D>("lobby_bg");
        var cam = Camera.main;
        if (bgTex != null && cam != null)
        {
            const float dist = 16f;
            float aspect = Screen.height > 0
                ? Screen.width / (float)Screen.height : 16f / 9f;
            float frustumH = 2f * dist *
                Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float quadH = frustumH * 1.03f;
            float quadW = quadH * aspect;
            // Cover-crop: image is 16:9; wider screens crop
            // top/bottom, narrower crop sides. Vertical crop is
            // biased up so the glowing ring (lower third of the
            // picture) stays in frame under the hero's feet.
            const float imgAspect = 16f / 9f;
            var uvScale = Vector2.one;
            var uvOffset = Vector2.zero;
            if (aspect > imgAspect)
            {
                uvScale.y = imgAspect / aspect;
                uvOffset.y = (1f - uvScale.y) * 0.62f;
            }
            else if (aspect < imgAspect)
            {
                uvScale.x = aspect / imgAspect;
                uvOffset.x = (1f - uvScale.x) * 0.5f;
            }
            var quad = new GameObject("LobbyBgImage");
            quad.transform.SetParent(lobbyStage.transform, false);
            // Centre the quad on the camera axis at dist, in
            // stage-local space (stage may sit anywhere).
            Vector3 centreWorld = cam.transform.position +
                cam.transform.forward * dist;
            quad.transform.localPosition =
                lobbyStage.transform.InverseTransformPoint(centreWorld);
            // Face the camera WITHOUT mirroring the picture:
            // MeshGen.Quad UVs run left-to-right with +X, and
            // the camera looks along +Z, so identity rotation
            // shows the image the right way round (the old
            // Y-180 rotation mirrored it). Transparent shader
            // is Cull Off + unlit, so the picture renders at
            // full brightness exactly as Lyly sent it.
            quad.transform.localRotation = Quaternion.identity;
            quad.AddComponent<MeshFilter>().sharedMesh =
                MeshGen.Quad(quadW, quadH);
            var qr = quad.AddComponent<MeshRenderer>();
            var template = Resources.Load<Material>("NZoneTransparent");
            if (template != null)
            {
                var mat = new Material(template)
                    { name = "LobbyBgImageMat", color = Color.white };
                mat.mainTexture = bgTex;
                mat.mainTextureScale = uvScale;
                mat.mainTextureOffset = uvOffset;
                qr.sharedMaterial = mat;
            }
            qr.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            qr.receiveShadows = false;
        }
        // Soft contact shadow only, so the hero grounds on the
        // picture's glowing ring instead of floating.
        LobbyPart("LobbyContactShadow", MeshGen.Quad(1.35f, 1.35f),
            new Vector3(0.12f, 0.058f, 2.95f), Vector3.one, "blobShadow",
            new Color(0.06f, 0.04f, 0.08f, 0.42f), NZMatKind.Transparent,
            Quaternion.Euler(-90f, 0f, 0f));
    }

    // Glowing rounded arch behind the hero (original N Zone
    // design — a krama-check ring arch, not the reference's
    // triangle portal): emissive-look colours only, no real-time
    // lights or shadows, so the Y21 cost is a handful of meshes.
    // Torus arc 180/start 90 rotated X90 = upper semicircle.
    void BuildLobbyArch()
    {
        const float archZ = 4.45f;
        const float archY = 1.62f;
        // Soft portal glow inside the arch.
        LobbyPart("LobbyArchGlow", MeshGen.Quad(4.4f, 4.4f),
            new Vector3(0f, 1.85f, archZ + 0.22f), Vector3.one, "sunGlow",
            new Color(1f, 0.70f, 0.40f, 0.46f), NZMatKind.Transparent,
            Quaternion.Euler(0f, 180f, 0f));
        LobbyPart("LobbyArchGlowCore", MeshGen.Quad(2.7f, 2.7f),
            new Vector3(0f, 1.70f, archZ + 0.16f), Vector3.one, "sunGlow",
            new Color(1f, 0.84f, 0.56f, 0.50f), NZMatKind.Transparent,
            Quaternion.Euler(0f, 180f, 0f));
        // Main arch + inner/outer glow rings.
        LobbyPart("LobbyArchMain", MeshGen.Torus(2.08f, 0.105f, 180f, 90f),
            new Vector3(0f, archY, archZ), Vector3.one, "fabric",
            new Color(1.28f, 0.74f, 0.34f), NZMatKind.Diffuse,
            Quaternion.Euler(90f, 0f, 0f));
        LobbyPart("LobbyArchInner", MeshGen.Torus(1.84f, 0.038f, 180f, 90f),
            new Vector3(0f, archY, archZ - 0.04f), Vector3.one, "fabric",
            new Color(1.30f, 0.98f, 0.72f), NZMatKind.Diffuse,
            Quaternion.Euler(90f, 0f, 0f));
        LobbyPart("LobbyArchOuter", MeshGen.Torus(2.32f, 0.034f, 180f, 90f),
            new Vector3(0f, archY, archZ + 0.04f), Vector3.one, "fabric",
            new Color(0.78f, 0.30f, 0.26f), NZMatKind.Diffuse,
            Quaternion.Euler(90f, 0f, 0f));
        // Krama-check blocks alternating muted red / cream around
        // the arch — the Cambodian signature on the portal.
        for (int i = 0; i < 17; i++)
        {
            float a = i / 16f * Mathf.PI;
            LobbyPart("LobbyArchCheck",
                MeshGen.SoftBox(0.20f, 0.20f, 0.13f),
                new Vector3(Mathf.Cos(a) * 2.08f,
                            archY + Mathf.Sin(a) * 2.08f, archZ - 0.10f),
                Vector3.one, "fabric",
                i % 2 == 0 ? new Color(0.72f, 0.24f, 0.20f)
                           : new Color(0.94f, 0.88f, 0.74f),
                NZMatKind.Diffuse, Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg));
        }
        // Pillars with krama bands + glowing caps.
        for (int side = -1; side <= 1; side += 2)
        {
            LobbyPart("LobbyArchPillar", MeshGen.SoftBox(0.36f, 1.78f, 0.36f),
                new Vector3(side * 2.08f, 0.82f, archZ), Vector3.one,
                "stone", new Color(0.34f, 0.34f, 0.48f));
            for (int i = 0; i < 4; i++)
                LobbyPart("LobbyArchBand", MeshGen.Box(0.42f, 0.13f, 0.42f),
                    new Vector3(side * 2.08f, 0.30f + i * 0.38f, archZ),
                    Vector3.one, "fabric",
                    i % 2 == 0 ? new Color(0.72f, 0.24f, 0.20f)
                               : new Color(0.94f, 0.88f, 0.74f));
            LobbyPart("LobbyArchCap", MeshGen.Sphere(0.17f, 12, 9),
                new Vector3(side * 2.08f, 1.80f, archZ), Vector3.one,
                "fabric", new Color(1.28f, 0.80f, 0.40f));
            LobbyPart("LobbyArchCapGlow", MeshGen.Quad(1.15f, 1.15f),
                new Vector3(side * 2.08f, 1.80f, archZ - 0.06f),
                Vector3.one, "sunGlow",
                new Color(1f, 0.76f, 0.44f, 0.50f), NZMatKind.Transparent,
                Quaternion.Euler(0f, 180f, 0f));
            LobbyPart("LobbyArchBase", MeshGen.SoftBox(0.62f, 0.22f, 0.62f),
                new Vector3(side * 2.08f, 0.11f, archZ), Vector3.one,
                "stone", new Color(0.40f, 0.40f, 0.54f));
        }
    }

    void LobbyHouse(Vector3 pos, float yaw, string wallTex, Color wall,
                    string roofTex)
    {
        var house = new GameObject("LobbyHouse");
        house.transform.SetParent(lobbyStage.transform, false);
        house.transform.localPosition = pos;
        house.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        void Part(string n, Mesh m, Vector3 p, Vector3 sc, string tex, Color c)
        {
            var go = new GameObject(n);
            go.transform.SetParent(house.transform, false);
            go.transform.localPosition = p;
            go.transform.localScale = sc;
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>();
            NZoneMaterials.Apply(go, tex, c, new Vector2(2f, 1f),
                                 NZMatKind.Diffuse, 1f);
        }
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
                Part("Stilt", MeshGen.TaperedCyl(0.09f, 0.09f, 1.6f, 8),
                     new Vector3(sx * 1.5f, 0.8f, sz * 1.2f), Vector3.one,
                     "woodDark", Color.white);
        Part("Walls", MeshGen.Box(3.6f, 2.0f, 2.9f),
             new Vector3(0f, 2.6f, 0f), Vector3.one, wallTex, wall);
        Part("Roof", MeshGen.Prism(4.4f, 1.5f, 3.7f),
             new Vector3(0f, 4.35f, 0f), Vector3.one, roofTex, Color.white);
        Part("WindowGlow", MeshGen.Quad(0.7f, 0.8f),
             new Vector3(-0.8f, 2.7f, -1.47f), Vector3.one, "fabric",
             new Color(1.15f, 0.82f, 0.42f));
        Part("WindowGlow", MeshGen.Quad(0.7f, 0.8f),
             new Vector3(0.8f, 2.7f, -1.47f), Vector3.one, "fabric",
             new Color(1.15f, 0.82f, 0.42f));
        Part("Door", MeshGen.Box(0.85f, 1.7f, 0.08f),
             new Vector3(0f, 2.45f, -1.47f), Vector3.one, "woodDark",
             Color.white);
        Part("Trim", MeshGen.Box(3.7f, 0.16f, 3.0f),
             new Vector3(0f, 3.62f, 0f), Vector3.one, "woodDark",
             Color.white);
        Part("Porch", MeshGen.Box(3.4f, 0.12f, 1.1f),
             new Vector3(0f, 1.62f, -1.95f), Vector3.one, "wood",
             Color.white);
    }

    void BuildLobbyBackdropB()
    {
        // Framing palms (near, dark silhouettes against the sunset),
        // broadleaf trees, lanterns + bunting, bushes/flowers,
        // clouds, birds and drifting golden motes.
        LobbyPalm(new Vector3(-3.9f, 0f, 5.6f), 1.05f);
        LobbyPalm(new Vector3(4.7f, 0f, 6.2f), 1.18f);
        LobbyPalm(new Vector3(-7.5f, 0f, 13f), 1.25f);
        LobbyPalm(new Vector3(8.5f, 0f, 15f), 1.32f);
        LobbyPalm(new Vector3(-13f, 0f, 24f), 1.4f);
        LobbyPalm(new Vector3(14f, 0f, 27f), 1.35f);
        LobbyBroadleaf(new Vector3(7.5f, 0f, 20f), 1.0f);
        LobbyBroadleaf(new Vector3(-8.5f, 0f, 22f), 0.9f);
        LobbyBroadleaf(new Vector3(13f, 0f, 34f), 1.2f);
        // Lanterns flanking the hero + two bunting strings.
        LobbyLantern(new Vector3(-2.30f, 0f, 2.9f),
                     new Color(1.25f, 0.78f, 0.34f));
        LobbyLantern(new Vector3(2.30f, 0f, 2.9f),
                     new Color(1.20f, 0.50f, 0.34f));
        LobbyLantern(new Vector3(-4.6f, 0f, 8.5f),
                     new Color(1.15f, 0.66f, 0.34f));
        LobbyLantern(new Vector3(5.2f, 0f, 9.5f),
                     new Color(1.10f, 0.52f, 0.36f));
        LobbyBunting(new Vector3(-2.30f, 3.35f, 2.9f),
                     new Vector3(2.30f, 3.35f, 2.9f), 9);
        LobbyBunting(new Vector3(-4.6f, 3.3f, 8.5f),
                     new Vector3(5.2f, 3.3f, 9.5f), 13);
        // Bushes, grass tufts and flower dots around the plaza.
        Vector3[] bushPos = { new Vector3(-3.1f, 0f, 4.4f),
            new Vector3(3.2f, 0f, 4.6f), new Vector3(-5.2f, 0f, 9f),
            new Vector3(6f, 0f, 10f), new Vector3(-2.6f, 0f, 0.6f),
            new Vector3(2.9f, 0f, 0.4f), new Vector3(-6.5f, 0f, 16f),
            new Vector3(7.5f, 0f, 17f) };
        Color[] flowerCols = { new Color(1f, 0.55f, 0.45f),
            new Color(1f, 0.82f, 0.35f), new Color(0.98f, 0.92f, 0.85f),
            new Color(0.92f, 0.45f, 0.62f) };
        int fi = 0;
        foreach (var bp in bushPos)
        {
            LobbyPart("LobbyBush", MeshGen.CanopyBlob(2),
                bp + Vector3.up * 0.5f, new Vector3(0.9f, 0.68f, 0.9f),
                "leaf", new Color(0.62f, 0.92f, 0.68f), NZMatKind.Diffuse,
                null, new Vector2(2f, 1f));
            for (int i = 0; i < 3; i++)
            {
                LobbyPart("LobbyTuft", MeshGen.Quad(1.0f, 0.7f),
                    bp + new Vector3(0.9f - i * 0.7f, 0.32f, 0.5f),
                    Vector3.one, "grassTuft", Color.white,
                    NZMatKind.Cutout, Quaternion.Euler(0f, i * 60f + 20f, 0f));
                LobbyPart("LobbyFlower", MeshGen.Sphere(0.055f, 8, 6),
                    bp + new Vector3(0.45f - i * 0.4f, 0.62f + (i % 2) * 0.18f,
                                     0.55f),
                    Vector3.one, "fabric", flowerCols[fi++ % flowerCols.Length]);
            }
        }
        // Sunset clouds, warm-lit.
        for (int i = 0; i < 8; i++)
        {
            float x = -52f + i * 15f;
            LobbyPart("LobbyCloud", MeshGen.Quad(28f, 8.5f),
                new Vector3(x, 22f + (i % 3) * 5f, 92f), Vector3.one,
                "cloud", new Color(1f, 0.82f, 0.70f, 0.55f),
                NZMatKind.Transparent, Quaternion.Euler(0f, 180f, 0f));
        }
        // Distant birds: tiny dark V silhouettes.
        for (int i = 0; i < 7; i++)
        {
            Vector3 bp = new Vector3(-18f + i * 5.5f,
                15f + (i % 3) * 2.2f, 70f + (i % 2) * 8f);
            LobbyPart("LobbyBird", MeshGen.Box(0.85f, 0.07f, 0.16f),
                bp, Vector3.one, "fabric", new Color(0.16f, 0.14f, 0.16f),
                NZMatKind.Diffuse, Quaternion.Euler(0f, 0f, 18f));
            LobbyPart("LobbyBird", MeshGen.Box(0.85f, 0.07f, 0.16f),
                bp + new Vector3(0.62f, 0.14f, 0f), Vector3.one, "fabric",
                new Color(0.16f, 0.14f, 0.16f), NZMatKind.Diffuse,
                Quaternion.Euler(0f, 0f, -18f));
        }
        // Drifting golden motes around the hero (animated in Update).
        lobbyMotes.Clear();
        lobbyMoteBase.Clear();
        var rng = new System.Random(20261213);
        for (int i = 0; i < 26; i++)
        {
            Vector3 mp = new Vector3(
                (float)(rng.NextDouble() * 7.0 - 3.5),
                0.35f + (float)rng.NextDouble() * 2.6f,
                0.4f + (float)rng.NextDouble() * 5.5f);
            var mote = LobbyPart("LobbyMote",
                MeshGen.Quad(0.09f, 0.09f), mp, Vector3.one, "sunGlow",
                new Color(1f, 0.80f, 0.48f, 0.85f),
                NZMatKind.Transparent, Quaternion.Euler(0f, 180f, 0f));
            lobbyMotes.Add(mote.transform);
            lobbyMoteBase.Add(mp);
        }
    }

    void LobbyBroadleaf(Vector3 pos, float s)
    {
        LobbyPart("LobbyTrunk", MeshGen.TaperedCyl(0.32f, 0.2f, 3.4f, 9),
            pos + Vector3.up * 1.7f * s, Vector3.one * s, "treeBark",
            new Color(0.92f, 0.84f, 0.76f));
        for (int i = 0; i < 6; i++)
        {
            float a = i / 6f * Mathf.PI * 2f;
            LobbyPart("LobbyCanopy", MeshGen.CanopyBlob(i % 6),
                pos + new Vector3(Mathf.Cos(a) * 1.5f * s,
                                  (4.2f + (i % 2) * 0.8f) * s,
                                  Mathf.Sin(a) * 1.5f * s),
                new Vector3(1.8f, 1.4f, 1.8f) * s, "leaf",
                new Color(0.70f, 0.98f, 0.68f), NZMatKind.Diffuse, null,
                new Vector2(2f, 2f));
        }
    }

    void LobbyBunting(Vector3 from, Vector3 to, int count)
    {
        Color[] flags = { new Color(0.90f, 0.34f, 0.28f),
            new Color(0.16f, 0.55f, 0.80f), new Color(0.99f, 0.74f, 0.22f),
            new Color(0.24f, 0.72f, 0.44f), new Color(0.97f, 0.91f, 0.82f) };
        for (int i = 0; i < count; i++)
        {
            float t = (i + 0.5f) / count;
            Vector3 p = Vector3.Lerp(from, to, t);
            p.y -= Mathf.Sin(t * Mathf.PI) * 0.42f;
            LobbyPart("LobbyFlag", MeshGen.Box(0.36f, 0.52f, 0.03f), p,
                Vector3.one, "fabric", flags[i % flags.Length],
                NZMatKind.Diffuse,
                Quaternion.Euler(0f, 0f, i % 2 == 0 ? 6f : -6f));
        }
    }

    void LobbyPalm(Vector3 pos, float s)
    {
        var trunk = LobbyPart("LobbyPalmTrunk",
            MeshGen.TaperedCyl(0.26f, 0.14f, 6.4f, 10),
            pos + Vector3.up * 3.2f * s, Vector3.one * s, "palmBark",
            new Color(0.9f, 0.83f, 0.74f), NZMatKind.Diffuse,
            Quaternion.Euler(4f, 0f, 3f), new Vector2(2f, 2f));
        Vector3 crown = pos + new Vector3(0.35f * s, 6.5f * s, 0f);
        for (int i = 0; i < 15; i++)
        {
            float a = i / 15f * 360f;
            int tier = i % 3;
            float lift = tier == 0 ? 34f : tier == 1 ? 14f : -8f;
            LobbyPart("LobbyFrond", MeshGen.FrondStrip(3.6f, 1.4f, 0.3f),
                crown, Vector3.one * s, "frond",
                tier == 0 ? new Color(0.78f, 0.95f, 0.72f)
                          : new Color(0.84f, 0.94f, 0.78f),
                NZMatKind.Cutout,
                Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(0f, 0f, lift));
        }
    }

    void LobbyLantern(Vector3 pos, Color glow)
    {
        LobbyPart("LobbyLanternPole", MeshGen.Box(0.09f, 3f, 0.09f),
            pos + Vector3.up * 1.5f, Vector3.one, "woodDark", Color.white);
        LobbyPart("LobbyLantern", MeshGen.Sphere(0.24f, 10, 8),
            pos + Vector3.up * 3.05f, new Vector3(1f, 1.25f, 1f),
            "fabric", glow);
        LobbyPart("LobbyLanternCap", MeshGen.Cone(0.30f, 0.22f, 10),
            pos + Vector3.up * 3.42f, Vector3.one, "thatch",
            new Color(1.05f, 0.9f, 0.65f));
        LobbyPart("LobbyLanternGlow", MeshGen.Quad(2.1f, 2.1f),
            pos + Vector3.up * 3.05f, Vector3.one, "sunGlow",
            new Color(glow.r, glow.g, glow.b, 0.48f),
            NZMatKind.Transparent, Quaternion.Euler(0f, 180f, 0f));
    }

    void TeardownLobby()
    {
        LobbyReady = false;
        LobbyHeroName = "";
        lobbyMotes.Clear();
        lobbyMoteBase.Clear();
        if (lobbyStage != null) Destroy(lobbyStage);
        lobbyStage = null;
        lobbyHero = null;
        lobbyPic = null;
        lobbyRing = null;
        lobbyRing2 = null;
        lobbySparkles.Clear();
        lobbySparkleBase.Clear();
        lobbyHeroDriver = null;
        var cam = Camera.main;
        if (cam != null)
        {
            cam.transform.localPosition =
                PlayerController.HipCamOffset;
            cam.transform.localRotation = Quaternion.Euler(
                PlayerController.DefaultPitch, 0f, 0f);
            cam.backgroundColor = new Color(0.74f, 0.85f, 0.92f, 1f);
        }
    }

    public void CycleCharacter(int dir)
    {
        if (characterSelect == null || characterSelect.characters.Count == 0) return;
        selectedCharIndex = (selectedCharIndex + dir + characterSelect.characters.Count)
            % characterSelect.characters.Count;
        characterSelect.Select(selectedCharIndex);
        PlayerPrefs.SetString("nzone_selected_hero",
            characterSelect.Selected.characterName);
        PlayerPrefs.Save();
        bootstrap?.RebuildPlayerModel();
        if (MenuVisible && lobbyStage != null) BuildLobbyHero();
        RefreshCharName();
    }

    public void SelectDifficulty(Difficulty d)
    {
        selectedDifficulty = d;
        UpdateDifficultyButtons();
    }

    void UpdateDifficultyButtons()
    {
        if (difficultyButtons == null) return;
        for (int i = 0; i < difficultyButtons.Length; i++)
        {
            if ((Difficulty)i == selectedDifficulty)
                StyleRounded(difficultyButtons[i], TealTop, TealBottom, GoldTrim);
            else
                StyleRounded(difficultyButtons[i], SlateTop, SlateBottom, SoftTrim);
        }
    }

    public void ToggleLanguage()
    {
        Localization.Toggle();
        RefreshAllLabels();
    }

    public void SetLanguage(Language lang)
    {
        Localization.Current = lang;
        RefreshAllLabels();
        RefreshLanguagePicker();
    }

    // ---------- language picker (6 languages) ----------
    // Own canvas above menu/HUD so it works from the lobby,
    // settings and the pause panel. Each button shows the
    // language's native name sprite (always readable).
    void BuildLanguagePicker()
    {
        langPickerCanvas = MakeCanvas("LanguagePickerCanvas", 40);
        var dim = MakePanel(langPickerCanvas, "LanguagePickerDim",
            new Color(0.01f, 0.02f, 0.08f, 0.72f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(1280f, 720f));
        dim.GetComponent<Image>().raycastTarget = true;
        var dimBtn = dim.AddComponent<Button>();
        dimBtn.onClick.AddListener(CloseLanguagePicker);
        langPickerPanel = MakePanel(langPickerCanvas,
            "LanguagePickerPanel",
            new Color(0.05f, 0.06f, 0.24f, 0.98f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(760f, 560f));
        StyleRounded(langPickerPanel.GetComponent<Image>(),
            SlateTop, SlateBottom, GoldTrim);
        MakeLocalizedLabel(langPickerPanel, "LanguagePickerTitle",
            "select_language", 32, AccentGold,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 228f),
            new Vector2(640f, 56f), 44f);
        var langs = Localization.All;
        for (int i = 0; i < langs.Length; i++)
        {
            var lang = langs[i];
            float x = (i % 2 == 0) ? -185f : 185f;
            float y = 140f - (i / 2) * 110f;
            var btn = MakePanelButton(langPickerPanel,
                "LangButton_" + Localization.Code(lang), ButtonDark,
                new Vector2(0.5f, 0.5f), new Vector2(x, y),
                new Vector2(340f, 92f),
                () => { SetLanguage(lang); CloseLanguagePicker(); });
            StyleRounded(btn, SlateTop, SlateBottom, SoftTrim);
            var nameGO = new GameObject("LangName");
            nameGO.transform.SetParent(btn.transform, false);
            var nameImg = nameGO.AddComponent<Image>();
            nameImg.sprite = LocalizedSprites.LangName(lang);
            nameImg.preserveAspect = true;
            nameImg.raycastTarget = false;
            float aspect = nameImg.sprite != null
                ? nameImg.sprite.rect.width /
                  nameImg.sprite.rect.height : 2f;
            float w = Mathf.Min(44f * aspect, 300f);
            Rect(nameGO, new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(w, w / aspect));
            langPickerButtons[lang] = btn;
        }
        var closeBtn = MakeLocalizedButton(langPickerPanel,
            "LanguagePickerClose", "close", 24, ButtonDark,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -228f),
            new Vector2(300f, 62f), CloseLanguagePicker, 36f);
        StyleRounded(closeBtn, TealTop, TealBottom, GoldTrim);
        langPickerCanvas.SetActive(false);
        RefreshLanguagePicker();
    }

    void RefreshLanguagePicker()
    {
        foreach (var pair in langPickerButtons)
        {
            if (pair.Key == Localization.Current)
                StyleRounded(pair.Value, PlayTop, PlayBottom,
                    GoldTrim);
            else
                StyleRounded(pair.Value, SlateTop, SlateBottom,
                    SoftTrim);
        }
    }

    public bool LanguagePickerOpen =>
        langPickerCanvas != null && langPickerCanvas.activeSelf;

    public void OpenLanguagePicker()
    {
        if (langPickerCanvas == null) return;
        RefreshLanguagePicker();
        langPickerCanvas.SetActive(true);
    }

    public void CloseLanguagePicker()
    {
        if (langPickerCanvas != null)
            langPickerCanvas.SetActive(false);
    }

    // Banner gate: lobby only, no panel/picker open, never in a
    // match or on the loading screen. Bottom-centre native banner
    // sits between the bottom-left buttons and PLAY.
    bool lastBannerAllowed;
    void UpdateBannerVisibility()
    {
        bool allowed = MenuVisible && !loading &&
                       string.IsNullOrEmpty(openPanelName) &&
                       !LanguagePickerOpen;
        if (allowed == lastBannerAllowed) return;
        lastBannerAllowed = allowed;
        AdManager.Ensure().SetBannerAllowed(allowed);
    }

    public void RefreshAllLabels()
    {
        foreach (var label in labels) label.Refresh();
        ApplyNoticeVisibility();
        RefreshToggleLabels();
        RefreshCharName();
        if (HUD.Instance != null) HUD.Instance.RefreshLanguage();
    }

    // Display name only (internal id stays Bot20 for saves).
    static string DisplayName(string n) =>
        n == "Bot20" ? "Toyfa" : n;

    void RefreshCharName()
    {
        if (charLabel == null || characterSelect == null || characterSelect.Selected == null)
            return;
        var d = characterSelect.Selected;
        string key = "char_" + d.characterName.ToLowerInvariant();
        string english = DisplayName(d.characterName) + "  •  " +
            (d.gender == Gender.Male ? "Male" : "Female");
        charLabel.SetKey(key, english);
        RefreshProfile();
    }

    void RefreshProfile()
    {
        if (characterSelect == null || characterSelect.Selected == null) return;
        var d = characterSelect.Selected;
        // Profile avatar is FIXED choice, does NOT change
        // when switching hero (Neang 2026-12-16).
        string avatarChoice = PlayerPrefs.GetString(
            "nzone_avatar", "lyfa");
        var face = avatarChoice == "custom"
            ? CustomAvatarSprite()
              ?? HeroPicture("hero_lyfa_face")
            : HeroPicture("hero_" + avatarChoice + "_face")
              ?? HeroPicture("hero_lyfa_face");
        foreach (var av in new[] { profileAvatar,
                     profilePanelAvatar, hudProfileAvatar })
        {
            if (av == null) continue;
            if (face != null)
            {
                av.sprite = face;
                av.type = Image.Type.Simple;
                av.preserveAspect = false;
                av.color = Color.white;
            }
            else av.color = d.jacketColor;
        }
        bool showLetter = face == null;
        if (profileAvatarText != null)
            profileAvatarText.gameObject.SetActive(showLetter);
        if (profilePanelAvatarText != null)
            profilePanelAvatarText.gameObject.SetActive(showLetter);
        if (hudProfileAvatarText != null)
            hudProfileAvatarText.gameObject.SetActive(showLetter);
        string initial = PlayerProfile.PlayerName.Length > 0
            ? PlayerProfile.PlayerName.Substring(0, 1) : "L";
        if (profileAvatarText != null) profileAvatarText.text = initial;
        if (profilePanelAvatarText != null)
            profilePanelAvatarText.text = initial;
        if (hudProfileAvatarText != null)
            hudProfileAvatarText.text = initial;
        if (lobbyNameText != null)
            lobbyNameText.text = PlayerProfile.PlayerName;
        if (profileLevelText != null)
            profileLevelText.text = "Lv. " + PlayerProfile.Level;
        if (lobbyXpFill != null)
        {
            float w = Mathf.Max(4f, 248f * PlayerProfile.LevelProgress);
            var rt = lobbyXpFill.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(w, 6f);
            rt.anchoredPosition = new Vector2(14f + w * 0.5f, 7f);
        }
        if (profileCoinsText != null)
            profileCoinsText.text = PlayerProfile.Coins.ToString();
        if (profileGemsText != null)
            profileGemsText.text = PlayerProfile.Gems.ToString();
        for (int i = 0; i < heroPortraits.Count; i++)
            if (heroPortraits[i] != null)
                heroPortraits[i].color = i == selectedCharIndex
                    ? new Color(0.25f, 0.95f, 1.10f, 1f)
                    : new Color(0.35f, 0.38f, 0.60f, 0.95f);
        for (int i = 0; i < heroSelectedMarks.Count; i++)
            if (heroSelectedMarks[i] != null)
                heroSelectedMarks[i].SetActive(
                    i == selectedCharIndex);
        for (int i = 0; i < heroPictures.Count; i++)
            if (heroPictures[i] != null)
                heroPictures[i].color = i == selectedCharIndex
                    ? Color.white
                    : new Color(0.62f, 0.62f, 0.72f, 1f);
        for (int i = 0; i < heroDots.Count; i++)
            if (heroDots[i] != null)
                heroDots[i].color = i == selectedCharIndex
                    ? AccentGold : new Color(1f, 1f, 1f, 0.35f);
        if (profileHeroLabel != null)
            profileHeroLabel.SetKey("char_" +
                d.characterName.ToLowerInvariant(),
                DisplayName(d.characterName) + "  •  " +
                (d.gender == Gender.Male ? "Male" : "Female"));
    }

    // Same code path as the Play button — the editor play test calls
    // this. Match setup (map, characters, bots) is deferred to here
    // and spread across frames behind the loading screen, so a weak
    // phone never freezes on black. Setup errors are shown on the
    // loading screen with Continue/Menu buttons instead of hanging.
    public void PressPlay()
    {
        if (menuCanvas == null || loading) return;
        // Audio starts only now, on the Play tap — the menu stays
        // silent and does no audio work on a weak phone.
        NZoneAudio.EnsureStarted();
        if (characterSelect?.Selected != null)
            PlayerProfile.NoteHeroPlayed(
                characterSelect.Selected.characterName);
        loading = true;
        loadingErrorCount = 0;
        CloseLobbyPanels();
        TeardownLobby();
        menuCanvas.SetActive(false);
        ShowLoadingError(null);
        RefreshLoadingRoster();
        if (loadingCanvas != null) loadingCanvas.SetActive(true);
        SetProgress(0f, "start");
        if (bootstrap != null)
            bootstrap.BeginMatch(selectedDifficulty, SetProgress, OnSetupDone);
        else
            OnSetupDone(new List<string>());
    }

    void OnSetupDone(List<string> errors)
    {
        loadingErrorCount = errors != null ? errors.Count : 0;
        if (loadingErrorCount == 0)
        {
            ProceedToMatch();
            return;
        }
        // Stay on the loading screen with the error visible so it can
        // be screenshotted; Continue starts the match anyway.
        ShowLoadingError(string.Join("\n", errors));
    }

    void ProceedToMatch()
    {
        try
        {
            loading = false;
            if (loadingCanvas != null) loadingCanvas.SetActive(false);
            if (hudCanvas != null) hudCanvas.SetActive(true);
            ApplyHudLayout();
            GameManager.Instance?.StartMatch(selectedDifficulty);
            var hud = HUD.Instance;
            if (hud != null)
            {
                hud.RefreshCounts(GameManager.Instance != null
                        ? GameManager.Instance.aliveCount : 6, 0);
                var player = GameObject.Find("Player");
                var health = player != null ? player.GetComponent<Health>() : null;
                if (health != null) hud.RefreshHealth(health.CurrentHealth, health.maxHealth, 0);
                var weapon = player != null ? player.GetComponent<WeaponSystem>() : null;
                if (weapon != null)
                {
                    hud.RefreshAmmo(weapon.AmmoInMag, weapon.ReserveAmmo);
                    hud.RefreshWeapon(weapon.Current.type);
                }
                var pcWalls = player != null
                    ? player.GetComponent<PlayerController>() : null;
                if (pcWalls != null) pcWalls.ResetCoverWalls();
                hud.RefreshWalls(pcWalls != null
                    ? pcWalls.coverWalls : 2);
                hud.RefreshLanguage();
            }
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            loading = true;
            if (hudCanvas != null) hudCanvas.SetActive(false);
            if (loadingCanvas != null) loadingCanvas.SetActive(true);
            ShowLoadingError("start: " + e.Message);
        }
    }

    // ---------- in-game HUD ----------

    void BuildHUD()
    {
        hudCanvas = MakeCanvas("HUDCanvasRuntime", 0);
        // Menu builds from GameBootstrap.Awake (executionOrder -100),
        // before HUD.Awake sets HUD.Instance — find the component in
        // the scene instead of relying on the singleton.
        var hud = FindObjectOfType<HUD>();
        var mobile = FindObjectOfType<MobileControls>();

        // Hurt vignette FIRST so it renders behind counters,
        // joystick and buttons; raycast off so it never blocks
        // touch. Alpha 0 until HUD.FlashHurt() / low HP.
        var vignetteGO = new GameObject("HurtVignette");
        vignetteGO.transform.SetParent(hudCanvas.transform, false);
        var vrt = vignetteGO.AddComponent<RectTransform>();
        vrt.anchorMin = Vector2.zero;
        vrt.anchorMax = Vector2.one;
        vrt.offsetMin = Vector2.zero;
        vrt.offsetMax = Vector2.zero;
        var vignette = vignetteGO.AddComponent<Image>();
        vignette.color = new Color(0.8f, 0.05f, 0.05f, 0f);
        vignette.raycastTarget = false;
        if (hud != null) hud.hurtVignette = vignette;

        // Lyly layout (2026-12-14, superseding v1.8.0 positions):
        // UPPER ROW at top-left = profile card AND alive/kills
        // counters side by side ("Profile and kill upper, map
        // under"); minimap UNDER that row on the left. Zone
        // pill TOP-CENTRE, gun/ammo/walls panel RIGHT UPPER
        // with Setting gear next below it on the right,
        // joystick BOTTOM-LEFT
        // with ONLY prone+crouch big, FIRE cluster
        // BOTTOM-RIGHT, HP BOTTOM-CENTRE.
        // Row extents (1280x720 units, centre y668): profile
        // x16-274, alive ~x286-374, kills ~x382-470, zone pill
        // ~x560-720 (no overlap, incl. narrow 4:3 test canvas);
        // minimap x16-206 y426-616 —
        // clear of joystick/prone and inside safe margins at
        // 16:9 and 20:9 (~1431x644 visible units; minimap
        // bottom is 294 below the top edge there).
        hudProfileCard = MakePanel(hudCanvas, "HudProfileCard",
            new Color(0.02f, 0.08f, 0.10f, 0.72f),
            new Vector2(0f, 1f), new Vector2(145f, -52f),
            new Vector2(258f, 84f));
        MakePanel(hudProfileCard, "HudProfileAccent", AccentGold,
            new Vector2(0f, 0.5f), new Vector2(3f, 0f),
            new Vector2(6f, 84f));
        var hudAvatarFrame = MakeCircle(hudProfileCard, "HudAvatarFrame",
            AccentGold, new Vector2(0f, 0.5f), new Vector2(40f, 0f),
            new Vector2(68f, 68f));
        var hudAvatar = MakeCircle(hudAvatarFrame, "HudAvatar",
            new Color(0.17f, 0.32f, 0.54f, 1f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(58f, 58f));
        hudProfileAvatar = hudAvatar.GetComponent<Image>();
        hudProfileAvatarText = MakeText(hudAvatar, "HudAvatarLetter", "S",
            30, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(58f, 58f));
        MakeText(hudProfileCard, "HudProfileName", "Lyly", 25, Color.white,
            new Vector2(0f, 0.5f), new Vector2(128f, 15f),
            new Vector2(88f, 40f), TextAnchor.MiddleLeft);
        MakeLocalizedLabel(hudProfileCard, "HudProfileLabel", "profile",
            18, AccentGold, new Vector2(0f, 0.5f),
            new Vector2(214f, 15f), new Vector2(72f, 34f), 23f);
        // HP inside the profile card (avatar/name/HP group);
        // the big HP bar bottom-centre stays as the main readout.
        var hudProfileHpText = MakeText(hudProfileCard,
            "HudProfileHpText", "100", 17, Color.white,
            new Vector2(0f, 0.5f), new Vector2(104f, -21f),
            new Vector2(42f, 26f));
        var hudProfileHpBg = MakePanel(hudProfileCard,
            "HudProfileHpBackground", new Color(0f, 0f, 0f, 0.55f),
            new Vector2(0f, 0.5f), new Vector2(184f, -21f),
            new Vector2(120f, 12f));
        hudProfileHpBg.GetComponent<Image>().raycastTarget = false;
        var hudProfileHpFill = MakePanel(hudProfileHpBg,
            "HudProfileHpFill", new Color(0.25f, 0.85f, 0.35f, 1f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(114f, 8f));
        var hudProfileHpImage = hudProfileHpFill.GetComponent<Image>();
        hudProfileHpImage.type = Image.Type.Filled;
        hudProfileHpImage.fillMethod = Image.FillMethod.Horizontal;
        hudProfileHpImage.fillOrigin =
            (int)Image.OriginHorizontal.Left;
        hudProfileHpImage.fillAmount = 1f;
        hudProfileHpImage.raycastTarget = false;

        // Neang 2026-12-27: "ប៊ូតុងបង្ហាញ ត្រូវកែ ទំហំ អោយធំ
        // សមល្មម តែជួរលើ" — top-row display bigger, just
        // right, ONLY the top row. Alive/kills font 20->24,
        // zone 18->22, all on the profile row centre Y (-52).
        // Weapon/ammo/walls (already 30/32/26) unchanged.
        var zone = MakeCounter(hudCanvas, "ZoneCounter", "zone", 22, 26f,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(30f, -52f),
            TextAnchor.MiddleCenter);
        // Alive/kills beside the profile card on the same
        // upper row (same centre Y), ending before the zone
        // pill; row clear at 16:9 and 20:9 (his phone).
        var alive = MakeCounter(hudCanvas, "AliveCounter", "alive", 24, 27f,
            new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(282f, -52f),
            TextAnchor.MiddleLeft);
        var kills = MakeCounter(hudCanvas, "KillCounter", "kills", 24, 27f,
            new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(412f, -52f),
            TextAnchor.MiddleLeft);

        // Setting gear: ONE fixed place (Neang 2026-12-27
        // "Setting ត្រូវដាក់មួយកន្លែង លើ ស្តាំ ឃ្លាតពី
        // អេក្រង់20%"): top row, centre at 80% of screen
        // width = inset 20% from the right edge, same centre
        // Y as the top row (-52), size 72 to match the bigger
        // top row. Anchor (0.8,1) keeps it fully on-screen at
        // 16:9 and 20:9; clear of zone pill and weapon pill.
        var settingsGO = MakeCircle(hudCanvas, "HudSettingsButton",
            ButtonDark, new Vector2(0.8f, 1f), new Vector2(0f, -52f),
            new Vector2(72f, 72f));
        MakeCircle(settingsGO, "HudSettingsRing",
            new Color(0.98f, 0.72f, 0.25f, 0.9f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(72f, 72f),
            true);
        MakeRealIcon(settingsGO, "settings",
            new Vector2(0f, 9f), 52f);
        MakeLocalizedLabel(settingsGO, "HudSettingsLabel", "settings",
            14, AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -24f), new Vector2(70f, 24f), 17f);
        hudSettingsButton = settingsGO.AddComponent<Button>();
        hudSettingsButton.targetGraphic = settingsGO.GetComponent<Image>();
        hudSettingsButton.onClick.AddListener(
            () => GameManager.Instance?.TogglePause(true));

        // Circular minimap LEFT, under the profile/counters row
        // (2D dots, no extra camera — safe on the Vivo Y21).
        // A Mask clips the terrain backdrop, zone ring and dots
        // to the disc so the square/ring mismatch is gone.
        var minimap = MakeCircle(hudCanvas, "Minimap",
            new Color(0.10f, 0.26f, 0.16f, 0.80f),
            new Vector2(0f, 1f), new Vector2(111f, -199f),
            new Vector2(190f, 190f));
        minimap.GetComponent<Image>().raycastTarget = false;
        var minimapMask = minimap.AddComponent<Mask>();
        minimapMask.showMaskGraphic = true;
        // Terrain-ish backdrop: sea corner, sand shore, rice plots,
        // village blocks and two dirt paths (all clipped to disc).
        MakeCircle(minimap, "MinimapSea",
            new Color(0.12f, 0.42f, 0.58f, 0.85f),
            new Vector2(0.5f, 0.5f), new Vector2(55f, -55f),
            new Vector2(137f, 137f))
            .GetComponent<Image>().raycastTarget = false;
        MakeCircle(minimap, "MinimapShore",
            new Color(0.88f, 0.76f, 0.50f, 0.55f),
            new Vector2(0.5f, 0.5f), new Vector2(40f, -40f),
            new Vector2(137f, 137f), true)
            .GetComponent<Image>().raycastTarget = false;
        MakeCircle(minimap, "MinimapLand",
            new Color(0.24f, 0.48f, 0.24f, 0.55f),
            new Vector2(0.5f, 0.5f), new Vector2(-21f, 18f),
            new Vector2(153f, 153f))
            .GetComponent<Image>().raycastTarget = false;
        foreach (var patch in new[] {
            new Vector4(-50f, 45f, 45f, 26f),
            new Vector4(8f, 55f, 40f, 24f),
            new Vector4(-58f, -8f, 37f, 29f) })
        {
            var rice = MakePanel(minimap, "MinimapRice",
                new Color(0.55f, 0.78f, 0.34f, 0.50f),
                new Vector2(0.5f, 0.5f),
                new Vector2(patch.x, patch.y),
                new Vector2(patch.z, patch.w));
            rice.GetComponent<Image>().raycastTarget = false;
        }
        foreach (var house in new[] {
            new Vector2(-16f, 11f), new Vector2(13f, 21f),
            new Vector2(-3f, -18f), new Vector2(29f, -5f) })
        {
            var block = MakePanel(minimap, "MinimapVillage",
                new Color(0.92f, 0.82f, 0.62f, 0.75f),
                new Vector2(0.5f, 0.5f), house, new Vector2(14f, 10f));
            block.GetComponent<Image>().raycastTarget = false;
        }
        var pathA = MakePanel(minimap, "MinimapPath",
            new Color(0.82f, 0.66f, 0.42f, 0.55f),
            new Vector2(0.5f, 0.5f), new Vector2(-5f, 3f),
            new Vector2(174f, 9f));
        pathA.GetComponent<Image>().raycastTarget = false;
        pathA.transform.localRotation = Quaternion.Euler(0f, 0f, -16f);
        var pathB = MakePanel(minimap, "MinimapPath",
            new Color(0.82f, 0.66f, 0.42f, 0.45f),
            new Vector2(0.5f, 0.5f), new Vector2(3f, 0f),
            new Vector2(9f, 164f));
        pathB.GetComponent<Image>().raycastTarget = false;
        pathB.transform.localRotation = Quaternion.Euler(0f, 0f, 10f);
        // Border rings inside the disc edge.
        MakeCircle(minimap, "MinimapBorder",
            new Color(0.98f, 0.72f, 0.25f, 0.95f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(190f, 190f), true)
            .GetComponent<Image>().raycastTarget = false;
        MakeCircle(minimap, "MinimapInnerRing",
            new Color(1f, 1f, 1f, 0.28f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(169f, 169f), true)
            .GetComponent<Image>().raycastTarget = false;
        var zoneRing = MakeCircle(minimap, "MinimapZoneRing",
            new Color(0.35f, 0.80f, 1f, 0.95f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(185f, 185f), true);
        zoneRing.GetComponent<Image>().raycastTarget = false;
        // Faint outer zone ring that stretches with the main ring.
        var zoneRingOuter = MakeCircle(zoneRing, "MinimapZoneRingOuter",
            new Color(0.35f, 0.80f, 1f, 0.35f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(185f, 185f), true);
        zoneRingOuter.GetComponent<Image>().raycastTarget = false;
        var zroRt = zoneRingOuter.GetComponent<RectTransform>();
        zroRt.anchorMin = Vector2.zero;
        zroRt.anchorMax = Vector2.one;
        zroRt.offsetMin = new Vector2(-7f, -7f);
        zroRt.offsetMax = new Vector2(7f, 7f);
        // Player arrow + dot (HUD rotates it with player yaw).
        var playerDot = new GameObject("MinimapPlayerDot");
        playerDot.transform.SetParent(minimap.transform, false);
        Rect(playerDot, new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(26f, 26f));
        MakeCircle(playerDot, "MinimapPlayerHalo",
            new Color(1f, 1f, 1f, 0.95f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(20f, 20f))
            .GetComponent<Image>().raycastTarget = false;
        MakeCircle(playerDot, "MinimapPlayerCore",
            AccentGold, new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(15f, 15f))
            .GetComponent<Image>().raycastTarget = false;
        MakeText(playerDot, "MinimapPlayerArrow", "▲", 19,
            Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(0f, 17f), new Vector2(26f, 22f));

        // Crosshair + red hit marker (gold, larger on kill).
        var crosshair = new GameObject("Crosshair");
        crosshair.transform.SetParent(hudCanvas.transform, false);
        Rect(crosshair, new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(44f, 44f));
        MakeCircle(crosshair, "CrosshairDot",
            new Color(1f, 1f, 1f, 0.92f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(6f, 6f))
            .GetComponent<Image>().raycastTarget = false;
        foreach (var tick in new[] {
            new Vector4(0f, 14f, 3f, 11f), new Vector4(0f, -14f, 3f, 11f),
            new Vector4(-14f, 0f, 11f, 3f), new Vector4(14f, 0f, 11f, 3f) })
        {
            var t = MakePanel(crosshair, "CrosshairTick",
                new Color(1f, 1f, 1f, 0.82f), new Vector2(0.5f, 0.5f),
                new Vector2(tick.x, tick.y), new Vector2(tick.z, tick.w));
            t.GetComponent<Image>().raycastTarget = false;
        }
        var hitMarker = new GameObject("HitMarker");
        hitMarker.transform.SetParent(hudCanvas.transform, false);
        Rect(hitMarker, new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(88f, 88f));
        var hitText = MakeText(hitMarker, "HitMarkerX", "✕", 64,
            new Color(1f, 0.16f, 0.10f, 1f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(88f, 88f));
        hitText.fontStyle = FontStyle.Bold;
        var hitOutline = hitText.gameObject.AddComponent<Outline>();
        hitOutline.effectColor = new Color(0.25f, 0.02f, 0.02f, 0.9f);
        hitOutline.effectDistance = new Vector2(2f, -2f);
        hitMarker.SetActive(false);

        // Red enemy dots + edge direction indicators (pooled).
        var markerLayer = new GameObject("EnemyMarkerLayer");
        markerLayer.transform.SetParent(hudCanvas.transform, false);
        Rect(markerLayer, new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(1280f, 720f));
        if (hud != null)
        {
            hud.hitMarker = hitMarker;
            hud.hitMarkerText = hitText;
            hud.enemyMarkers.Clear();
            hud.enemyMarkerDistances.Clear();
            hud.enemyMarkerNames.Clear();
            hud.enemyMarkerHpFills.Clear();
            hud.enemyMarkerHpImages.Clear();
            hud.edgeIndicators.Clear();
            for (int i = 0; i < 11; i++)
            {
                var marker = new GameObject("EnemyMarker" + (i + 1));
                marker.transform.SetParent(markerLayer.transform, false);
                // Anchor = point just above the bot's head (HUD
                // projects it, stance-aware). EVERY child sits at
                // y >= 0 so name/HP/red dot are above the head,
                // never in front of the body/face (Lyly v1.8.0).
                Rect(marker, new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(140f, 110f));
                MakeCircle(marker, "EnemyMarkerRing",
                    new Color(1f, 1f, 1f, 0.95f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 16f), new Vector2(28f, 28f), true)
                    .GetComponent<Image>().raycastTarget = false;
                MakeCircle(marker, "EnemyRedDot",
                    new Color(0.96f, 0.10f, 0.08f, 1f),
                    new Vector2(0.5f, 0.5f), new Vector2(0f, 16f),
                    new Vector2(19f, 19f))
                    .GetComponent<Image>().raycastTarget = false;
                MakeText(marker, "EnemyMarkerArrow", "▼", 16,
                    new Color(0.96f, 0.10f, 0.08f, 1f),
                    new Vector2(0.5f, 0.5f), new Vector2(0f, 2f),
                    new Vector2(24f, 18f));
                var distText = MakeText(marker, "EnemyMarkerDistance",
                    "", 15, Color.white, new Vector2(0.5f, 0.5f),
                    new Vector2(38f, 16f), new Vector2(52f, 22f),
                    TextAnchor.MiddleLeft);
                distText.fontStyle = FontStyle.Bold;
                var distOutline = distText.gameObject
                    .AddComponent<Outline>();
                distOutline.effectColor =
                    new Color(0f, 0f, 0f, 0.85f);
                distOutline.effectDistance = new Vector2(1.5f, -1.5f);
                // HP bar above the red dot (HUD fills/flashes it).
                var hpBg = MakePanel(marker, "EnemyHpBackground",
                    new Color(0f, 0f, 0f, 0.72f),
                    new Vector2(0.5f, 0.5f), new Vector2(0f, 38f),
                    new Vector2(64f, 9f));
                hpBg.GetComponent<Image>().raycastTarget = false;
                var hpFill = MakePanel(hpBg, "EnemyHpFill",
                    new Color(0.30f, 0.88f, 0.38f, 1f),
                    new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(60f, 6f));
                hpFill.GetComponent<Image>().raycastTarget = false;
                // Bot name on top, readable against sky/ground.
                var nameText = MakeText(marker, "EnemyMarkerName",
                    "", 21, Color.white, new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 60f), new Vector2(140f, 28f));
                nameText.fontStyle = FontStyle.Bold;
                var nameOutline = nameText.gameObject
                    .AddComponent<Outline>();
                nameOutline.effectColor =
                    new Color(0f, 0f, 0f, 0.90f);
                nameOutline.effectDistance = new Vector2(2f, -2f);
                marker.SetActive(false);
                hud.enemyMarkers.Add(
                    marker.GetComponent<RectTransform>());
                hud.enemyMarkerDistances.Add(distText);
                hud.enemyMarkerNames.Add(nameText);
                hud.enemyMarkerHpFills.Add(
                    hpFill.GetComponent<RectTransform>());
                hud.enemyMarkerHpImages.Add(
                    hpFill.GetComponent<Image>());

                var edge = new GameObject("EnemyEdgeIndicator" + (i + 1));
                edge.transform.SetParent(markerLayer.transform, false);
                Rect(edge, new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(50f, 60f));
                MakeCircle(edge, "EdgeRedDot",
                    new Color(0.96f, 0.10f, 0.08f, 0.92f),
                    new Vector2(0.5f, 0.5f), new Vector2(0f, -8f),
                    new Vector2(28f, 28f))
                    .GetComponent<Image>().raycastTarget = false;
                MakeText(edge, "EdgeArrow", "▲", 28,
                    new Color(0.96f, 0.10f, 0.08f, 1f),
                    new Vector2(0.5f, 0.5f), new Vector2(0f, 18f),
                    new Vector2(42f, 38f));
                edge.SetActive(false);
                hud.edgeIndicators.Add(edge.GetComponent<RectTransform>());
            }
        }

        // Pooled floating damage numbers (Lyly: hits must be
        // unmistakable). Created once here; HUD.ShowDamageNumber
        // reuses slots with no per-hit allocation.
        var damageLayer = new GameObject("DamageNumberLayer");
        damageLayer.transform.SetParent(hudCanvas.transform, false);
        Rect(damageLayer, new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(1280f, 720f));
        if (hud != null)
        {
            hud.damageNumbers.Clear();
            hud.damageNumberTexts.Clear();
            for (int i = 0; i < 12; i++)
            {
                var dmg = new GameObject("DamageNumber" + (i + 1));
                dmg.transform.SetParent(damageLayer.transform, false);
                Rect(dmg, new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(140f, 56f));
                var dmgText = MakeText(dmg, "DamageText", "",
                    36, new Color(1f, 0.92f, 0.45f, 1f),
                    new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(140f, 56f));
                dmgText.fontStyle = FontStyle.Bold;
                var dmgOutline = dmgText.gameObject
                    .AddComponent<Outline>();
                dmgOutline.effectColor =
                    new Color(0.20f, 0.05f, 0.02f, 0.95f);
                dmgOutline.effectDistance = new Vector2(2.5f, -2.5f);
                dmg.SetActive(false);
                hud.damageNumbers.Add(
                    dmg.GetComponent<RectTransform>());
                hud.damageNumberTexts.Add(dmgText);
            }
        }

        // HP at TOP centre (Neang 2026-12-16), below zone pill.
        var hpPanel = MakePanel(hudCanvas, "HpPanel",
            new Color(0.02f, 0.08f, 0.10f, 0.72f),
            new Vector2(0.5f, 1f), new Vector2(0f, -118f),
            new Vector2(400f, 68f));
        StyleRounded(hpPanel.GetComponent<Image>(),
            new Color(0.06f, 0.16f, 0.20f, 0.78f),
            new Color(0.02f, 0.07f, 0.10f, 0.78f), GoldTrim);
        var hp = MakeCounter(hpPanel, "HPCounter", "health", 24, 28f,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(14f, 15f), TextAnchor.MiddleLeft);
        var hpBarBg = MakePanel(hpPanel, "HpBarBackground",
            new Color(0f, 0f, 0f, 0.55f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -19f),
            new Vector2(364f, 16f));
        var hpBar = MakePanel(hpBarBg, "HpBarFill",
            new Color(0.25f, 0.85f, 0.35f, 1f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(358f, 12f));
        var hpBarImage = hpBar.GetComponent<Image>();
        hpBarImage.type = Image.Type.Filled;
        hpBarImage.fillMethod = Image.FillMethod.Horizontal;
        hpBarImage.fillOrigin = (int)Image.OriginHorizontal.Left;
        hpBarImage.fillAmount = 1f;
        hpBarImage.raycastTarget = false;
        // Gun panel RIGHT UPPER (Lyly: "gun right upper"):
        // weapon/ammo/wall-count stack right-aligned with a
        // 28-unit margin, fully on-screen; Setting gear below.
        var weaponCounter = MakeCounter(hudCanvas, "WeaponCounter", "weapon_ar",
            30, 36f, new Vector2(1f, 0f), new Vector2(1f, 0.5f),
            new Vector2(-28f, 560f), TextAnchor.MiddleRight);
        var ammo = MakeCounter(hudCanvas, "AmmoCounter", "ammo", 32, 38f,
            new Vector2(1f, 0f), new Vector2(1f, 0.5f), new Vector2(-28f, 505f),
            TextAnchor.MiddleRight);
        var wall = MakeCounter(hudCanvas, "WallCounter", "wall", 26, 32f,
            new Vector2(1f, 0f), new Vector2(1f, 0.5f), new Vector2(-28f, 450f),
            TextAnchor.MiddleRight);
        var reloadLabel = MakeLocalizedLabel(hudCanvas, "ReloadIndicator",
            "reload", 28, AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -170f), new Vector2(600f, 52f), 42f);
        reloadLabel.Text.transform.parent.gameObject.SetActive(false);
        if (hud != null)
        {
            hud.hpLabel = hp.label; hud.hpText = hp.value;
            hud.hpBarFill = hpBarImage;
            hud.profileHpText = hudProfileHpText;
            hud.profileHpBarFill = hudProfileHpImage;
            hud.zoneLabel = zone.label; hud.zoneText = zone.value;
            hud.aliveLabel = alive.label; hud.aliveText = alive.value;
            hud.killLabel = kills.label; hud.killText = kills.value;
            hud.ammoLabel = ammo.label; hud.ammoText = ammo.value;
            hud.wallLabel = wall.label; hud.wallText = wall.value;
            hud.weaponLabel = weaponCounter.label;
            hud.weaponText = weaponCounter.value;
            hud.reloadIndicator =
                reloadLabel.Text.transform.parent.gameObject;
            hud.minimapPanel = minimap.GetComponent<RectTransform>();
            hud.minimapPlayerDot =
                playerDot.GetComponent<RectTransform>();
            hud.minimapZoneRing = zoneRing.GetComponent<RectTransform>();
            hud.minimapBotDots.Clear();
            for (int i = 0; i < 11; i++)
            {
                var dot = MakeCircle(minimap, "MinimapBotDot" + (i + 1),
                    new Color(0.96f, 0.22f, 0.16f, 0.98f),
                    new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(13f, 13f));
                MakeCircle(dot, "MinimapBotCore",
                    Color.white, new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(5f, 5f))
                    .GetComponent<Image>().raycastTarget = false;
                dot.GetComponent<Image>().raycastTarget = false;
                hud.minimapBotDots.Add(dot.GetComponent<RectTransform>());
            }
            hud.minimapBoxDots.Clear();
            for (int i = 0; i < 5; i++)
            {
                var dot = MakePanel(minimap, "MinimapBoxDot" + (i + 1),
                    new Color(1f, 0.80f, 0.28f, 0.98f),
                    new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(14f, 14f));
                dot.transform.localRotation =
                    Quaternion.Euler(0f, 0f, 45f);
                MakeCircle(dot, "MinimapBoxCore",
                    new Color(0.35f, 0.20f, 0.05f, 1f),
                    new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(5f, 5f))
                    .GetComponent<Image>().raycastTarget = false;
                dot.GetComponent<Image>().raycastTarget = false;
                dot.SetActive(false);
                hud.minimapBoxDots.Add(dot.GetComponent<RectTransform>());
            }
            // Player arrow renders above bot/box dots.
            playerDot.transform.SetAsLastSibling();
        }
        RefreshProfile();

        // Circular joystick, bottom-left (Lyly's layout). Floating
        // origin inside a tight capture zone (MobileControls):
        // deadzone + response curve + smoothing, progressive gold
        // run ring + RUN label with hysteresis.
        var joyBase = MakeCircle(hudCanvas, "JoystickBase",
            new Color(0.03f, 0.10f, 0.12f, 0.52f),
            new Vector2(0f, 0f), new Vector2(146f, 146f),
            new Vector2(184f, 184f));
        joyBase.GetComponent<Image>().raycastTarget = false;
        var runRing = MakeCircle(joyBase, "JoystickRunRing",
            new Color(0.98f, 0.72f, 0.25f, 0.24f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(184f, 184f), true);
        runRing.GetComponent<Image>().raycastTarget = false;
        // Inner ring marks the walk -> run boundary (0.78 of the
        // 70-unit stick radius, doubled for diameter).
        MakeCircle(joyBase, "JoystickInnerRing",
            new Color(1f, 1f, 1f, 0.30f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(109f, 109f), true)
            .GetComponent<Image>().raycastTarget = false;
        var knob = MakeCircle(joyBase, "JoystickKnob",
            new Color(0.92f, 0.96f, 0.97f, 0.82f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(78f, 78f));
        knob.GetComponent<Image>().raycastTarget = false;
        MakeText(knob, "JoystickKnobMark", "✥", 30,
            new Color(0.05f, 0.16f, 0.20f, 0.85f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(78f, 78f));
        var runLabel = MakeLocalizedLabel(hudCanvas, "RunLabel", "run",
            22, AccentGold, new Vector2(0f, 0f),
            new Vector2(146f, 254f), new Vector2(140f, 40f), 31f);
        runLabel.Text.transform.parent.gameObject.SetActive(false);
        hudJoystick = joyBase;
        if (mobile != null)
        {
            mobile.joystickBase = joyBase.GetComponent<RectTransform>();
            mobile.joystickKnob = knob.GetComponent<RectTransform>();
            mobile.joystickRadius = 70f;
            mobile.runRing = runRing.GetComponent<Image>();
            mobile.runLabel = runLabel.Text.transform.parent.gameObject;
            mobile.RefreshRunVisual();
        }

        // Big round FIRE button, right side, with gold ring and
        // pressed scale/colour feedback (see Update).
        var fireGO = MakeCircle(hudCanvas, "FireButton", ButtonRed,
            new Vector2(1f, 0f), new Vector2(-124f, 136f),
            new Vector2(164f, 164f));
        MakeCircle(fireGO, "FireRing",
            new Color(0.98f, 0.72f, 0.25f, 0.95f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(164f, 164f), true)
            .GetComponent<Image>().raycastTarget = false;
        MakeRealIcon(fireGO, "fire", new Vector2(0f, 24f),
            152f);
        MakeLocalizedLabel(fireGO, "Label", "fire", 28, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -35f),
            new Vector2(140f, 50f), 38f);
        hudFireButton = fireGO;
        hudFireImage = fireGO.GetComponent<Image>();
        hudFireRect = fireGO.GetComponent<RectTransform>();
        AddHoldButton(fireGO, mobile);
        // Tidy round companions around FIRE: reload above-left,
        // wall left. No clutter over the aim area.
        var reloadGO = MakeCircle(hudCanvas, "ReloadButton", ButtonDark,
            new Vector2(1f, 0f), new Vector2(-272f, 218f),
            new Vector2(82f, 82f));
        MakeCircle(reloadGO, "HudRing",
            new Color(1f, 1f, 1f, 0.70f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(82f, 82f), true)
            .GetComponent<Image>().raycastTarget = false;
        MakeRealIcon(reloadGO, "reload",
            new Vector2(0f, 9f), 74f);
        MakeLocalizedLabel(reloadGO, "ReloadLabel", "reload", 15,
            AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -26f), new Vector2(80f, 26f), 19f);
        var reloadBtn = reloadGO.AddComponent<Button>();
        reloadBtn.targetGraphic = reloadGO.GetComponent<Image>();
        reloadBtn.onClick.AddListener(() => mobile?.OnReloadButton());
        var wallGO = MakeCircle(hudCanvas, "WallButton", ButtonDark,
            new Vector2(1f, 0f), new Vector2(-292f, 102f),
            new Vector2(82f, 82f));
        MakeCircle(wallGO, "HudRing",
            new Color(1f, 1f, 1f, 0.70f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(82f, 82f), true)
            .GetComponent<Image>().raycastTarget = false;
        MakeRealIcon(wallGO, "wall", new Vector2(0f, 9f), 66f);
        MakeLocalizedLabel(wallGO, "WallLabel", "wall", 15,
            AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -26f), new Vector2(80f, 26f), 19f);
        var wallBtn = wallGO.AddComponent<Button>();
        wallBtn.targetGraphic = wallGO.GetComponent<Image>();
        wallBtn.onClick.AddListener(() => mobile?.OnWallButton());
        // JUMP button above FIRE, right side (Neang 2026-12-16).
        var jumpGO = MakeCircle(hudCanvas, "JumpButton",
            new Color(0.05f, 0.10f, 0.18f, 0.78f),
            new Vector2(1f, 0f), new Vector2(-124f, 322f),
            new Vector2(100f, 100f));
        MakeCircle(jumpGO, "JumpRing",
            new Color(1f, 1f, 1f, 0.75f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(100f, 100f), true)
            .GetComponent<Image>().raycastTarget = false;
        MakeText(jumpGO, "JumpArrow", "^", 44, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 14f),
            new Vector2(80f, 50f));
        MakeText(jumpGO, "JumpLabel", "JUMP", 20, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -28f),
            new Vector2(90f, 30f));
        var jumpBtn = jumpGO.AddComponent<Button>();
        jumpBtn.targetGraphic = jumpGO.GetComponent<Image>();
        jumpBtn.onClick.AddListener(() => mobile?.OnJumpButton());
        // DRIVE / EXIT vehicle + BRAKE (Neang drivable batch).
        var driveGO = MakeCircle(hudCanvas, "DriveButton",
            new Color(0.45f, 0.20f, 0.85f, 0.96f),
            new Vector2(1f, 0f), new Vector2(-260f, 322f),
            new Vector2(110f, 110f));
        hudDriveLabel = MakeText(driveGO, "DriveLabel", "DRIVE", 24,
            Color.white, new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(104f, 40f));
        var driveBtn = driveGO.AddComponent<Button>();
        driveBtn.targetGraphic = driveGO.GetComponent<Image>();
        driveBtn.onClick.AddListener(() => mobile?.OnVehicleButton());
        hudDriveButton = driveGO;
        driveGO.SetActive(false);
        var brakeGO = MakeCircle(hudCanvas, "BrakeButton",
            new Color(0.85f, 0.16f, 0.12f, 0.96f),
            new Vector2(1f, 0f), new Vector2(-124f, 452f),
            new Vector2(100f, 100f));
        MakeText(brakeGO, "BrakeLabel", "BRAKE", 22, Color.white,
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(96f, 40f));
        var brakeBtn = brakeGO.AddComponent<Button>();
        brakeBtn.targetGraphic = brakeGO.GetComponent<Image>();
        var brakeTrig = brakeGO.AddComponent<UnityEngine.EventSystems.EventTrigger>();
        var bd = new UnityEngine.EventSystems.EventTrigger.Entry
            { eventID = UnityEngine.EventSystems.EventTriggerType.PointerDown };
        bd.callback.AddListener(_ => mobile?.OnBrakeDown());
        brakeTrig.triggers.Add(bd);
        var bu = new UnityEngine.EventSystems.EventTrigger.Entry
            { eventID = UnityEngine.EventSystems.EventTriggerType.PointerUp };
        bu.callback.AddListener(_ => mobile?.OnBrakeUp());
        brakeTrig.triggers.Add(bu);
        hudBrakeButton = brakeGO;
        brakeGO.SetActive(false);

        // v1.4.0 stance + snap buttons (Lyly): crouch/prone stacked
        // right of the joystick, snap above FIRE. Round, colourful,
        // active state recolours gold (see Update). Icons are drawn
        // pictograms — font glyphs read as crude letters.
        // Lyly: ONLY prone + crouch bigger, and just a bit
        // ("only two big", "a bit bigger is enough") — 112
        // units (+33%), person icons fill the buttons.
        var crouchGO = MakeCircle(hudCanvas, "CrouchButton",
            new Color(0.05f, 0.10f, 0.18f, 0.78f),
            new Vector2(0f, 0f), new Vector2(315f, 95f),
            new Vector2(112f, 112f));
        MakeCircle(crouchGO, "HudRing",
            new Color(1f, 1f, 1f, 0.70f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(112f, 112f), true)
            .GetComponent<Image>().raycastTarget = false;
        MakeRealIcon(crouchGO, "crouch", new Vector2(0f, 10f), 100f);
        MakeLocalizedLabel(crouchGO, "CrouchLabel", "crouch", 18,
            Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -40f), new Vector2(106f, 28f), 23f);
        hudCrouchImage = crouchGO.GetComponent<Image>();
        var crouchBtn = crouchGO.AddComponent<Button>();
        crouchBtn.targetGraphic = hudCrouchImage;
        crouchBtn.onClick.AddListener(() => mobile?.OnCrouchButton());
        var proneGO = MakeCircle(hudCanvas, "ProneButton",
            new Color(0.05f, 0.10f, 0.18f, 0.78f),
            new Vector2(0f, 0f), new Vector2(315f, 225f),
            new Vector2(112f, 112f));
        MakeCircle(proneGO, "HudRing",
            new Color(1f, 1f, 1f, 0.70f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(112f, 112f), true)
            .GetComponent<Image>().raycastTarget = false;
        MakeRealIcon(proneGO, "prone", new Vector2(0f, 10f), 106f);
        MakeLocalizedLabel(proneGO, "ProneLabel", "prone", 18,
            Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -40f), new Vector2(106f, 28f), 23f);
        hudProneImage = proneGO.GetComponent<Image>();
        var proneBtn = proneGO.AddComponent<Button>();
        proneBtn.targetGraphic = hudProneImage;
        proneBtn.onClick.AddListener(() => mobile?.OnProneButton());
        // Auto-run (Lyly): line-figure runner + chevrons, right
        // of crouch/prone, clear of HP panel (x440+, y<=76).
        var autoRunGO = MakeCircle(hudCanvas, "AutoRunButton",
            new Color(0.05f, 0.10f, 0.18f, 0.78f),
            new Vector2(0f, 0f), new Vector2(430f, 150f),
            new Vector2(88f, 88f));
        MakeCircle(autoRunGO, "AutoRunRing",
            new Color(1f, 1f, 1f, 0.70f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(88f, 88f), true)
            .GetComponent<Image>().raycastTarget = false;
        MakeRealIcon(autoRunGO, "autorun", new Vector2(0f, 10f), 70f);
        MakeLocalizedLabel(autoRunGO, "AutoRunLabel", "auto_run", 14,
            Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -31f), new Vector2(104f, 24f), 17f);
        hudAutoRunImage = autoRunGO.GetComponent<Image>();
        var autoRunBtn = autoRunGO.AddComponent<Button>();
        autoRunBtn.targetGraphic = hudAutoRunImage;
        autoRunBtn.onClick.AddListener(
            () => mobile?.OnAutoRunButton());
        var snapGO = MakeCircle(hudCanvas, "SnapButton",
            new Color(0.05f, 0.10f, 0.18f, 0.78f),
            new Vector2(1f, 0f), new Vector2(-258f, 342f),
            new Vector2(88f, 88f));
        MakeCircle(snapGO, "SnapRing",
            new Color(1f, 1f, 1f, 0.70f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(88f, 88f), true)
            .GetComponent<Image>().raycastTarget = false;
        MakeRealIcon(snapGO, "snap", new Vector2(0f, 10f), 68f);
        MakeLocalizedLabel(snapGO, "SnapLabel", "snap", 15,
            Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -31f), new Vector2(86f, 24f), 18f);
        hudSnapImage = snapGO.GetComponent<Image>();
        AddSnapHoldButton(snapGO, mobile);

        // Auto-detection banner (top centre, under the zone pill)
        // + scope overlay for DMR/sniper snap aim.
        var banner = MakePanel(hudCanvas, "EnemyDetectedBanner",
            new Color(0.72f, 0.10f, 0.08f, 0.92f),
            new Vector2(0.5f, 1f), new Vector2(0f, -104f),
            new Vector2(340f, 48f));
        StyleRounded(banner.GetComponent<Image>(),
            new Color(0.88f, 0.18f, 0.12f, 0.95f),
            new Color(0.55f, 0.06f, 0.05f, 0.95f), GoldTrim);
        MakeText(banner, "DetectedIcon", "!", 27, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(-142f, 0f),
            new Vector2(36f, 40f));
        MakeLocalizedLabel(banner, "DetectedLabel", "enemy_detected",
            22, Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(16f, 0f), new Vector2(292f, 42f), 30f);
        banner.SetActive(false);
        if (hud != null) hud.detectedBanner = banner;
        var lootPrompt = MakePanel(hudCanvas, "LootPrompt",
            new Color(0.10f, 0.42f, 0.24f, 0.94f),
            new Vector2(0.5f, 0f), new Vector2(0f, 118f),
            new Vector2(300f, 48f));
        StyleRounded(lootPrompt.GetComponent<Image>(),
            new Color(0.16f, 0.62f, 0.32f, 0.95f),
            new Color(0.05f, 0.32f, 0.16f, 0.95f), GoldTrim);
        MakeLocalizedLabel(lootPrompt, "LootPromptLabel", "loot",
            22, Color.white, new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(284f, 42f), 30f);
        lootPrompt.SetActive(false);
        if (hud != null) hud.lootPrompt = lootPrompt;
        var wallNotice = MakePanel(hudCanvas, "WallNotice",
            new Color(0.72f, 0.10f, 0.08f, 0.92f),
            new Vector2(0.5f, 0f), new Vector2(0f, 178f),
            new Vector2(380f, 52f));
        StyleRounded(wallNotice.GetComponent<Image>(),
            new Color(0.88f, 0.18f, 0.12f, 0.95f),
            new Color(0.55f, 0.06f, 0.05f, 0.95f), GoldTrim);
        wallNotice.GetComponent<Image>().raycastTarget = false;
        MakeLocalizedLabel(wallNotice, "WallNoticeLabel",
            "wall_empty", 24, Color.white, new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(364f, 44f), 34f);
        wallNotice.SetActive(false);
        if (hud != null) hud.wallNotice = wallNotice;
        var scope = new GameObject("ScopeOverlay");
        scope.transform.SetParent(hudCanvas.transform, false);
        var scopeRt = scope.AddComponent<RectTransform>();
        scopeRt.anchorMin = Vector2.zero; scopeRt.anchorMax = Vector2.one;
        scopeRt.offsetMin = Vector2.zero; scopeRt.offsetMax = Vector2.zero;
        var scopeShade = MakePanel(scope, "ScopeShade",
            new Color(0.01f, 0.02f, 0.03f, 0.55f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(2200f, 1300f));
        scopeShade.GetComponent<Image>().raycastTarget = false;
        var scopeRing = MakeCircle(scope, "ScopeRing",
            new Color(0.02f, 0.03f, 0.04f, 0.95f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(760f, 760f), true);
        scopeRing.GetComponent<Image>().raycastTarget = false;
        MakePanel(scope, "ScopeLineH", new Color(0f, 0f, 0f, 0.85f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(720f, 3f))
            .GetComponent<Image>().raycastTarget = false;
        MakePanel(scope, "ScopeLineV", new Color(0f, 0f, 0f, 0.85f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(3f, 720f))
            .GetComponent<Image>().raycastTarget = false;
        scope.SetActive(false);
        if (hud != null) hud.scopeOverlay = scope;

        // Diagnostics hidden in normal play (Lyly's screenshot
        // showed the line); enable only via -nzonedebug arg or
        // PlayerPrefs "nzone_debug_overlay"=1.
        debugText = MakeText(hudCanvas, "DebugOverlay", "", 11,
            new Color(1f, 1f, 1f, 0.34f),
            new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(920f, 18f));
        debugText.gameObject.SetActive(DebugOverlayEnabled);
        // Optional FPS readout (Settings toggle, default off).
        var fpsPill = MakePanel(hudCanvas, "FpsPill",
            new Color(0.02f, 0.08f, 0.10f, 0.55f),
            new Vector2(0.5f, 1f), new Vector2(0f, -104f),
            new Vector2(118f, 34f));
        fpsPill.GetComponent<Image>().raycastTarget = false;
        StyleRounded(fpsPill.GetComponent<Image>(),
            new Color(0.06f, 0.16f, 0.20f, 0.62f),
            new Color(0.02f, 0.07f, 0.10f, 0.62f),
            new Color(1f, 0.80f, 0.42f, 0.30f));
        fpsText = MakeText(fpsPill, "FpsText", "FPS 60", 19,
            Color.white, new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(112f, 32f));
        fpsPill.SetActive(false);

        // Pause / settings panel (hidden): resume, sound, vibrate,
        // language, quality, quit to menu — all bilingual.
        var pausePanel = MakePanel(hudCanvas, "PausePanel",
            new Color(0.01f, 0.05f, 0.07f, 0.88f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2000f, 1200f));
        var pauseCard = MakePanel(pausePanel, "PauseCard", PanelDark,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 580f));
        StyleRounded(pauseCard.GetComponent<Image>(),
            new Color(0.06f, 0.31f, 0.35f, 0.97f),
            new Color(0.02f, 0.14f, 0.18f, 0.97f), GoldTrim);
        MakePanel(pauseCard, "PauseAccent", AccentGold,
            new Vector2(0.5f, 1f), new Vector2(0f, -4f),
            new Vector2(720f, 8f));
        MakeLocalizedLabel(pauseCard, "PauseTitle", "settings", 44,
            Color.white, new Vector2(0.5f, 0.5f), new Vector2(0f, 232f),
            new Vector2(560f, 80f), 58f);
        MakeLocalizedButton(pauseCard, "ResumeButton", "resume", 30,
            ButtonGreen, new Vector2(0.5f, 0.5f), new Vector2(0f, 152f),
            new Vector2(340f, 76f),
            () => GameManager.Instance?.TogglePause(false), 48f);
        soundToggleButton = MakeLocalizedButton(pauseCard,
            "SoundToggleButton", "sound_on", 26, ButtonDark,
            new Vector2(0.5f, 0.5f), new Vector2(-172f, 64f),
            new Vector2(330f, 68f), ToggleSound, 42f);
        soundLabels.Add(labels[labels.Count - 1]);
        vibrateToggleButton = MakeLocalizedButton(pauseCard,
            "VibrateToggleButton", "vibrate_on", 26, ButtonDark,
            new Vector2(0.5f, 0.5f), new Vector2(172f, 64f),
            new Vector2(330f, 68f), ToggleVibrate, 42f);
        vibrateLabels.Add(labels[labels.Count - 1]);
        MakeLocalizedLabel(pauseCard, "HudLanguageLabel", "language", 25,
            Color.white, new Vector2(0.5f, 0.5f), new Vector2(-172f, -16f),
            new Vector2(300f, 48f), 36f);
        MakeLocalizedButton(pauseCard, "HudLangButton", "lang", 25,
            ButtonDark, new Vector2(0.5f, 0.5f), new Vector2(172f, -16f),
            new Vector2(330f, 68f), OpenLanguagePicker, 40f);
        MakeLocalizedLabel(pauseCard, "HudQualityLabel", "quality", 25,
            Color.white, new Vector2(0.5f, 0.5f), new Vector2(-172f, -96f),
            new Vector2(300f, 48f), 36f);
        hudQualityButtons = new Button[2];
        hudQualityButtons[0] = MakeLocalizedButton(pauseCard,
            "HudQualityLowButton", "quality_low", 24, ButtonDark,
            new Vector2(0.5f, 0.5f), new Vector2(88f, -96f),
            new Vector2(156f, 68f), () => SelectQuality(0), 38f);
        hudQualityButtons[1] = MakeLocalizedButton(pauseCard,
            "HudQualityMediumButton", "quality_medium", 24, ButtonDark,
            new Vector2(0.5f, 0.5f), new Vector2(256f, -96f),
            new Vector2(156f, 68f), () => SelectQuality(1), 38f);
        MakeLocalizedButton(pauseCard, "QuitButton", "quit", 28,
            ButtonRed, new Vector2(0.5f, 0.5f), new Vector2(0f, -188f),
            new Vector2(340f, 76f),
            () => SceneManager.LoadScene(
                SceneManager.GetActiveScene().buildIndex), 44f);
        UpdateQualityButtons();
        RefreshToggleLabels();
        pausePanel.SetActive(false);
        if (hud != null) hud.pausePanel = pausePanel;

        // Victory / defeat screen (hidden) — neon style matching
        // Neang's design: art background, code panels with REAL
        // stats/rewards, Continue (lobby) + Replay (new match).
        var endPanel = MakePanel(hudCanvas, "EndPanel",
            new Color(0.03f, 0.02f, 0.10f, 1f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400f, 800f));
        var endBgTex = Resources.Load<Texture2D>("end_bg");
        if (endBgTex != null)
        {
            var bgImg = endPanel.GetComponent<Image>();
            bgImg.sprite = Sprite.Create(endBgTex,
                new Rect(0, 0, endBgTex.width, endBgTex.height),
                new Vector2(0.5f, 0.5f));
            bgImg.color = Color.white;
        }
        var endShade = MakePanel(endPanel, "EndShade",
            new Color(0.02f, 0.01f, 0.08f, 0.30f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400f, 800f));
        endShade.GetComponent<Image>().raycastTarget = false;
        var endTitleText = MakeText(endPanel, "EndTitle", "", 72,
            new Color(0.55f, 0.97f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -118f), new Vector2(800f, 100f));
        var endTitleImageGO = new GameObject("EndTitleImage");
        endTitleImageGO.transform.SetParent(endPanel.transform, false);
        Rect(endTitleImageGO, new Vector2(0.5f, 1f), new Vector2(0f, -118f),
            new Vector2(330f, 92f));
        var endTitleImage = endTitleImageGO.AddComponent<Image>();
        endTitleImage.color = Color.white;
        endTitleImage.preserveAspect = true;
        endTitleImage.raycastTarget = false;
        endTitleImageGO.SetActive(false);
        // Left stats card.
        var statsCard = MakePanel(endPanel, "EndStatsCard",
            new Color(0.04f, 0.03f, 0.16f, 0.86f),
            new Vector2(0f, 0.5f), new Vector2(278f, 10f),
            new Vector2(350f, 330f));
        StyleRounded(statsCard.GetComponent<Image>(),
            new Color(0.10f, 0.06f, 0.30f, 0.90f),
            new Color(0.03f, 0.02f, 0.14f, 0.90f), GoldTrim);
        statsCard.GetComponent<Image>().raycastTarget = false;
        MakeLocalizedLabel(statsCard, "EndKillsLabel", "kills", 26,
            new Color(0.55f, 0.97f, 1f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 122f), new Vector2(300f, 44f), 36f);
        var endKills = MakeText(statsCard, "EndKills", "0", 64, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 62f), new Vector2(300f, 80f));
        MakeLocalizedLabel(statsCard, "EndHeadshotsLabel", "headshots", 22,
            new Color(0.80f, 0.75f, 1f), new Vector2(0.5f, 0.5f),
            new Vector2(-78f, -6f), new Vector2(190f, 40f), 30f);
        var endHeadshots = MakeText(statsCard, "EndHeadshots", "0", 28,
            Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(118f, -6f), new Vector2(90f, 42f));
        MakeLocalizedLabel(statsCard, "EndDamageLabel", "damage", 22,
            new Color(0.80f, 0.75f, 1f), new Vector2(0.5f, 0.5f),
            new Vector2(-78f, -58f), new Vector2(190f, 40f), 30f);
        var endDamage = MakeText(statsCard, "EndDamage", "0", 28,
            Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(118f, -58f), new Vector2(90f, 42f));
        var endTime = MakeText(statsCard, "EndTime", "0:00", 26,
            new Color(0.55f, 0.97f, 1f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -118f), new Vector2(300f, 42f));
        // Right rewards card.
        var rewardCard = MakePanel(endPanel, "EndRewardCard",
            new Color(0.04f, 0.03f, 0.16f, 0.86f),
            new Vector2(1f, 0.5f), new Vector2(-278f, 10f),
            new Vector2(350f, 330f));
        StyleRounded(rewardCard.GetComponent<Image>(),
            new Color(0.16f, 0.06f, 0.34f, 0.90f),
            new Color(0.05f, 0.02f, 0.16f, 0.90f), SoftTrim);
        rewardCard.GetComponent<Image>().raycastTarget = false;
        MakeLocalizedLabel(rewardCard, "EndRewardsLabel", "rewards", 26,
            new Color(0.85f, 0.65f, 1f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 122f), new Vector2(300f, 44f), 36f);
        var rewardCoins = MakeText(rewardCard, "EndRewardCoins", "", 32,
            new Color(1f, 0.85f, 0.35f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 58f), new Vector2(320f, 50f));
        var rewardXp = MakeText(rewardCard, "EndRewardXp", "", 32,
            new Color(0.55f, 0.97f, 1f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -2f), new Vector2(320f, 50f));
        var rewardGems = MakeText(rewardCard, "EndRewardGems", "", 32,
            new Color(0.85f, 0.65f, 1f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -62f), new Vector2(320f, 50f));
        // Accent bars (cyan victory / red defeat, set by HUD).
        var accentL = MakePanel(endPanel, "EndAccentL",
            new Color(0.25f, 0.95f, 1f, 0.95f),
            new Vector2(0.5f, 1f), new Vector2(-330f, -118f),
            new Vector2(180f, 6f));
        var accentR = MakePanel(endPanel, "EndAccentR",
            new Color(0.25f, 0.95f, 1f, 0.95f),
            new Vector2(0.5f, 1f), new Vector2(330f, -118f),
            new Vector2(180f, 6f));
        accentL.GetComponent<Image>().raycastTarget = false;
        accentR.GetComponent<Image>().raycastTarget = false;
        var endStats = MakeCounter(endPanel, "EndStats", "kills", 20, 24f,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, -60f),
            TextAnchor.MiddleCenter);
        var continueBtn = MakeLocalizedButton(endPanel, "ContinueButton", "continue",
            34, new Color(0.05f, 0.55f, 0.75f, 0.96f),
            new Vector2(0.5f, 0f), new Vector2(-262f, 114f), new Vector2(470f, 92f),
            () => SceneManager.LoadScene(
                SceneManager.GetActiveScene().buildIndex), 52f);
        StyleRounded(continueBtn, TealTop, TealBottom, GoldTrim);
        var replayBtn = MakeLocalizedButton(endPanel, "PlayAgainButton", "play_again",
            34, new Color(0.45f, 0.15f, 0.85f, 0.96f),
            new Vector2(0.5f, 0f), new Vector2(262f, 114f), new Vector2(470f, 92f),
            () =>
            {
                PlayerPrefs.SetInt("nzone_autostart", 1);
                PlayerPrefs.SetInt("nzone_autostart_diff",
                    (int)selectedDifficulty);
                PlayerPrefs.Save();
                SceneManager.LoadScene(
                    SceneManager.GetActiveScene().buildIndex);
            }, 52f);
        StyleRounded(replayBtn, InviteTop, InviteBottom, SoftTrim);
        endPanel.SetActive(false);
        if (hud != null)
        {
            hud.endPanel = endPanel;
            hud.endTitleText = endTitleText;
            hud.endTitleImage = endTitleImage;
            hud.endStatsLabel = endStats.label;
            hud.endStatsText = endStats.value;
            hud.endKillsText = endKills;
            hud.endHeadshotsText = endHeadshots;
            hud.endDamageText = endDamage;
            hud.endTimeText = endTime;
            hud.endRewardCoinsText = rewardCoins;
            hud.endRewardXpText = rewardXp;
            hud.endRewardGemsText = rewardGems;
            hud.endAccentImages.Clear();
            hud.endAccentImages.Add(accentL.GetComponent<Image>());
            hud.endAccentImages.Add(accentR.GetComponent<Image>());
            // Do NOT hand langButton to HUD: HUD.Awake runs after
            // this and would add a second toggle listener, making
            // the lobby language button toggle twice (= no change).
            // RefreshAllLabels already calls HUD.RefreshLanguage().
            hud.languageButton = null;
            hud.RefreshLanguage();
        }
        // Rounded corners on HUD panels/buttons too (Lyly).
        StyleRoundedPass(hudCanvas);
    }

    void ToggleSound()
    {
        NZoneAudio.SetMuted(!NZoneAudio.IsMuted);
        RefreshToggleLabels();
        // Audible confirmation when turning sound back on.
        if (!NZoneAudio.IsMuted)
            NZoneAudio.PlayPickup(Camera.main != null
                ? Camera.main.transform.position : Vector3.zero);
    }

    void ToggleVibrate()
    {
        NZoneHaptics.SetEnabled(!NZoneHaptics.IsEnabled);
        RefreshToggleLabels();
        if (NZoneHaptics.IsEnabled) NZoneHaptics.Pickup();
    }

    void RefreshToggleLabels()
    {
        foreach (var l in soundLabels)
            l.SetKey(NZoneAudio.IsMuted ? "sound_off" : "sound_on");
        StyleToggleButton(soundToggleButton, !NZoneAudio.IsMuted);
        StyleToggleButton(lobbySoundButton, !NZoneAudio.IsMuted);
        lobbySoundLabel?.SetKey(NZoneAudio.IsMuted ? "off" : "on");
        foreach (var l in vibrateLabels)
            l.SetKey(NZoneHaptics.IsEnabled ? "vibrate_on" : "vibrate_off");
        StyleToggleButton(vibrateToggleButton, NZoneHaptics.IsEnabled);
        StyleToggleButton(lobbyVibrateButton, NZoneHaptics.IsEnabled);
        lobbyVibrateLabel?.SetKey(
            NZoneHaptics.IsEnabled ? "on" : "off");
    }

    static void StyleToggleButton(Button b, bool on)
    {
        if (b == null) return;
        if (on) StyleRounded(b, TealTop, TealBottom, GoldTrim);
        else StyleRounded(b, SlateTop, SlateBottom, SoftTrim);
    }

    // Hold buttons pass the pointer id through, so only the
    // finger that pressed FIRE/snap can release it; sliding off
    // the button also releases (no stuck firing).
    static void AddSnapHoldButton(GameObject go, MobileControls mobile)
    {
        if (mobile == null) return;
        var trigger = go.AddComponent<EventTrigger>();
        var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
        down.callback.AddListener(e =>
            mobile.OnSnapDown(((PointerEventData)e).pointerId));
        trigger.triggers.Add(down);
        var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        up.callback.AddListener(e =>
            mobile.OnSnapUp(((PointerEventData)e).pointerId));
        trigger.triggers.Add(up);
        var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exit.callback.AddListener(e =>
            mobile.OnSnapUp(((PointerEventData)e).pointerId));
        trigger.triggers.Add(exit);
    }

    static void AddHoldButton(GameObject go, MobileControls mobile)
    {
        if (mobile == null) return;
        var trigger = go.AddComponent<EventTrigger>();
        var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
        down.callback.AddListener(e =>
            mobile.OnFireDown(((PointerEventData)e).pointerId));
        trigger.triggers.Add(down);
        var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        up.callback.AddListener(e =>
            mobile.OnFireUp(((PointerEventData)e).pointerId));
        trigger.triggers.Add(up);
        var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exit.callback.AddListener(e =>
            mobile.OnFireUp(((PointerEventData)e).pointerId));
        trigger.triggers.Add(exit);
    }
}


// Receives the gallery pick from NZoneActivity
// (UnitySendMessage "AvatarPicker" / "OnAvatarPicked").
public class AvatarPickerBridge : MonoBehaviour
{
    public MenuUI Menu;
    public void OnAvatarPicked(string path)
    {
        if (Menu == null) Menu = FindObjectOfType<MenuUI>();
        if (Menu != null) Menu.OnCustomAvatarPicked(path);
    }
}
