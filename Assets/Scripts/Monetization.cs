// N Zone — Monetization.cs
// Store monetization HOOKS only — ready to wire up, nothing live yet.
// Free-to-play base game. No forced ads. No loot-box gambling.
//   - Rewarded ads: OPTIONAL, player chooses to watch for a reward
//     (e.g. +50 coins, 1 revive). Requires Unity Ads / AdMob SDK in
//     Unity; this class is the interface the game calls.
//   - In-app purchases: original skins / characters only (no random
//     loot boxes, no pay-to-win weapons). Requires Unity IAP package;
//     product IDs below are the planned catalogue.
// Do NOT enable ads/IAP until Lyly sets up the store accounts and
// the ad/IAP SDKs. In the editor / without SDKs every call is a safe no-op.
using UnityEngine;

public class Monetization : MonoBehaviour
{
    public static Monetization Instance { get; private set; }

    [Header("Planned IAP products (original N Zone skins only)")]
    public string[] skinProductIds = new string[]
    {
        "nzone_skin_sokha_gold",   // Sokha gold outfit
        "nzone_skin_vannak_jungle",// Vannak jungle outfit
        "nzone_character_maly",    // Maly character unlock
        "nzone_coins_500",         // 500 coins (fixed amount, not random)
        "nzone_remove_ads",        // Remove optional ads forever
    };

    public int Coins { get; private set; }
    public bool AdsRemoved { get; private set; }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        Coins = PlayerPrefs.GetInt("nzone_coins", 0);
        AdsRemoved = PlayerPrefs.GetInt("nzone_remove_ads", 0) == 1;
    }

    // --- Rewarded ads (optional, player-initiated only) ---
    public bool IsRewardedAdReady() => false; // true once Unity Ads / AdMob is wired up

    public void ShowRewardedAdForCoins(System.Action onRewarded)
    {
        if (AdsRemoved || !IsRewardedAdReady())
        {
            Debug.Log("[N Zone] Rewarded ad not available yet — ad SDK not set up.");
            return;
        }
        // Wire Unity Ads ShowRewardedAd here; on success call GrantCoins(50).
        onRewarded?.Invoke();
    }

    public void GrantCoins(int amount)
    {
        Coins += amount;
        PlayerPrefs.SetInt("nzone_coins", Coins);
        PlayerPrefs.Save();
    }

    // --- In-app purchases (Unity IAP; call after the IAP package is added) ---
    public void BuyProduct(string productId)
    {
        Debug.Log($"[N Zone] IAP not wired up yet — product requested: {productId}. " +
                  "Add Unity IAP in Unity and implement IStoreListener before enabling purchases.");
    }

    public void OnPurchaseSucceeded(string productId)
    {
        if (productId == "nzone_coins_500") GrantCoins(500);
        if (productId == "nzone_remove_ads")
        {
            AdsRemoved = true;
            PlayerPrefs.SetInt("nzone_remove_ads", 1);
            PlayerPrefs.Save();
        }
        // Skin/character products unlock their CharacterData in CharacterSelect.
        PlayerPrefs.SetInt("nzone_owned_" + productId, 1);
        PlayerPrefs.Save();
    }

    public bool Owns(string productId) => PlayerPrefs.GetInt("nzone_owned_" + productId, 0) == 1;
}
