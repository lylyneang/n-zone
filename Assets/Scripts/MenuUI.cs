// N Zone — MenuUI.cs
// Builds the whole UI at runtime (the Phnom scene has no Canvas, no
// buttons and no EventSystem): main menu with character select and
// difficulty, loading screen, in-game HUD (HP, ammo, alive, kills,
// zone, joystick, fire / wall / reload buttons, pause), pause panel
// and victory/defeat panel. Also wires the built controls into HUD
// and MobileControls, whose references were never assigned in the
// scene.
//
// Built from GameBootstrap.Awake so the menu is on the FIRST frame —
// nothing heavy runs before it. Pressing Play shows the loading
// screen while GameBootstrap builds the map/characters across frames.
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MenuUI : MonoBehaviour
{
    public bool MenuVisible => menuCanvas != null && menuCanvas.activeSelf;

    GameBootstrap bootstrap;
    CharacterSelect characterSelect;
    GameObject menuCanvas;
    GameObject hudCanvas;
    GameObject loadingCanvas;
    Text loadingText;
    bool loading;
    Text charNameText;
    Button[] difficultyButtons;
    Difficulty selectedDifficulty = Difficulty.Normal;
    int selectedCharIndex;
    Button langButton;

    // Unity 2022.3 removed Arial.ttf as a built-in font; the legacy
    // runtime font is LegacyRuntime.ttf (Arial.ttf throws).
    Font Font => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    static readonly Color PanelDark = new Color(0f, 0f, 0f, 0.6f);
    static readonly Color ButtonDark = new Color(0.12f, 0.12f, 0.14f, 0.9f);
    static readonly Color ButtonGreen = new Color(0.1f, 0.65f, 0.2f, 1f);
    static readonly Color ButtonRed = new Color(0.75f, 0.15f, 0.12f, 0.9f);
    static readonly Color ButtonGold = new Color(0.85f, 0.65f, 0.15f, 0.95f);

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
        BuildMenu();
        BuildHUD();
        hudCanvas.SetActive(false);
        BuildLoading();
        loadingCanvas.SetActive(false);
        RefreshMenuLabels();
    }

    void BuildLoading()
    {
        loadingCanvas = MakeCanvas("LoadingCanvas", 30);
        MakePanel(loadingCanvas, "Background", new Color(0.05f, 0.08f, 0.05f, 1f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2000f, 1200f));
        MakeText(loadingCanvas, "Title", "N ZONE", 56, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(700f, 90f));
        loadingText = MakeText(loadingCanvas, "LoadingText", Localization.Get("loading"), 32,
            new Color(0.9f, 0.9f, 0.9f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(700f, 60f));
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

        MakeText(menuCanvas, "CharLabel", Localization.Get("select"), 24, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0f, -215f), new Vector2(500f, 36f));
        MakeButton(menuCanvas, "CharPrev", "<", 36, ButtonDark,
            new Vector2(0.5f, 1f), new Vector2(-260f, -280f), new Vector2(80f, 80f),
            () => CycleCharacter(-1));
        charNameText = MakeText(menuCanvas, "CharName", "", 30, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0f, -280f), new Vector2(420f, 80f));
        MakeButton(menuCanvas, "CharNext", ">", 36, ButtonDark,
            new Vector2(0.5f, 1f), new Vector2(260f, -280f), new Vector2(80f, 80f),
            () => CycleCharacter(1));

        MakeText(menuCanvas, "DiffLabel", Localization.Get("difficulty"), 24, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0f, -380f), new Vector2(400f, 36f));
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

        MakeButton(menuCanvas, "PlayButton", Localization.Get("play"), 36, ButtonGreen,
            new Vector2(0.5f, 0f), new Vector2(0f, 95f), new Vector2(340f, 90f), PressPlay);

        langButton = MakeButton(menuCanvas, "LangButton", "EN / ខ្មែរ", 22, ButtonDark,
            new Vector2(1f, 1f), new Vector2(-80f, -40f), new Vector2(150f, 50f), ToggleLanguage);
    }

    void CycleCharacter(int dir)
    {
        if (characterSelect == null || characterSelect.characters.Count == 0) return;
        selectedCharIndex = (selectedCharIndex + dir + characterSelect.characters.Count)
            % characterSelect.characters.Count;
        characterSelect.Select(selectedCharIndex);
        bootstrap?.RebuildPlayerModel();
        RefreshMenuLabels();
    }

    void SelectDifficulty(Difficulty d)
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

    void ToggleLanguage()
    {
        Localization.Toggle();
        RefreshMenuLabels();
        // HUD labels use Localization too; refresh the visible counters.
        if (HUD.Instance != null && GameManager.Instance != null)
            HUD.Instance.RefreshCounts(GameManager.Instance.aliveCount, GameManager.Instance.killCount);
    }

    void RefreshMenuLabels()
    {
        if (charNameText != null && characterSelect != null && characterSelect.Selected != null)
        {
            var d = characterSelect.Selected;
            charNameText.text = d.characterName + "  •  " +
                (d.gender == Gender.Male ? Localization.Get("male") : Localization.Get("female"));
        }
    }

    // Same code path as the Play button — the editor play test calls
    // this. Match setup (map, characters, bots) is deferred to here
    // and spread across frames behind the loading screen, so a weak
    // phone never freezes on black.
    public void PressPlay()
    {
        if (menuCanvas == null || loading) return;
        loading = true;
        menuCanvas.SetActive(false);
        if (loadingText != null) loadingText.text = Localization.Get("loading");
        loadingCanvas.SetActive(true);
        if (bootstrap != null)
            bootstrap.BeginMatch(selectedDifficulty, OnMatchReady);
        else
            OnMatchReady();
    }

    void OnMatchReady()
    {
        loading = false;
        loadingCanvas.SetActive(false);
        hudCanvas.SetActive(true);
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

        hud.hpText = MakeText(hudCanvas, "HPText", "", 26, Color.white,
            new Vector2(0f, 1f), new Vector2(150f, -35f), new Vector2(300f, 40f), TextAnchor.MiddleLeft);
        hud.zoneText = MakeText(hudCanvas, "ZoneText", "", 26, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0f, -35f), new Vector2(400f, 40f));
        hud.aliveText = MakeText(hudCanvas, "AliveText", "", 26, Color.white,
            new Vector2(1f, 1f), new Vector2(-140f, -35f), new Vector2(260f, 40f), TextAnchor.MiddleRight);
        hud.killText = MakeText(hudCanvas, "KillText", "", 26, Color.white,
            new Vector2(1f, 1f), new Vector2(-140f, -80f), new Vector2(260f, 40f), TextAnchor.MiddleRight);
        hud.ammoText = MakeText(hudCanvas, "AmmoText", "", 26, Color.white,
            new Vector2(1f, 0f), new Vector2(-170f, 270f), new Vector2(300f, 40f), TextAnchor.MiddleRight);
        hud.wallText = MakeText(hudCanvas, "WallText", "", 22, Color.white,
            new Vector2(1f, 0f), new Vector2(-170f, 220f), new Vector2(300f, 36f), TextAnchor.MiddleRight);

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
        MakeButton(hudCanvas, "WallButton", Localization.Get("wall"), 20, ButtonDark,
            new Vector2(1f, 0f), new Vector2(-320f, 120f), new Vector2(110f, 80f),
            () => mobile?.OnWallButton());
        MakeButton(hudCanvas, "ReloadButton", "R", 28, ButtonDark,
            new Vector2(1f, 0f), new Vector2(-320f, 240f), new Vector2(80f, 80f),
            () => mobile?.OnReloadButton());
        MakeButton(hudCanvas, "PauseButton", "II", 28, ButtonDark,
            new Vector2(1f, 1f), new Vector2(-40f, -140f), new Vector2(60f, 60f),
            () => GameManager.Instance?.TogglePause(true));

        // Pause panel (hidden).
        var pausePanel = MakePanel(hudCanvas, "PausePanel", PanelDark,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2000f, 1200f));
        MakeText(pausePanel, "PauseTitle", Localization.Get("pause"), 48, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 80f), new Vector2(400f, 80f));
        MakeButton(pausePanel, "ResumeButton", Localization.Get("resume"), 30, ButtonGreen,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(280f, 80f),
            () => GameManager.Instance?.TogglePause(false));
        pausePanel.SetActive(false);
        hud.pausePanel = pausePanel;

        // Victory / defeat panel (hidden).
        var endPanel = MakePanel(hudCanvas, "EndPanel", PanelDark,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2000f, 1200f));
        hud.endTitleText = MakeText(endPanel, "EndTitle", "", 56, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(600f, 90f));
        hud.endStatsText = MakeText(endPanel, "EndStats", "", 28, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(600f, 50f));
        MakeButton(endPanel, "PlayAgainButton", Localization.Get("play"), 30, ButtonGreen,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -90f), new Vector2(300f, 80f),
            () => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex));
        endPanel.SetActive(false);
        hud.endPanel = endPanel;

        // HUD's language button: HUD.Awake already ran (the button was
        // null then, so its own listener was never added). The button
        // already toggles the language via BuildMenu, so just hand it over.
        hud.languageButton = langButton;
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
