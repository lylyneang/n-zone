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

    // Cached values so a language toggle can re-render everything.
    int lastHp = 100, lastMaxHp = 100, lastArmour;
    int lastMag, lastReserve;
    int lastAlive = 12, lastKills;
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

    void Update()
    {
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
