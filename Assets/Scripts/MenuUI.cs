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
    LocalizedLabel stepLabel;
    string lastStepKey = "";
    WeaponSystem playerWeapon;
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
        try { BuildMenu(); } catch (Exception e) { Debug.LogException(e); }
        try { BuildHUD(); if (hudCanvas != null) hudCanvas.SetActive(false); }
        catch (Exception e) { Debug.LogException(e); }
        try { BuildLoading(); if (loadingCanvas != null) loadingCanvas.SetActive(false); }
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
                0f, 180f + Mathf.Sin(lobbyTime * 0.35f) * 26f, 0f);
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
        MakePanel(loadingCanvas, "Background", new Color(0.02f, 0.07f, 0.09f, 1f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2000f, 1200f));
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

    // Battle-royale lobby (original N Zone design): 3D hero on a
    // Phnom stage centre-frame, logo top-left, language/settings
    // top-right, character select left, difficulty + big PLAY
    // bottom-right. UI builds instantly; the 3D stage fades in
    // behind it over the next frames (BuildLobbyStage).
    void BuildMenu()
    {
        menuCanvas = MakeCanvas("MenuCanvas", 20);
        // Translucent top bar + gold rule; centre stays open so the
        // 3D hero/backdrop shows through.
        MakePanel(menuCanvas, "TopBar", new Color(0.02f, 0.07f, 0.09f, 0.72f),
            new Vector2(0.5f, 1f), new Vector2(0f, -62f), new Vector2(2000f, 124f));
        MakePanel(menuCanvas, "AccentBar", AccentGold,
            new Vector2(0.5f, 1f), new Vector2(0f, -126f), new Vector2(2000f, 4f));
        MakeText(menuCanvas, "TitleShadow", "N ZONE", 62,
            new Color(0f, 0f, 0f, 0.55f),
            new Vector2(0f, 1f), new Vector2(223f, -53f), new Vector2(430f, 86f));
        MakeText(menuCanvas, "Title", "N ZONE", 62, Color.white,
            new Vector2(0f, 1f), new Vector2(220f, -50f), new Vector2(430f, 86f));
        MakeLocalizedLabel(menuCanvas, "Subtitle", "subtitle", 22, AccentGold,
            new Vector2(0f, 1f), new Vector2(220f, -104f),
            new Vector2(430f, 38f), 30f);

        // Language + settings (sound/haptics) top-right.
        langButton = MakeLocalizedButton(menuCanvas, "LangButton", "lang", 22,
            ButtonDark, new Vector2(1f, 1f), new Vector2(-100f, -42f),
            new Vector2(180f, 56f), ToggleLanguage, 38f);
        lobbySoundButton = MakeLocalizedButton(menuCanvas, "LobbySoundButton",
            "sound_on", 20, ButtonDark, new Vector2(1f, 1f),
            new Vector2(-100f, -108f), new Vector2(180f, 50f), ToggleSound, 34f);
        soundLabels.Add(labels[labels.Count - 1]);
        lobbyVibrateButton = MakeLocalizedButton(menuCanvas, "LobbyVibrateButton",
            "vibrate_on", 20, ButtonDark, new Vector2(1f, 1f),
            new Vector2(-100f, -166f), new Vector2(180f, 50f), ToggleVibrate, 34f);
        vibrateLabels.Add(labels[labels.Count - 1]);

        // Character select panel (left).
        MakePanel(menuCanvas, "CharPanel", new Color(0.02f, 0.08f, 0.10f, 0.66f),
            new Vector2(0f, 0.5f), new Vector2(185f, -30f), new Vector2(350f, 310f));
        MakePanel(menuCanvas, "CharPanelAccent", AccentGold,
            new Vector2(0f, 0.5f), new Vector2(185f, 127f), new Vector2(350f, 4f));
        MakeLocalizedLabel(menuCanvas, "CharLabel", "select", 24, Color.white,
            new Vector2(0f, 0.5f), new Vector2(185f, 82f),
            new Vector2(330f, 42f), 34f);
        charLabel = MakeLocalizedLabel(menuCanvas, "CharName", "char_sokha", 32,
            AccentGold, new Vector2(0f, 0.5f), new Vector2(185f, 22f),
            new Vector2(330f, 72f), 48f);
        MakeButton(menuCanvas, "CharPrev", "<", 38, ButtonDark,
            new Vector2(0f, 0.5f), new Vector2(82f, -72f), new Vector2(76f, 76f),
            () => CycleCharacter(-1));
        MakeButton(menuCanvas, "CharNext", ">", 38, ButtonDark,
            new Vector2(0f, 0.5f), new Vector2(288f, -72f), new Vector2(76f, 76f),
            () => CycleCharacter(1));

        // Difficulty panel + big PLAY (bottom-right).
        MakePanel(menuCanvas, "DiffPanel", new Color(0.02f, 0.08f, 0.10f, 0.66f),
            new Vector2(1f, 0f), new Vector2(-232f, 218f), new Vector2(444f, 148f));
        MakeLocalizedLabel(menuCanvas, "DiffLabel", "difficulty", 23, Color.white,
            new Vector2(1f, 0f), new Vector2(-232f, 262f),
            new Vector2(400f, 40f), 32f);
        difficultyButtons = new Button[3];
        difficultyButtons[0] = MakeLocalizedButton(menuCanvas, "DiffEasy", "easy",
            25, ButtonDark, new Vector2(1f, 0f), new Vector2(-372f, 198f),
            new Vector2(132f, 62f), () => SelectDifficulty(Difficulty.Easy), 38f);
        difficultyButtons[1] = MakeLocalizedButton(menuCanvas, "DiffNormal", "normal",
            25, ButtonDark, new Vector2(1f, 0f), new Vector2(-232f, 198f),
            new Vector2(132f, 62f), () => SelectDifficulty(Difficulty.Normal), 38f);
        difficultyButtons[2] = MakeLocalizedButton(menuCanvas, "DiffHard", "hard",
            25, ButtonDark, new Vector2(1f, 0f), new Vector2(-92f, 198f),
            new Vector2(132f, 62f), () => SelectDifficulty(Difficulty.Hard), 38f);
        UpdateDifficultyButtons();

        MakePanel(menuCanvas, "PlayFrame", AccentGold,
            new Vector2(1f, 0f), new Vector2(-232f, 80f), new Vector2(452f, 124f));
        MakeLocalizedButton(menuCanvas, "PlayButton", "play", 46, ButtonGreen,
            new Vector2(1f, 0f), new Vector2(-232f, 80f),
            new Vector2(436f, 108f), PressPlay, 66f);
        playLabel = labels[labels.Count - 1];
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
            cam.transform.localPosition = new Vector3(0.05f, 0.48f, -0.55f);
            cam.transform.localRotation = Quaternion.Euler(5f, 0f, 0f);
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
        lobbyHero = HeroFactory.Build(data, "LobbyHero_" + data.characterName);
        lobbyHero.transform.SetParent(lobbyStage.transform, false);
        lobbyHero.transform.localPosition = new Vector3(0.45f, 0f, 2.95f);
        lobbyHero.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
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
        NZoneMaterials.Apply(go, tex, c, tiling ?? Vector2.one, kind);
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        return go;
    }

    void BuildLobbyBackdropA()
    {
        // Sky, ground stage, hills, stilt houses.
        LobbyPart("LobbySky", MeshGen.Sphere(150f, 24, 12),
            new Vector3(0f, 0f, 30f), Vector3.one, "sky", Color.white,
            NZMatKind.Sky);
        LobbyPart("LobbySun", MeshGen.Quad(42f, 42f),
            new Vector3(34f, 34f, 95f), Vector3.one, "sunGlow",
            new Color(1f, 0.90f, 0.68f, 0.95f), NZMatKind.Transparent,
            Quaternion.Euler(0f, 180f, 0f));
        LobbyPart("LobbyGround", MeshGen.Quad(110f, 80f),
            new Vector3(0f, 0f, 26f), Vector3.one, "grass",
            new Color(0.94f, 1.04f, 0.84f), NZMatKind.Diffuse,
            Quaternion.Euler(-90f, 0f, 0f), new Vector2(26f, 20f));
        LobbyPart("LobbyPlaza", MeshGen.Quad(6.4f, 6.4f),
            new Vector3(0.45f, 0.03f, 2.95f), Vector3.one, "dirt",
            new Color(1.0f, 0.94f, 0.84f), NZMatKind.Diffuse,
            Quaternion.Euler(-90f, 0f, 0f), new Vector2(3f, 3f));
        for (int i = 0; i < 14; i++)
        {
            float a = i / 14f * Mathf.PI * 2f;
            LobbyPart("LobbyStone", MeshGen.SoftBox(0.85f, 0.14f, 0.42f),
                new Vector3(0.45f + Mathf.Cos(a) * 3.3f, 0.07f,
                            2.95f + Mathf.Sin(a) * 3.3f),
                Vector3.one, "stone",
                i % 2 == 0 ? Color.white : new Color(0.88f, 0.86f, 0.82f),
                NZMatKind.Diffuse, Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f));
        }
        LobbyPart("LobbyHill", MeshGen.Sphere(1f, 20, 12),
            new Vector3(-19f, -3.5f, 46f), new Vector3(28f, 9f, 15f),
            "distantHill", new Color(0.52f, 0.68f, 0.62f),
            NZMatKind.Diffuse, null, new Vector2(6f, 2f));
        LobbyPart("LobbyHill", MeshGen.Sphere(1f, 20, 12),
            new Vector3(21f, -4f, 52f), new Vector3(33f, 11f, 17f),
            "distantHill", new Color(0.46f, 0.64f, 0.60f),
            NZMatKind.Diffuse, null, new Vector2(6f, 2f));
        LobbyHouse(new Vector3(-9.5f, 0f, 19f), 28f, "wallPlaster",
                   new Color(1.06f, 0.96f, 0.82f), "roofTile");
        LobbyHouse(new Vector3(10.5f, 0f, 21f), -24f, "wood",
                   new Color(1.0f, 0.88f, 0.74f), "thatch");
        LobbyHouse(new Vector3(-15f, 0f, 28f), 14f, "wood",
                   new Color(0.95f, 0.85f, 0.72f), "thatch");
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
            NZoneMaterials.Apply(go, tex, c, new Vector2(2f, 1f));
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
        // Palms, broadleaf, lanterns + bunting, bushes, clouds.
        LobbyPalm(new Vector3(-4.6f, 0f, 7.5f), 1.0f);
        LobbyPalm(new Vector3(5.6f, 0f, 9f), 1.15f);
        LobbyPalm(new Vector3(-9f, 0f, 19f), 1.3f);
        LobbyPalm(new Vector3(12f, 0f, 24f), 1.25f);
        // Broadleaf canopy right-mid.
        LobbyPart("LobbyTrunk", MeshGen.TaperedCyl(0.32f, 0.2f, 3.4f, 9),
            new Vector3(7.5f, 1.7f, 20f), Vector3.one, "treeBark", Color.white);
        for (int i = 0; i < 5; i++)
        {
            float a = i / 5f * Mathf.PI * 2f;
            LobbyPart("LobbyCanopy", MeshGen.CanopyBlob(i % 6),
                new Vector3(7.5f + Mathf.Cos(a) * 1.5f, 4.3f + (i % 2) * 0.7f,
                            20f + Mathf.Sin(a) * 1.5f),
                new Vector3(1.7f, 1.35f, 1.7f), "leaf",
                new Color(0.76f, 1.0f, 0.70f), NZMatKind.Diffuse, null,
                new Vector2(2f, 2f));
        }
        // Lanterns flanking the hero + bunting overhead.
        LobbyLantern(new Vector3(-2.7f, 0f, 4.9f),
                     new Color(1.15f, 0.72f, 0.30f));
        LobbyLantern(new Vector3(3.6f, 0f, 4.9f),
                     new Color(1.10f, 0.42f, 0.30f));
        Color[] flags = { new Color(0.88f, 0.32f, 0.26f),
            new Color(0.16f, 0.52f, 0.78f), new Color(0.98f, 0.72f, 0.20f),
            new Color(0.22f, 0.70f, 0.42f), new Color(0.96f, 0.90f, 0.80f) };
        for (int i = 0; i < 9; i++)
        {
            float t = (i + 0.5f) / 9f;
            Vector3 p = Vector3.Lerp(new Vector3(-2.7f, 3.25f, 4.9f),
                                     new Vector3(3.6f, 3.25f, 4.9f), t);
            p.y -= Mathf.Sin(t * Mathf.PI) * 0.45f;
            LobbyPart("LobbyFlag", MeshGen.Box(0.30f, 0.42f, 0.03f), p,
                Vector3.one, "fabric", flags[i % flags.Length],
                NZMatKind.Diffuse,
                Quaternion.Euler(0f, 90f, i % 2 == 0 ? 6f : -6f));
        }
        // Bushes + grass tufts + flowers around the stage.
        Vector3[] bushPos = { new Vector3(-3.4f, 0f, 5.5f),
            new Vector3(4.4f, 0f, 6f), new Vector3(-6f, 0f, 11f),
            new Vector3(7f, 0f, 12f), new Vector3(-2.8f, 0f, 1.2f),
            new Vector3(3.8f, 0f, 0.8f) };
        foreach (var bp in bushPos)
        {
            LobbyPart("LobbyBush", MeshGen.CanopyBlob(2),
                bp + Vector3.up * 0.5f, new Vector3(0.85f, 0.65f, 0.85f),
                "leaf", new Color(0.68f, 0.96f, 0.72f), NZMatKind.Diffuse,
                null, new Vector2(2f, 1f));
            for (int i = 0; i < 2; i++)
                LobbyPart("LobbyTuft", MeshGen.Quad(1.0f, 0.7f),
                    bp + new Vector3(0.9f, 0.32f, 0.4f), Vector3.one,
                    "grassTuft", Color.white, NZMatKind.Cutout,
                    Quaternion.Euler(0f, i * 70f + 20f, 0f));
        }
        for (int i = 0; i < 7; i++)
        {
            float x = -45f + i * 15f;
            LobbyPart("LobbyCloud", MeshGen.Quad(26f, 8f),
                new Vector3(x, 24f + (i % 3) * 5f, 85f), Vector3.one,
                "cloud", new Color(1f, 0.98f, 0.94f, 0.5f),
                NZMatKind.Transparent, Quaternion.Euler(0f, 180f, 0f));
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
        for (int i = 0; i < 12; i++)
        {
            float a = i / 12f * 360f;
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
    }

    void TeardownLobby()
    {
        LobbyReady = false;
        LobbyHeroName = "";
        if (lobbyStage != null) Destroy(lobbyStage);
        lobbyStage = null;
        lobbyHero = null;
        var cam = Camera.main;
        if (cam != null)
        {
            cam.transform.localPosition = new Vector3(0f, 2.6f, -6.5f);
            cam.transform.localRotation = Quaternion.identity;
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
            var img = difficultyButtons[i].GetComponent<Image>();
            if (img != null) img.color = (Difficulty)i == selectedDifficulty ? ButtonGreen : ButtonDark;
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
                hud.RefreshCounts(12, 0);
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

        var hp = MakeCounter(hudCanvas, "HPCounter", "health", 26, 32f,
            new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(8f, -35f),
            TextAnchor.MiddleLeft);
        var zone = MakeCounter(hudCanvas, "ZoneCounter", "zone", 26, 32f,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -35f),
            TextAnchor.MiddleCenter);
        var alive = MakeCounter(hudCanvas, "AliveCounter", "alive", 26, 32f,
            new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-10f, -35f),
            TextAnchor.MiddleRight);
        var kills = MakeCounter(hudCanvas, "KillCounter", "kills", 26, 32f,
            new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-10f, -80f),
            TextAnchor.MiddleRight);
        var ammo = MakeCounter(hudCanvas, "AmmoCounter", "ammo", 26, 32f,
            new Vector2(1f, 0f), new Vector2(1f, 0.5f), new Vector2(-20f, 270f),
            TextAnchor.MiddleRight);
        var wall = MakeCounter(hudCanvas, "WallCounter", "wall", 22, 28f,
            new Vector2(1f, 0f), new Vector2(1f, 0.5f), new Vector2(-20f, 220f),
            TextAnchor.MiddleRight);
        var weaponCounter = MakeCounter(hudCanvas, "WeaponCounter", "weapon_ar",
            24, 30f, new Vector2(1f, 0f), new Vector2(1f, 0.5f),
            new Vector2(-20f, 322f), TextAnchor.MiddleRight);
        var reloadLabel = MakeLocalizedLabel(hudCanvas, "ReloadIndicator",
            "reload", 28, AccentGold, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -170f), new Vector2(600f, 52f), 42f);
        reloadLabel.Text.transform.parent.gameObject.SetActive(false);
        if (hud != null)
        {
            hud.hpLabel = hp.label; hud.hpText = hp.value;
            hud.zoneLabel = zone.label; hud.zoneText = zone.value;
            hud.aliveLabel = alive.label; hud.aliveText = alive.value;
            hud.killLabel = kills.label; hud.killText = kills.value;
            hud.ammoLabel = ammo.label; hud.ammoText = ammo.value;
            hud.wallLabel = wall.label; hud.wallText = wall.value;
            hud.weaponLabel = weaponCounter.label;
            hud.weaponText = weaponCounter.value;
            hud.reloadIndicator =
                reloadLabel.Text.transform.parent.gameObject;
        }

        // Virtual joystick, bottom-left. MobileControls anchors it to the
        // touch point when the player first touches the left half.
        var joyBase = MakePanel(hudCanvas, "JoystickBase", new Color(1f, 1f, 1f, 0.15f),
            new Vector2(0f, 0f), new Vector2(150f, 150f), new Vector2(170f, 170f));
        var knob = MakePanel(joyBase, "JoystickKnob", new Color(1f, 1f, 1f, 0.35f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(80f, 80f));
        if (mobile != null)
        {
            mobile.joystickBase = joyBase.GetComponent<RectTransform>();
            mobile.joystickKnob = knob.GetComponent<RectTransform>();
        }

        // FIRE (hold), WALL and RELOAD buttons, bottom-right.
        var fireGO = MakePanel(hudCanvas, "FireButton", ButtonRed,
            new Vector2(1f, 0f), new Vector2(-150f, 150f), new Vector2(140f, 140f));
        MakeLocalizedLabel(fireGO, "Label", "fire", 28, Color.white,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140f, 60f), 44f);
        AddHoldButton(fireGO, mobile);
        MakeLocalizedButton(hudCanvas, "WallButton", "wall", 20, ButtonDark,
            new Vector2(1f, 0f), new Vector2(-355f, 120f), new Vector2(170f, 80f),
            () => mobile?.OnWallButton(), 40f);
        MakeButton(hudCanvas, "ReloadButton", "R", 28, ButtonDark,
            new Vector2(1f, 0f), new Vector2(-320f, 240f), new Vector2(80f, 80f),
            () => mobile?.OnReloadButton());
        MakeButton(hudCanvas, "PauseButton", "II", 28, ButtonDark,
            new Vector2(1f, 1f), new Vector2(-40f, -140f), new Vector2(60f, 60f),
            () => GameManager.Instance?.TogglePause(true));

        debugText = MakeText(hudCanvas, "DebugOverlay", "", 17,
            new Color(1f, 1f, 1f, 0.8f),
            new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(1100f, 30f));

        // Pause panel (hidden).
        var pausePanel = MakePanel(hudCanvas, "PausePanel", PanelDark,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2000f, 1200f));
        MakeLocalizedLabel(pausePanel, "PauseTitle", "pause", 48, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 80f), new Vector2(500f, 90f), 64f);
        MakeLocalizedButton(pausePanel, "ResumeButton", "resume", 30, ButtonGreen,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(280f, 80f),
            () => GameManager.Instance?.TogglePause(false), 48f);
        // Sound / vibrate toggles, localized both ways (dynamic
        // sound_on/off + vibrate_on/off keys with Khmer sprites).
        soundToggleButton = MakeLocalizedButton(pausePanel, "SoundToggleButton",
            "sound_on", 26, ButtonDark, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -135f), new Vector2(320f, 64f), ToggleSound, 42f);
        soundLabels.Add(labels[labels.Count - 1]);
        vibrateToggleButton = MakeLocalizedButton(pausePanel, "VibrateToggleButton",
            "vibrate_on", 26, ButtonDark, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -220f), new Vector2(320f, 64f), ToggleVibrate, 42f);
        vibrateLabels.Add(labels[labels.Count - 1]);
        RefreshToggleLabels();
        pausePanel.SetActive(false);
        if (hud != null) hud.pausePanel = pausePanel;

        // Victory / defeat panel (hidden).
        var endPanel = MakePanel(hudCanvas, "EndPanel", PanelDark,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2000f, 1200f));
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
                var img = b.GetComponent<Image>();
                if (img != null)
                    img.color = NZoneAudio.IsMuted ? ButtonDark : ButtonGreen;
            }
        foreach (var l in vibrateLabels)
            l.SetKey(NZoneHaptics.IsEnabled ? "vibrate_on" : "vibrate_off");
        foreach (var b in new[] { vibrateToggleButton, lobbyVibrateButton })
            if (b != null)
            {
                var img = b.GetComponent<Image>();
                if (img != null)
                    img.color = NZoneHaptics.IsEnabled ? ButtonGreen : ButtonDark;
            }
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
