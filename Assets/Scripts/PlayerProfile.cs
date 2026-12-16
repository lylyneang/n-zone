// N Zone — PlayerProfile.cs
// Local player profile (v1.9.0): name, level/XP, real match stats,
// coins/gems earned by playing, favourite hero, achievements and
// cosmetic ownership — all in PlayerPrefs on the device. There is
// no account/server yet, so everything here is honestly local:
// stats only ever come from real finished matches (GameManager
// calls RecordMatch once per match), coins are earned by playing
// (plus a one-time welcome grant so the shop works on day one),
// and gems drop from wins until real store purchases exist.
using UnityEngine;

public static class PlayerProfile
{
    public static string PlayerName
    {
        get => PlayerPrefs.GetString("nzone_player_name", "Lyly");
        set
        {
            string clean = string.IsNullOrWhiteSpace(value)
                ? "Lyly" : value.Trim();
            if (clean.Length > 16) clean = clean.Substring(0, 16);
            PlayerPrefs.SetString("nzone_player_name", clean);
            PlayerPrefs.Save();
        }
    }

    public static int Matches => PlayerPrefs.GetInt("nzone_stat_matches", 0);
    public static int Wins => PlayerPrefs.GetInt("nzone_stat_wins", 0);
    public static int TotalKills => PlayerPrefs.GetInt("nzone_stat_kills", 0);
    // 0 = no finished match yet; otherwise 1..6 (1 = victory).
    public static int BestPlacement =>
        PlayerPrefs.GetInt("nzone_stat_best", 0);
    public static int Xp => PlayerPrefs.GetInt("nzone_xp", 0);
    public const int XpPerLevel = 300;
    public static int Level => 1 + Xp / XpPerLevel;
    public static float LevelProgress =>
        (Xp % XpPerLevel) / (float)XpPerLevel;

    public static int Coins => PlayerPrefs.GetInt("nzone_coins", 0);
    public static int Gems => PlayerPrefs.GetInt("nzone_gems", 0);

    // One-time welcome grant (300 coins) so a new player can use
    // the shop before their first match. Idempotent.
    public static void EnsureWelcomeGrant()
    {
        if (PlayerPrefs.GetInt("nzone_welcome_grant", 0) == 1) return;
        PlayerPrefs.SetInt("nzone_welcome_grant", 1);
        PlayerPrefs.SetInt("nzone_coins", Coins + 300);
        PlayerPrefs.Save();
    }

    public static void AddCoins(int amount)
    {
        PlayerPrefs.SetInt("nzone_coins", Mathf.Max(0, Coins + amount));
        PlayerPrefs.Save();
    }

    // Spend coins if affordable; returns false (no change) if not.
    public static bool SpendCoins(int amount)
    {
        if (amount < 0 || Coins < amount) return false;
        PlayerPrefs.SetInt("nzone_coins", Coins - amount);
        PlayerPrefs.Save();
        return true;
    }

    public static void AddGems(int amount)
    {
        PlayerPrefs.SetInt("nzone_gems", Mathf.Max(0, Gems + amount));
        PlayerPrefs.Save();
    }

    public static bool SpendGems(int amount)
    {
        if (amount < 0 || Gems < amount) return false;
        PlayerPrefs.SetInt("nzone_gems", Gems - amount);
        PlayerPrefs.Save();
        return true;
    }

    // Rewarded-ad daily counters (Neang 2026-12-16: coins 20/day,
    // gems 10/day; simulated test ad until a real SDK connects).
    public static int AdCoinsToday => AdCountToday("coins");
    public static int AdGemsToday => AdCountToday("gems");
    public const int AdCoinsDailyLimit = 20;
    public const int AdGemsDailyLimit = 10;
    static int AdCountToday(string kind)
    {
        string today = System.DateTime.Now.ToString("yyyy-MM-dd");
        return PlayerPrefs.GetString("nzone_ad_date_" + kind, "") == today
            ? PlayerPrefs.GetInt("nzone_ad_count_" + kind, 0) : 0;
    }

    // Record one completed rewarded-ad watch (simulated test ad
    // until a real ad SDK is connected). False at daily limit.
    public static bool RecordAdWatch(string kind)
    {
        int limit = kind == "gems" ? AdGemsDailyLimit
                                   : AdCoinsDailyLimit;
        int count = AdCountToday(kind);
        if (count >= limit) return false;
        string today = System.DateTime.Now.ToString("yyyy-MM-dd");
        PlayerPrefs.SetString("nzone_ad_date_" + kind, today);
        PlayerPrefs.SetInt("nzone_ad_count_" + kind, count + 1);
        PlayerPrefs.Save();
        return true;
    }

    // One-time download bonus (+500 coins), Invite panel.
    public static bool DownloadBonusClaimed =>
        PlayerPrefs.GetInt("nzone_download_bonus", 0) == 1;
    public static bool ClaimDownloadBonus()
    {
        if (DownloadBonusClaimed) return false;
        PlayerPrefs.SetInt("nzone_download_bonus", 1);
        PlayerPrefs.Save();
        AddCoins(500);
        return true;
    }

    // Record one finished match. Called exactly once per match by
    // GameManager.EndMatch (guarded there). Rewards: XP and coins
    // for playing/kills/winning, +1 gem for a win.
    public static (int xp, int coins, int gems) RecordMatch(bool victory, int kills, int placement)
    {
        placement = Mathf.Clamp(placement, 1, 6);
        PlayerPrefs.SetInt("nzone_stat_matches", Matches + 1);
        if (victory) PlayerPrefs.SetInt("nzone_stat_wins", Wins + 1);
        PlayerPrefs.SetInt("nzone_stat_kills",
            TotalKills + Mathf.Max(0, kills));
        int best = BestPlacement;
        if (best == 0 || placement < best)
            PlayerPrefs.SetInt("nzone_stat_best", placement);
        int xpGain = 50 + Mathf.Max(0, kills) * 25 + (victory ? 100 : 0);
        PlayerPrefs.SetInt("nzone_xp", Xp + xpGain);
        int coinGain = 20 + Mathf.Max(0, kills) * 10 + (victory ? 50 : 0);
        PlayerPrefs.SetInt("nzone_coins", Coins + coinGain);
        if (victory) PlayerPrefs.SetInt("nzone_gems", Gems + 1);
        PlayerPrefs.Save();
        return (xpGain, coinGain, victory ? 1 : 0);
    }

    // Favourite hero = most matches started with that hero.
    public static void NoteHeroPlayed(string heroName)
    {
        if (string.IsNullOrEmpty(heroName)) return;
        string key = "nzone_hero_plays_" + heroName.ToLowerInvariant();
        PlayerPrefs.SetInt(key, PlayerPrefs.GetInt(key, 0) + 1);
        PlayerPrefs.Save();
    }

    public static int HeroPlays(string heroName) =>
        PlayerPrefs.GetInt(
            "nzone_hero_plays_" + heroName.ToLowerInvariant(), 0);

    // Achievements (local, derived from real stats).
    public static bool AchFirstWin => Wins >= 1;
    public static bool AchKills10 => TotalKills >= 10;
    public static bool AchMatches5 => Matches >= 5;
    public static bool AchChampion => Wins >= 3;

    // Cosmetic ownership / equip slots (shop).
    public static bool Owns(string itemId) =>
        PlayerPrefs.GetInt("nzone_owned_" + itemId, 0) == 1;

    public static void GrantOwned(string itemId)
    {
        PlayerPrefs.SetInt("nzone_owned_" + itemId, 1);
        PlayerPrefs.Save();
    }

    public static string Equipped(string slot) =>
        PlayerPrefs.GetString("nzone_equipped_" + slot, "");

    public static void SetEquipped(string slot, string itemId)
    {
        PlayerPrefs.SetString("nzone_equipped_" + slot, itemId ?? "");
        PlayerPrefs.Save();
    }

    // Stable local room code for the Invite screen (ready for
    // real networking later; today it is display/copy only).
    public static string RoomCode
    {
        get
        {
            string code = PlayerPrefs.GetString("nzone_room_code", "");
            if (code.Length == 0)
            {
                const string chars = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
                var rng = new System.Random(
                    SystemInfo.deviceUniqueIdentifier.GetHashCode());
                code = "NZ-";
                for (int i = 0; i < 5; i++)
                    code += chars[rng.Next(chars.Length)];
                PlayerPrefs.SetString("nzone_room_code", code);
                PlayerPrefs.Save();
            }
            return code;
        }
    }
}
