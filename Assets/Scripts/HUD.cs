// N Zone — HUD.cs
// HUD: HP, armour, ammo, alive, kills, zone timer, minimap, pause,
// victory/defeat screens, Khmer/English toggle. Landscape phone layout.
//
// Non-English labels are pre-shaped sprites (LocalizedSprites — legacy UI
// Text cannot shape Khmer), shown next to Latin-digit values when
// the language is Khmer. In English the value Text carries the full
// "HP: 100/100" string and the label sprite is hidden. MenuUI builds
// the objects and wires the references; this class owns the values.
using UnityEngine;
using System.Collections.Generic;
using UnityEngine.UI;

public class HUD : MonoBehaviour
{
    public static HUD Instance { get; private set; }

    [Header("UI refs (wired by MenuUI at runtime)")]
    public Text hpText;
    public Text ammoText;
    public Text aliveText;
    public Text killText;
    public Text zoneText;
    public Text wallText;
    public Image hpLabel;
    public Image ammoLabel;
    public Image aliveLabel;
    public Image killLabel;
    public Image zoneLabel;
    public Image wallLabel;
    public GameObject pausePanel;
    public GameObject endPanel;
    // Full-screen red hurt vignette (built by MenuUI as the HUD
    // canvas's first child, raycastTarget off so it never blocks
    // joystick/buttons). Alpha 0 when idle.
    public Image hurtVignette;
    public Text endTitleText;
    public Image endTitleImage;
    public Text endStatsText;
    public Image endStatsLabel;
    // Neon victory/defeat screen (MenuUI builds, HUD fills).
    public Text endKillsText;
    public Text endHeadshotsText;
    public Text endDamageText;
    public Text endTimeText;
    public Text endRewardCoinsText;
    public Text endRewardXpText;
    public Text endRewardGemsText;
    public readonly List<Image> endAccentImages = new List<Image>();
    int endHeadshots, endDamage, endCoinGain, endXpGain, endGemGain;
    public Text weaponText;
    public Image weaponLabel;
    public GameObject reloadIndicator;  // container, toggled while reloading
    public Button languageButton;
    public Image hpBarFill;
    // Mini HP readout inside the top-left profile card.
    public Text profileHpText;
    public Image profileHpBarFill;
    public RectTransform minimapPanel;
    public RectTransform minimapPlayerDot;
    public RectTransform minimapZoneRing;
    public readonly List<RectTransform> minimapBotDots =
        new List<RectTransform>();
    float minimapTimer;
    public readonly List<RectTransform> enemyMarkers =
        new List<RectTransform>();
    public readonly List<Text> enemyMarkerDistances =
        new List<Text>();
    public readonly List<Text> enemyMarkerNames =
        new List<Text>();
    public readonly List<RectTransform> enemyMarkerHpFills =
        new List<RectTransform>();
    public readonly List<Image> enemyMarkerHpImages =
        new List<Image>();
    public readonly List<RectTransform> edgeIndicators =
        new List<RectTransform>();
    public GameObject hitMarker;
    public Text hitMarkerText;
    float hitMarkerUntil;
    float hitMarkerDuration = 0.45f;
    float hitMarkerBaseScale = 1.25f;
    // Pooled floating damage numbers (built by MenuUI, 12 slots).
    // Digits read the same in Khmer and English.
    public readonly List<RectTransform> damageNumbers =
        new List<RectTransform>();
    public readonly List<Text> damageNumberTexts =
        new List<Text>();
    public int LastDamageNumber { get; private set; }
    public int DamageNumbersShown { get; private set; }
    const int DamagePoolSize = 16;
    readonly Vector3[] damageWorldPos = new Vector3[DamagePoolSize];
    readonly float[] damageStart = new float[DamagePoolSize];
    readonly bool[] damageKill = new bool[DamagePoolSize];
    readonly bool[] damageActive = new bool[DamagePoolSize];
    int damageNextSlot;
    Canvas damageCanvas;
    static readonly string[] DamageStrings = BuildDamageStrings();
    static string[] BuildDamageStrings()
    {
        var values = new string[301];
        for (int i = 0; i < values.Length; i++)
            values[i] = i.ToString();
        return values;
    }
    public bool HitMarkerVisible => hitMarker != null &&
        hitMarker.activeSelf;
    public bool LastHitMarkerKill { get; private set; }
    public int VisibleEnemyMarkerCount { get; private set; }
    // Auto enemy-position detection (Lyly): firing / nearby /
    // visible enemies are marked for a few seconds with marker +
    // distance, minimap dot, edge indicator and a HUD banner.
    public GameObject detectedBanner;
    public GameObject lootPrompt;
    // "No cover walls left" notice (never a silent no-op).
    public GameObject wallNotice;
    float wallNoticeUntil;
    public bool WallNoticeVisible => wallNotice != null &&
        wallNotice.activeSelf;
    public void ShowWallNotice()
    {
        if (wallNotice == null) return;
        wallNotice.SetActive(true);
        wallNoticeUntil = Time.unscaledTime + 1.6f;
    }
    public readonly List<RectTransform> minimapBoxDots =
        new List<RectTransform>();
    public void SetLootPrompt(bool show)
    {
        if (lootPrompt != null && lootPrompt.activeSelf != show)
            lootPrompt.SetActive(show);
    }
    public GameObject scopeOverlay;
    public int DetectedCount { get; private set; }
    readonly float[] detectedUntil = new float[11];
    public bool IsDetected(int botIndex) =>
        botIndex >= 0 && botIndex < 11 &&
        Time.time < detectedUntil[botIndex];
    public void SetScope(bool show)
    {
        if (scopeOverlay != null && scopeOverlay.activeSelf != show)
            scopeOverlay.SetActive(show);
    }
    // Dynamic crosshair (run-and-shoot): tick gap follows the
    // player's live spread multiplier — tight standing/crouch/
    // prone/snap, wide at a sprint. Ticks are built by MenuUI;
    // resolved lazily by name so no wiring change is needed.
    readonly RectTransform[] crosshairTicks = new RectTransform[4];
    bool crosshairResolved;
    public float CrosshairGap { get; private set; } = 14f;
    public void SetCrosshairSpread(float spreadMultiplier)
    {
        float gap = Mathf.Clamp(8f + spreadMultiplier * 9f, 10f, 34f);
        if (!crosshairResolved)
        {
            var cross = GameObject.Find("Crosshair");
            if (cross == null) return;
            int n = 0;
            foreach (Transform child in cross.transform)
                if (child.name == "CrosshairTick" && n < 4)
                    crosshairTicks[n++] = child as RectTransform;
            crosshairResolved = n == 4;
            if (!crosshairResolved) return;
        }
        if (Mathf.Abs(gap - CrosshairGap) < 0.25f) return;
        CrosshairGap = gap;
        // Tick order from MenuUI: top, bottom, left, right.
        crosshairTicks[0].anchoredPosition = new Vector2(0f, gap);
        crosshairTicks[1].anchoredPosition = new Vector2(0f, -gap);
        crosshairTicks[2].anchoredPosition = new Vector2(-gap, 0f);
        crosshairTicks[3].anchoredPosition = new Vector2(gap, 0f);
    }
    public int EdgeIndicatorCount { get; private set; }
    readonly bool[] markerVisible = new bool[11];
    readonly bool[] edgeVisible = new bool[11];
    float markerTimer;
    // Cached scene references: no per-frame Find/GetComponent in
    // the minimap/marker hot paths. Slots retry only while null
    // (bots spawn after HUD build); Unity fake-null re-resolves
    // after a scene reload.
    Camera cachedCam;
    Transform cachedPlayer;
    ZoneManager cachedZone;
    readonly Transform[] botTransforms = new Transform[11];
    readonly Health[] botHealth = new Health[11];
    readonly WeaponSystem[] botWeapons = new WeaponSystem[11];
    readonly BotAI[] botAIs = new BotAI[11];
    readonly string[] botNames = new string[11];
    Canvas markerCanvas;
    float nextCacheResolve;
    readonly int[] lastMarkerDistance = new int[11];
    readonly int[] lastMarkerHp = new int[11];
    readonly float[] markerHpFlashUntil = new float[11];
    readonly bool[] markerHpFlashing = new bool[11];
    readonly RaycastHit[] losHits = new RaycastHit[32];
    Vector2 lastPlayerDotPos = new Vector2(9999f, 9999f);
    float lastPlayerDotYaw = 9999f;
    Vector2 lastZoneRingPos = new Vector2(9999f, 9999f);
    float lastZoneRingSize = -1f;

    // Cached values so a language toggle can re-render everything.
    int lastHp = 100, lastMaxHp = 100, lastArmour;
    int lastMag, lastReserve;
    int lastAlive = 6, lastKills; // 1 player + 5 bots
    float lastZoneSeconds, lastZoneRadius;
    int lastWalls = 2;
    WeaponType lastWeapon = WeaponType.Pistol;
    bool reloading;
    // Rendered-value caches: Refresh* is called per frame by
    // gameplay, so unchanged values skip string building entirely.
    bool renderedKhmer, renderedAmmoKhmer, renderedCountsKhmer;
    bool renderedZoneKhmer, renderedWallsKhmer, renderedWeaponKhmer;
    bool renderedKnown;
    Language renderedLang = Language.Khmer;
    int renderedHp = -999, renderedMaxHp, renderedArmour;
    int renderedMag = -999, renderedReserve;
    int renderedAlive = -999, renderedKills;
    int renderedZoneSec = -999, renderedZoneRadius;
    int renderedWalls = -999;
    WeaponType renderedWeapon;
    bool renderedWeaponKnown;
    UnityEngine.UI.LayoutElement weaponLabelLayout;
    float endTime;
    string endTitleKey; // "victory" / "defeat" once the match ends
    float hurtAlpha;    // decaying flash from FlashHurt()
    float shownVignetteAlpha = -1f;
    public float HurtVignetteAlpha => shownVignetteAlpha < 0f ? 0f : shownVignetteAlpha;

    // True when labels show as sprites (every non-English
    // language); value texts then carry only ": <numbers>".
    static bool Khmer => Localization.Current != Language.English;
    static Language SpriteLang => Localization.Current;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        for (int i = 0; i < 11; i++)
        {
            lastMarkerDistance[i] = -999;
            lastMarkerHp[i] = -999;
        }
        if (languageButton != null)
            languageButton.onClick.AddListener(() => { Localization.Toggle(); RefreshLanguage(); });
    }

    // Toggle Khmer label sprites vs English label text and re-render
    // every cached value in the new language.
    public void RefreshLanguage()
    {
        renderedLang = SpriteLang;
        renderedKnown = false;
        renderedHp = renderedMag = renderedAlive = -999;
        renderedZoneSec = renderedWalls = -999;
        renderedWeaponKnown = false;
        SetLabel(hpLabel, "health"); SetLabel(ammoLabel, "ammo");
        SetLabel(aliveLabel, "alive"); SetLabel(killLabel, "kills");
        SetLabel(zoneLabel, "zone"); SetLabel(wallLabel, "wall");
        SetLabel(endStatsLabel, "kills");
        ApplyHealth(); ApplyAmmo(); ApplyCounts(); ApplyZone(); ApplyWalls();
        ApplyWeapon(); ApplyReloading();
        ApplyEndTitle(); ApplyEndStats();
    }

    static void SetLabel(Image label, string key)
    {
        if (label == null) return;
        label.sprite = LocalizedSprites.GetCurrent(key);
        label.gameObject.SetActive(Khmer && label.sprite != null);
        // Sprite aspect differs per language; keep the pill snug.
        var le = label.GetComponent<UnityEngine.UI.LayoutElement>();
        if (le != null && label.sprite != null &&
            le.preferredHeight > 0f)
            le.preferredWidth = le.preferredHeight *
                label.sprite.rect.width / label.sprite.rect.height;
    }

    public void RefreshHealth(int hp, int max, int armour)
    {
        lastHp = hp; lastMaxHp = max; lastArmour = armour;
        ApplyHealth();
    }

    void ApplyHealth()
    {
        if (renderedKnown && renderedKhmer == Khmer &&
            renderedHp == lastHp && renderedMaxHp == lastMaxHp &&
            renderedArmour == lastArmour) return;
        renderedKnown = true; renderedKhmer = Khmer;
        renderedHp = lastHp; renderedMaxHp = lastMaxHp;
        renderedArmour = lastArmour;
        float frac = lastMaxHp > 0
            ? Mathf.Clamp01((float)lastHp / lastMaxHp) : 0f;
        Color hpColour = frac > 0.5f
            ? new Color(0.25f, 0.85f, 0.35f, 1f)
            : frac > 0.25f ? new Color(0.98f, 0.72f, 0.25f, 1f)
            : new Color(0.90f, 0.25f, 0.18f, 1f);
        if (hpBarFill != null)
        {
            hpBarFill.fillAmount = frac;
            hpBarFill.color = hpColour;
        }
        if (profileHpBarFill != null)
        {
            profileHpBarFill.fillAmount = frac;
            profileHpBarFill.color = hpColour;
        }
        if (profileHpText != null)
            profileHpText.text = lastHp.ToString();
        if (hpText == null) return;
        hpText.text = Khmer
            ? $": {lastHp}/{lastMaxHp}  +{lastArmour}"
            : $"{Localization.GetEnglish("health")}: {lastHp}/{lastMaxHp}  +{lastArmour}";
    }

    public void RefreshAmmo(int mag, int reserve)
    {
        lastMag = mag; lastReserve = reserve;
        ApplyAmmo();
    }

    void ApplyAmmo()
    {
        if (renderedMag == lastMag && renderedReserve == lastReserve &&
            renderedAmmoKhmer == Khmer) return;
        renderedMag = lastMag; renderedReserve = lastReserve;
        renderedAmmoKhmer = Khmer;
        if (ammoText == null) return;
        ammoText.text = Khmer
            ? $": {lastMag} / {lastReserve}"
            : $"{Localization.GetEnglish("ammo")}: {lastMag} / {lastReserve}";
    }

    public void RefreshCounts(int alive, int kills)
    {
        lastAlive = alive; lastKills = kills;
        ApplyCounts();
    }

    void ApplyCounts()
    {
        if (renderedAlive == lastAlive && renderedKills == lastKills &&
            renderedCountsKhmer == Khmer) return;
        renderedAlive = lastAlive; renderedKills = lastKills;
        renderedCountsKhmer = Khmer;
        if (aliveText != null)
            aliveText.text = Khmer ? $": {lastAlive}"
                : $"{Localization.GetEnglish("alive")}: {lastAlive}";
        if (killText != null)
            killText.text = Khmer ? $": {lastKills}"
                : $"{Localization.GetEnglish("kills")}: {lastKills}";
    }

    public void RefreshZone(float seconds, float radius)
    {
        lastZoneSeconds = seconds; lastZoneRadius = radius;
        ApplyZone();
    }

    void ApplyZone()
    {
        int sec = Mathf.CeilToInt(lastZoneSeconds);
        int radius = Mathf.RoundToInt(lastZoneRadius);
        if (renderedZoneSec == sec && renderedZoneRadius == radius &&
            renderedZoneKhmer == Khmer) return;
        renderedZoneSec = sec; renderedZoneRadius = radius;
        renderedZoneKhmer = Khmer;
        if (zoneText != null)
        {
            string value = $"{sec}s  R{radius}";
            bool danger = cachedZone != null &&
                (cachedZone.PlayerOutside || cachedZone.IsShrinking);
            if (danger) value = "! " + value;
            zoneText.text = Khmer ? ": " + value
                : $"{Localization.GetEnglish("zone")}: {value}";
            zoneText.color = danger
                ? new Color(1f, 0.35f, 0.3f) : Color.white;
        }
    }

    public void RefreshWalls(int count)
    {
        lastWalls = count;
        ApplyWalls();
    }

    void ApplyWalls()
    {
        if (renderedWalls == lastWalls && renderedWallsKhmer == Khmer)
            return;
        renderedWalls = lastWalls; renderedWallsKhmer = Khmer;
        if (wallText == null) return;
        wallText.text = Khmer ? $": {lastWalls}"
            : $"{Localization.GetEnglish("wall")}: {lastWalls}";
    }

    // Equipped-weapon name next to the ammo counter, both languages
    // (Khmer sprite weapon_<type>, English text).
    public void RefreshWeapon(WeaponType type)
    {
        lastWeapon = type;
        ApplyWeapon();
    }

    void ApplyWeapon()
    {
        if (renderedWeaponKnown && renderedWeapon == lastWeapon &&
            renderedWeaponKhmer == Khmer) return;
        renderedWeaponKnown = true;
        renderedWeapon = lastWeapon; renderedWeaponKhmer = Khmer;
        string key = "weapon_" + lastWeapon.ToString().ToLowerInvariant();
        if (weaponLabel != null)
        {
            SetLabel(weaponLabel, key);
            // Sprite aspect differs per weapon; keep the pill snug.
            if (weaponLabelLayout == null)
                weaponLabelLayout = weaponLabel
                    .GetComponent<UnityEngine.UI.LayoutElement>();
            if (weaponLabelLayout != null && weaponLabel.sprite != null)
                weaponLabelLayout.preferredWidth =
                    weaponLabelLayout.preferredHeight *
                    weaponLabel.sprite.rect.width /
                    weaponLabel.sprite.rect.height;
        }
        if (weaponText != null)
            weaponText.text = Khmer ? "" : Localization.GetEnglish(key);
    }

    public void SetReloading(bool value)
    {
        if (reloading == value && reloadIndicator != null &&
            reloadIndicator.activeSelf == value) return;
        reloading = value;
        ApplyReloading();
    }

    void ApplyReloading()
    {
        if (reloadIndicator != null &&
            reloadIndicator.activeSelf != reloading)
            reloadIndicator.SetActive(reloading);
    }

    public void ShowPause(bool show)
    {
        // MenuUI builds before HUD.Awake in some orders, so the
        // wired reference can be missing; resolve by name once.
        if (pausePanel == null)
        {
            var t = transform.root.Find("HUDCanvasRuntime/PausePanel");
            if (t == null)
                foreach (var c in FindObjectsOfType<Canvas>(true))
                    if (c.name == "HUDCanvasRuntime")
                    { var f = c.transform.Find("PausePanel");
                      if (f != null) { t = f; break; } }
            if (t != null) pausePanel = t.gameObject;
        }
        if (pausePanel != null && pausePanel.activeSelf != show)
            pausePanel.SetActive(show);
    }

    // Red flash when the player takes damage (visual pair for the
    // hurt sound/buzz). Decays in Update; under 30 HP a gentle
    // pulse stays on as a low-HP warning.
    public void FlashHurt() { hurtAlpha = 0.45f; }

    // Big, longer, pulsing hit marker: red on hit, gold on kill.
    // The X arms sit around the (smaller) crosshair, so aim stays
    // readable while the hit is unmistakable.
    public void ShowHitMarker(bool kill)
    {
        LastHitMarkerKill = kill;
        hitMarkerDuration = kill ? 0.80f : 0.45f;
        hitMarkerBaseScale = kill ? 1.45f : 1.15f;
        hitMarkerUntil = Time.unscaledTime + hitMarkerDuration;
        if (hitMarker != null)
        {
            if (!hitMarker.activeSelf) hitMarker.SetActive(true);
            float scale = hitMarkerBaseScale * 1.25f;
            hitMarker.transform.localScale =
                new Vector3(scale, scale, 1f);
        }
        if (hitMarkerText != null)
            hitMarkerText.color = kill
                ? new Color(1f, 0.72f, 0.16f, 1f)
                : new Color(1f, 0.16f, 0.10f, 1f);
    }

    // Floating damage number at a world position (WeaponSystem
    // calls this on every landed hit). Pooled by MenuUI; after
    // pool creation this allocates nothing for damage 0..300
    // (pre-built digit strings, round-robin slots).
    public void ShowDamageNumber(int damage, Vector3 worldPosition, bool kill)
    {
        LastDamageNumber = damage;
        DamageNumbersShown++;
        int pool = damageNumbers.Count;
        if (pool == 0 || damageNumberTexts.Count == 0) return;
        if (pool > DamagePoolSize) pool = DamagePoolSize;
        int slot = damageNextSlot % pool;
        damageNextSlot++;
        var rect = damageNumbers[slot];
        var text = slot < damageNumberTexts.Count
            ? damageNumberTexts[slot] : null;
        if (rect == null || text == null) return;
        damageWorldPos[slot] = worldPosition;
        damageStart[slot] = Time.unscaledTime;
        damageKill[slot] = kill;
        damageActive[slot] = true;
        text.text = damage >= 0 && damage < DamageStrings.Length
            ? DamageStrings[damage] : damage.ToString();
        text.fontSize = kill ? 48 : 36;
        text.color = kill
            ? new Color(1f, 0.62f, 0.10f, 1f)
            : new Color(1f, 0.92f, 0.45f, 1f);
        if (!rect.gameObject.activeSelf)
            rect.gameObject.SetActive(true);
        UpdateDamageNumber(slot, 0f);
    }

    void UpdateDamageNumbers()
    {
        int pool = damageNumbers.Count;
        if (pool > DamagePoolSize) pool = DamagePoolSize;
        for (int i = 0; i < pool; i++)
        {
            if (!damageActive[i]) continue;
            float age = Time.unscaledTime - damageStart[i];
            if (age >= 0.7f)
            {
                damageActive[i] = false;
                var rect = damageNumbers[i];
                if (rect != null && rect.gameObject.activeSelf)
                    rect.gameObject.SetActive(false);
                continue;
            }
            UpdateDamageNumber(i, age);
        }
    }

    void UpdateDamageNumber(int slot, float age)
    {
        var rect = damageNumbers[slot];
        if (rect == null) return;
        if (cachedCam == null) cachedCam = Camera.main;
        if (cachedCam == null) return;
        if (damageCanvas == null)
            damageCanvas = rect.GetComponentInParent<Canvas>();
        float scale = damageCanvas != null
            ? damageCanvas.scaleFactor : 1f;
        if (scale <= 0f) scale = 1f;
        Vector3 screen = cachedCam.WorldToScreenPoint(
            damageWorldPos[slot]);
        bool visible = screen.z > 0f;
        if (rect.gameObject.activeSelf != visible)
            rect.gameObject.SetActive(visible);
        if (!visible) return;
        float t = age / 0.7f;
        // Rise ~58 canvas units, slight sideways drift on kills,
        // pop scale at birth, fade over the last third.
        float rise = 58f * t;
        float drift = damageKill[slot] ? 14f * t : 0f;
        rect.anchoredPosition = new Vector2(
            screen.x / scale - Screen.width / scale * 0.5f + drift,
            screen.y / scale - Screen.height / scale * 0.5f + rise);
        float pop = age < 0.12f
            ? 1.30f - 0.30f * (age / 0.12f) : 1f;
        float baseScale = damageKill[slot] ? 1.15f : 1f;
        float sc = baseScale * pop;
        rect.localScale = new Vector3(sc, sc, 1f);
        if (slot < damageNumberTexts.Count &&
            damageNumberTexts[slot] != null)
        {
            var text = damageNumberTexts[slot];
            var c = text.color;
            c.a = t < 0.62f ? 1f : 1f - (t - 0.62f) / 0.38f;
            text.color = c;
        }
    }

    void Update()
    {
        if (wallNotice != null && wallNotice.activeSelf &&
            Time.unscaledTime >= wallNoticeUntil)
            wallNotice.SetActive(false);
        UpdateMinimap();
        UpdateEnemyMarkers(false);
        UpdateDamageNumbers();
        if (hitMarker != null && hitMarker.activeSelf)
        {
            float remain = hitMarkerUntil - Time.unscaledTime;
            if (remain <= 0f) hitMarker.SetActive(false);
            else
            {
                float progress = 1f - remain / hitMarkerDuration;
                float markerPulse = hitMarkerBaseScale *
                    (1f + 0.22f * Mathf.Sin(progress * Mathf.PI));
                hitMarker.transform.localScale =
                    new Vector3(markerPulse, markerPulse, 1f);
            }
        }
        if (hurtVignette == null) return;
        hurtAlpha = Mathf.Max(0f, hurtAlpha - Time.unscaledDeltaTime * 1.2f);
        float pulse = lastHp > 0 && lastHp < 30
            ? 0.10f + 0.07f * Mathf.Sin(Time.unscaledTime * 4f)
            : 0f;
        float alpha = Mathf.Max(hurtAlpha, pulse);
        if (Mathf.Abs(alpha - shownVignetteAlpha) < 0.002f) return;
        shownVignetteAlpha = alpha;
        hurtVignette.color = new Color(0.8f, 0.05f, 0.05f, alpha);
    }

    // Resolve/cache player, camera, zone and bot references.
    // Find/GetComponent run only while a slot is still null.
    void ResolveCaches(bool bots, bool force = false)
    {
        // Missing slots (e.g. Bot6..Bot11, which never spawn in a
        // 5-bot match) retry at most twice a second, not per frame.
        bool missing = cachedCam == null || cachedPlayer == null ||
            cachedZone == null;
        if (!missing && bots)
            for (int i = 0; i < 11; i++)
                if (botTransforms[i] == null) { missing = true; break; }
        if (!missing) return;
        if (!force && Time.unscaledTime < nextCacheResolve) return;
        nextCacheResolve = Time.unscaledTime + 0.5f;
        if (cachedCam == null) cachedCam = Camera.main;
        if (cachedPlayer == null)
        {
            var player = GameObject.Find("Player");
            cachedPlayer = player != null ? player.transform : null;
        }
        if (cachedZone == null)
            cachedZone = FindObjectOfType<ZoneManager>();
        if (!bots) return;
        for (int i = 0; i < 11; i++)
        {
            if (botTransforms[i] != null) continue;
            var bot = GameObject.Find("Bot" + (i + 1));
            if (bot == null) continue;
            botTransforms[i] = bot.transform;
            botHealth[i] = bot.GetComponent<Health>();
            botWeapons[i] = bot.GetComponent<WeaponSystem>();
            botAIs[i] = bot.GetComponent<BotAI>();
            // Overhead label name from the model child
            // ("BotModel_Maly" -> "Maly").
            foreach (Transform child in bot.transform)
                if (child.name.StartsWith("BotModel_"))
                    botNames[i] = child.name.Substring(9);
        }
    }

    // World -> minimap disc coordinates (map is 320 m across,
    // clamped inside the circular mask so dots never sit in the
    // clipped corners).
    static Vector2 ToMap(Vector3 w, float size)
    {
        Vector2 m = new Vector2(w.x / 320f, w.z / 320f) * size;
        float maxR = size * 0.46f;
        float len = m.magnitude;
        if (len > maxR) m *= maxR / len;
        return m;
    }

    static void SetDot(RectTransform dot, bool show, Vector2 pos)
    {
        if (dot == null) return;
        if (dot.gameObject.activeSelf != show)
            dot.gameObject.SetActive(show);
        if (show && (dot.anchoredPosition - pos).sqrMagnitude > 0.01f)
            dot.anchoredPosition = pos;
    }

    // Lightweight 2D minimap (no second camera/render texture —
    // Y21-safe): gold player arrow, red bot dots, gold death-box
    // diamonds, clipped zone ring on a terrain backdrop.
    void UpdateMinimap()
    {
        if (minimapPanel == null || !minimapPanel.gameObject.activeInHierarchy)
            return;
        minimapTimer -= Time.unscaledDeltaTime;
        if (minimapTimer > 0f) return;
        minimapTimer = 0.2f;
        ResolveCaches(true);
        float size = minimapPanel.sizeDelta.x;
        if (cachedPlayer != null && minimapPlayerDot != null)
        {
            Vector2 pos = ToMap(cachedPlayer.position, size);
            if ((pos - lastPlayerDotPos).sqrMagnitude > 0.01f)
            {
                lastPlayerDotPos = pos;
                minimapPlayerDot.anchoredPosition = pos;
            }
            float yaw = cachedPlayer.eulerAngles.y;
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, lastPlayerDotYaw)) > 1f)
            {
                lastPlayerDotYaw = yaw;
                minimapPlayerDot.localRotation =
                    Quaternion.Euler(0f, 0f, -yaw);
            }
        }
        if (cachedZone != null && minimapZoneRing != null)
        {
            Vector2 pos = ToMap(cachedZone.Centre, size);
            float d = Mathf.Clamp(
                cachedZone.CurrentRadius * 2f / 320f, 0f, 1.4f) * size;
            if ((pos - lastZoneRingPos).sqrMagnitude > 0.01f)
            {
                lastZoneRingPos = pos;
                minimapZoneRing.anchoredPosition = pos;
            }
            if (Mathf.Abs(d - lastZoneRingSize) > 0.1f)
            {
                lastZoneRingSize = d;
                minimapZoneRing.sizeDelta = new Vector2(d, d);
            }
        }
        for (int i = 0; i < minimapBoxDots.Count; i++)
        {
            bool show = i < DeathLootBox.Active.Count &&
                        DeathLootBox.Active[i] != null;
            SetDot(minimapBoxDots[i], show, show
                ? ToMap(DeathLootBox.Active[i].transform.position, size)
                : Vector2.zero);
        }
        Vector3 playerPos = cachedPlayer != null
            ? cachedPlayer.position : Vector3.zero;
        for (int i = 0; i < minimapBotDots.Count && i < 11; i++)
        {
            var bot = botTransforms[i];
            var health = botHealth[i];
            bool alive = bot != null && health != null && !health.IsDead;
            float distSqr = alive
                ? (bot.position - playerPos).sqrMagnitude : 99999f;
            var botWeapon = botWeapons[i];
            bool firing = botWeapon != null &&
                Time.time - botWeapon.LastShotTime < 2.5f;
            bool show = alive && (distSqr <= 60f * 60f ||
                (firing && distSqr <= 90f * 90f) || IsDetected(i));
            SetDot(minimapBotDots[i], show,
                show ? ToMap(bot.position, size) : Vector2.zero);
        }
    }

    // Fair red enemy indicators: overhead red dot only with clear
    // line of sight (no wall-hack); edge indicator only for very
    // close or recently firing enemies off-screen. Visibility
    // refreshes at 12.5 Hz; positions track every frame from
    // cached references with a non-allocating LOS raycast.
    public void UpdateEnemyMarkers(bool force)
    {
        if (enemyMarkers.Count == 0) return;
        ResolveCaches(true, force);
        if (cachedCam == null || cachedPlayer == null) return;
        markerTimer -= Time.unscaledDeltaTime;
        bool refreshVisibility = force || markerTimer <= 0f;
        if (refreshVisibility) markerTimer = 0.08f;
        if (markerCanvas == null && enemyMarkers[0] != null)
            markerCanvas = enemyMarkers[0]
                .GetComponentInParent<Canvas>();
        float canvasScale = markerCanvas != null
            ? markerCanvas.scaleFactor : 1f;
        if (canvasScale <= 0f) canvasScale = 1f;
        float halfW = Screen.width / canvasScale * 0.5f;
        float halfH = Screen.height / canvasScale * 0.5f;
        Vector3 playerPos = cachedPlayer.position;
        Vector3 camPos = cachedCam.transform.position;
        int visibleCount = 0, edgeCount = 0;
        for (int i = 0; i < 11 && i < enemyMarkers.Count; i++)
        {
            var bot = botTransforms[i];
            var health = botHealth[i];
            bool alive = bot != null && health != null && !health.IsDead;
            Vector3 botPos = alive ? bot.position : Vector3.zero;
            float distSqr = alive
                ? (botPos - playerPos).sqrMagnitude : 99999f;
            // Overhead anchor well above the head with a clear
            // gap (Lyly: "above the bot, a bit farther up").
            // Root y=1 is capsule centre, head top ~+0.85:
            // stand +1.75, crouch +1.35, prone +0.85 — name/HP
            // float above the body, never touching/in front.
            float overhead = 1.75f;
            var botAi = botAIs[i];
            if (botAi != null)
                overhead -= 0.40f * botAi.CrouchAmount +
                            0.90f * botAi.ProneAmount;
            if (overhead < 0.85f) overhead = 0.85f;
            Vector3 screen = alive
                ? cachedCam.WorldToScreenPoint(
                    botPos + Vector3.up * overhead)
                : Vector3.zero;
            bool onScreen = alive && screen.z > 0f &&
                screen.x > 30f && screen.x < Screen.width - 30f &&
                screen.y > 30f && screen.y < Screen.height - 30f;
            if (refreshVisibility)
            {
                markerVisible[i] = false;
                edgeVisible[i] = false;
                if (alive && distSqr <= 80f * 80f && onScreen)
                {
                    Vector3 chest = botPos + Vector3.up * 1.3f;
                    Vector3 toChest = chest - camPos;
                    float range = toChest.magnitude;
                    int hitCount = Physics.RaycastNonAlloc(
                        camPos, toChest / range, losHits, range);
                    float nearest = float.MaxValue;
                    bool nearestIsBot = false;
                    for (int h = 0; h < hitCount; h++)
                    {
                        var root = losHits[h].collider.transform.root;
                        if (root == cachedPlayer.root) continue;
                        if (losHits[h].distance < nearest)
                        {
                            nearest = losHits[h].distance;
                            nearestIsBot = root == bot.root;
                        }
                    }
                    markerVisible[i] = nearestIsBot;
                }
                var botWeapon = botWeapons[i];
                bool firing = botWeapon != null &&
                    Time.time - botWeapon.LastShotTime < 2.5f;
                edgeVisible[i] = alive && !markerVisible[i] &&
                    (distSqr <= 35f * 35f ||
                     (firing && distSqr <= 90f * 90f));
                // Auto-detection: visible (<=80 m LOS), firing
                // (<=95 m), or very close (<=28 m proximity sensor)
                // refreshes a timed mark; it then persists briefly
                // so the player can track the position.
                if (alive && (markerVisible[i] ||
                              (firing && distSqr <= 95f * 95f) ||
                              distSqr <= 28f * 28f))
                    detectedUntil[i] = Time.time +
                        (firing ? 3.5f : 2f);
                if (alive && IsDetected(i) && onScreen)
                    markerVisible[i] = true;
                if (alive && IsDetected(i) && !markerVisible[i])
                    edgeVisible[i] = true;
            }
            var marker = enemyMarkers[i];
            bool showMarker = markerVisible[i] && onScreen;
            if (marker != null)
            {
                if (marker.gameObject.activeSelf != showMarker)
                    marker.gameObject.SetActive(showMarker);
                if (showMarker)
                {
                    visibleCount++;
                    marker.anchoredPosition = new Vector2(
                        screen.x / canvasScale - halfW,
                        screen.y / canvasScale - halfH);
                    int distInt = Mathf.RoundToInt(
                        Mathf.Sqrt(distSqr));
                    if (distInt != lastMarkerDistance[i] &&
                        i < enemyMarkerDistances.Count &&
                        enemyMarkerDistances[i] != null)
                    {
                        lastMarkerDistance[i] = distInt;
                        enemyMarkerDistances[i].text =
                            distInt < DamageStrings.Length
                            ? DamageStrings[distInt] + "m"
                            : distInt + "m";
                    }
                    // Model child may appear after first cache;
                    // keep resolving the name until found.
                    if (botNames[i] == null && bot != null)
                        foreach (Transform child in bot)
                            if (child.name.StartsWith("BotModel_"))
                                botNames[i] =
                                    child.name.Substring(9);
                    if (i < enemyMarkerNames.Count &&
                        enemyMarkerNames[i] != null &&
                        botNames[i] != null &&
                        enemyMarkerNames[i].text != botNames[i])
                        enemyMarkerNames[i].text = botNames[i];
                    UpdateMarkerHp(i, health);
                }
            }
            var edge = i < edgeIndicators.Count ? edgeIndicators[i] : null;
            if (edge != null)
            {
                bool showEdge = edgeVisible[i] && alive;
                if (edge.gameObject.activeSelf != showEdge)
                    edge.gameObject.SetActive(showEdge);
                if (showEdge)
                {
                    edgeCount++;
                    Vector3 local = cachedCam.transform
                        .InverseTransformPoint(botPos);
                    Vector2 dir = new Vector2(local.x, local.z);
                    if (dir.sqrMagnitude < 0.001f) dir = Vector2.up;
                    dir.Normalize();
                    // Ellipse just inside the reference frame so
                    // indicators stay on smaller landscape screens.
                    edge.anchoredPosition = new Vector2(
                        dir.x * halfW * 0.88f, dir.y * halfH * 0.80f);
                    edge.localRotation = Quaternion.Euler(0f, 0f,
                        Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
                }
            }
        }
        VisibleEnemyMarkerCount = visibleCount;
        EdgeIndicatorCount = edgeCount;
        int detected = 0;
        for (int i = 0; i < 11; i++) if (IsDetected(i)) detected++;
        DetectedCount = detected;
        if (detectedBanner != null)
        {
            bool show = detected > 0;
            if (detectedBanner.activeSelf != show)
                detectedBanner.SetActive(show);
            if (show)
            {
                float pulse = 1f + 0.06f *
                    Mathf.Sin(Time.unscaledTime * 6f);
                detectedBanner.transform.localScale =
                    new Vector3(pulse, pulse, 1f);
            }
        }
    }

    // HP bar under the enemy red dot: fills from bot Health and
    // flashes white for 0.18 s when HP drops, so landed damage
    // is visible even before the damage number is read.
    void UpdateMarkerHp(int i, Health health)
    {
        if (health == null || i >= enemyMarkerHpFills.Count) return;
        int hp = health.CurrentHealth;
        if (hp < lastMarkerHp[i])
            markerHpFlashUntil[i] = Time.unscaledTime + 0.18f;
        bool flashing = Time.unscaledTime < markerHpFlashUntil[i];
        if (hp == lastMarkerHp[i] && flashing == markerHpFlashing[i])
            return;
        lastMarkerHp[i] = hp;
        markerHpFlashing[i] = flashing;
        var fill = enemyMarkerHpFills[i];
        if (fill != null)
        {
            float frac = health.maxHealth > 0
                ? Mathf.Clamp01((float)hp / health.maxHealth) : 0f;
            float w = 60f * frac;
            fill.sizeDelta = new Vector2(w, 6f);
            fill.anchoredPosition = new Vector2((w - 60f) * 0.5f, 0f);
        }
        if (i < enemyMarkerHpImages.Count &&
            enemyMarkerHpImages[i] != null)
        {
            float frac = health.maxHealth > 0
                ? Mathf.Clamp01((float)hp / health.maxHealth) : 0f;
            enemyMarkerHpImages[i].color = flashing
                ? Color.white
                : frac > 0.5f ? new Color(0.30f, 0.88f, 0.38f, 1f)
                : frac > 0.25f ? new Color(0.98f, 0.72f, 0.25f, 1f)
                : new Color(0.92f, 0.25f, 0.18f, 1f);
        }
    }

    public void ShowEndScreen(bool victory, int kills, float time) =>
        ShowEndScreen(victory, kills, time, 0, 0, 0, 0, 0);

    public void ShowEndScreen(bool victory, int kills, float time,
        int headshots, int damage, int coinGain, int xpGain, int gemGain)
    {
        lastKills = kills;
        endTitleKey = victory ? "victory" : "defeat";
        endTime = time;
        endHeadshots = headshots; endDamage = damage;
        endCoinGain = coinGain; endXpGain = xpGain; endGemGain = gemGain;
        if (endPanel != null) endPanel.SetActive(true);
        // Victory = cyan neon, defeat = red/purple neon.
        var accent = victory
            ? new Color(0.25f, 0.95f, 1f, 0.95f)
            : new Color(1f, 0.30f, 0.45f, 0.95f);
        foreach (var img in endAccentImages)
            if (img != null) img.color = accent;
        if (endTitleText != null) endTitleText.color = accent;
        ApplyEndTitle();
        ApplyEndStats();
    }

    void ApplyEndTitle()
    {
        if (endTitleKey == null) return;
        bool showSprite = Khmer && endTitleImage != null &&
                          LocalizedSprites.GetCurrent(endTitleKey) != null;
        if (endTitleImage != null)
        {
            endTitleImage.sprite =
                LocalizedSprites.GetCurrent(endTitleKey);
            endTitleImage.gameObject.SetActive(showSprite);
        }
        if (endTitleText != null)
        {
            endTitleText.gameObject.SetActive(!showSprite);
            endTitleText.text = Localization.GetEnglish(endTitleKey);
        }
    }

    void ApplyEndStats()
    {
        string time = $"{Mathf.FloorToInt(endTime / 60)}:{Mathf.FloorToInt(endTime % 60):00}";
        if (endStatsText != null)
            endStatsText.text = Khmer
                ? $": {lastKills}   {time}"
                : $"{Localization.GetEnglish("kills")}: {lastKills}   {time}";
        if (endKillsText != null) endKillsText.text = lastKills.ToString();
        if (endHeadshotsText != null)
            endHeadshotsText.text = endHeadshots.ToString();
        if (endDamageText != null) endDamageText.text = endDamage.ToString();
        if (endTimeText != null) endTimeText.text = time;
        if (endRewardCoinsText != null)
            endRewardCoinsText.text = "+" + endCoinGain + "  COINS";
        if (endRewardXpText != null)
            endRewardXpText.text = "+" + endXpGain + "  XP";
        if (endRewardGemsText != null)
            endRewardGemsText.text = endGemGain > 0
                ? "+" + endGemGain + "  GEM" : "";
    }
}
