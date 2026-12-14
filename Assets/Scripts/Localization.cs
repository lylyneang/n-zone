// N Zone — Localization.cs
// English + Khmer UI strings, switchable at runtime from the menu
// EN/ខ្មែរ toggle and persisted across restarts in PlayerPrefs
// (nzone_language; default Khmer — Lyly's language first).
//
// Khmer is displayed as pre-shaped sprites (KhmerSprites) because
// Unity 2022.3 legacy Text/TMP cannot shape Khmer complex script;
// the km table below is the source text those sprites were rendered
// from (Tools/gen_khmer_sprites.py) and must stay in sync with
// Assets/Resources/KhmerText/*.png. Every key here has a sprite
// except "title" (N ZONE is Latin in both languages) and the
// char_* name sprites (name + gender, rendered earlier).
using System.Collections.Generic;
using UnityEngine;

public enum Language { English, Khmer }

public static class Localization
{
    const string PrefsKey = "nzone_language";
    static Language current = Language.Khmer;
    static bool loaded;

    public static Language Current
    {
        get { EnsureLoaded(); return current; }
        set
        {
            current = value;
            loaded = true;
            PlayerPrefs.SetInt(PrefsKey, (int)value);
            PlayerPrefs.Save();
        }
    }

    static void EnsureLoaded()
    {
        if (loaded) return;
        loaded = true;
        current = PlayerPrefs.GetInt(PrefsKey, (int)Language.Khmer)
                  == (int)Language.English
            ? Language.English : Language.Khmer;
    }

    // Re-read the persisted choice (used by the play test to prove
    // persistence without restarting the player).
    public static void ReloadFromPrefs()
    {
        loaded = false;
        EnsureLoaded();
    }

    public static void Toggle()
    {
        Current = Current == Language.Khmer
            ? Language.English : Language.Khmer;
    }

    // All localizable keys (play test audits both tables + sprites).
    public static IEnumerable<string> Keys => en.Keys;
    public static bool HasEnglish(string key) => en.ContainsKey(key);
    public static bool HasKhmer(string key) => km.ContainsKey(key);

    static readonly Dictionary<string, string> en = new Dictionary<string, string>
    {
        { "play", "PLAY" }, { "title", "N ZONE" }, { "alive", "Alive" },
        { "kills", "Kills" }, { "zone", "Zone" }, { "health", "HP" },
        { "ammo", "Ammo" }, { "victory", "VICTORY!" }, { "defeat", "DEFEAT" },
        { "pause", "Paused" }, { "resume", "Resume" }, { "select", "Select Character" },
        { "male", "Male" }, { "female", "Female" }, { "difficulty", "Difficulty" },
        { "reload", "Reloading..." }, { "loot", "Pick up" }, { "wall", "Cover Wall" },
        { "loading", "Loading..." }, { "error", "Error" },
        // v1.3.0 bilingual-completeness additions:
        { "subtitle", "PHNOM  •  SOLO vs 5 BOTS" },
        { "easy", "Easy" }, { "normal", "Normal" }, { "hard", "Hard" },
        { "menu", "MENU" }, { "continue", "Continue" }, { "fire", "FIRE" }, { "run", "RUN" }, { "quit", "Quit" },
        { "sound_on", "SOUND: ON" }, { "sound_off", "SOUND: OFF" },
        { "vibrate_on", "VIBRATE: ON" }, { "vibrate_off", "VIBRATE: OFF" },
        { "play_again", "PLAY AGAIN" }, { "lang", "EN / KM" },
        { "step_start", "Starting" }, { "step_map", "Map" },
        { "step_loot", "Loot" }, { "step_player", "Character" },
        { "step_bots", "Bots" }, { "step_setup", "Setup" },
        { "step_done", "Done" },
        { "weapon_pistol", "Pistol" }, { "weapon_ar", "AR" },
        { "weapon_smg", "SMG" }, { "weapon_shotgun", "Shotgun" },
        { "weapon_sniper", "Sniper" },
        { "weapon_ranger", "Ranger Rifle" },
        { "weapon_carbine", "Carbine" }, { "weapon_lmg", "LMG" },
        { "weapon_dmr", "DMR" }, { "weapon_revolver", "Revolver" },
        // Lyly lobby layout: profile / shop / settings / invite.
        { "profile", "Profile" }, { "shop", "Shop" },
        { "settings", "Settings" }, { "invite_friends", "Invite Friends" },
        { "close", "Close" }, { "level", "Level" }, { "coins", "Coins" },
        { "matches", "Matches" }, { "wins", "Wins" },
        { "selected_hero", "Selected Hero" },
        { "coming_soon", "Coming Soon" },
        { "quality", "Quality" }, { "quality_low", "Low" },
        { "quality_medium", "Medium" }, { "language", "Language" },
        { "invite_body", "Invite friends to play together" },
        { "item_sokha_gold", "Sokha Gold Outfit" },
        { "item_vannak_jungle", "Vannak Jungle Outfit" },
        { "item_dara", "Dara Crimson Outfit" },
        { "item_coins", "500 Coins" },
        { "item_remove_ads", "Remove Ads" },
        // v1.4.0 stance / snap / auto-detection (Lyly):
        { "prone", "Prone" }, { "crouch", "Crouch" },
        { "snap", "Snap Aim" },
        { "enemy_detected", "Enemy Detected" },
        // Round-3 lobby chrome (reference layout, original text):
        { "gems", "Gems" }, { "mail", "Mail" },
        { "friends", "Friends" }, { "new_player", "New Player" },
        { "missions", "Missions" },
        { "mission_daily", "Daily: finish 1 match" },
        { "mode_solo", "Solo vs 5 Bots" },
        { "wardrobe", "Wardrobe" }, { "preset", "Preset" },
        // v1.9.0 full screens: profile / settings / shop / invite.
        { "best", "Best" }, { "achievements", "Achievements" },
        { "favourite_hero", "Favourite Hero" },
        { "edit_name", "Edit Name" },
        { "sound_volume", "Sound Volume" },
        { "music_volume", "Music Volume" },
        { "sensitivity", "Aim Sensitivity" },
        { "vibration", "Vibration" },
        { "fps_display", "Show FPS" },
        { "on", "ON" }, { "off", "OFF" },
        { "featured", "Featured" },
        { "buy", "Buy" }, { "equip", "Equip" },
        { "equipped", "Equipped" }, { "owned", "Owned" },
        { "not_enough_coins", "Not Enough Coins" },
        { "room_code", "Room Code" },
        { "copy", "Copy" }, { "copied", "Copied" },
        { "join", "Join" }, { "create_room", "Create Room" },
        { "enter_code", "Enter Room Code" },
        { "online", "Online" }, { "in_lobby", "In Lobby" },
        { "invite_notice", "Playing with friends is coming soon" },
        { "item_rith_amber", "Rith Amber Outfit" },
        { "item_krama_red", "Red Krama" },
        { "item_krama_gold", "Gold Krama" },
        { "item_krama_teal", "Teal Krama" },
        { "item_weapon_gold", "Gold Rifle Skin" },
        { "ach_first_win", "First Win" },
        { "ach_kills10", "10 Kills" },
        { "ach_matches5", "5 Matches" },
        { "ach_champion", "Champion" },
        { "locked", "Locked" },
        { "xp", "XP" },
        { "shop_coins_tab", "Coins" },
        { "shop_gems_tab", "Diamonds" },
        { "shop_clothes_tab", "Clothes" },
        { "shop_shoes_tab", "Shoes" },
        { "shop_free_tab", "Free" },
        { "buy_coins", "Buy Coins" },
        { "buy_gems", "Buy Diamonds" },
        { "watch_ad_coins", "Watch Ad +50 Coins" },
        { "watch_ad_gems", "Watch Ad +5 Diamonds" },
        { "daily_limit", "Daily Limit" },
        { "today", "Today" },
        { "free_rewards", "Free Rewards" },
        { "not_enough_gems", "Not Enough Diamonds" },
        { "shop_notice", "Purchases and ads are coming soon" },
        { "balance", "Balance" },
        { "price", "Price" },
        { "item_shoes_red", "Red Runner Shoes" },
        { "item_shoes_teal", "Teal Street Shoes" },
        { "item_shoes_gold", "Gold Champion Shoes" },
        { "item_shoes_violet", "Violet Neon Shoes" },
        { "item_jacket_blue", "Blue Street Jacket" },
        { "item_jacket_green", "Jungle Jacket" },
        { "pack_coins_100", "100 Coins" },
        { "pack_coins_550", "550 Coins" },
        { "pack_coins_1200", "1,200 Coins" },
        { "pack_coins_3000", "3,000 Coins" },
        { "pack_gems_10", "10 Diamonds" },
        { "pack_gems_60", "60 Diamonds" },
        { "pack_gems_140", "140 Diamonds" },
        { "pack_gems_360", "360 Diamonds" },
        { "best_value", "Best Value" },
        { "popular", "Popular" },
        { "back", "Back" },
        { "save", "Save" },
        { "sample_friends", "Friend list preview" },
        { "control_buttons", "Control Buttons" },
        { "button_size", "Button Size" },
        { "reset_default", "Reset Default" },
        { "drag_hint", "Drag buttons to move them" },
        { "minimap", "Map" },
        { "joystick", "Joystick" },
        { "selected_button", "Selected Button" },
    };

    static readonly Dictionary<string, string> km = new Dictionary<string, string>
    {
        { "play", "លេង" }, { "title", "N ZONE" }, { "alive", "នៅរស់" },
        { "kills", "សម្លាប់" }, { "zone", "តំបន់" }, { "health", "ឈាម" },
        { "ammo", "គ្រាប់" }, { "victory", "ឈ្នះ!" }, { "defeat", "ចាញ់" },
        { "pause", "ផ្អាក" }, { "resume", "បន្ត" }, { "select", "ជ្រើសតួអង្គ" },
        { "male", "ប្រុស" }, { "female", "ស្រី" }, { "difficulty", "កម្រិតលំបាក" },
        { "reload", "កំពុងបញ្ចូលគ្រាប់..." }, { "loot", "រើស" }, { "wall", "ជញ្ជាំងការពារ" },
        { "loading", "កំពុងផ្ទុក..." }, { "error", "កំហុស" },
        { "subtitle", "ភ្នំ • លេងម្នាក់ឯង ទល់នឹងបូត 5" },
        { "easy", "ងាយ" }, { "normal", "ធម្មតា" }, { "hard", "លំបាក" },
        { "menu", "ម៉ឺនុយ" }, { "continue", "បន្ត" }, { "fire", "បាញ់" }, { "run", "រត់" }, { "quit", "ចាកចេញ" },
        { "sound_on", "សំឡេង៖ បើក" }, { "sound_off", "សំឡេង៖ បិទ" },
        { "vibrate_on", "រំញ័រ៖ បើក" }, { "vibrate_off", "រំញ័រ៖ បិទ" },
        { "play_again", "លេងម្ដងទៀត" }, { "lang", "EN / ខ្មែរ" },
        { "step_start", "ចាប់ផ្តើម" }, { "step_map", "ផែនទី" },
        { "step_loot", "របស់របរ" }, { "step_player", "តួអង្គ" },
        { "step_bots", "បូត" }, { "step_setup", "រៀបចំ" },
        { "step_done", "រួចរាល់" },
        { "weapon_pistol", "កាំភ្លើងខ្លី" }, { "weapon_ar", "កាំភ្លើងវែង" },
        { "weapon_smg", "កាំភ្លើង SMG" }, { "weapon_shotgun", "កាំភ្លើងបាញ់រាយ" },
        { "weapon_sniper", "កាំភ្លើងឆ្មក់" },
        { "weapon_ranger", "កាំភ្លើង Ranger" },
        { "weapon_carbine", "កាំភ្លើង Carbine" },
        { "weapon_lmg", "កាំភ្លើង LMG" },
        { "weapon_dmr", "កាំភ្លើង DMR" },
        { "weapon_revolver", "កាំភ្លើងបង្វិល" },
        { "profile", "ប្រវត្តិរូប" }, { "shop", "ហាង" },
        { "settings", "ការកំណត់" }, { "invite_friends", "អញ្ជើញមិត្តភក្តិ" },
        { "close", "បិទ" }, { "level", "កម្រិត" }, { "coins", "កាក់" },
        { "matches", "ការប្រកួត" }, { "wins", "ឈ្នះ" },
        { "selected_hero", "តួអង្គដែលបានជ្រើស" },
        { "coming_soon", "នឹងមកដល់ឆាប់ៗ" },
        { "quality", "គុណភាព" }, { "quality_low", "ទាប" },
        { "quality_medium", "មធ្យម" }, { "language", "ភាសា" },
        { "invite_body", "អញ្ជើញមិត្តភក្តិមកលេងជាមួយគ្នា" },
        { "item_sokha_gold", "ឈុតមាសសុខា" },
        { "item_vannak_jungle", "ឈុតព្រៃវណ្ណៈ" },
        { "item_dara", "ឈុតក្រហមដារា" },
        { "item_coins", "កាក់ 500" },
        { "item_remove_ads", "ដកការផ្សាយពាណិជ្ជកម្ម" },
        { "prone", "ដេក" }, { "crouch", "អង្គុយ" },
        { "snap", "គោលដៅ" },
        { "enemy_detected", "រកឃើញសត្រូវ" },
        { "gems", "ត្បូង" }, { "mail", "សំបុត្រ" },
        { "friends", "មិត្តភក្តិ" }, { "new_player", "អ្នកលេងថ្មី" },
        { "missions", "បេសកកម្ម" },
        { "mission_daily", "ប្រចាំថ្ងៃ៖ បញ្ចប់ការប្រកួត 1" },
        { "mode_solo", "លេងម្នាក់ឯង ទល់នឹងបូត 5" },
        { "wardrobe", "សម្លៀកបំពាក់" }, { "preset", "រៀបចំទុក" },
        { "best", "ល្អបំផុត" }, { "achievements", "សមិទ្ធផល" },
        { "favourite_hero", "តួអង្គសំណព្វ" },
        { "edit_name", "ប្តូរឈ្មោះ" },
        { "sound_volume", "កម្រិតសំឡេង" },
        { "music_volume", "សំឡេងភ្លេង" },
        { "sensitivity", "ល្បឿនបង្វិល" },
        { "vibration", "រំញ័រ" },
        { "fps_display", "បង្ហាញ FPS" },
        { "on", "បើក" }, { "off", "បិទ" },
        { "featured", "ពិសេស" },
        { "buy", "ទិញ" }, { "equip", "ពាក់" },
        { "equipped", "កំពុងពាក់" }, { "owned", "មានហើយ" },
        { "not_enough_coins", "កាក់មិនគ្រប់" },
        { "room_code", "លេខបន្ទប់" },
        { "copy", "ចម្លង" }, { "copied", "ចម្លងរួច" },
        { "join", "ចូល" }, { "create_room", "បង្កើតបន្ទប់" },
        { "enter_code", "បញ្ចូលលេខបន្ទប់" },
        { "online", "កំពុងលេង" }, { "in_lobby", "រង់ចាំ" },
        { "invite_notice", "លេងជាមួយមិត្តភក្តិ នឹងមកដល់ឆាប់ៗ" },
        { "item_rith_amber", "ឈុតលឿងរិទ្ធ" },
        { "item_krama_red", "ក្រមាក្រហម" },
        { "item_krama_gold", "ក្រមាមាស" },
        { "item_krama_teal", "ក្រមាខៀវ" },
        { "item_weapon_gold", "កាំភ្លើងមាស" },
        { "ach_first_win", "ឈ្នះលើកដំបូង" },
        { "ach_kills10", "សម្លាប់ 10" },
        { "ach_matches5", "ប្រកួត 5 ដង" },
        { "ach_champion", "ជើងឯក" },
        { "locked", "ចាក់សោ" },
        { "xp", "XP" },
        { "shop_coins_tab", "ទិញកាក់" },
        { "shop_gems_tab", "ទិញពេជ្រ" },
        { "shop_clothes_tab", "សម្លៀកបំពាក់" },
        { "shop_shoes_tab", "ស្បែកជើង" },
        { "shop_free_tab", "ឥតគិតថ្លៃ" },
        { "buy_coins", "ទិញកាក់" },
        { "buy_gems", "ទិញពេជ្រ" },
        { "watch_ad_coins", "មើលពាណិជ្ជកម្ម +50 កាក់" },
        { "watch_ad_gems", "មើលពាណិជ្ជកម្ម +5 ពេជ្រ" },
        { "daily_limit", "កំណត់ប្រចាំថ្ងៃ" },
        { "today", "ថ្ងៃនេះ" },
        { "free_rewards", "រង្វាន់ឥតគិតថ្លៃ" },
        { "not_enough_gems", "ពេជ្រមិនគ្រប់" },
        { "shop_notice", "ការទិញ និងពាណិជ្ជកម្ម នឹងមកដល់ឆាប់ៗ" },
        { "balance", "សមតុល្យ" },
        { "price", "តម្លៃ" },
        { "item_shoes_red", "ស្បែកជើងរត់ក្រហម" },
        { "item_shoes_teal", "ស្បែកជើងខៀវ" },
        { "item_shoes_gold", "ស្បែកជើងមាស" },
        { "item_shoes_violet", "ស្បែកជើងស្វាយ" },
        { "item_jacket_blue", "អាវខៀវ" },
        { "item_jacket_green", "អាវព្រៃ" },
        { "pack_coins_100", "កាក់ 100" },
        { "pack_coins_550", "កាក់ 550" },
        { "pack_coins_1200", "កាក់ 1,200" },
        { "pack_coins_3000", "កាក់ 3,000" },
        { "pack_gems_10", "ពេជ្រ 10" },
        { "pack_gems_60", "ពេជ្រ 60" },
        { "pack_gems_140", "ពេជ្រ 140" },
        { "pack_gems_360", "ពេជ្រ 360" },
        { "best_value", "តម្លៃល្អបំផុត" },
        { "popular", "ពេញនិយម" },
        { "back", "ត្រឡប់" },
        { "save", "រក្សាទុក" },
        { "sample_friends", "បញ្ជីមិត្តភក្តិគំរូ" },
        { "control_buttons", "ប៊ូតុងបញ្ជា" },
        { "button_size", "ទំហំប៊ូតុង" },
        { "reset_default", "ត្រឡប់ដើម" },
        { "drag_hint", "អូសប៊ូតុងដើម្បីរើទីតាំង" },
        { "minimap", "ផែនទី" },
        { "joystick", "រង្វង់ដើរ" },
        { "selected_button", "ប៊ូតុងដែលបានជ្រើស" },
    };

    public static string Get(string key)
    {
        var table = Current == Language.Khmer ? km : en;
        return table.TryGetValue(key, out var v) ? v : key;
    }

    // English string regardless of current language. Khmer UI text is
    // shown as pre-shaped sprites (see KhmerSprites), so Text objects
    // only ever need the English wording.
    public static string GetEnglish(string key)
        => en.TryGetValue(key, out var v) ? v : key;
}
