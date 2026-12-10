// N Zone — HUD.cs
// HUD: HP, armour, ammo, alive, kills, zone timer, minimap, pause,
// victory/defeat screens, Khmer/English toggle. Landscape phone layout.
using UnityEngine;
using UnityEngine.UI;

public class HUD : MonoBehaviour
{
    public static HUD Instance { get; private set; }

    [Header("UI refs (assign in Phnom scene)")]
    public Text hpText;
    public Text ammoText;
    public Text aliveText;
    public Text killText;
    public Text zoneText;
    public Text wallText;
    public GameObject pausePanel;
    public GameObject endPanel;
    public Text endTitleText;
    public Text endStatsText;
    public Button languageButton;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        if (languageButton != null)
            languageButton.onClick.AddListener(() => { Localization.Toggle(); RefreshAllLabels(); });
    }

    public void RefreshHealth(int hp, int max, int armour)
        { if (hpText != null) hpText.text = $"{Localization.Get("health")}: {hp}/{max}  +{armour}"; }

    public void RefreshAmmo(int mag, int reserve)
        { if (ammoText != null) ammoText.text = $"{Localization.Get("ammo")}: {mag} / {reserve}"; }

    public void RefreshCounts(int alive, int kills)
    {
        if (aliveText != null) aliveText.text = $"{Localization.Get("alive")}: {alive}";
        if (killText != null) killText.text = $"{Localization.Get("kills")}: {kills}";
    }

    public void RefreshZone(float seconds, float radius)
        { if (zoneText != null) zoneText.text = $"{Localization.Get("zone")}: {Mathf.CeilToInt(seconds)}s  R{Mathf.RoundToInt(radius)}"; }

    public void RefreshWalls(int count)
        { if (wallText != null) wallText.text = $"{Localization.Get("wall")}: {count}"; }

    public void ShowPause(bool show) { if (pausePanel != null) pausePanel.SetActive(show); }

    public void ShowEndScreen(bool victory, int kills, float time)
    {
        if (endPanel != null) endPanel.SetActive(true);
        if (endTitleText != null) endTitleText.text = victory ? Localization.Get("victory") : Localization.Get("defeat");
        if (endStatsText != null) endStatsText.text = $"{Localization.Get("kills")}: {kills}   {Mathf.FloorToInt(time / 60)}:{Mathf.FloorToInt(time % 60):00}";
    }

    void RefreshAllLabels()
    {
        RefreshCounts(GameManager.Instance != null ? GameManager.Instance.aliveCount : 12,
                      GameManager.Instance != null ? GameManager.Instance.killCount : 0);
    }
}
