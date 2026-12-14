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
// Khmer text: legacy UI Text cannot shape Khmer complex script, so
// Khmer labels are pre-shaped sprites (see KhmerSprites). English
// uses normal Text. The EN/ខ្មែរ toggle switches both ways.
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
    public string LobbyHeroName { get; private set; } = "";
    public bool LobbyBackdropPresent =>
        lobbyStage != null && lobbyStage.transform.childCount > 10;
    public bool LobbyProfileVisible => profileButton != null &&
        profileButton.gameObject.activeInHierarchy;
    public bool LobbyShopVisible => shopButton != null &&
        shopButton.gameObject.activeInHierarchy;
    public bool LobbySettingsVisible => settingsButton != null &&
        settingsButton.gameObject.activeInHierarchy;
    public bool LobbyInviteVisible => inviteButton != null &&
        inviteButton.gameObject.activeInHierarchy;
    public string OpenLobbyPanelName => openPanelName;
    public bool LobbyHeroAnimated => lobbyHeroDriver != null &&
        lobbyHeroDriver.animator != null;
    public float LobbyHeroAnimTime => lobbyHeroDriver != null &&
        lobbyHeroDriver.animator != null
        ? lobbyHeroDriver.animator
            .GetCurrentAnimatorStateInfo(0).normalizedTime : -1f;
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
    Text progressText;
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
    Difficulty selectedDifficulty = Difficulty.Normal;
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
    Image hudFireImage;
    RectTransform hudFireRect;
    Image hudCrouchImage, hudProneImage, hudSnapImage;
    PlayerController hudPlayer;
    int lastHudStance = -1;
    bool lastHudSnapping;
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
    static readonly Color PanelDark = new Color(0.02f, 0.09f, 0.11f, 0.62f);
    static readonly Color ButtonDark = new Color(0.08f, 0.16f, 0.20f, 0.92f);
    static readonly Color ButtonGreen = new Color(0.10f, 0.62f, 0.30f, 1f);
    static readonly Color ButtonRed = new Color(0.85f, 0.28f, 0.12f, 0.92f);
    static readonly Color AccentGold = new Color(0.98f, 0.72f, 0.25f, 1f);
    // Button colour system (Lyly: "ពណ៌ប៊ូតុង" + rounded corners):
    // PLAY gold hero button, teal primary, deep slate + gold trim
    // secondary, warm coral invite, red FIRE. Gradients are baked
    // into rounded-corner sprites (see RoundedGradient).
    static readonly Color PlayTop = new Color(1.00f, 0.80f, 0.30f, 1f);
    static readonly Color PlayBottom = new Color(0.92f, 0.52f, 0.10f, 1f);
    static readonly Color TealTop = new Color(0.10f, 0.62f, 0.58f, 1f);
    static readonly Color TealBottom = new Color(0.04f, 0.38f, 0.42f, 1f);
    static readonly Color SlateTop = new Color(0.13f, 0.24f, 0.30f, 0.96f);
    static readonly Color SlateBottom = new Color(0.04f, 0.10f, 0.14f, 0.96f);
    static readonly Color InviteTop = new Color(0.98f, 0.52f, 0.28f, 1f);
    static readonly Color InviteBottom = new Color(0.82f, 0.28f, 0.22f, 1f);
    static readonly Color ShopTop = new Color(0.95f, 0.62f, 0.20f, 1f);
    static readonly Color ShopBottom = new Color(0.72f, 0.36f, 0.10f, 1f);
    static readonly Color GoldTrim = new Color(1.00f, 0.80f, 0.42f, 0.95f);
    static readonly Color SoftTrim = new Color(0.75f, 0.90f, 0.94f, 0.35f);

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
            if (Image != null)
            {
                Image.sprite = KhmerSprites.Get(key);
                if (Image.sprite != null && ImageHeight > 0f)
                {
                    float aspect = Image.sprite.rect.width /
                                   Image.sprite.rect.height;
                    float w = Mathf.Min(ImageHeight * aspect, Size.x);
                    var rt = Image.GetComponent<RectTransform>();
                    if (rt != null) rt.sizeDelta = new Vector2(w, w / aspect);
                }
            }
            Refresh();
        }

        public void Refresh()
        {
            bool km = Localization.Current == Language.Khmer &&
                      Image != null && Image.sprite != null;
            if (Image != null) Image.gameObject.SetActive(km);
            if (Text != null)
            {
                Text.gameObject.SetActive(!km);
                if (!km) Text.text = EnglishText ?? Localization.GetEnglish(Key);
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
        if (FindObjectOfType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }
        // Each section guarded: even if HUD/loading construction hit
        // a problem, the menu itself must still appear.
        try { BuildMenu(); BuildLobbyPanels(); StyleRoundedPass(menuCanvas); }
        catch (Exception e) { Debug.LogException(e); }
        try { BuildHUD(); if (hudCanvas != null) hudCanvas.SetActive(false); }
        catch (Exception e) { Debug.LogException(e); }
        try { BuildLoading(); StyleRoundedPass(loadingCanvas);
              if (loadingCanvas != null) loadingCanvas.SetActive(false); }
        catch (Exception e) { Debug.LogException(e); }
        RefreshAllLabels();
        // Lobby 3D stage loads AFTER the UI's first frames so the
        // lobby UI is on screen immediately even on the Vivo Y21.
        StartCoroutine(BuildLobbyStage());
    }

    void Update()
    {
        UpdatePanelAnimation();
        UpdateDebugOverlay();
        if (MenuVisible && lobbyHero != null)
        {
            // Slow turntable sway: hero stays mostly facing camera.
            lobbyTime += Time.unscaledDeltaTime;
            lobbyHero.transform.localRotation = Quaternion.Euler(
                0f, 198f + Mathf.Sin(lobbyTime * 0.25f) * 9f, 0f);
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
                 hudPlayer.IsSnapping != lastHudSnapping))
            {
                lastHudStance = (int)hudPlayer.Stance;
                lastHudSnapping = hudPlayer.IsSnapping;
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
            if (hudFireButton != null && hudFireRect != null)
            {
                bool fireHeld = MobileControls.FireHeld;
                float target = fireHeld ? 0.92f : 1f;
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
        progressText.text = $"{Mathf.RoundToInt(progressValue * 100f)}%{dots}" +
            (stall > 3f ? $"  ({stall:0}s)" : "");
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

    void BuildLoading()
    {
        loadingCanvas = MakeCanvas("LoadingCanvas", 30);
        var loadBg = MakePanel(loadingCanvas, "Background",
            new Color(0.02f, 0.07f, 0.09f, 1f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2000f, 1200f));
        StyleRounded(loadBg.GetComponent<Image>(),
            new Color(0.10f, 0.22f, 0.28f), new Color(0.02f, 0.06f, 0.09f),
            new Color(0f, 0f, 0f, 0f));
        var loadCard = MakePanel(loadingCanvas, "LoadingCard",
            new Color(0.03f, 0.10f, 0.13f, 0.92f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -40f),
            new Vector2(880f, 560f));
        StyleRounded(loadCard.GetComponent<Image>(),
            new Color(0.05f, 0.30f, 0.34f, 0.96f),
            new Color(0.02f, 0.11f, 0.16f, 0.96f), GoldTrim);
        MakePanel(loadingCanvas, "AccentBar", AccentGold,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 168f), new Vector2(420f, 5f));
        MakeText(loadingCanvas, "Title", "N ZONE", 56, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 110f), new Vector2(700f, 90f));
        MakeLocalizedLabel(loadingCanvas, "LoadingLabel", "loading", 32, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(700f, 64f), 46f);
        progressText = MakeText(loadingCanvas, "ProgressText", "0%", 26,
            new Color(0.9f, 0.9f, 0.9f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -45f), new Vector2(700f, 40f));
        stepLabel = MakeLocalizedLabel(loadingCanvas, "StepLabel", "step_start",
            24, AccentGold, new Vector2(0.5f, 0.5f), new Vector2(0f, -88f),
            new Vector2(500f, 40f), 34f);
        var errLabel = MakeLocalizedLabel(loadingCanvas, "ErrorTitle", "error", 30,
            new Color(1f, 0.45f, 0.4f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -115f), new Vector2(500f, 48f), 40f);
        errorTitle = errLabel.Text.transform.parent.gameObject;
        errorText = MakeText(loadingCanvas, "ErrorText", "", 22,
            new Color(1f, 0.6f, 0.55f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -200f), new Vector2(1050f, 110f));
        continueButton = MakeLocalizedButton(loadingCanvas, "ContinueButton", "continue",
            30, ButtonGreen, new Vector2(0.5f, 0.5f), new Vector2(-175f, -300f),
            new Vector2(300f, 80f), ProceedToMatch, 48f);
        menuButton = MakeLocalizedButton(loadingCanvas, "MenuButton", "menu",
            30, ButtonDark, new Vector2(0.5f, 0.5f), new Vector2(175f, -300f),
            new Vector2(300f, 80f), BackToMenu, 44f);
        ShowLoadingError(null);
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
        image.sprite = KhmerSprites.Get(key);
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
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var labelGO = new GameObject("KhmerLabel");
        labelGO.transform.SetParent(container.transform, false);
        var label = labelGO.AddComponent<Image>();
        label.sprite = KhmerSprites.Get(key);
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
        MakeText(profileButton.gameObject, "ProfileName", "Lyly", 27,
            Color.white, new Vector2(0f, 0.5f), new Vector2(132f, 16f),
            new Vector2(104f, 36f), TextAnchor.MiddleLeft);
        MakeLocalizedLabel(profileButton.gameObject, "ProfileLabel", "profile",
            17, AccentGold, new Vector2(0f, 0.5f), new Vector2(132f, -18f),
            new Vector2(104f, 30f), 23f);
        profileLevelText = MakeText(profileButton.gameObject, "ProfileLevel",
            "Lv. 1", 20, AccentGold, new Vector2(1f, 0.5f),
            new Vector2(-40f, 0f), new Vector2(72f, 34f));

        // Currency counters (display values; tap opens the shop).
        var coinsBtn = MakePanelButton(menuCanvas, "CoinsButton",
            ButtonDark, new Vector2(0f, 1f), new Vector2(368f, -42f),
            new Vector2(144f, 52f), () => OpenLobbyPanel("shop"));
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
            new Vector2(132f, 52f), () => OpenLobbyPanel("shop"));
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

        // N ZONE title, right of the counters (reference layout).
        MakeText(menuCanvas, "TitleShadow", "N ZONE", 42,
            new Color(0f, 0f, 0f, 0.55f),
            new Vector2(0.5f, 1f), new Vector2(63f, -31f), new Vector2(300f, 54f));
        MakeText(menuCanvas, "TitleGlow", "N ZONE", 42,
            new Color(0.98f, 0.62f, 0.18f, 0.45f),
            new Vector2(0.5f, 1f), new Vector2(60f, -25f), new Vector2(300f, 54f));
        MakeText(menuCanvas, "Title", "N ZONE", 42,
            new Color(1f, 0.96f, 0.88f),
            new Vector2(0.5f, 1f), new Vector2(60f, -28f), new Vector2(300f, 54f));
        MakeLocalizedLabel(menuCanvas, "Subtitle", "subtitle", 16, AccentGold,
            new Vector2(0.5f, 1f), new Vector2(60f, -66f),
            new Vector2(340f, 28f), 22f);

        // TOP-RIGHT icon buttons: friends, mail, shop, settings,
        // language. Mail/friends open the invite panel (honest
        // Coming Soon inside); shop/settings open their panels.
        var friendsBtn = MakeIconTopButton("FriendsButton", "friends", "☺",
            -404f, () => OpenLobbyPanel("invite"));
        StyleRounded(friendsBtn, TealTop, TealBottom, SoftTrim);
        var mailBtn = MakeIconTopButton("MailButton", "mail", "✉",
            -320f, () => OpenLobbyPanel("invite"));
        StyleRounded(mailBtn, SlateTop, SlateBottom, SoftTrim);
        MakeCircle(mailBtn.gameObject, "MailDot",
            new Color(0.92f, 0.30f, 0.22f), new Vector2(1f, 1f),
            new Vector2(-10f, -10f), new Vector2(16f, 16f))
            .GetComponent<Image>().raycastTarget = false;
        shopButton = MakeIconTopButton("ShopButton", "shop", "◆",
            -236f, () => OpenLobbyPanel("shop"));
        StyleRounded(shopButton, ShopTop, ShopBottom, GoldTrim);
        settingsButton = MakeIconTopButton("SettingsButton", "settings", "⚙",
            -152f, () => OpenLobbyPanel("settings"));
        StyleRounded(settingsButton, SlateTop, SlateBottom, SoftTrim);
        langButton = MakeLocalizedButton(menuCanvas, "LangButton", "lang", 20,
            ButtonDark, new Vector2(1f, 1f), new Vector2(-50f, -42f),
            new Vector2(92f, 64f), ToggleLanguage, 31f);
        StyleRounded(langButton, TealTop, TealBottom, SoftTrim);

        // TOP-LEFT event banner (original N Zone welcome card).
        var banner = MakePanelButton(menuCanvas, "EventBanner",
            ButtonDark, new Vector2(0f, 1f), new Vector2(158f, -150f),
            new Vector2(300f, 104f), () => OpenLobbyPanel("shop"));
        StyleRounded(banner,
            new Color(0.85f, 0.45f, 0.14f, 0.96f),
            new Color(0.52f, 0.16f, 0.10f, 0.96f), GoldTrim);
        MakeCircle(banner.gameObject, "BannerBadge", AccentGold,
            new Vector2(0f, 0.5f), new Vector2(48f, 0f),
            new Vector2(72f, 72f)).GetComponent<Image>().raycastTarget = false;
        MakeText(banner.gameObject, "BannerStar", "★", 40,
            new Color(0.45f, 0.22f, 0.02f), new Vector2(0f, 0.5f),
            new Vector2(48f, 0f), new Vector2(72f, 72f));
        MakeLocalizedLabel(banner.gameObject, "BannerTitle", "new_player",
            27, Color.white, new Vector2(0f, 0.5f), new Vector2(196f, 20f),
            new Vector2(196f, 44f), 38f);
        MakeLocalizedLabel(banner.gameObject, "BannerBody", "subtitle",
            15, new Color(1f, 0.90f, 0.72f), new Vector2(0f, 0.5f),
            new Vector2(196f, -22f), new Vector2(196f, 34f), 21f);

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
        charLabel = MakeLocalizedLabel(menuCanvas, "CharName", "char_sokha", 28,
            AccentGold, new Vector2(0.5f, 0f), new Vector2(0f, 104f),
            new Vector2(330f, 42f), 37f);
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

        // BOTTOM-LEFT: wardrobe + preset shortcuts above invite.
        var wardrobeBtn = MakeLocalizedButton(menuCanvas, "WardrobeButton",
            "wardrobe", 21, ButtonDark, new Vector2(0f, 0f),
            new Vector2(86f, 118f), new Vector2(156f, 56f),
            () => OpenLobbyPanel("shop"), 34f);
        StyleRounded(wardrobeBtn,
            new Color(0.42f, 0.26f, 0.62f, 0.96f),
            new Color(0.22f, 0.12f, 0.38f, 0.96f), GoldTrim);
        MakeRealIcon(wardrobeBtn.gameObject, "wardrobe",
            new Vector2(-56f, 0f), 48f);
        var presetBtn = MakeLocalizedButton(menuCanvas, "PresetButton",
            "preset", 21, ButtonDark, new Vector2(0f, 0f),
            new Vector2(254f, 118f), new Vector2(156f, 56f),
            () => OpenLobbyPanel("settings"), 34f);
        StyleRounded(presetBtn, TealTop, TealBottom, SoftTrim);
        MakeRealIcon(presetBtn.gameObject, "preset",
            new Vector2(-56f, 0f), 48f);
        inviteButton = MakeLocalizedButton(menuCanvas, "InviteFriendsButton",
            "invite_friends", 25, InviteBottom,
            new Vector2(0f, 0f), new Vector2(164f, 48f),
            new Vector2(312f, 72f), () => OpenLobbyPanel("invite"), 42f);
        StyleRounded(inviteButton, InviteTop, InviteBottom, GoldTrim);
        MakeRealIcon(inviteButton.gameObject, "invite",
            new Vector2(-126f, 0f), 62f);

        // BOTTOM-RIGHT stack: missions card, mode card, big PLAY.
        var missions = MakePanelButton(menuCanvas, "MissionsCard",
            ButtonDark, new Vector2(1f, 0f), new Vector2(-182f, 272f),
            new Vector2(348f, 84f), () => OpenLobbyPanel("profile"));
        StyleRounded(missions,
            new Color(0.48f, 0.24f, 0.58f, 0.94f),
            new Color(0.24f, 0.10f, 0.34f, 0.94f), GoldTrim);
        MakeLocalizedLabel(missions.gameObject, "MissionsTitle", "missions",
            19, AccentGold, new Vector2(0f, 1f), new Vector2(92f, -20f),
            new Vector2(168f, 32f), 27f);
        MakeLocalizedLabel(missions.gameObject, "MissionsBody", "mission_daily",
            18, Color.white, new Vector2(0f, 0.5f), new Vector2(118f, -4f),
            new Vector2(220f, 34f), 26f);
        var missionBar = MakePanel(missions.gameObject, "MissionBar",
            new Color(0f, 0f, 0f, 0.45f), new Vector2(0f, 0f),
            new Vector2(118f, 16f), new Vector2(200f, 10f));
        missionBar.GetComponent<Image>().raycastTarget = false;
        var missionFill = MakePanel(missions.gameObject, "MissionFill",
            AccentGold, new Vector2(0f, 0f), new Vector2(52f, 16f),
            new Vector2(68f, 10f));
        missionFill.GetComponent<Image>().raycastTarget = false;
        MakeCircle(missions.gameObject, "MissionReward", AccentGold,
            new Vector2(1f, 0.5f), new Vector2(-38f, 0f),
            new Vector2(44f, 44f)).GetComponent<Image>().raycastTarget = false;
        MakeText(missions.gameObject, "MissionRewardMark", "C", 22,
            new Color(0.35f, 0.20f, 0.02f), new Vector2(1f, 0.5f),
            new Vector2(-38f, 0f), new Vector2(44f, 44f));

        var modeCard = MakePanel(menuCanvas, "ModeCard",
            new Color(0.05f, 0.14f, 0.20f, 0.92f),
            new Vector2(1f, 0f), new Vector2(-182f, 168f),
            new Vector2(348f, 120f));
        modeCard.GetComponent<Image>().raycastTarget = false;
        StyleRounded(modeCard.GetComponent<Image>(),
            new Color(0.16f, 0.30f, 0.62f, 0.94f),
            new Color(0.08f, 0.14f, 0.38f, 0.94f), GoldTrim);
        MakeLocalizedLabel(modeCard, "ModeTitle", "mode_solo", 23,
            Color.white, new Vector2(0.5f, 1f), new Vector2(-52f, -22f),
            new Vector2(240f, 38f), 32f);
        MakeText(modeCard, "ModeMap", "PHNOM", 19, AccentGold,
            new Vector2(1f, 1f), new Vector2(-52f, -22f),
            new Vector2(96f, 34f));
        MakeLocalizedLabel(modeCard, "DifficultyLabel", "difficulty", 15,
            new Color(0.85f, 0.90f, 1f), new Vector2(0f, 1f),
            new Vector2(58f, -52f), new Vector2(104f, 26f), 21f);
        difficultyButtons = new Button[3];
        difficultyButtons[0] = MakeLocalizedButton(modeCard, "DiffEasy", "easy",
            20, ButtonDark, new Vector2(0.5f, 0f), new Vector2(-112f, 30f),
            new Vector2(104f, 46f), () => SelectDifficulty(Difficulty.Easy), 32f);
        difficultyButtons[1] = MakeLocalizedButton(modeCard, "DiffNormal", "normal",
            20, ButtonDark, new Vector2(0.5f, 0f), new Vector2(0f, 30f),
            new Vector2(112f, 46f), () => SelectDifficulty(Difficulty.Normal), 32f);
        difficultyButtons[2] = MakeLocalizedButton(modeCard, "DiffHard", "hard",
            20, ButtonDark, new Vector2(0.5f, 0f), new Vector2(112f, 30f),
            new Vector2(104f, 46f), () => SelectDifficulty(Difficulty.Hard), 32f);
        UpdateDifficultyButtons();

        var playBtn = MakeLocalizedButton(menuCanvas, "PlayButton", "play", 48,
            PlayBottom, new Vector2(1f, 0f), new Vector2(-182f, 52f),
            new Vector2(348f, 88f), PressPlay, 62f);
        StyleRounded(playBtn, PlayTop, PlayBottom,
            new Color(1f, 0.92f, 0.62f, 1f));
        playLabel = labels[labels.Count - 1];
        // Dark label on the gold PLAY button for readability.
        if (playLabel.Text != null)
            playLabel.Text.color = new Color(0.20f, 0.10f, 0.02f);
        if (playLabel.Image != null)
            playLabel.Image.color = new Color(0.20f, 0.10f, 0.02f);
        RefreshProfile();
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
        MakeRealIcon(btn.gameObject, key, new Vector2(0f, 11f),
            54f);
        MakeLocalizedLabel(btn.gameObject, "Label", key, 14, Color.white,
            new Vector2(0.5f, 0f), new Vector2(0f, 13f),
            new Vector2(74f, 24f), 19f);
        return btn;
    }

    // ---------- lobby panels: profile / shop / settings / invite ----------

    void BuildLobbyPanels()
    {
        BuildProfilePanel();
        BuildShopPanel();
        BuildSettingsPanel();
        BuildInvitePanel();
        CloseLobbyPanels();
    }

    GameObject MakeLobbyPanel(string name, string titleKey)
    {
        var dim = MakePanel(menuCanvas, name + "Dim",
            new Color(0f, 0f, 0f, 0.58f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(2000f, 1200f));
        var panel = MakePanel(dim, name,
            new Color(0.025f, 0.10f, 0.13f, 0.98f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 510f));
        // Lyly "មានពណ៌" (colourful): each panel its own harmonious
        // accent hue — profile teal, shop amber, settings violet,
        // invite coral — rounded gradient + gold trim.
        Color pTop, pBottom;
        switch (name)
        {
            case "shop":
                pTop = new Color(0.36f, 0.21f, 0.06f, 0.98f);
                pBottom = new Color(0.17f, 0.09f, 0.03f, 0.98f); break;
            case "settings":
                pTop = new Color(0.23f, 0.16f, 0.40f, 0.98f);
                pBottom = new Color(0.10f, 0.07f, 0.21f, 0.98f); break;
            case "invite":
                pTop = new Color(0.40f, 0.17f, 0.12f, 0.98f);
                pBottom = new Color(0.19f, 0.07f, 0.06f, 0.98f); break;
            default: // profile teal
                pTop = new Color(0.06f, 0.31f, 0.35f, 0.98f);
                pBottom = new Color(0.02f, 0.14f, 0.18f, 0.98f); break;
        }
        StyleRounded(panel.GetComponent<Image>(), pTop, pBottom, GoldTrim);
        // Accent header band under the title.
        var band = MakePanel(panel, "PanelAccentBand", AccentGold,
            new Vector2(0.5f, 1f), new Vector2(0f, -86f),
            new Vector2(720f, 5f));
        StyleRounded(band.GetComponent<Image>(),
            new Color(1f, 0.82f, 0.40f), new Color(0.92f, 0.55f, 0.14f),
            new Color(0f, 0f, 0f, 0f));
        MakeLocalizedLabel(panel, "PanelTitle", titleKey, 36, Color.white,
            new Vector2(0.5f, 1f), new Vector2(-36f, -48f),
            new Vector2(560f, 60f), 47f);
        var closeBtn = MakeLocalizedButton(panel, "CloseButton", "close", 22,
            ButtonRed, new Vector2(1f, 1f), new Vector2(-76f, -48f),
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

    void BuildProfilePanel()
    {
        var panel = MakeLobbyPanel("profile", "profile");
        var frame = MakePanel(panel, "ProfileAvatarFrame", AccentGold,
            new Vector2(0f, 0.5f), new Vector2(132f, 58f),
            new Vector2(148f, 148f));
        var avatar = MakePanel(frame, "ProfileAvatar",
            new Color(0.17f, 0.32f, 0.54f, 1f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(136f, 136f));
        profilePanelAvatar = avatar.GetComponent<Image>();
        profilePanelAvatarText = MakeText(avatar, "ProfileAvatarLetter", "S", 68, Color.white,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(136f, 136f));
        MakeText(panel, "ProfileName", "Lyly", 42, Color.white,
            new Vector2(0f, 0.5f), new Vector2(350f, 112f),
            new Vector2(250f, 60f), TextAnchor.MiddleLeft);
        MakeLocalizedLabel(panel, "ProfileLevelLabel", "level", 24,
            AccentGold, new Vector2(0f, 0.5f), new Vector2(305f, 58f),
            new Vector2(150f, 42f), 34f);
        MakeText(panel, "ProfileLevelValue", "1", 30, Color.white,
            new Vector2(0f, 0.5f), new Vector2(430f, 58f),
            new Vector2(70f, 48f), TextAnchor.MiddleLeft);
        MakeLocalizedLabel(panel, "SelectedHeroLabel", "selected_hero", 23,
            new Color(0.82f, 0.94f, 0.96f),
            new Vector2(0f, 0.5f), new Vector2(350f, 4f),
            new Vector2(250f, 42f), 32f);
        profileHeroLabel = MakeLocalizedLabel(panel, "ProfileHero", "char_sokha",
            30, AccentGold, new Vector2(0f, 0.5f), new Vector2(350f, -48f),
            new Vector2(250f, 56f), 42f);
        MakeStat(panel, "matches", "0", -272f);
        MakeStat(panel, "wins", "0", 0f);
        MakeStat(panel, "kills", "0", 272f);
        MakeLocalizedLabel(panel, "ProfileCoinsLabel", "coins", 24,
            AccentGold, new Vector2(0.5f, 0f), new Vector2(-70f, 36f),
            new Vector2(180f, 42f), 34f);
        MakeText(panel, "ProfileCoinsValue",
            PlayerPrefs.GetInt("nzone_coins", 0).ToString(), 28, Color.white,
            new Vector2(0.5f, 0f), new Vector2(70f, 36f),
            new Vector2(120f, 48f), TextAnchor.MiddleLeft);
    }

    void MakeStat(GameObject panel, string key, string value, float x)
    {
        var stat = MakePanel(panel, "Stat_" + key,
            new Color(0.06f, 0.17f, 0.21f, 1f),
            new Vector2(0.5f, 0f), new Vector2(x, 116f),
            new Vector2(232f, 88f));
        StyleRounded(stat.GetComponent<Image>(),
            new Color(0.08f, 0.34f, 0.38f), new Color(0.03f, 0.17f, 0.21f),
            GoldTrim);
        MakeText(panel, "StatValue_" + key, value, 36, Color.white,
            new Vector2(0.5f, 0f), new Vector2(x, 138f),
            new Vector2(214f, 50f));
        MakeLocalizedLabel(panel, "StatLabel_" + key, key, 21, AccentGold,
            new Vector2(0.5f, 0f), new Vector2(x, 94f),
            new Vector2(214f, 38f), 30f);
    }

    void BuildShopPanel()
    {
        var panel = MakeLobbyPanel("shop", "shop");
        string[] keys = { "item_sokha_gold", "item_vannak_jungle",
            "item_dara", "item_coins", "item_remove_ads" };
        string[] icons = { "S", "V", "D", "500", "AD" };
        Color[] colours = {
            new Color(0.78f, 0.52f, 0.12f), new Color(0.24f, 0.46f, 0.24f),
            new Color(0.42f, 0.28f, 0.58f), new Color(0.82f, 0.62f, 0.14f),
            new Color(0.16f, 0.42f, 0.58f) };
        for (int i = 0; i < keys.Length; i++)
        {
            float x = -272f + (i % 3) * 272f;
            float y = i < 3 ? 48f : -128f;
            if (i >= 3) x = -136f + (i - 3) * 272f;
            var card = MakePanel(panel, "ShopCard_" + keys[i],
                new Color(0.06f, 0.17f, 0.21f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(x, y),
                new Vector2(250f, 156f));
            StyleRounded(card.GetComponent<Image>(),
                Color.Lerp(colours[i], Color.black, 0.45f),
                Color.Lerp(colours[i], Color.black, 0.72f),
                new Color(colours[i].r, colours[i].g, colours[i].b, 0.85f));
            MakePanel(card, "ShopIcon", colours[i],
                new Vector2(0.5f, 1f), new Vector2(0f, -38f),
                new Vector2(84f, 56f));
            MakeText(card, "ShopIconText", icons[i], icons[i].Length > 1 ? 24 : 36,
                Color.white, new Vector2(0.5f, 1f), new Vector2(0f, -38f),
                new Vector2(84f, 56f));
            MakeLocalizedLabel(card, "ShopItem", keys[i], 22, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -16f),
                new Vector2(234f, 46f), 33f);
            MakeLocalizedLabel(card, "ShopState", "coming_soon", 19,
                AccentGold, new Vector2(0.5f, 0f), new Vector2(0f, 23f),
                new Vector2(220f, 36f), 29f);
        }
    }

    void BuildSettingsPanel()
    {
        var panel = MakeLobbyPanel("settings", "settings");
        lobbySoundButton = MakeLocalizedButton(panel, "SettingSoundButton",
            "sound_on", 27, ButtonDark, new Vector2(0.5f, 0.5f),
            new Vector2(-182f, 108f), new Vector2(324f, 64f),
            ToggleSound, 44f);
        soundLabels.Add(labels[labels.Count - 1]);
        lobbyVibrateButton = MakeLocalizedButton(panel, "SettingVibrateButton",
            "vibrate_on", 27, ButtonDark, new Vector2(0.5f, 0.5f),
            new Vector2(182f, 108f), new Vector2(324f, 64f),
            ToggleVibrate, 44f);
        vibrateLabels.Add(labels[labels.Count - 1]);

        MakeLocalizedLabel(panel, "LanguageLabel", "language", 26, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(-182f, 24f),
            new Vector2(300f, 48f), 38f);
        MakeLocalizedButton(panel, "SettingLangButton", "lang", 25, ButtonDark,
            new Vector2(0.5f, 0.5f), new Vector2(182f, 24f),
            new Vector2(324f, 62f), ToggleLanguage, 40f);

        MakeLocalizedLabel(panel, "QualityLabel", "quality", 26, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(-182f, -60f),
            new Vector2(300f, 48f), 38f);
        qualityButtons = new Button[2];
        qualityButtons[0] = MakeLocalizedButton(panel, "QualityLowButton",
            "quality_low", 25, ButtonDark, new Vector2(0.5f, 0.5f),
            new Vector2(98f, -60f), new Vector2(156f, 62f),
            () => SelectQuality(0), 40f);
        qualityButtons[1] = MakeLocalizedButton(panel, "QualityMediumButton",
            "quality_medium", 25, ButtonDark, new Vector2(0.5f, 0.5f),
            new Vector2(266f, -60f), new Vector2(156f, 62f),
            () => SelectQuality(1), 40f);
        UpdateQualityButtons();
        RefreshToggleLabels();
    }

    void BuildInvitePanel()
    {
        var panel = MakeLobbyPanel("invite", "invite_friends");
        MakeText(panel, "InviteIcon", "+", 84, AccentGold,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 82f),
            new Vector2(150f, 118f));
        MakeLocalizedLabel(panel, "InviteBody", "invite_body", 30, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -8f),
            new Vector2(680f, 60f), 46f);
        MakeLocalizedLabel(panel, "InviteSoon", "coming_soon", 27,
            AccentGold, new Vector2(0.5f, 0.5f), new Vector2(0f, -76f),
            new Vector2(500f, 54f), 40f);
        MakeLocalizedButton(panel, "InviteCloseButton", "close", 27,
            ButtonGreen, new Vector2(0.5f, 0f), new Vector2(0f, 52f),
            new Vector2(268f, 64f), CloseLobbyPanels, 42f);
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
            cam.backgroundColor = new Color(0.98f, 0.70f, 0.50f, 1f);
        }
        BuildLobbyHero();
        yield return null;
        BuildLobbyBackdropA();
        yield return null;
        BuildLobbyBackdropB();
        LobbyReady = true;
    }

    void BuildLobbyHero()
    {
        if (lobbyStage == null || characterSelect == null ||
            characterSelect.Selected == null) return;
        if (lobbyHero != null) Destroy(lobbyHero);
        var data = characterSelect.Selected;
        lobbyHero = HeroFactory.Build(data, "LobbyHero_" + data.characterName, true);
        lobbyHero.transform.SetParent(lobbyStage.transform, false);
        // Hero large centre-stage in front of the glowing arch.
        lobbyHero.transform.localPosition = new Vector3(0f, 0.02f, 2.30f);
        lobbyHero.transform.localRotation = Quaternion.Euler(0f, 194f, 0f);
        lobbyHero.transform.localScale = Vector3.one * 1.14f;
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
                            Mathf.Min(clone.GetFloat("_Fill") + 0.34f, 0.54f));
                    warmMats[mats[i]] = clone;
                }
                mats[i] = clone;
            }
            rend.sharedMaterials = mats;
        }
        LobbyHeroName = data.characterName;
        lobbyHeroDriver = lobbyHero.GetComponent<HeroAnimatorDriver>();
        if (lobbyHeroDriver != null && lobbyHeroDriver.animator != null)
            lobbyHeroDriver.animator.SetFloat("Speed", 0f); // AimIdle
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
        // Golden-hour Phnom vista: sunset sky + sun glow, layered
        // fogged ridges, village silhouettes, warm plaza stage.
        // Everything carries the lobby _Warmth grade (see shaders).
        LobbyPart("LobbySky", MeshGen.Sphere(150f, 24, 12),
            new Vector3(0f, 0f, 30f), Vector3.one, "sky", Color.white,
            NZMatKind.Sky);
        // Big low sun glow left of the hero + warm core.
        LobbyPart("LobbySun", MeshGen.Quad(70f, 70f),
            new Vector3(-38f, 13f, 105f), Vector3.one, "sunGlow",
            new Color(1f, 0.72f, 0.42f, 0.95f), NZMatKind.Transparent,
            Quaternion.Euler(0f, 180f, 0f));
        LobbyPart("LobbySunCore", MeshGen.Quad(26f, 26f),
            new Vector3(-38f, 13f, 104f), Vector3.one, "sunGlow",
            new Color(1f, 0.88f, 0.62f, 1f), NZMatKind.Transparent,
            Quaternion.Euler(0f, 180f, 0f));
        // Ground: warm meadow rolling to the horizon.
        LobbyPart("LobbyGround", MeshGen.Quad(160f, 110f),
            new Vector3(0f, -0.02f, 34f), Vector3.one, "grass",
            new Color(0.84f, 0.96f, 0.68f), NZMatKind.Diffuse,
            Quaternion.Euler(-90f, 0f, 0f), new Vector2(30f, 22f));
        // Dirt path from camera to the plaza, worn centre.
        LobbyPart("LobbyPath", MeshGen.Quad(2.6f, 26f),
            new Vector3(0f, 0.015f, 8f), Vector3.one, "dirt",
            new Color(1.05f, 0.92f, 0.76f), NZMatKind.Diffuse,
            Quaternion.Euler(-90f, 0f, 0f), new Vector2(1f, 9f));
        // Reflective-look arena floor (fake gloss, no real-time
        // reflection): deep slate-violet plaza discs so the arch
        // glow and hero pop, concentric emissive-look rings, and
        // elongated warm reflection streaks running from the arch
        // toward the camera under the hero.
        LobbyPart("LobbyPlaza", MeshGen.Disc(4.10f, 40),
            new Vector3(0f, 0.03f, 2.05f), Vector3.one, "stone",
            new Color(0.30f, 0.30f, 0.44f), NZMatKind.Diffuse,
            null, new Vector2(4.5f, 4.5f));
        LobbyPart("LobbyPlazaRing", MeshGen.Torus(3.80f, 0.040f),
            new Vector3(0f, 0.055f, 2.05f), new Vector3(1f, 0.45f, 1f),
            "fabric", new Color(1.20f, 0.78f, 0.36f));
        LobbyPart("LobbyPlazaInner", MeshGen.Disc(1.85f, 36),
            new Vector3(0f, 0.04f, 2.05f), Vector3.one, "stone",
            new Color(0.42f, 0.42f, 0.58f), NZMatKind.Diffuse,
            null, new Vector2(2.2f, 2.2f));
        LobbyPart("LobbyPlazaRingInner", MeshGen.Torus(1.80f, 0.028f),
            new Vector3(0f, 0.055f, 2.05f), new Vector3(1f, 0.45f, 1f),
            "fabric", new Color(1.15f, 0.70f, 0.40f));
        LobbyPart("LobbyGlow", MeshGen.Quad(4.6f, 4.6f),
            new Vector3(0f, 0.045f, 2.05f), Vector3.one, "sunGlow",
            new Color(1f, 0.74f, 0.44f, 0.30f), NZMatKind.Transparent,
            Quaternion.Euler(-90f, 0f, 0f));
        // Reflection streaks: arch glow smeared toward camera.
        LobbyPart("LobbyReflectCentre", MeshGen.Quad(1.15f, 4.6f),
            new Vector3(0f, 0.050f, 2.35f), Vector3.one, "sunGlow",
            new Color(1f, 0.72f, 0.42f, 0.42f), NZMatKind.Transparent,
            Quaternion.Euler(-90f, 0f, 0f));
        LobbyPart("LobbyReflectLeft", MeshGen.Quad(0.42f, 3.6f),
            new Vector3(-1.55f, 0.050f, 2.55f), Vector3.one, "sunGlow",
            new Color(0.85f, 0.62f, 0.95f, 0.30f), NZMatKind.Transparent,
            Quaternion.Euler(-90f, 0f, 0f));
        LobbyPart("LobbyReflectRight", MeshGen.Quad(0.42f, 3.6f),
            new Vector3(1.55f, 0.050f, 2.55f), Vector3.one, "sunGlow",
            new Color(0.85f, 0.62f, 0.95f, 0.30f), NZMatKind.Transparent,
            Quaternion.Euler(-90f, 0f, 0f));
        // Hero reflection smear + contact shadow.
        LobbyPart("LobbyHeroReflect", MeshGen.Quad(0.85f, 1.9f),
            new Vector3(0f, 0.052f, 1.05f), Vector3.one, "blobShadow",
            new Color(0.10f, 0.08f, 0.16f, 0.30f), NZMatKind.Transparent,
            Quaternion.Euler(-90f, 0f, 0f));
        LobbyPart("LobbyContactShadow", MeshGen.Quad(1.35f, 1.35f),
            new Vector3(0.12f, 0.058f, 1.92f), Vector3.one, "blobShadow",
            new Color(0.06f, 0.04f, 0.08f, 0.42f), NZMatKind.Transparent,
            Quaternion.Euler(-90f, 0f, 0f));
        for (int i = 0; i < 16; i++)
        {
            float a = i / 16f * Mathf.PI * 2f;
            LobbyPart("LobbyStone", MeshGen.SoftBox(0.95f, 0.16f, 0.46f),
                new Vector3(Mathf.Cos(a) * 3.55f, 0.08f,
                            2.05f + Mathf.Sin(a) * 3.55f),
                Vector3.one, "stone",
                i % 2 == 0 ? new Color(1.02f, 0.92f, 0.80f)
                           : new Color(0.90f, 0.82f, 0.72f),
                NZMatKind.Diffuse, Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f));
        }
        BuildLobbyArch();
        // Layered ridges: near dark teal-green, far peach-fogged.
        LobbyPart("LobbyRidgeFar", MeshGen.Sphere(1f, 20, 12),
            new Vector3(-34f, -6f, 88f), new Vector3(52f, 17f, 22f),
            "distantHill", new Color(0.72f, 0.62f, 0.60f),
            NZMatKind.Diffuse, null, new Vector2(6f, 2f));
        LobbyPart("LobbyRidgeFar", MeshGen.Sphere(1f, 20, 12),
            new Vector3(38f, -7f, 95f), new Vector3(58f, 19f, 24f),
            "distantHill", new Color(0.68f, 0.60f, 0.60f),
            NZMatKind.Diffuse, null, new Vector2(6f, 2f));
        LobbyPart("LobbyHill", MeshGen.Sphere(1f, 20, 12),
            new Vector3(-20f, -3.5f, 48f), new Vector3(30f, 10f, 16f),
            "distantHill", new Color(0.34f, 0.56f, 0.44f),
            NZMatKind.Diffuse, null, new Vector2(6f, 2f));
        LobbyPart("LobbyHill", MeshGen.Sphere(1f, 20, 12),
            new Vector3(23f, -4f, 54f), new Vector3(35f, 12f, 18f),
            "distantHill", new Color(0.30f, 0.52f, 0.42f),
            NZMatKind.Diffuse, null, new Vector2(6f, 2f));
        LobbyPart("LobbyHillCentre", MeshGen.Sphere(1f, 20, 12),
            new Vector3(2f, -5f, 66f), new Vector3(34f, 11f, 16f),
            "distantHill", new Color(0.42f, 0.58f, 0.48f),
            NZMatKind.Diffuse, null, new Vector2(6f, 2f));
        // Village silhouettes with glowing windows, both sides.
        LobbyHouse(new Vector3(-9.5f, 0f, 19f), 28f, "wallPlaster",
                   new Color(1.06f, 0.94f, 0.80f), "roofTile");
        LobbyHouse(new Vector3(10.5f, 0f, 21f), -24f, "wood",
                   new Color(1.0f, 0.86f, 0.72f), "thatch");
        LobbyHouse(new Vector3(-16f, 0f, 30f), 14f, "wood",
                   new Color(0.95f, 0.84f, 0.70f), "thatch");
        LobbyHouse(new Vector3(17f, 0f, 33f), -16f, "wallPlaster",
                   new Color(1.0f, 0.90f, 0.78f), "roofTile");
        LobbyHouse(new Vector3(-6f, 0f, 34f), 6f, "wood",
                   new Color(0.92f, 0.82f, 0.70f), "thatch");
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
        lobbyHeroDriver = null;
        var cam = Camera.main;
        if (cam != null)
        {
            cam.transform.localPosition = new Vector3(0f, 2.6f, -6.5f);
            cam.transform.localRotation = Quaternion.identity;
            cam.backgroundColor = new Color(0.74f, 0.85f, 0.92f, 1f);
        }
    }

    public void CycleCharacter(int dir)
    {
        if (characterSelect == null || characterSelect.characters.Count == 0) return;
        selectedCharIndex = (selectedCharIndex + dir + characterSelect.characters.Count)
            % characterSelect.characters.Count;
        characterSelect.Select(selectedCharIndex);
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

    public void RefreshAllLabels()
    {
        foreach (var label in labels) label.Refresh();
        RefreshToggleLabels();
        RefreshCharName();
        if (HUD.Instance != null) HUD.Instance.RefreshLanguage();
    }

    void RefreshCharName()
    {
        if (charLabel == null || characterSelect == null || characterSelect.Selected == null)
            return;
        var d = characterSelect.Selected;
        string key = "char_" + d.characterName.ToLowerInvariant();
        string english = d.characterName + "  •  " +
            (d.gender == Gender.Male ? "Male" : "Female");
        charLabel.SetKey(key, english);
        RefreshProfile();
    }

    void RefreshProfile()
    {
        if (characterSelect == null || characterSelect.Selected == null) return;
        var d = characterSelect.Selected;
        if (profileAvatar != null) profileAvatar.color = d.jacketColor;
        if (profilePanelAvatar != null)
            profilePanelAvatar.color = d.jacketColor;
        if (hudProfileAvatar != null)
            hudProfileAvatar.color = d.jacketColor;
        string initial = d.characterName.Substring(0, 1);
        if (profileAvatarText != null) profileAvatarText.text = initial;
        if (profilePanelAvatarText != null)
            profilePanelAvatarText.text = initial;
        if (hudProfileAvatarText != null)
            hudProfileAvatarText.text = initial;
        if (profileLevelText != null)
            profileLevelText.text = "Lv. " +
                Mathf.Max(1, PlayerPrefs.GetInt("nzone_level", 1));
        if (profileCoinsText != null)
            profileCoinsText.text = PlayerPrefs.GetInt("nzone_coins", 0).ToString();
        if (profileGemsText != null)
            profileGemsText.text = PlayerPrefs.GetInt("nzone_gems", 0).ToString();
        if (profileHeroLabel != null)
            profileHeroLabel.SetKey("char_" +
                d.characterName.ToLowerInvariant(),
                d.characterName + "  •  " +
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
        loading = true;
        loadingErrorCount = 0;
        CloseLobbyPanels();
        TeardownLobby();
        menuCanvas.SetActive(false);
        ShowLoadingError(null);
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
                hud.RefreshWalls(2);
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

        // Lyly's v1.8.0 layout (annotated screenshot 2026-12-14:
        // "change the positions, buttons bigger"): minimap +
        // alive/kills TOP-LEFT, zone pill TOP-CENTRE, profile +
        // settings TOP-RIGHT, joystick BOTTOM-LEFT with ONLY
        // prone+crouch buttons big (Lyly: "only two big"), FIRE
        // cluster BOTTOM-RIGHT at normal size, HP BOTTOM-CENTRE.
        // Everything
        // inside safe margins at 16:9 and 20:9 (canvas units
        // 1280x720 down to ~1431x644).
        hudProfileCard = MakePanel(hudCanvas, "HudProfileCard",
            new Color(0.02f, 0.08f, 0.10f, 0.72f),
            new Vector2(1f, 1f), new Vector2(-178f, -52f),
            new Vector2(300f, 84f));
        MakePanel(hudProfileCard, "HudProfileAccent", AccentGold,
            new Vector2(0f, 0.5f), new Vector2(3f, 0f),
            new Vector2(6f, 84f));
        var hudAvatarFrame = MakeCircle(hudProfileCard, "HudAvatarFrame",
            AccentGold, new Vector2(0f, 0.5f), new Vector2(44f, 0f),
            new Vector2(72f, 72f));
        var hudAvatar = MakeCircle(hudAvatarFrame, "HudAvatar",
            new Color(0.17f, 0.32f, 0.54f, 1f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(62f, 62f));
        hudProfileAvatar = hudAvatar.GetComponent<Image>();
        hudProfileAvatarText = MakeText(hudAvatar, "HudAvatarLetter", "S",
            32, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(62f, 62f));
        MakeText(hudProfileCard, "HudProfileName", "Lyly", 27, Color.white,
            new Vector2(0f, 0.5f), new Vector2(140f, 0f),
            new Vector2(104f, 40f), TextAnchor.MiddleLeft);
        MakeLocalizedLabel(hudProfileCard, "HudProfileLabel", "profile",
            19, AccentGold, new Vector2(0f, 0.5f),
            new Vector2(238f, 0f), new Vector2(88f, 34f), 26f);

        var zone = MakeCounter(hudCanvas, "ZoneCounter", "zone", 28, 34f,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -42f),
            TextAnchor.MiddleCenter);
        // Alive/kills beside the top-left minimap (Lyly's arrow).
        var alive = MakeCounter(hudCanvas, "AliveCounter", "alive", 26, 32f,
            new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(218f, -54f),
            TextAnchor.MiddleLeft);
        var kills = MakeCounter(hudCanvas, "KillCounter", "kills", 26, 32f,
            new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(218f, -108f),
            TextAnchor.MiddleLeft);

        // Settings (gear) top-right: opens pause/settings panel.
        var settingsGO = MakeCircle(hudCanvas, "HudSettingsButton",
            ButtonDark, new Vector2(1f, 1f), new Vector2(-368f, -52f),
            new Vector2(64f, 64f));
        MakeCircle(settingsGO, "HudSettingsRing",
            new Color(0.98f, 0.72f, 0.25f, 0.9f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 64f),
            true);
        MakeRealIcon(settingsGO, "settings",
            new Vector2(0f, 8f), 46f);
        MakeLocalizedLabel(settingsGO, "HudSettingsLabel", "settings",
            13, AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -21f), new Vector2(62f, 22f), 16f);
        hudSettingsButton = settingsGO.AddComponent<Button>();
        hudSettingsButton.targetGraphic = settingsGO.GetComponent<Image>();
        hudSettingsButton.onClick.AddListener(
            () => GameManager.Instance?.TogglePause(true));

        // Circular minimap TOP-LEFT (Lyly's arrow; 2D dots,
        // no extra camera — safe on the Vivo Y21). A Mask clips the
        // terrain backdrop, zone ring and dots to the disc so the
        // square/ring mismatch is gone.
        var minimap = MakeCircle(hudCanvas, "Minimap",
            new Color(0.10f, 0.26f, 0.16f, 0.80f),
            new Vector2(0f, 1f), new Vector2(111f, -111f),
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

        // HP bottom-centre (Lyly v1.8.0): big bar + counter,
        // clear of profile (top-right) and both thumb clusters.
        var hpPanel = MakePanel(hudCanvas, "HpPanel",
            new Color(0.02f, 0.08f, 0.10f, 0.72f),
            new Vector2(0.5f, 0f), new Vector2(0f, 42f),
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
        // Weapon/ammo/wall-count stack above FIRE, right-aligned
        // with a 28-unit margin so nothing clips the screen edge
        // (Lyly's screenshot had it cut off).
        var weaponCounter = MakeCounter(hudCanvas, "WeaponCounter", "weapon_ar",
            30, 36f, new Vector2(1f, 0f), new Vector2(1f, 0.5f),
            new Vector2(-28f, 532f), TextAnchor.MiddleRight);
        var ammo = MakeCounter(hudCanvas, "AmmoCounter", "ammo", 32, 38f,
            new Vector2(1f, 0f), new Vector2(1f, 0.5f), new Vector2(-28f, 480f),
            TextAnchor.MiddleRight);
        var wall = MakeCounter(hudCanvas, "WallCounter", "wall", 26, 32f,
            new Vector2(1f, 0f), new Vector2(1f, 0.5f), new Vector2(-28f, 430f),
            TextAnchor.MiddleRight);
        var reloadLabel = MakeLocalizedLabel(hudCanvas, "ReloadIndicator",
            "reload", 28, AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -170f), new Vector2(600f, 52f), 42f);
        reloadLabel.Text.transform.parent.gameObject.SetActive(false);
        if (hud != null)
        {
            hud.hpLabel = hp.label; hud.hpText = hp.value;
            hud.hpBarFill = hpBarImage;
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
        MakeRealIcon(wallGO, "wall", new Vector2(0f, 9f), 66f);
        MakeLocalizedLabel(wallGO, "WallLabel", "wall", 15,
            AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -26f), new Vector2(80f, 26f), 19f);
        var wallBtn = wallGO.AddComponent<Button>();
        wallBtn.targetGraphic = wallGO.GetComponent<Image>();
        wallBtn.onClick.AddListener(() => mobile?.OnWallButton());

        // v1.4.0 stance + snap buttons (Lyly): crouch/prone stacked
        // right of the joystick, snap above FIRE. Round, colourful,
        // active state recolours gold (see Update). Icons are drawn
        // pictograms — font glyphs read as crude letters.
        // Lyly: ONLY prone + crouch bigger, and just a bit
        // ("only two big", "a bit bigger is enough") — 112
        // units (+33%), person icons fill the buttons.
        var crouchGO = MakeCircle(hudCanvas, "CrouchButton",
            new Color(0.08f, 0.48f, 0.50f, 0.94f),
            new Vector2(0f, 0f), new Vector2(315f, 95f),
            new Vector2(112f, 112f));
        MakeRealIcon(crouchGO, "crouch", new Vector2(0f, 10f), 100f);
        MakeLocalizedLabel(crouchGO, "CrouchLabel", "crouch", 18,
            Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -40f), new Vector2(106f, 28f), 23f);
        hudCrouchImage = crouchGO.GetComponent<Image>();
        var crouchBtn = crouchGO.AddComponent<Button>();
        crouchBtn.targetGraphic = hudCrouchImage;
        crouchBtn.onClick.AddListener(() => mobile?.OnCrouchButton());
        var proneGO = MakeCircle(hudCanvas, "ProneButton",
            new Color(0.38f, 0.30f, 0.72f, 0.94f),
            new Vector2(0f, 0f), new Vector2(315f, 225f),
            new Vector2(112f, 112f));
        MakeRealIcon(proneGO, "prone", new Vector2(0f, 10f), 106f);
        MakeLocalizedLabel(proneGO, "ProneLabel", "prone", 18,
            Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -40f), new Vector2(106f, 28f), 23f);
        hudProneImage = proneGO.GetComponent<Image>();
        var proneBtn = proneGO.AddComponent<Button>();
        proneBtn.targetGraphic = hudProneImage;
        proneBtn.onClick.AddListener(() => mobile?.OnProneButton());
        var snapGO = MakeCircle(hudCanvas, "SnapButton",
            new Color(0.92f, 0.58f, 0.10f, 0.94f),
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
            new Vector2(330f, 68f), ToggleLanguage, 40f);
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

        // Victory / defeat panel (hidden).
        var endPanel = MakePanel(hudCanvas, "EndPanel",
            new Color(0.01f, 0.05f, 0.07f, 0.82f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2000f, 1200f));
        var endCard = MakePanel(endPanel, "EndCard",
            new Color(0.03f, 0.10f, 0.13f, 0.96f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 430f));
        StyleRounded(endCard.GetComponent<Image>(),
            new Color(0.38f, 0.24f, 0.07f, 0.97f),
            new Color(0.16f, 0.09f, 0.03f, 0.97f), GoldTrim);
        var endTitleText = MakeText(endPanel, "EndTitle", "", 56, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 82f), new Vector2(580f, 86f));
        var endTitleImageGO = new GameObject("EndTitleImage");
        endTitleImageGO.transform.SetParent(endPanel.transform, false);
        Rect(endTitleImageGO, new Vector2(0.5f, 0.5f), new Vector2(0f, 82f),
            new Vector2(580f, 72f));
        var endTitleImage = endTitleImageGO.AddComponent<Image>();
        endTitleImage.color = Color.white;
        endTitleImage.preserveAspect = true;
        endTitleImage.raycastTarget = false;
        endTitleImageGO.SetActive(false);
        var endStats = MakeCounter(endPanel, "EndStats", "kills", 28, 34f,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f),
            TextAnchor.MiddleCenter);
        MakeLocalizedButton(endPanel, "PlayAgainButton", "play_again", 30, ButtonGreen,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -84f), new Vector2(300f, 80f),
            () => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex), 48f);
        endPanel.SetActive(false);
        if (hud != null)
        {
            hud.endPanel = endPanel;
            hud.endTitleText = endTitleText;
            hud.endTitleImage = endTitleImage;
            hud.endStatsLabel = endStats.label;
            hud.endStatsText = endStats.value;
            // HUD's language button: HUD.Awake already ran (the button
            // was null then, so its own listener was never added). The
            // menu button toggles via ToggleLanguage, so just hand it over.
            hud.languageButton = langButton;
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
        foreach (var l in vibrateLabels)
            l.SetKey(NZoneHaptics.IsEnabled ? "vibrate_on" : "vibrate_off");
        StyleToggleButton(vibrateToggleButton, NZoneHaptics.IsEnabled);
        StyleToggleButton(lobbyVibrateButton, NZoneHaptics.IsEnabled);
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
