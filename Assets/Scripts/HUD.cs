// N Zone — HUD.cs
// HUD: HP, armour, ammo, alive, kills, zone timer, minimap, pause,
// victory/defeat screens, Khmer/English toggle. Landscape phone layout.
//
// Khmer labels are pre-shaped sprites (see KhmerSprites — legacy UI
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
    public Text weaponText;
    public Image weaponLabel;
    public GameObject reloadIndicator;  // container, toggled while reloading
    public Button languageButton;
    public Image hpBarFill;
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
    public readonly List<RectTransform> edgeIndicators =
        new List<RectTransform>();
    public GameObject hitMarker;
    public Text hitMarkerText;
    float hitMarkerUntil;
    public bool HitMarkerVisible => hitMarker != null &&
        hitMarker.activeSelf;
    public bool LastHitMarkerKill { get; private set; }
    public int VisibleEnemyMarkerCount { get; private set; }
    // Auto enemy-position detection (Lyly): firing / nearby /
    // visible enemies are marked for a few seconds with marker +
    // distance, minimap dot, edge indicator and a HUD banner.
    public GameObject detectedBanner;
    public GameObject lootPrompt;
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
    public int EdgeIndicatorCount { get; private set; }
    readonly bool[] markerVisible = new bool[11];
    readonly bool[] edgeVisible = new bool[11];
    float markerTimer;

    // Cached values so a language toggle can re-render everything.
    int lastHp = 100, lastMaxHp = 100, lastArmour;
    int lastMag, lastReserve;
    int lastAlive = 6, lastKills; // 1 player + 5 bots
    float lastZoneSeconds, lastZoneRadius;
    int lastWalls = 2;
    WeaponType lastWeapon = WeaponType.Pistol;
    bool reloading;
    float endTime;
    string endTitleKey; // "victory" / "defeat" once the match ends
    float hurtAlpha;    // decaying flash from FlashHurt()
    float shownVignetteAlpha = -1f;
    public float HurtVignetteAlpha => shownVignetteAlpha < 0f ? 0f : shownVignetteAlpha;

    static bool Khmer => Localization.Current == Language.Khmer;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        if (languageButton != null)
            languageButton.onClick.AddListener(() => { Localization.Toggle(); RefreshLanguage(); });
    }

    // Toggle Khmer label sprites vs English label text and re-render
    // every cached value in the new language.
    public void RefreshLanguage()
    {
        SetLabel(hpLabel); SetLabel(ammoLabel); SetLabel(aliveLabel);
        SetLabel(killLabel); SetLabel(zoneLabel); SetLabel(wallLabel);
        SetLabel(endStatsLabel);
        ApplyHealth(); ApplyAmmo(); ApplyCounts(); ApplyZone(); ApplyWalls();
        ApplyWeapon(); ApplyReloading();
        ApplyEndTitle(); ApplyEndStats();
    }

    static void SetLabel(Image label)
    {
        if (label != null) label.gameObject.SetActive(Khmer && label.sprite != null);
    }

    public void RefreshHealth(int hp, int max, int armour)
    {
        lastHp = hp; lastMaxHp = max; lastArmour = armour;
        ApplyHealth();
    }

    void ApplyHealth()
    {
        if (hpBarFill != null)
        {
            float frac = lastMaxHp > 0
                ? Mathf.Clamp01((float)lastHp / lastMaxHp) : 0f;
            hpBarFill.fillAmount = frac;
            hpBarFill.color = frac > 0.5f
                ? new Color(0.25f, 0.85f, 0.35f, 1f)
                : frac > 0.25f ? new Color(0.98f, 0.72f, 0.25f, 1f)
                : new Color(0.90f, 0.25f, 0.18f, 1f);
        }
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
        if (zoneText != null)
        {
            string value = $"{Mathf.CeilToInt(lastZoneSeconds)}s  R{Mathf.RoundToInt(lastZoneRadius)}";
            zoneText.text = Khmer ? ": " + value
                : $"{Localization.GetEnglish("zone")}: {value}";
        }
    }

    public void RefreshWalls(int count)
    {
        lastWalls = count;
        ApplyWalls();
    }

    void ApplyWalls()
    {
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
        string key = "weapon_" + lastWeapon.ToString().ToLowerInvariant();
        if (weaponLabel != null)
        {
            weaponLabel.sprite = KhmerSprites.Get(key);
            SetLabel(weaponLabel);
            // Sprite aspect differs per weapon; keep the pill snug.
            var le = weaponLabel.GetComponent<UnityEngine.UI.LayoutElement>();
            if (le != null && weaponLabel.sprite != null)
                le.preferredWidth = le.preferredHeight *
                    weaponLabel.sprite.rect.width / weaponLabel.sprite.rect.height;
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
        if (reloadIndicator != null)
            reloadIndicator.SetActive(reloading);
    }

    public void ShowPause(bool show) { if (pausePanel != null) pausePanel.SetActive(show); }

    // Red flash when the player takes damage (visual pair for the
    // hurt sound/buzz). Decays in Update; under 30 HP a gentle
    // pulse stays on as a low-HP warning.
    public void FlashHurt() { hurtAlpha = 0.45f; }

    public void ShowHitMarker(bool kill)
    {
        LastHitMarkerKill = kill;
        hitMarkerUntil = Time.unscaledTime + (kill ? 0.55f : 0.28f);
        if (hitMarker != null)
        {
            hitMarker.SetActive(true);
            float scale = kill ? 1.55f : 1f;
            hitMarker.transform.localScale = new Vector3(scale, scale, 1f);
        }
        if (hitMarkerText != null)
            hitMarkerText.color = kill
                ? new Color(1f, 0.72f, 0.16f, 1f)
                : new Color(1f, 0.16f, 0.10f, 1f);
    }

    void Update()
    {
        UpdateMinimap();
        UpdateEnemyMarkers(false);
        if (hitMarker != null && hitMarker.activeSelf &&
            Time.unscaledTime > hitMarkerUntil)
            hitMarker.SetActive(false);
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

    // Lightweight 2D minimap (no second camera/render texture —
    // Y21-safe): gold player dot, red bot dots, zone ring.
    void UpdateMinimap()
    {
        if (minimapPanel == null || !minimapPanel.gameObject.activeInHierarchy)
            return;
        minimapTimer -= Time.unscaledDeltaTime;
        if (minimapTimer > 0f) return;
        minimapTimer = 0.2f;
        float size = minimapPanel.sizeDelta.x;
        Vector2 ToMap(Vector3 w) => new Vector2(
            Mathf.Clamp(w.x / 320f, -0.5f, 0.5f) * size,
            Mathf.Clamp(w.z / 320f, -0.5f, 0.5f) * size);
        var player = GameObject.Find("Player");
        if (player != null && minimapPlayerDot != null)
            minimapPlayerDot.anchoredPosition = ToMap(player.transform.position);
        var zone = FindObjectOfType<ZoneManager>();
        if (zone != null && minimapZoneRing != null)
        {
            minimapZoneRing.anchoredPosition = ToMap(zone.Centre);
            float d = Mathf.Clamp(zone.CurrentRadius * 2f / 320f, 0f, 1.4f) * size;
            minimapZoneRing.sizeDelta = new Vector2(d, d);
        }
        for (int i = 0; i < minimapBoxDots.Count; i++)
        {
            var dot = minimapBoxDots[i];
            if (dot == null) continue;
            bool show = i < DeathLootBox.Active.Count &&
                        DeathLootBox.Active[i] != null;
            dot.gameObject.SetActive(show);
            if (show)
                dot.anchoredPosition =
                    ToMap(DeathLootBox.Active[i].transform.position);
        }
        for (int i = 0; i < minimapBotDots.Count; i++)
        {
            var bot = GameObject.Find("Bot" + (i + 1));
            var dot = minimapBotDots[i];
            if (dot == null) continue;
            var health = bot != null ? bot.GetComponent<Health>() : null;
            var playerObj = GameObject.Find("Player");
            float dist = bot != null && playerObj != null
                ? Vector3.Distance(bot.transform.position,
                    playerObj.transform.position) : 999f;
            var botWeapon = bot != null
                ? bot.GetComponent<WeaponSystem>() : null;
            bool firing = botWeapon != null &&
                Time.time - botWeapon.LastShotTime < 2.5f;
            bool show = bot != null && health != null && !health.IsDead &&
                (dist <= 60f || (firing && dist <= 90f) || IsDetected(i));
            dot.gameObject.SetActive(show);
            if (show) dot.anchoredPosition = ToMap(bot.transform.position);
        }
    }

    // Fair red enemy indicators: overhead red dot only with clear
    // line of sight (no wall-hack); edge indicator only for very
    // close or recently firing enemies off-screen.
    public void UpdateEnemyMarkers(bool force)
    {
        if (enemyMarkers.Count == 0) return;
        var cam = Camera.main;
        var player = GameObject.Find("Player");
        if (cam == null || player == null) return;
        markerTimer -= Time.unscaledDeltaTime;
        bool refreshVisibility = force || markerTimer <= 0f;
        if (refreshVisibility) markerTimer = 0.08f;
        int visibleCount = 0, edgeCount = 0;
        for (int i = 0; i < 11 && i < enemyMarkers.Count; i++)
        {
            var bot = GameObject.Find("Bot" + (i + 1));
            var health = bot != null ? bot.GetComponent<Health>() : null;
            bool alive = bot != null && health != null && !health.IsDead;
            float dist = alive ? Vector3.Distance(
                bot.transform.position, player.transform.position) : 999f;
            Vector3 head = alive ? bot.transform.position +
                Vector3.up * 2.08f : Vector3.zero;
            Vector3 screen = alive
                ? cam.WorldToScreenPoint(head) : Vector3.zero;
            bool onScreen = alive && screen.z > 0f &&
                screen.x > 30f && screen.x < Screen.width - 30f &&
                screen.y > 30f && screen.y < Screen.height - 30f;
            if (refreshVisibility)
            {
                markerVisible[i] = false;
                edgeVisible[i] = false;
                if (alive && dist <= 80f && onScreen)
                {
                    Vector3 chest = bot.transform.position + Vector3.up * 1.3f;
                    Vector3 origin = cam.transform.position;
                    Vector3 toChest = chest - origin;
                    var hits = Physics.RaycastAll(origin,
                        toChest.normalized, toChest.magnitude);
                    System.Array.Sort(hits,
                        (a, b) => a.distance.CompareTo(b.distance));
                    foreach (var hit in hits)
                    {
                        if (hit.collider.transform.root ==
                            bot.transform.root)
                        { markerVisible[i] = true; break; }
                        if (hit.collider.GetComponentInParent<
                                PlayerController>() != null) continue;
                        break;
                    }
                }
                var botWeapon = bot != null
                    ? bot.GetComponent<WeaponSystem>() : null;
                bool firing = botWeapon != null &&
                    Time.time - botWeapon.LastShotTime < 2.5f;
                edgeVisible[i] = alive && !markerVisible[i] &&
                    (dist <= 35f || (firing && dist <= 90f));
                // Auto-detection: visible (<=80 m LOS), firing
                // (<=95 m), or very close (<=28 m proximity sensor)
                // refreshes a timed mark; it then persists briefly
                // so the player can track the position.
                if (alive && (markerVisible[i] ||
                              (firing && dist <= 95f) || dist <= 28f))
                    detectedUntil[i] = Time.time +
                        (firing ? 3.5f : 2f);
                if (alive && IsDetected(i) && onScreen)
                    markerVisible[i] = true;
                if (alive && IsDetected(i) && !markerVisible[i])
                    edgeVisible[i] = true;
            }
            var marker = enemyMarkers[i];
            if (marker != null)
            {
                marker.gameObject.SetActive(markerVisible[i] && onScreen);
                if (markerVisible[i] && onScreen)
                {
                    visibleCount++;
                    var canvas = marker.GetComponentInParent<Canvas>();
                    float scale = canvas != null
                        ? canvas.scaleFactor : 1f;
                    float halfW = Screen.width / scale * 0.5f;
                    float halfH = Screen.height / scale * 0.5f;
                    marker.anchoredPosition = new Vector2(
                        screen.x / scale - halfW,
                        screen.y / scale - halfH);
                    if (i < enemyMarkerDistances.Count &&
                        enemyMarkerDistances[i] != null)
                        enemyMarkerDistances[i].text =
                            Mathf.RoundToInt(dist) + "m";
                }
            }
            var edge = i < edgeIndicators.Count ? edgeIndicators[i] : null;
            if (edge != null)
            {
                bool showEdge = edgeVisible[i] && alive;
                edge.gameObject.SetActive(showEdge);
                if (showEdge)
                {
                    edgeCount++;
                    Vector3 local = cam.transform.InverseTransformPoint(
                        bot.transform.position);
                    Vector2 dir = new Vector2(local.x, local.z);
                    if (dir.sqrMagnitude < 0.001f) dir = Vector2.up;
                    dir.Normalize();
                    edge.anchoredPosition = new Vector2(
                        dir.x * 560f, dir.y * 285f);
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

    public void ShowEndScreen(bool victory, int kills, float time)
    {
        lastKills = kills;
        endTitleKey = victory ? "victory" : "defeat";
        endTime = time;
        if (endPanel != null) endPanel.SetActive(true);
        ApplyEndTitle();
        ApplyEndStats();
    }

    void ApplyEndTitle()
    {
        if (endTitleKey == null) return;
        bool showSprite = Khmer && endTitleImage != null &&
                          KhmerSprites.Get(endTitleKey) != null;
        if (endTitleImage != null)
        {
            endTitleImage.sprite = KhmerSprites.Get(endTitleKey);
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
        if (endStatsText == null) return;
        string time = $"{Mathf.FloorToInt(endTime / 60)}:{Mathf.FloorToInt(endTime % 60):00}";
        endStatsText.text = Khmer
            ? $": {lastKills}   {time}"
            : $"{Localization.GetEnglish("kills")}: {lastKills}   {time}";
    }
}
