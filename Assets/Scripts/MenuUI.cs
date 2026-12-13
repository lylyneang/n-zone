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
    public bool LobbyHeroAnimated => lobbyHero != null &&
        lobbyHero.GetComponent<HeroAnimatorDriver>()?.animator != null;
    public float LobbyHeroAnimTime => lobbyHero != null &&
        lobbyHero.GetComponent<HeroAnimatorDriver>()?.animator != null
        ? lobbyHero.GetComponent<HeroAnimatorDriver>().animator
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
    float lobbyTime;
    Button profileButton;
    Button shopButton;
    Button settingsButton;
    Button inviteButton;
    Image profileAvatar;
    Text profileAvatarText;
    Text profileLevelText;
    Text profileCoinsText;
    LocalizedLabel profileHeroLabel;
    readonly Dictionary<string, GameObject> lobbyPanels =
        new Dictionary<string, GameObject>();
    string openPanelName = "";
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
    Image hudCrouchImage, hudProneImage, hudSnapImage;
    PlayerController hudPlayer;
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
    Font Font => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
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
            if (hudPlayer != null)
            {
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
            if (hudFireButton != null)
            {
                float target = MobileControls.FireHeld ? 0.92f : 1f;
                var rt = hudFireButton.GetComponent<RectTransform>();
                float cur = rt.localScale.x;
                float next = Mathf.Lerp(cur, target,
                    1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
                rt.localScale = new Vector3(next, next, 1f);
                if (hudFireImage != null)
                    hudFireImage.color = MobileControls.FireHeld
                        ? new Color(1f, 0.42f, 0.16f, 0.98f) : ButtonRed;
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

    // Tiny diagnostics line on the HUD (camera/player position, HP,
    // renderer count, ground shader, fps). If anything renders
    // wrong on a phone again, one screenshot shows the state.
    void UpdateDebugOverlay()
    {
        if (debugText == null || hudCanvas == null || !hudCanvas.activeSelf) return;
        debugTimer -= Time.unscaledDeltaTime;
        if (debugTimer > 0f) return;
        debugTimer = 0.5f;
        var cam = Camera.main;
        var player = GameObject.Find("Player");
        var health = player != null ? player.GetComponent<Health>() : null;
        var ground = GameObject.Find("Ground");
        var gr = ground != null ? ground.GetComponent<Renderer>() : null;
        string shader = gr != null && gr.sharedMaterial != null && gr.sharedMaterial.shader != null
            ? gr.sharedMaterial.shader.name : "none";
        int renderers = FindObjectsOfType<Renderer>().Length;
        float fps = Time.unscaledDeltaTime > 0f ? 1f / Time.unscaledDeltaTime : 0f;
        debugText.text =
            $"cam {(cam != null ? cam.transform.position.ToString("0.0") : "?")} " +
            $"py {(player != null ? player.transform.position.y : 0f):0.00} " +
            $"hp {(health != null ? health.CurrentHealth : -1)} " +
            $"rend {renderers} shader {shader} fps {fps:0}";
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

    // ---------- main menu ----------

    // Lyly's specified lobby layout (original N Zone design):
    // TOP profile + shop + setting, CENTRE animated selected hero
    // on the Phnom stage, BOTTOM invite friends + difficulty + PLAY.
    // UI builds instantly; the 3D stage is deferred behind it.
    void BuildMenu()
    {
        menuCanvas = MakeCanvas("MenuCanvas", 20);
        selectedQuality = Mathf.Clamp(
            PlayerPrefs.GetInt("nzone_quality", 0), 0, 1);
        ApplyQuality(selectedQuality, true);

        // Translucent dusk chrome with rounded gradient panels;
        // centre stays open for the hero and the golden vista.
        var topBar = MakePanel(menuCanvas, "TopBar",
            new Color(0.02f, 0.08f, 0.11f, 0.66f),
            new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(2000f, 116f));
        StyleRounded(topBar.GetComponent<Image>(),
            new Color(0.05f, 0.14f, 0.18f, 0.72f),
            new Color(0.01f, 0.05f, 0.08f, 0.60f),
            new Color(1f, 0.80f, 0.42f, 0.55f));
        MakePanel(menuCanvas, "TopAccent", AccentGold,
            new Vector2(0.5f, 1f), new Vector2(0f, -118f), new Vector2(2000f, 3f));
        var bottomShade = MakePanel(menuCanvas, "BottomShade",
            new Color(0.015f, 0.06f, 0.08f, 0.50f),
            new Vector2(0.5f, 0f), new Vector2(0f, 62f), new Vector2(2000f, 124f));
        StyleRounded(bottomShade.GetComponent<Image>(),
            new Color(0.02f, 0.07f, 0.10f, 0.34f),
            new Color(0.01f, 0.04f, 0.07f, 0.66f),
            new Color(1f, 0.80f, 0.42f, 0.35f));

        // TOP-LEFT: profile card (avatar, name, level, coins).
        profileButton = MakePanelButton(menuCanvas, "ProfileButton",
            ButtonDark, new Vector2(0f, 1f), new Vector2(176f, -58f),
            new Vector2(332f, 92f), () => OpenLobbyPanel("profile"));
        StyleRounded(profileButton, SlateTop, SlateBottom, GoldTrim);
        var avatarFrame = MakePanel(profileButton.gameObject, "AvatarFrame",
            AccentGold, new Vector2(0f, 0.5f), new Vector2(48f, 0f),
            new Vector2(76f, 76f));
        StyleRounded(avatarFrame.GetComponent<Image>(),
            new Color(1f, 0.84f, 0.45f), new Color(0.85f, 0.55f, 0.16f),
            GoldTrim);
        profileAvatar = MakePanel(avatarFrame, "Avatar",
            new Color(0.17f, 0.32f, 0.54f, 1f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(68f, 68f))
            .GetComponent<Image>();
        StyleRounded(profileAvatar, new Color(0.20f, 0.38f, 0.62f),
            new Color(0.10f, 0.20f, 0.38f), SoftTrim);
        profileAvatarText = MakeText(avatarFrame, "AvatarLetter", "S", 38,
            Color.white, new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(68f, 68f));
        MakeText(profileButton.gameObject, "ProfileName", "Lyly", 30,
            Color.white, new Vector2(0f, 0.5f), new Vector2(151f, 20f),
            new Vector2(110f, 42f), TextAnchor.MiddleLeft);
        MakeLocalizedLabel(profileButton.gameObject, "ProfileLabel", "profile",
            19, AccentGold, new Vector2(0f, 0.5f), new Vector2(151f, -22f),
            new Vector2(110f, 34f), 26f);
        profileLevelText = MakeText(profileButton.gameObject, "ProfileLevel",
            "Lv. 1", 21, Color.white, new Vector2(1f, 0.5f),
            new Vector2(-48f, 20f), new Vector2(82f, 36f));
        MakeCircle(profileButton.gameObject, "CoinDot", AccentGold,
            new Vector2(1f, 0.5f), new Vector2(-82f, -22f),
            new Vector2(20f, 20f));
        profileCoinsText = MakeText(profileButton.gameObject, "ProfileCoins",
            "0", 21, Color.white, new Vector2(1f, 0.5f),
            new Vector2(-38f, -22f), new Vector2(64f, 36f),
            TextAnchor.MiddleLeft);

        // Centre title.
        MakeText(menuCanvas, "TitleShadow", "N ZONE", 54,
            new Color(0f, 0f, 0f, 0.55f),
            new Vector2(0.5f, 1f), new Vector2(3f, -43f), new Vector2(380f, 72f));
        MakeText(menuCanvas, "TitleGlow", "N ZONE", 54,
            new Color(0.98f, 0.62f, 0.18f, 0.45f),
            new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(380f, 72f));
        MakeText(menuCanvas, "Title", "N ZONE", 54,
            new Color(1f, 0.96f, 0.88f),
            new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(380f, 72f));
        MakeLocalizedLabel(menuCanvas, "Subtitle", "subtitle", 19, AccentGold,
            new Vector2(0.5f, 1f), new Vector2(0f, -88f),
            new Vector2(430f, 34f), 26f);

        // TOP-RIGHT: shop, setting, language.
        shopButton = MakeTopButton("ShopButton", "shop", "◆",
            new Vector2(-332f, -58f), ShopBottom,
            () => OpenLobbyPanel("shop"));
        StyleRounded(shopButton, ShopTop, ShopBottom, GoldTrim);
        settingsButton = MakeTopButton("SettingsButton", "settings", "⚙",
            new Vector2(-184f, -58f), ButtonDark,
            () => OpenLobbyPanel("settings"));
        StyleRounded(settingsButton, SlateTop, SlateBottom, SoftTrim);
        langButton = MakeLocalizedButton(menuCanvas, "LangButton", "lang", 21,
            ButtonDark, new Vector2(1f, 1f), new Vector2(-58f, -58f),
            new Vector2(104f, 76f), ToggleLanguage, 34f);
        StyleRounded(langButton, TealTop, TealBottom, SoftTrim);

        // CENTRE hero identity + cycling arrows flanking the hero.
        var heroPill = MakePanel(menuCanvas, "HeroNamePill",
            new Color(0.015f, 0.07f, 0.09f, 0.72f),
            new Vector2(0.5f, 0f), new Vector2(0f, 176f),
            new Vector2(390f, 76f));
        StyleRounded(heroPill.GetComponent<Image>(),
            new Color(0.06f, 0.16f, 0.20f, 0.78f),
            new Color(0.02f, 0.07f, 0.10f, 0.78f), GoldTrim);
        MakeLocalizedLabel(menuCanvas, "CharLabel", "select", 18,
            new Color(0.82f, 0.94f, 0.96f),
            new Vector2(0.5f, 0f), new Vector2(0f, 196f),
            new Vector2(360f, 30f), 24f);
        charLabel = MakeLocalizedLabel(menuCanvas, "CharName", "char_sokha", 31,
            AccentGold, new Vector2(0.5f, 0f), new Vector2(0f, 158f),
            new Vector2(360f, 52f), 42f);
        var prevBtn = MakeButton(menuCanvas, "CharPrev", "‹", 48, ButtonDark,
            new Vector2(0.5f, 0.5f), new Vector2(-300f, -34f),
            new Vector2(68f, 92f), () => CycleCharacter(-1));
        StyleRounded(prevBtn,
            new Color(0.10f, 0.22f, 0.28f, 0.82f),
            new Color(0.03f, 0.09f, 0.13f, 0.82f), GoldTrim);
        var nextBtn = MakeButton(menuCanvas, "CharNext", "›", 48, ButtonDark,
            new Vector2(0.5f, 0.5f), new Vector2(300f, -34f),
            new Vector2(68f, 92f), () => CycleCharacter(1));
        StyleRounded(nextBtn,
            new Color(0.10f, 0.22f, 0.28f, 0.82f),
            new Color(0.03f, 0.09f, 0.13f, 0.82f), GoldTrim);

        // BOTTOM-LEFT: invite friends (prominent, per Lyly).
        inviteButton = MakeLocalizedButton(menuCanvas, "InviteFriendsButton",
            "invite_friends", 27, InviteBottom,
            new Vector2(0f, 0f), new Vector2(190f, 62f),
            new Vector2(348f, 86f), () => OpenLobbyPanel("invite"), 46f);
        StyleRounded(inviteButton, InviteTop, InviteBottom, GoldTrim);
        MakeText(inviteButton.gameObject, "InviteIcon", "+", 42, Color.white,
            new Vector2(0f, 0.5f), new Vector2(34f, 2f),
            new Vector2(52f, 62f));

        // BOTTOM-CENTRE: difficulty.
        MakeLocalizedLabel(menuCanvas, "DiffLabel", "difficulty", 19,
            Color.white, new Vector2(0.5f, 0f), new Vector2(-42f, 112f),
            new Vector2(300f, 32f), 26f);
        difficultyButtons = new Button[3];
        difficultyButtons[0] = MakeLocalizedButton(menuCanvas, "DiffEasy", "easy",
            23, ButtonDark, new Vector2(0.5f, 0f), new Vector2(-182f, 62f),
            new Vector2(126f, 62f), () => SelectDifficulty(Difficulty.Easy), 36f);
        difficultyButtons[1] = MakeLocalizedButton(menuCanvas, "DiffNormal", "normal",
            23, ButtonDark, new Vector2(0.5f, 0f), new Vector2(-42f, 62f),
            new Vector2(140f, 62f), () => SelectDifficulty(Difficulty.Normal), 36f);
        difficultyButtons[2] = MakeLocalizedButton(menuCanvas, "DiffHard", "hard",
            23, ButtonDark, new Vector2(0.5f, 0f), new Vector2(98f, 62f),
            new Vector2(126f, 62f), () => SelectDifficulty(Difficulty.Hard), 36f);
        UpdateDifficultyButtons();

        // BOTTOM-RIGHT: big PLAY.
        var playBtn = MakeLocalizedButton(menuCanvas, "PlayButton", "play", 48,
            PlayBottom, new Vector2(1f, 0f), new Vector2(-190f, 62f),
            new Vector2(348f, 96f), PressPlay, 64f);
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
            new Vector2(1f, 1f), pos, new Vector2(136f, 76f), onClick);
        MakeText(btn.gameObject, "Icon", icon, 30, AccentGold,
            new Vector2(0.5f, 1f), new Vector2(0f, -20f),
            new Vector2(70f, 38f));
        MakeLocalizedLabel(btn.gameObject, "Label", key, 20, Color.white,
            new Vector2(0.5f, 0f), new Vector2(0f, 19f),
            new Vector2(128f, 34f), 28f);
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
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860f, 540f));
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
            new Vector2(0.5f, 1f), new Vector2(0f, -92f),
            new Vector2(760f, 5f));
        StyleRounded(band.GetComponent<Image>(),
            new Color(1f, 0.82f, 0.40f), new Color(0.92f, 0.55f, 0.14f),
            new Color(0f, 0f, 0f, 0f));
        MakeLocalizedLabel(panel, "PanelTitle", titleKey, 38, Color.white,
            new Vector2(0.5f, 1f), new Vector2(-40f, -52f),
            new Vector2(620f, 64f), 50f);
        var closeBtn = MakeLocalizedButton(panel, "CloseButton", "close", 23,
            ButtonRed, new Vector2(1f, 1f), new Vector2(-82f, -52f),
            new Vector2(132f, 58f), CloseLobbyPanels, 36f);
        StyleRounded(closeBtn, new Color(0.92f, 0.38f, 0.24f),
            new Color(0.70f, 0.18f, 0.12f), GoldTrim);
        lobbyPanels[name] = dim;
        dim.SetActive(false);
        return panel;
    }

    void BuildProfilePanel()
    {
        var panel = MakeLobbyPanel("profile", "profile");
        var frame = MakePanel(panel, "ProfileAvatarFrame", AccentGold,
            new Vector2(0f, 0.5f), new Vector2(150f, 58f),
            new Vector2(168f, 168f));
        var avatar = MakePanel(frame, "ProfileAvatar",
            new Color(0.17f, 0.32f, 0.54f, 1f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(154f, 154f));
        profilePanelAvatar = avatar.GetComponent<Image>();
        profilePanelAvatarText = MakeText(avatar, "ProfileAvatarLetter", "S", 76, Color.white,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(154f, 154f));
        MakeText(panel, "ProfileName", "Lyly", 44, Color.white,
            new Vector2(0f, 0.5f), new Vector2(375f, 112f),
            new Vector2(260f, 64f), TextAnchor.MiddleLeft);
        MakeLocalizedLabel(panel, "ProfileLevelLabel", "level", 24,
            AccentGold, new Vector2(0f, 0.5f), new Vector2(330f, 58f),
            new Vector2(170f, 42f), 34f);
        MakeText(panel, "ProfileLevelValue", "1", 30, Color.white,
            new Vector2(0f, 0.5f), new Vector2(452f, 58f),
            new Vector2(80f, 48f), TextAnchor.MiddleLeft);
        MakeLocalizedLabel(panel, "SelectedHeroLabel", "selected_hero", 23,
            new Color(0.82f, 0.94f, 0.96f),
            new Vector2(0f, 0.5f), new Vector2(360f, 4f),
            new Vector2(330f, 42f), 32f);
        profileHeroLabel = MakeLocalizedLabel(panel, "ProfileHero", "char_sokha",
            30, AccentGold, new Vector2(0f, 0.5f), new Vector2(360f, -48f),
            new Vector2(330f, 56f), 42f);
        MakeStat(panel, "matches", "0", -300f);
        MakeStat(panel, "wins", "0", 0f);
        MakeStat(panel, "kills", "0", 300f);
        MakeLocalizedLabel(panel, "ProfileCoinsLabel", "coins", 24,
            AccentGold, new Vector2(0.5f, 0f), new Vector2(-70f, 42f),
            new Vector2(180f, 42f), 34f);
        MakeText(panel, "ProfileCoinsValue",
            PlayerPrefs.GetInt("nzone_coins", 0).ToString(), 28, Color.white,
            new Vector2(0.5f, 0f), new Vector2(70f, 42f),
            new Vector2(120f, 48f), TextAnchor.MiddleLeft);
    }

    void MakeStat(GameObject panel, string key, string value, float x)
    {
        var stat = MakePanel(panel, "Stat_" + key,
            new Color(0.06f, 0.17f, 0.21f, 1f),
            new Vector2(0.5f, 0f), new Vector2(x, 132f),
            new Vector2(238f, 96f));
        StyleRounded(stat.GetComponent<Image>(),
            new Color(0.08f, 0.34f, 0.38f), new Color(0.03f, 0.17f, 0.21f),
            GoldTrim);
        MakeText(panel, "StatValue_" + key, value, 36, Color.white,
            new Vector2(0.5f, 0f), new Vector2(x, 154f),
            new Vector2(220f, 52f));
        MakeLocalizedLabel(panel, "StatLabel_" + key, key, 21, AccentGold,
            new Vector2(0.5f, 0f), new Vector2(x, 108f),
            new Vector2(220f, 38f), 30f);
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
            float x = -320f + (i % 3) * 320f;
            float y = i < 3 ? 58f : -142f;
            if (i >= 3) x = -160f + (i - 3) * 320f;
            var card = MakePanel(panel, "ShopCard_" + keys[i],
                new Color(0.06f, 0.17f, 0.21f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(x, y),
                new Vector2(286f, 168f));
            StyleRounded(card.GetComponent<Image>(),
                Color.Lerp(colours[i], Color.black, 0.45f),
                Color.Lerp(colours[i], Color.black, 0.72f),
                new Color(colours[i].r, colours[i].g, colours[i].b, 0.85f));
            MakePanel(card, "ShopIcon", colours[i],
                new Vector2(0.5f, 1f), new Vector2(0f, -42f),
                new Vector2(92f, 62f));
            MakeText(card, "ShopIconText", icons[i], icons[i].Length > 1 ? 25 : 38,
                Color.white, new Vector2(0.5f, 1f), new Vector2(0f, -42f),
                new Vector2(92f, 62f));
            MakeLocalizedLabel(card, "ShopItem", keys[i], 23, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -18f),
                new Vector2(268f, 48f), 34f);
            MakeLocalizedLabel(card, "ShopState", "coming_soon", 20,
                AccentGold, new Vector2(0.5f, 0f), new Vector2(0f, 25f),
                new Vector2(240f, 38f), 30f);
        }
    }

    void BuildSettingsPanel()
    {
        var panel = MakeLobbyPanel("settings", "settings");
        lobbySoundButton = MakeLocalizedButton(panel, "SettingSoundButton",
            "sound_on", 27, ButtonDark, new Vector2(0.5f, 0.5f),
            new Vector2(-190f, 118f), new Vector2(340f, 72f),
            ToggleSound, 44f);
        soundLabels.Add(labels[labels.Count - 1]);
        lobbyVibrateButton = MakeLocalizedButton(panel, "SettingVibrateButton",
            "vibrate_on", 27, ButtonDark, new Vector2(0.5f, 0.5f),
            new Vector2(190f, 118f), new Vector2(340f, 72f),
            ToggleVibrate, 44f);
        vibrateLabels.Add(labels[labels.Count - 1]);

        MakeLocalizedLabel(panel, "LanguageLabel", "language", 26, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(-190f, 28f),
            new Vector2(300f, 48f), 38f);
        MakeLocalizedButton(panel, "SettingLangButton", "lang", 25, ButtonDark,
            new Vector2(0.5f, 0.5f), new Vector2(190f, 28f),
            new Vector2(340f, 68f), ToggleLanguage, 40f);

        MakeLocalizedLabel(panel, "QualityLabel", "quality", 26, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(-190f, -62f),
            new Vector2(300f, 48f), 38f);
        qualityButtons = new Button[2];
        qualityButtons[0] = MakeLocalizedButton(panel, "QualityLowButton",
            "quality_low", 25, ButtonDark, new Vector2(0.5f, 0.5f),
            new Vector2(105f, -62f), new Vector2(160f, 68f),
            () => SelectQuality(0), 40f);
        qualityButtons[1] = MakeLocalizedButton(panel, "QualityMediumButton",
            "quality_medium", 25, ButtonDark, new Vector2(0.5f, 0.5f),
            new Vector2(275f, -62f), new Vector2(160f, 68f),
            () => SelectQuality(1), 40f);
        UpdateQualityButtons();
        RefreshToggleLabels();
    }

    void BuildInvitePanel()
    {
        var panel = MakeLobbyPanel("invite", "invite_friends");
        MakeText(panel, "InviteIcon", "+", 92, AccentGold,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 92f),
            new Vector2(160f, 130f));
        MakeLocalizedLabel(panel, "InviteBody", "invite_body", 30, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -12f),
            new Vector2(720f, 64f), 48f);
        MakeLocalizedLabel(panel, "InviteSoon", "coming_soon", 27,
            AccentGold, new Vector2(0.5f, 0.5f), new Vector2(0f, -92f),
            new Vector2(520f, 56f), 42f);
        MakeLocalizedButton(panel, "InviteCloseButton", "close", 27,
            ButtonGreen, new Vector2(0.5f, 0f), new Vector2(0f, 58f),
            new Vector2(280f, 72f), CloseLobbyPanels, 44f);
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
            RefreshProfile();
            RefreshAllLabels();
        }
    }

    public void CloseLobbyPanels()
    {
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
        if (qualityButtons == null) return;
        var allQuality = new List<Button>();
        if (qualityButtons != null) allQuality.AddRange(qualityButtons);
        if (hudQualityButtons != null) allQuality.AddRange(hudQualityButtons);
        for (int i = 0; i < allQuality.Count; i++)
        {
            if (allQuality[i] == null) continue;
            if ((i % 2) == selectedQuality)
                StyleRounded(allQuality[i], TealTop, TealBottom, GoldTrim);
            else
                StyleRounded(allQuality[i], SlateTop, SlateBottom, SoftTrim);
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
            cam.transform.localPosition = new Vector3(0f, 0.18f, -0.30f);
            cam.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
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
        lobbyHero.transform.localPosition = new Vector3(0f, 0.02f, 2.05f);
        lobbyHero.transform.localRotation = Quaternion.Euler(0f, 198f, 0f);
        lobbyHero.transform.localScale = Vector3.one * 1.05f;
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
                    clone.SetFloat("_Warmth", 0.85f);
                    if (clone.HasProperty("_Fill"))
                        clone.SetFloat("_Fill",
                            Mathf.Min(clone.GetFloat("_Fill") + 0.14f, 0.34f));
                    warmMats[mats[i]] = clone;
                }
                mats[i] = clone;
            }
            rend.sharedMaterials = mats;
        }
        LobbyHeroName = data.characterName;
        var driver = lobbyHero.GetComponent<HeroAnimatorDriver>();
        if (driver != null && driver.animator != null)
            driver.animator.SetFloat("Speed", 0f); // AimIdle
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
        // Circular stone plaza under the hero with a warm glow disc
        // and contact shadow so the hero is grounded in the light.
        LobbyPart("LobbyPlaza", MeshGen.Disc(3.85f, 40),
            new Vector3(0f, 0.03f, 2.05f), Vector3.one, "stone",
            new Color(0.94f, 0.86f, 0.78f), NZMatKind.Diffuse,
            null, new Vector2(4.5f, 4.5f));
        LobbyPart("LobbyPlazaRing", MeshGen.Torus(3.55f, 0.045f),
            new Vector3(0f, 0.055f, 2.05f), new Vector3(1f, 0.45f, 1f),
            "fabric", new Color(1.12f, 0.82f, 0.38f));
        LobbyPart("LobbyPlazaInner", MeshGen.Disc(1.55f, 36),
            new Vector3(0f, 0.04f, 2.05f), Vector3.one, "stone",
            new Color(1.04f, 0.94f, 0.82f), NZMatKind.Diffuse,
            null, new Vector2(2.2f, 2.2f));
        LobbyPart("LobbyGlow", MeshGen.Quad(4.6f, 4.6f),
            new Vector3(0f, 0.045f, 2.05f), Vector3.one, "sunGlow",
            new Color(1f, 0.74f, 0.44f, 0.34f), NZMatKind.Transparent,
            Quaternion.Euler(-90f, 0f, 0f));
        LobbyPart("LobbyContactShadow", MeshGen.Quad(1.35f, 1.35f),
            new Vector3(0.12f, 0.055f, 2.11f), Vector3.one, "blobShadow",
            new Color(0.10f, 0.05f, 0.03f, 0.36f), NZMatKind.Transparent,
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
        foreach (var img in new[] { profileAvatar, profilePanelAvatar,
                                    hudProfileAvatar })
            if (img != null) img.color = d.jacketColor;
        foreach (var txt in new[] { profileAvatarText,
                                    profilePanelAvatarText,
                                    hudProfileAvatarText })
            if (txt != null) txt.text = d.characterName.Substring(0, 1);
        if (profileLevelText != null)
            profileLevelText.text = "Lv. " +
                Mathf.Max(1, PlayerPrefs.GetInt("nzone_level", 1));
        if (profileCoinsText != null)
            profileCoinsText.text = PlayerPrefs.GetInt("nzone_coins", 0).ToString();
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

        // Lyly's in-game layout (original N Zone design):
        // TOP profile + settings, BOTTOM-LEFT circular joystick
        // (push further = run), RIGHT big round FIRE button.
        hudProfileCard = MakePanel(hudCanvas, "HudProfileCard",
            new Color(0.02f, 0.08f, 0.10f, 0.72f),
            new Vector2(0f, 1f), new Vector2(172f, -54f),
            new Vector2(328f, 92f));
        MakePanel(hudProfileCard, "HudProfileAccent", AccentGold,
            new Vector2(0f, 0.5f), new Vector2(3f, 0f),
            new Vector2(6f, 92f));
        var hudAvatarFrame = MakeCircle(hudProfileCard, "HudAvatarFrame",
            AccentGold, new Vector2(0f, 0.5f), new Vector2(48f, 0f),
            new Vector2(76f, 76f));
        var hudAvatar = MakeCircle(hudAvatarFrame, "HudAvatar",
            new Color(0.17f, 0.32f, 0.54f, 1f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(66f, 66f));
        hudProfileAvatar = hudAvatar.GetComponent<Image>();
        hudProfileAvatarText = MakeText(hudAvatar, "HudAvatarLetter", "S",
            34, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(66f, 66f));
        MakeText(hudProfileCard, "HudProfileName", "Lyly", 27, Color.white,
            new Vector2(0f, 0.5f), new Vector2(148f, 24f),
            new Vector2(104f, 38f), TextAnchor.MiddleLeft);
        MakeLocalizedLabel(hudProfileCard, "HudProfileLabel", "profile",
            19, AccentGold, new Vector2(0f, 0.5f),
            new Vector2(252f, 24f), new Vector2(104f, 34f), 26f);
        var hp = MakeCounter(hudProfileCard, "HPCounter", "health", 22, 27f,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(96f, -8f), TextAnchor.MiddleLeft);
        var hpBarBg = MakePanel(hudProfileCard, "HpBarBackground",
            new Color(0f, 0f, 0f, 0.55f),
            new Vector2(0f, 0.5f), new Vector2(202f, -32f),
            new Vector2(212f, 13f));
        var hpBar = MakePanel(hpBarBg, "HpBarFill",
            new Color(0.25f, 0.85f, 0.35f, 1f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(208f, 10f));
        var hpBarImage = hpBar.GetComponent<Image>();
        hpBarImage.type = Image.Type.Filled;
        hpBarImage.fillMethod = Image.FillMethod.Horizontal;
        hpBarImage.fillOrigin = (int)Image.OriginHorizontal.Left;
        hpBarImage.fillAmount = 1f;
        hpBarImage.raycastTarget = false;

        var zone = MakeCounter(hudCanvas, "ZoneCounter", "zone", 25, 31f,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -36f),
            TextAnchor.MiddleCenter);
        var alive = MakeCounter(hudCanvas, "AliveCounter", "alive", 24, 30f,
            new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-104f, -36f),
            TextAnchor.MiddleRight);
        var kills = MakeCounter(hudCanvas, "KillCounter", "kills", 24, 30f,
            new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-104f, -78f),
            TextAnchor.MiddleRight);

        // Settings (gear) top-right: opens pause/settings panel.
        var settingsGO = MakeCircle(hudCanvas, "HudSettingsButton",
            ButtonDark, new Vector2(1f, 1f), new Vector2(-48f, -48f),
            new Vector2(76f, 76f));
        MakeCircle(settingsGO, "HudSettingsRing",
            new Color(0.98f, 0.72f, 0.25f, 0.9f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(76f, 76f),
            true);
        MakeText(settingsGO, "HudSettingsGear", "⚙", 42, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 7f),
            new Vector2(76f, 52f));
        MakeLocalizedLabel(settingsGO, "HudSettingsLabel", "settings",
            15, AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -24f), new Vector2(72f, 24f), 18f);
        hudSettingsButton = settingsGO.AddComponent<Button>();
        hudSettingsButton.targetGraphic = settingsGO.GetComponent<Image>();
        hudSettingsButton.onClick.AddListener(
            () => GameManager.Instance?.TogglePause(true));

        // Minimap under the top-right counters (2D dots, no extra
        // camera — safe on the Vivo Y21).
        var minimap = MakePanel(hudCanvas, "Minimap",
            new Color(0.03f, 0.10f, 0.09f, 0.66f),
            new Vector2(1f, 1f), new Vector2(-92f, -196f),
            new Vector2(156f, 156f));
        MakePanel(minimap, "MinimapBorder", AccentGold,
            new Vector2(0.5f, 1f), new Vector2(0f, -2f),
            new Vector2(156f, 4f));
        var zoneRing = MakeCircle(minimap, "MinimapZoneRing",
            new Color(0.35f, 0.75f, 1f, 0.85f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(150f, 150f), true);
        zoneRing.GetComponent<Image>().raycastTarget = false;
        var playerDot = MakeCircle(minimap, "MinimapPlayerDot",
            AccentGold, new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(13f, 13f));
        playerDot.GetComponent<Image>().raycastTarget = false;

        // Crosshair + red hit marker (gold, larger on kill).
        var crosshair = new GameObject("Crosshair");
        crosshair.transform.SetParent(hudCanvas.transform, false);
        Rect(crosshair, new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(54f, 54f));
        MakeCircle(crosshair, "CrosshairDot",
            new Color(1f, 1f, 1f, 0.92f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(7f, 7f))
            .GetComponent<Image>().raycastTarget = false;
        foreach (var tick in new[] {
            new Vector4(0f, 17f, 3f, 14f), new Vector4(0f, -17f, 3f, 14f),
            new Vector4(-17f, 0f, 14f, 3f), new Vector4(17f, 0f, 14f, 3f) })
        {
            var t = MakePanel(crosshair, "CrosshairTick",
                new Color(1f, 1f, 1f, 0.82f), new Vector2(0.5f, 0.5f),
                new Vector2(tick.x, tick.y), new Vector2(tick.z, tick.w));
            t.GetComponent<Image>().raycastTarget = false;
        }
        var hitMarker = new GameObject("HitMarker");
        hitMarker.transform.SetParent(hudCanvas.transform, false);
        Rect(hitMarker, new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(64f, 64f));
        var hitText = MakeText(hitMarker, "HitMarkerX", "✕", 48,
            new Color(1f, 0.16f, 0.10f, 1f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(64f, 64f));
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
            hud.edgeIndicators.Clear();
            for (int i = 0; i < 11; i++)
            {
                var marker = new GameObject("EnemyMarker" + (i + 1));
                marker.transform.SetParent(markerLayer.transform, false);
                Rect(marker, new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(54f, 64f));
                MakeCircle(marker, "EnemyMarkerRing",
                    new Color(1f, 1f, 1f, 0.95f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 12f), new Vector2(30f, 30f), true)
                    .GetComponent<Image>().raycastTarget = false;
                MakeCircle(marker, "EnemyRedDot",
                    new Color(0.96f, 0.10f, 0.08f, 1f),
                    new Vector2(0.5f, 0.5f), new Vector2(0f, 12f),
                    new Vector2(20f, 20f))
                    .GetComponent<Image>().raycastTarget = false;
                MakeText(marker, "EnemyMarkerArrow", "▼", 20,
                    new Color(0.96f, 0.10f, 0.08f, 1f),
                    new Vector2(0.5f, 0.5f), new Vector2(0f, -8f),
                    new Vector2(30f, 26f));
                var distText = MakeText(marker, "EnemyMarkerDistance",
                    "", 17, Color.white, new Vector2(0.5f, 0.5f),
                    new Vector2(0f, -27f), new Vector2(60f, 24f));
                marker.SetActive(false);
                hud.enemyMarkers.Add(
                    marker.GetComponent<RectTransform>());
                hud.enemyMarkerDistances.Add(distText);

                var edge = new GameObject("EnemyEdgeIndicator" + (i + 1));
                edge.transform.SetParent(markerLayer.transform, false);
                Rect(edge, new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(54f, 64f));
                MakeCircle(edge, "EdgeRedDot",
                    new Color(0.96f, 0.10f, 0.08f, 0.92f),
                    new Vector2(0.5f, 0.5f), new Vector2(0f, -8f),
                    new Vector2(30f, 30f))
                    .GetComponent<Image>().raycastTarget = false;
                MakeText(edge, "EdgeArrow", "▲", 30,
                    new Color(0.96f, 0.10f, 0.08f, 1f),
                    new Vector2(0.5f, 0.5f), new Vector2(0f, 20f),
                    new Vector2(44f, 40f));
                edge.SetActive(false);
                hud.edgeIndicators.Add(edge.GetComponent<RectTransform>());
            }
        }

        var ammo = MakeCounter(hudCanvas, "AmmoCounter", "ammo", 26, 32f,
            new Vector2(1f, 0f), new Vector2(1f, 0.5f), new Vector2(-20f, 318f),
            TextAnchor.MiddleRight);
        var wall = MakeCounter(hudCanvas, "WallCounter", "wall", 22, 28f,
            new Vector2(1f, 0f), new Vector2(1f, 0.5f), new Vector2(-20f, 268f),
            TextAnchor.MiddleRight);
        var weaponCounter = MakeCounter(hudCanvas, "WeaponCounter", "weapon_ar",
            24, 30f, new Vector2(1f, 0f), new Vector2(1f, 0.5f),
            new Vector2(-20f, 370f), TextAnchor.MiddleRight);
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
                    new Color(0.92f, 0.30f, 0.22f, 0.95f),
                    new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(9f, 9f));
                dot.GetComponent<Image>().raycastTarget = false;
                hud.minimapBotDots.Add(dot.GetComponent<RectTransform>());
            }
            hud.minimapBoxDots.Clear();
            for (int i = 0; i < 5; i++)
            {
                var dot = MakeCircle(minimap, "MinimapBoxDot" + (i + 1),
                    new Color(1f, 0.80f, 0.28f, 0.98f),
                    new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(11f, 11f));
                dot.GetComponent<Image>().raycastTarget = false;
                dot.SetActive(false);
                hud.minimapBoxDots.Add(dot.GetComponent<RectTransform>());
            }
        }
        RefreshProfile();

        // Circular joystick, bottom-left. Fixed base; analogue
        // movement inside, gold outer ring + RUN label when pushed
        // into the run zone.
        var joyBase = MakeCircle(hudCanvas, "JoystickBase",
            new Color(0.03f, 0.10f, 0.12f, 0.52f),
            new Vector2(0f, 0f), new Vector2(150f, 150f),
            new Vector2(196f, 196f));
        joyBase.GetComponent<Image>().raycastTarget = false;
        var runRing = MakeCircle(joyBase, "JoystickRunRing",
            new Color(0.98f, 0.72f, 0.25f, 0.28f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(196f, 196f), true);
        runRing.GetComponent<Image>().raycastTarget = false;
        MakeCircle(joyBase, "JoystickInnerRing",
            new Color(1f, 1f, 1f, 0.20f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(128f, 128f), true)
            .GetComponent<Image>().raycastTarget = false;
        var knob = MakeCircle(joyBase, "JoystickKnob",
            new Color(0.92f, 0.96f, 0.97f, 0.82f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(82f, 82f));
        knob.GetComponent<Image>().raycastTarget = false;
        MakeText(knob, "JoystickKnobMark", "✥", 34,
            new Color(0.05f, 0.16f, 0.20f, 0.85f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(82f, 82f));
        var runLabel = MakeLocalizedLabel(hudCanvas, "RunLabel", "run",
            24, AccentGold, new Vector2(0f, 0f),
            new Vector2(150f, 272f), new Vector2(150f, 44f), 34f);
        runLabel.Text.transform.parent.gameObject.SetActive(false);
        hudJoystick = joyBase;
        if (mobile != null)
        {
            mobile.joystickBase = joyBase.GetComponent<RectTransform>();
            mobile.joystickKnob = knob.GetComponent<RectTransform>();
            mobile.joystickRadius = 76f;
            mobile.runRing = runRing.GetComponent<Image>();
            mobile.runLabel = runLabel.Text.transform.parent.gameObject;
            mobile.RefreshRunVisual();
        }

        // Big round FIRE button, right side, with gold ring and
        // pressed scale/colour feedback (see Update).
        var fireGO = MakeCircle(hudCanvas, "FireButton", ButtonRed,
            new Vector2(1f, 0f), new Vector2(-132f, 142f),
            new Vector2(176f, 176f));
        MakeCircle(fireGO, "FireRing",
            new Color(0.98f, 0.72f, 0.25f, 0.95f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(176f, 176f), true)
            .GetComponent<Image>().raycastTarget = false;
        MakeText(fireGO, "FireIcon", "◎", 54, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 28f),
            new Vector2(120f, 70f));
        MakeLocalizedLabel(fireGO, "Label", "fire", 30, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -38f),
            new Vector2(150f, 54f), 40f);
        hudFireButton = fireGO;
        hudFireImage = fireGO.GetComponent<Image>();
        AddHoldButton(fireGO, mobile);
        // Tidy round companions around FIRE: reload above-left,
        // wall left. No clutter over the aim area.
        var reloadGO = MakeCircle(hudCanvas, "ReloadButton", ButtonDark,
            new Vector2(1f, 0f), new Vector2(-286f, 226f),
            new Vector2(92f, 92f));
        MakeText(reloadGO, "ReloadIcon", "↻", 42, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 10f),
            new Vector2(92f, 56f));
        MakeLocalizedLabel(reloadGO, "ReloadLabel", "reload", 16,
            AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -28f), new Vector2(88f, 28f), 20f);
        var reloadBtn = reloadGO.AddComponent<Button>();
        reloadBtn.targetGraphic = reloadGO.GetComponent<Image>();
        reloadBtn.onClick.AddListener(() => mobile?.OnReloadButton());
        var wallGO = MakeCircle(hudCanvas, "WallButton", ButtonDark,
            new Vector2(1f, 0f), new Vector2(-308f, 104f),
            new Vector2(92f, 92f));
        MakeText(wallGO, "WallIcon", "▦", 36, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 12f),
            new Vector2(92f, 54f));
        MakeLocalizedLabel(wallGO, "WallLabel", "wall", 16,
            AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -28f), new Vector2(88f, 28f), 20f);
        var wallBtn = wallGO.AddComponent<Button>();
        wallBtn.targetGraphic = wallGO.GetComponent<Image>();
        wallBtn.onClick.AddListener(() => mobile?.OnWallButton());

        // v1.4.0 stance + snap buttons (Lyly): crouch/prone stacked
        // right of the joystick, snap above FIRE. Round, colourful,
        // active state recolours gold (see Update).
        var crouchGO = MakeCircle(hudCanvas, "CrouchButton",
            new Color(0.08f, 0.48f, 0.50f, 0.94f),
            new Vector2(0f, 0f), new Vector2(302f, 104f),
            new Vector2(92f, 92f));
        MakeText(crouchGO, "CrouchIcon", "v", 40, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 12f),
            new Vector2(92f, 54f));
        MakeLocalizedLabel(crouchGO, "CrouchLabel", "crouch", 16,
            Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -28f), new Vector2(88f, 28f), 20f);
        hudCrouchImage = crouchGO.GetComponent<Image>();
        var crouchBtn = crouchGO.AddComponent<Button>();
        crouchBtn.targetGraphic = hudCrouchImage;
        crouchBtn.onClick.AddListener(() => mobile?.OnCrouchButton());
        var proneGO = MakeCircle(hudCanvas, "ProneButton",
            new Color(0.38f, 0.30f, 0.72f, 0.94f),
            new Vector2(0f, 0f), new Vector2(302f, 214f),
            new Vector2(92f, 92f));
        MakeText(proneGO, "ProneIcon", "=", 40, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 12f),
            new Vector2(92f, 54f));
        MakeLocalizedLabel(proneGO, "ProneLabel", "prone", 16,
            Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -28f), new Vector2(88f, 28f), 20f);
        hudProneImage = proneGO.GetComponent<Image>();
        var proneBtn = proneGO.AddComponent<Button>();
        proneBtn.targetGraphic = hudProneImage;
        proneBtn.onClick.AddListener(() => mobile?.OnProneButton());
        var snapGO = MakeCircle(hudCanvas, "SnapButton",
            new Color(0.92f, 0.58f, 0.10f, 0.94f),
            new Vector2(1f, 0f), new Vector2(-272f, 352f),
            new Vector2(96f, 96f));
        MakeCircle(snapGO, "SnapRing",
            new Color(1f, 1f, 1f, 0.85f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(104f, 104f), true)
            .GetComponent<Image>().raycastTarget = false;
        MakeText(snapGO, "SnapIcon", "+", 44, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 14f),
            new Vector2(104f, 56f));
        MakeLocalizedLabel(snapGO, "SnapLabel", "snap", 15,
            Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -30f), new Vector2(98f, 28f), 19f);
        hudSnapImage = snapGO.GetComponent<Image>();
        AddSnapHoldButton(snapGO, mobile);

        // Auto-detection banner (top centre, under the zone pill)
        // + scope overlay for DMR/sniper snap aim.
        var banner = MakePanel(hudCanvas, "EnemyDetectedBanner",
            new Color(0.72f, 0.10f, 0.08f, 0.92f),
            new Vector2(0.5f, 1f), new Vector2(0f, -118f),
            new Vector2(380f, 56f));
        StyleRounded(banner.GetComponent<Image>(),
            new Color(0.88f, 0.18f, 0.12f, 0.95f),
            new Color(0.55f, 0.06f, 0.05f, 0.95f), GoldTrim);
        MakeText(banner, "DetectedIcon", "!", 30, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(-158f, 0f),
            new Vector2(40f, 44f));
        MakeLocalizedLabel(banner, "DetectedLabel", "enemy_detected",
            24, Color.white, new Vector2(0.5f, 0.5f),
            new Vector2(18f, 0f), new Vector2(320f, 46f), 32f);
        banner.SetActive(false);
        if (hud != null) hud.detectedBanner = banner;
        var lootPrompt = MakePanel(hudCanvas, "LootPrompt",
            new Color(0.10f, 0.42f, 0.24f, 0.94f),
            new Vector2(0.5f, 0f), new Vector2(0f, 128f),
            new Vector2(340f, 54f));
        StyleRounded(lootPrompt.GetComponent<Image>(),
            new Color(0.16f, 0.62f, 0.32f, 0.95f),
            new Color(0.05f, 0.32f, 0.16f, 0.95f), GoldTrim);
        MakeLocalizedLabel(lootPrompt, "LootPromptLabel", "loot",
            24, Color.white, new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(320f, 46f), 32f);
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

        debugText = MakeText(hudCanvas, "DebugOverlay", "", 17,
            new Color(1f, 1f, 1f, 0.8f),
            new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(1100f, 30f));

        // Pause / settings panel (hidden): resume, sound, vibrate,
        // language, quality, quit to menu — all bilingual.
        var pausePanel = MakePanel(hudCanvas, "PausePanel",
            new Color(0.01f, 0.05f, 0.07f, 0.88f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2000f, 1200f));
        var pauseCard = MakePanel(pausePanel, "PauseCard", PanelDark,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 620f));
        StyleRounded(pauseCard.GetComponent<Image>(),
            new Color(0.06f, 0.31f, 0.35f, 0.97f),
            new Color(0.02f, 0.14f, 0.18f, 0.97f), GoldTrim);
        MakePanel(pauseCard, "PauseAccent", AccentGold,
            new Vector2(0.5f, 1f), new Vector2(0f, -4f),
            new Vector2(760f, 8f));
        MakeLocalizedLabel(pauseCard, "PauseTitle", "settings", 46,
            Color.white, new Vector2(0.5f, 0.5f), new Vector2(0f, 248f),
            new Vector2(560f, 80f), 58f);
        MakeLocalizedButton(pauseCard, "ResumeButton", "resume", 30,
            ButtonGreen, new Vector2(0.5f, 0.5f), new Vector2(0f, 164f),
            new Vector2(340f, 76f),
            () => GameManager.Instance?.TogglePause(false), 48f);
        soundToggleButton = MakeLocalizedButton(pauseCard,
            "SoundToggleButton", "sound_on", 26, ButtonDark,
            new Vector2(0.5f, 0.5f), new Vector2(-178f, 72f),
            new Vector2(330f, 68f), ToggleSound, 42f);
        soundLabels.Add(labels[labels.Count - 1]);
        vibrateToggleButton = MakeLocalizedButton(pauseCard,
            "VibrateToggleButton", "vibrate_on", 26, ButtonDark,
            new Vector2(0.5f, 0.5f), new Vector2(178f, 72f),
            new Vector2(330f, 68f), ToggleVibrate, 42f);
        vibrateLabels.Add(labels[labels.Count - 1]);
        MakeLocalizedLabel(pauseCard, "HudLanguageLabel", "language", 25,
            Color.white, new Vector2(0.5f, 0.5f), new Vector2(-178f, -16f),
            new Vector2(300f, 48f), 36f);
        MakeLocalizedButton(pauseCard, "HudLangButton", "lang", 25,
            ButtonDark, new Vector2(0.5f, 0.5f), new Vector2(178f, -16f),
            new Vector2(330f, 68f), ToggleLanguage, 40f);
        MakeLocalizedLabel(pauseCard, "HudQualityLabel", "quality", 25,
            Color.white, new Vector2(0.5f, 0.5f), new Vector2(-178f, -104f),
            new Vector2(300f, 48f), 36f);
        hudQualityButtons = new Button[2];
        hudQualityButtons[0] = MakeLocalizedButton(pauseCard,
            "HudQualityLowButton", "quality_low", 24, ButtonDark,
            new Vector2(0.5f, 0.5f), new Vector2(92f, -104f),
            new Vector2(156f, 68f), () => SelectQuality(0), 38f);
        hudQualityButtons[1] = MakeLocalizedButton(pauseCard,
            "HudQualityMediumButton", "quality_medium", 24, ButtonDark,
            new Vector2(0.5f, 0.5f), new Vector2(264f, -104f),
            new Vector2(156f, 68f), () => SelectQuality(1), 38f);
        MakeLocalizedButton(pauseCard, "QuitButton", "quit", 28,
            ButtonRed, new Vector2(0.5f, 0.5f), new Vector2(0f, -202f),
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
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 460f));
        StyleRounded(endCard.GetComponent<Image>(),
            new Color(0.38f, 0.24f, 0.07f, 0.97f),
            new Color(0.16f, 0.09f, 0.03f, 0.97f), GoldTrim);
        var endTitleText = MakeText(endPanel, "EndTitle", "", 56, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(600f, 90f));
        var endTitleImageGO = new GameObject("EndTitleImage");
        endTitleImageGO.transform.SetParent(endPanel.transform, false);
        Rect(endTitleImageGO, new Vector2(0.5f, 0.5f), new Vector2(0f, 90f),
            new Vector2(600f, 76f));
        var endTitleImage = endTitleImageGO.AddComponent<Image>();
        endTitleImage.color = Color.white;
        endTitleImage.preserveAspect = true;
        endTitleImage.raycastTarget = false;
        endTitleImageGO.SetActive(false);
        var endStats = MakeCounter(endPanel, "EndStats", "kills", 28, 34f,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f),
            TextAnchor.MiddleCenter);
        MakeLocalizedButton(endPanel, "PlayAgainButton", "play_again", 30, ButtonGreen,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -90f), new Vector2(300f, 80f),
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
        foreach (var b in new[] { soundToggleButton, lobbySoundButton })
            if (b != null)
            {
                if (NZoneAudio.IsMuted)
                    StyleRounded(b, SlateTop, SlateBottom, SoftTrim);
                else
                    StyleRounded(b, TealTop, TealBottom, GoldTrim);
            }
        foreach (var l in vibrateLabels)
            l.SetKey(NZoneHaptics.IsEnabled ? "vibrate_on" : "vibrate_off");
        foreach (var b in new[] { vibrateToggleButton, lobbyVibrateButton })
            if (b != null)
            {
                if (NZoneHaptics.IsEnabled)
                    StyleRounded(b, TealTop, TealBottom, GoldTrim);
                else
                    StyleRounded(b, SlateTop, SlateBottom, SoftTrim);
            }
    }

    static void AddSnapHoldButton(GameObject go, MobileControls mobile)
    {
        if (mobile == null) return;
        var trigger = go.AddComponent<EventTrigger>();
        var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
        down.callback.AddListener(_ => mobile.OnSnapDown());
        trigger.triggers.Add(down);
        var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        up.callback.AddListener(_ => mobile.OnSnapUp());
        trigger.triggers.Add(up);
    }

    static void AddHoldButton(GameObject go, MobileControls mobile)
    {
        if (mobile == null) return;
        var trigger = go.AddComponent<EventTrigger>();
        var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
        down.callback.AddListener(_ => mobile.OnFireDown());
        trigger.triggers.Add(down);
        var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        up.callback.AddListener(_ => mobile.OnFireUp());
        trigger.triggers.Add(up);
    }
}
