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
    Text soundToggleLabel;
    Text vibrateToggleLabel;
    readonly List<LocalizedLabel> labels = new List<LocalizedLabel>();

    // Unity 2022.3 removed Arial.ttf as a built-in font; the legacy
    // runtime font is LegacyRuntime.ttf (Arial.ttf throws).
    Font Font => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    static readonly Color PanelDark = new Color(0f, 0f, 0f, 0.6f);
    static readonly Color ButtonDark = new Color(0.12f, 0.12f, 0.14f, 0.9f);
    static readonly Color ButtonGreen = new Color(0.1f, 0.65f, 0.2f, 1f);
    static readonly Color ButtonRed = new Color(0.75f, 0.15f, 0.12f, 0.9f);

    // A label that is either English Text or a pre-shaped Khmer
    // sprite, depending on the current language.
    sealed class LocalizedLabel
    {
        public string Key;
        public string EnglishText;
        public Text Text;
        public Image Image;

        public void SetKey(string key, string englishText)
        {
            Key = key;
            EnglishText = englishText;
            if (Image != null) Image.sprite = KhmerSprites.Get(key);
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
    }

    void Update()
    {
        UpdateDebugOverlay();
        if (!loading || progressText == null) return;
        // Animated dots prove the main thread is alive; the stall
        // timer shows how long the current step has been running, so
        // a screenshot pinpoints where loading stopped.
        string dots = new string('.', 1 + (int)(Time.realtimeSinceStartup * 2f) % 3);
        float stall = Time.realtimeSinceStartup - lastProgressTime;
        progressText.text = $"{Mathf.RoundToInt(progressValue * 100f)}% — {progressStep}{dots}" +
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
        MakePanel(loadingCanvas, "Background", new Color(0.05f, 0.08f, 0.05f, 1f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2000f, 1200f));
        MakeText(loadingCanvas, "Title", "N ZONE", 56, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 110f), new Vector2(700f, 90f));
        MakeLocalizedLabel(loadingCanvas, "LoadingLabel", "loading", 32, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(700f, 64f), 46f);
        progressText = MakeText(loadingCanvas, "ProgressText", "0%", 26,
            new Color(0.9f, 0.9f, 0.9f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -45f), new Vector2(700f, 40f));
        var errLabel = MakeLocalizedLabel(loadingCanvas, "ErrorTitle", "error", 30,
            new Color(1f, 0.45f, 0.4f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -115f), new Vector2(500f, 48f), 40f);
        errorTitle = errLabel.Text.transform.parent.gameObject;
        errorText = MakeText(loadingCanvas, "ErrorText", "", 22,
            new Color(1f, 0.6f, 0.55f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -200f), new Vector2(1050f, 110f));
        continueButton = MakeLocalizedButton(loadingCanvas, "ContinueButton", "resume",
            30, ButtonGreen, new Vector2(0.5f, 0.5f), new Vector2(-175f, -300f),
            new Vector2(300f, 80f), ProceedToMatch, 48f);
        menuButton = MakeButton(loadingCanvas, "MenuButton", "MENU", 30, ButtonDark,
            new Vector2(0.5f, 0.5f), new Vector2(175f, -300f), new Vector2(300f, 80f),
            BackToMenu);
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
        var layout = container.AddComponent<HorizontalLayoutGroup>();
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

    void BuildMenu()
    {
        menuCanvas = MakeCanvas("MenuCanvas", 20);
        MakePanel(menuCanvas, "Background", PanelDark,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2000f, 1200f));
        MakeText(menuCanvas, "Title", "N ZONE", 64, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(700f, 100f));
        MakeText(menuCanvas, "Subtitle", "PHNOM  •  SOLO vs 11 BOTS", 24, new Color(0.9f, 0.9f, 0.9f),
            new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(700f, 40f));

        MakeLocalizedLabel(menuCanvas, "CharLabel", "select", 24, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0f, -215f), new Vector2(500f, 40f), 34f);
        MakeButton(menuCanvas, "CharPrev", "<", 36, ButtonDark,
            new Vector2(0.5f, 1f), new Vector2(-260f, -280f), new Vector2(80f, 80f),
            () => CycleCharacter(-1));
        charLabel = MakeLocalizedLabel(menuCanvas, "CharName", "char_sokha", 30, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0f, -280f), new Vector2(420f, 80f), 44f);
        MakeButton(menuCanvas, "CharNext", ">", 36, ButtonDark,
            new Vector2(0.5f, 1f), new Vector2(260f, -280f), new Vector2(80f, 80f),
            () => CycleCharacter(1));

        MakeLocalizedLabel(menuCanvas, "DiffLabel", "difficulty", 24, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0f, -380f), new Vector2(500f, 40f), 34f);
        difficultyButtons = new Button[3];
        difficultyButtons[0] = MakeButton(menuCanvas, "DiffEasy", "Easy", 26, ButtonDark,
            new Vector2(0.5f, 1f), new Vector2(-220f, -440f), new Vector2(180f, 70f),
            () => SelectDifficulty(Difficulty.Easy));
        difficultyButtons[1] = MakeButton(menuCanvas, "DiffNormal", "Normal", 26, ButtonDark,
            new Vector2(0.5f, 1f), new Vector2(0f, -440f), new Vector2(180f, 70f),
            () => SelectDifficulty(Difficulty.Normal));
        difficultyButtons[2] = MakeButton(menuCanvas, "DiffHard", "Hard", 26, ButtonDark,
            new Vector2(0.5f, 1f), new Vector2(220f, -440f), new Vector2(180f, 70f),
            () => SelectDifficulty(Difficulty.Hard));
        UpdateDifficultyButtons();

        MakeLocalizedButton(menuCanvas, "PlayButton", "play", 36, ButtonGreen,
            new Vector2(0.5f, 0f), new Vector2(0f, 95f), new Vector2(340f, 90f), PressPlay, 52f);
        playLabel = labels[labels.Count - 1];

        langButton = MakeLocalizedButton(menuCanvas, "LangButton", "lang", 22, ButtonDark,
            new Vector2(1f, 1f), new Vector2(-85f, -40f), new Vector2(160f, 54f),
            ToggleLanguage, 38f);
    }

    public void CycleCharacter(int dir)
    {
        if (characterSelect == null || characterSelect.characters.Count == 0) return;
        selectedCharIndex = (selectedCharIndex + dir + characterSelect.characters.Count)
            % characterSelect.characters.Count;
        characterSelect.Select(selectedCharIndex);
        bootstrap?.RebuildPlayerModel();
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
        // Sprite aspect may differ per character; resize the image.
        charLabel.SetKey(key, english);
        var sprite = KhmerSprites.Get(key);
        if (sprite != null && charLabel.Image != null)
        {
            float aspect = sprite.rect.width / sprite.rect.height;
            float h = 44f;
            float w = Mathf.Min(h * aspect, 420f);
            Rect(charLabel.Image.gameObject, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(w, w / aspect));
        }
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
                if (weapon != null) hud.RefreshAmmo(weapon.AmmoInMag, weapon.ReserveAmmo);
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
        if (hud != null)
        {
            hud.hpLabel = hp.label; hud.hpText = hp.value;
            hud.zoneLabel = zone.label; hud.zoneText = zone.value;
            hud.aliveLabel = alive.label; hud.aliveText = alive.value;
            hud.killLabel = kills.label; hud.killText = kills.value;
            hud.ammoLabel = ammo.label; hud.ammoText = ammo.value;
            hud.wallLabel = wall.label; hud.wallText = wall.value;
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
        MakeText(fireGO, "Label", "FIRE", 28, Color.white,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140f, 60f));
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
        // Sound / vibrate toggles (English labels: no Khmer sprites
        // exist for these and legacy Text cannot shape Khmer).
        soundToggleButton = MakeButton(pausePanel, "SoundToggleButton", "SOUND: ON",
            26, ButtonDark, new Vector2(0.5f, 0.5f), new Vector2(0f, -135f),
            new Vector2(280f, 64f), ToggleSound);
        soundToggleLabel = soundToggleButton.GetComponentInChildren<Text>();
        vibrateToggleButton = MakeButton(pausePanel, "VibrateToggleButton",
            "VIBRATE: ON", 26, ButtonDark, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -220f), new Vector2(280f, 64f), ToggleVibrate);
        vibrateToggleLabel = vibrateToggleButton.GetComponentInChildren<Text>();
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
        MakeLocalizedButton(endPanel, "PlayAgainButton", "play", 30, ButtonGreen,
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
        if (soundToggleLabel != null)
            soundToggleLabel.text = NZoneAudio.IsMuted ? "SOUND: OFF" : "SOUND: ON";
        if (soundToggleButton != null)
        {
            var img = soundToggleButton.GetComponent<Image>();
            if (img != null) img.color = NZoneAudio.IsMuted ? ButtonDark : ButtonGreen;
        }
        if (vibrateToggleLabel != null)
            vibrateToggleLabel.text = NZoneHaptics.IsEnabled ? "VIBRATE: ON" : "VIBRATE: OFF";
        if (vibrateToggleButton != null)
        {
            var img = vibrateToggleButton.GetComponent<Image>();
            if (img != null) img.color = NZoneHaptics.IsEnabled ? ButtonGreen : ButtonDark;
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
