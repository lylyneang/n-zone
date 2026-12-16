// N Zone — Localization.cs
// Six UI languages: English, Khmer, Vietnamese, Thai, Indonesian,
// Chinese. Switchable at runtime from the language picker and
// persisted across restarts in PlayerPrefs (nzone_language;
// default Khmer — Lyly's language first). Enum values are stable:
// English=0, Khmer=1 (old saves), then Vietnamese/Thai/
// Indonesian/Chinese.
//
// Every non-English language is displayed as pre-shaped sprites
// (LocalizedSprites) because Unity 2022.3 legacy Text/TMP cannot
// shape Khmer/Thai complex script and the built-in font has no
// CJK/Vietnamese glyphs. Khmer sprites: Tools/gen_khmer_sprites.py
// -> Resources/KhmerText. VI/TH/ID/ZH sprites + string tables:
// Tools/gen_localized_sprites.py (Tools/translations.py) ->
// Resources/TextVi|TextTh|TextId|TextZh + LocalizationExtra.cs.
using System.Collections.Generic;
using UnityEngine;

public enum Language
{
    English = 0, Khmer = 1, Vietnamese = 2, Thai = 3,
    Indonesian = 4, Chinese = 5
}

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
        int saved = PlayerPrefs.GetInt(PrefsKey, (int)Language.Khmer);
        current = saved >= 0 && saved <= (int)Language.Chinese
            ? (Language)saved : Language.Khmer;
    }

    // Re-read the persisted choice (used by the play test to prove
    // persistence without restarting the player).
    public static void ReloadFromPrefs()
    {
        loaded = false;
        EnsureLoaded();
    }

    // Cycles through all six languages (HUD quick button); the
    // lobby/settings language button opens the picker instead.
    public static void Toggle()
    {
        Current = (Language)(((int)Current + 1) % 6);
    }

    public static readonly Language[] All =
    {
        Language.English, Language.Khmer, Language.Vietnamese,
        Language.Thai, Language.Indonesian, Language.Chinese
    };

    // Short code shown on the language button / sprite folder key.
    public static string Code(Language lang) => lang switch
    {
        Language.English => "en",
        Language.Khmer => "km",
        Language.Vietnamese => "vi",
        Language.Thai => "th",
        Language.Indonesian => "id",
        _ => "zh"
    };

    // All localizable keys (play test audits both tables + sprites).
    public static IEnumerable<string> Keys => en.Keys;
    public static bool HasEnglish(string key) => en.ContainsKey(key);
    public static bool HasKhmer(string key) => km.ContainsKey(key);
    public static bool Has(Language lang, string key) =>
        Table(lang).ContainsKey(key);

    public static Dictionary<string, string> Table(Language lang) =>
        lang switch
        {
            Language.Khmer => km,
            Language.Vietnamese => LocalizationTables.vi,
            Language.Thai => LocalizationTables.th,
            Language.Indonesian => LocalizationTables.id,
            Language.Chinese => LocalizationTables.zh,
            _ => en
        };

    static readonly Dictionary<string, string> en = new Dictionary<string, string>
    {
        { "play", "PLAY" }, { "title", "N ZONE" }, { "alive", "Alive" },
        { "kills", "Kills" }, { "zone", "Zone" }, { "health", "HP" },
        { "ammo", "Ammo" }, { "victory", "VICTORY!" }, { "defeat", "DEFEAT" },
        { "pause", "Paused" }, { "resume", "Resume" }, { "select", "Select Character" },
        { "male", "Male" }, { "female", "Female" }, { "difficulty", "Difficulty" },
        { "reload", "Reloading..." }, { "loot", "Pick up" }, { "wall", "Cover Wall" },
        { "wall_empty", "No cover walls left" },
        { "loading", "Loading..." }, { "error", "Error" },
        // v1.3.0 bilingual-completeness additions:
        { "subtitle", "PHNOM  •  SOLO vs 5 BOTS" },
        { "easy", "Easy" }, { "normal", "Normal" }, { "hard", "Hard" },
        { "menu", "MENU" }, { "continue", "Continue" }, { "fire", "FIRE" }, { "run", "RUN" }, { "quit", "Quit" },
        { "auto_run", "Auto Run" },
        { "sound_on", "SOUND: ON" }, { "sound_off", "SOUND: OFF" },
        { "vibrate_on", "VIBRATE: ON" }, { "vibrate_off", "VIBRATE: OFF" },
        { "play_again", "PLAY AGAIN" }, { "lang", "EN / KM" },
        { "headshots", "HEADSHOTS" }, { "damage", "DAMAGE" },
        { "rewards", "REWARDS" }, { "tip", "TIP" },
        { "tip1", "Stay inside the zone and use cover" },
        { "tip2", "Headshots deal extra damage" },
        { "tip3", "Loot boxes give ammo and health" },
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
        { "shop_bag", "Shop / Bag" },
        { "mail_friends", "Mail / Friends" },
        { "no_mail", "No mail yet" },
        { "settings", "Settings" }, { "invite_friends", "Invite Friends" },
        { "close", "Close" }, { "level", "Level" }, { "coins", "Coins" },
        { "matches", "Matches" }, { "wins", "Wins" },
        { "selected_hero", "Selected Hero" },
        { "coming_soon", "Coming Soon" },
        { "quality", "Quality" }, { "quality_low", "Low" },
        { "quality_medium", "Medium" }, { "language", "Language" },
        { "invite_body", "Invite friends to play together" },
        { "item_sokha_gold", "Sokha Gold Outfit" },
        { "item_orange_hoodie_set", "Orange Hoodie Set" },
        { "item_olive_military_set", "Olive Military Set" },
        { "item_denim_jacket_set", "Denim Jacket Set" },
        { "item_vannak_jungle", "Vannak Jungle Outfit" },
        { "item_dara", "Dara Crimson Outfit" },
        { "item_kosal_neon", "Kosal Neon Techwear" },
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
        { "inventory", "Inventory" },
        // v1.9.0 full screens: profile / settings / shop / invite.
        { "best", "Best" }, { "achievements", "Achievements" },
        { "favourite_hero", "Favourite Hero" },
        { "char_lyfa", "Lyfa" }, { "char_roby", "Roby" },
        { "char_tongfa", "Tongfa" }, { "char_bot20", "Toyfa" },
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
        // Wave-2 shop variety: hats/hair/shirts/pants/shoes.
        { "item_hat_cap_red", "Red Cap" },
        { "item_hat_cap_blue", "Blue Cap" },
        { "item_hat_cap_black", "Black Cap" },
        { "item_hat_cap_white", "White Cap" },
        { "item_hat_cap_back", "Backwards Cap" },
        { "item_hat_bucket_khaki", "Khaki Bucket Hat" },
        { "item_hat_bucket_black", "Black Bucket Hat" },
        { "item_hat_band_crimson", "Crimson Headband" },
        { "item_hat_band_teal", "Teal Headband" },
        { "item_hat_krama_red", "Red Krama Wrap" },
        { "item_hat_krama_gold", "Gold Krama Wrap" },
        { "item_hat_krama_teal", "Teal Krama Wrap" },
        { "item_hat_boonie", "Jungle Boonie" },
        { "item_hair_black", "Black Hair" },
        { "item_hair_brown", "Brown Hair" },
        { "item_hair_auburn", "Auburn Hair" },
        { "item_hair_blonde", "Blonde Hair" },
        { "item_hair_violet", "Violet Hair" },
        { "item_hair_teal", "Teal Streak Hair" },
        { "item_hair_silver", "Silver Hair" },
        { "item_shirt_denim", "Denim Jacket" },
        { "item_shirt_olive", "Olive Jacket" },
        { "item_shirt_crimson", "Crimson Hoodie" },
        { "item_shirt_amber", "Amber Hoodie" },
        { "item_shirt_violet", "Violet Jacket" },
        { "item_shirt_teal", "Teal Jacket" },
        { "item_shirt_white_tee", "White Tee" },
        { "item_shirt_black_tech", "Black Techwear" },
        { "item_shirt_pink_tee", "Pink Tee" },
        { "item_shirt_camo", "Camo Jacket" },
        { "item_pants_indigo", "Indigo Jeans" },
        { "item_pants_black", "Black Jeans" },
        { "item_pants_khaki", "Khaki Pants" },
        { "item_pants_cargo", "Olive Cargo" },
        { "item_pants_grey", "Grey Pants" },
        { "item_pants_white", "White Pants" },
        { "item_pants_red_stripe", "Red Stripe Pants" },
        { "item_pants_camo", "Camo Pants" },
        { "item_pants_shorts", "Blue Shorts" },
        { "item_shoes_white", "White Court Shoes" },
        { "item_shoes_black", "Black Stealth Shoes" },
        { "item_shoes_blue", "Blue Wave Shoes" },
        { "item_shoes_orange", "Orange Blaze Shoes" },
        { "item_shoes_pink", "Pink Pop Shoes" },
        { "item_shoes_green", "Green Volt Shoes" },
        { "item_shoes_silver", "Silver Shoes" },
        { "item_shoes_glow", "Glow Sole Shoes" },
        { "item_shoes_future_black", "Future Black Shoes" },
        { "item_shoes_white_violet", "White Violet Shoes" },
        { "item_shoes_orange_future", "Orange Future Shoes" },
        { "item_shoes_red_tactical", "Red Tactical Shoes" },
        { "item_shoes_teal_khmer", "Khmer Teal Gold Shoes" },
        { "unequipped", "Unequipped" },
        // Wave-3 gun skins (shop Guns tab, slot "gun").
        { "shop_guns_tab", "Guns" },
        { "item_gun_default", "Default Gun Skin" },
        { "item_gun_desert", "Desert Tan Gun" },
        { "item_gun_jungle", "Jungle Camo Gun" },
        { "item_gun_crimson", "Crimson Gun" },
        { "item_gun_gold", "Gold Gem Gun" },
        { "item_gun_violet", "Violet Gun" },
        { "item_gun_teal", "Teal Gun" },
        { "item_gun_neon", "Kosal Neon Gun" },
        { "item_gun_red_shotgun", "Red Shotgun" },
        { "item_gun_blue_sniper", "Blue Sniper" },
        { "item_gun_orange_rifle", "Orange Rifle" },
        { "item_gun_teal_smg", "Teal Gold SMG" },
        { "item_gun_dragon_sniper", "Dragon Sniper" },
        { "item_gun_khmer_rifle", "Khmer Gold Rifle" },
        { "item_gun_violet_rifle", "Violet Rifle" },
        // Invite rewards panel (Neang 2026-12-16).
        { "invite", "Invite" },
        { "invite_download", "Invite Friends to Download" },
        { "share_link", "Share Download Link" },
        { "download_bonus", "Download Bonus +500 Coins" },
        { "claim", "Claim" }, { "claimed", "Claimed" },
        { "watch_ad_gems10", "Watch Ad +10 Diamonds" },
        { "ad_test", "Test Ad - reward when countdown ends" },
        { "limit_reached", "Daily limit reached" },
        { "upload_photo", "Upload Photo" },
        { "select_language", "Select Language" },
    };

    static readonly Dictionary<string, string> km = new Dictionary<string, string>
    {
        { "play", "លេង" }, { "title", "N ZONE" }, { "alive", "នៅរស់" },
        { "kills", "សម្លាប់" }, { "zone", "តំបន់" }, { "health", "ឈាម" },
        { "ammo", "គ្រាប់" }, { "victory", "ឈ្នះ!" }, { "defeat", "ចាញ់" },
        { "pause", "ផ្អាក" }, { "resume", "បន្ត" }, { "select", "ជ្រើសតួអង្គ" },
        { "male", "ប្រុស" }, { "female", "ស្រី" }, { "difficulty", "កម្រិតលំបាក" },
        { "reload", "កំពុងបញ្ចូលគ្រាប់..." }, { "loot", "រើស" }, { "wall", "ជញ្ជាំងការពារ" },
        { "wall_empty", "អស់ជញ្ជាំងការពារហើយ" },
        { "loading", "កំពុងផ្ទុក..." }, { "error", "កំហុស" },
        { "subtitle", "ភ្នំ • លេងម្នាក់ឯង ទល់នឹងបូត 5" },
        { "easy", "ងាយ" }, { "normal", "ធម្មតា" }, { "hard", "លំបាក" },
        { "menu", "ម៉ឺនុយ" }, { "continue", "បន្ត" }, { "fire", "បាញ់" }, { "run", "រត់" }, { "quit", "ចាកចេញ" },
        { "auto_run", "រត់ស្វ័យប្រវត្តិ" },
        { "sound_on", "សំឡេង៖ បើក" }, { "sound_off", "សំឡេង៖ បិទ" },
        { "vibrate_on", "រំញ័រ៖ បើក" }, { "vibrate_off", "រំញ័រ៖ បិទ" },
        { "play_again", "លេងម្ដងទៀត" }, { "lang", "EN / ខ្មែរ" },
        { "headshots", "បាញ់ចំក្បាល" }, { "damage", "ការខូចខាត" },
        { "rewards", "រង្វាន់" }, { "tip", "គន្លឹះ" },
        { "tip1", "នៅខាងក្នុងតំបន់ ហើយរកគម្របការពារ" },
        { "tip2", "បាញ់ចំក្បាល បានការខូចខាតច្រើនជាង" },
        { "tip3", "ប្រមូលប្រអប់ loot ដើម្បីបានគ្រាប់ និងឈាម" },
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
        { "shop_bag", "ហាង / កាបូប" },
        { "mail_friends", "សំបុត្រ / មិត្តភក្តិ" },
        { "no_mail", "មិនទាន់មានសំបុត្រទេ" },
        { "settings", "ការកំណត់" }, { "invite_friends", "អញ្ជើញមិត្តភក្តិ" },
        { "close", "បិទ" }, { "level", "កម្រិត" }, { "coins", "កាក់" },
        { "matches", "ការប្រកួត" }, { "wins", "ឈ្នះ" },
        { "selected_hero", "តួអង្គដែលបានជ្រើស" },
        { "coming_soon", "នឹងមកដល់ឆាប់ៗ" },
        { "quality", "គុណភាព" }, { "quality_low", "ទាប" },
        { "quality_medium", "មធ្យម" }, { "language", "ភាសា" },
        { "invite_body", "អញ្ជើញមិត្តភក្តិមកលេងជាមួយគ្នា" },
        { "item_sokha_gold", "ឈុតមាសសុខា" },
        { "item_orange_hoodie_set", "ឈុតអាវទឹកក្រូច" },
        { "item_olive_military_set", "ឈុតទាហានបៃតង" },
        { "item_denim_jacket_set", "ឈុតអាវជីនខៀវ" },
        { "item_vannak_jungle", "ឈុតព្រៃវណ្ណៈ" },
        { "item_dara", "ឈុតក្រហមដារា" },
        { "item_kosal_neon", "ឈុតខ្មៅភ្លើងខៀវកុសល" },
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
        { "inventory", "កាបូបរបស់" },
        { "best", "ល្អបំផុត" }, { "achievements", "សមិទ្ធផល" },
        { "favourite_hero", "តួអង្គសំណព្វ" },
        { "char_lyfa", "លីហ្វា" }, { "char_roby", "រ៉ូប៊ី" },
        { "char_tongfa", "តុងហ្វា" }, { "char_bot20", "តូយហ្វា" },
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
        // Wave-2 shop variety: hats/hair/shirts/pants/shoes.
        { "item_hat_cap_red", "មួកក្រហម" },
        { "item_hat_cap_blue", "មួកខៀវ" },
        { "item_hat_cap_black", "មួកខ្មៅ" },
        { "item_hat_cap_white", "មួកស" },
        { "item_hat_cap_back", "មួកបែរក្រោយ" },
        { "item_hat_bucket_khaki", "មួកធុងខាគី" },
        { "item_hat_bucket_black", "មួកធុងខ្មៅ" },
        { "item_hat_band_crimson", "ក្រវ៉ាត់ក្បាលក្រហម" },
        { "item_hat_band_teal", "ក្រវ៉ាត់ក្បាលខៀវ" },
        { "item_hat_krama_red", "ក្រមារុំក្បាលក្រហម" },
        { "item_hat_krama_gold", "ក្រមារុំក្បាលមាស" },
        { "item_hat_krama_teal", "ក្រមារុំក្បាលខៀវ" },
        { "item_hat_boonie", "មួកព្រៃ" },
        { "item_hair_black", "សក់ខ្មៅ" },
        { "item_hair_brown", "សក់ត្នោត" },
        { "item_hair_auburn", "សក់ក្រហមត្នោត" },
        { "item_hair_blonde", "សក់មាស" },
        { "item_hair_violet", "សក់ស្វាយ" },
        { "item_hair_teal", "សក់ខៀវលាយ" },
        { "item_hair_silver", "សក់ប្រាក់" },
        { "item_shirt_denim", "អាវជីន" },
        { "item_shirt_olive", "អាវបៃតងចាស់" },
        { "item_shirt_crimson", "អាវក្រហមមានមួក" },
        { "item_shirt_amber", "អាវលឿងមានមួក" },
        { "item_shirt_violet", "អាវស្វាយ" },
        { "item_shirt_teal", "អាវខៀវបៃតង" },
        { "item_shirt_white_tee", "អាវយឺតស" },
        { "item_shirt_black_tech", "អាវខ្មៅទំនើប" },
        { "item_shirt_pink_tee", "អាវយឺតផ្កាឈូក" },
        { "item_shirt_camo", "អាវព្រៃ" },
        { "item_pants_indigo", "ខោជីនខៀវ" },
        { "item_pants_black", "ខោជីនខ្មៅ" },
        { "item_pants_khaki", "ខោខាគី" },
        { "item_pants_cargo", "ខោបៃតងចាស់" },
        { "item_pants_grey", "ខោប្រផេះ" },
        { "item_pants_white", "ខោស" },
        { "item_pants_red_stripe", "ខោឆ្នូតក្រហម" },
        { "item_pants_camo", "ខោព្រៃ" },
        { "item_pants_shorts", "ខោខ្លីខៀវ" },
        { "item_shoes_white", "ស្បែកជើងស" },
        { "item_shoes_black", "ស្បែកជើងខ្មៅ" },
        { "item_shoes_blue", "ស្បែកជើងខៀវរលក" },
        { "item_shoes_orange", "ស្បែកជើងទឹកក្រូច" },
        { "item_shoes_pink", "ស្បែកជើងផ្កាឈូក" },
        { "item_shoes_green", "ស្បែកជើងបៃតង" },
        { "item_shoes_silver", "ស្បែកជើងប្រាក់" },
        { "item_shoes_glow", "ស្បែកជើងភ្លើងខៀវ" },
        { "item_shoes_future_black", "ស្បែកជើងខ្មៅអនាគត" },
        { "item_shoes_white_violet", "ស្បែកជើងសស្វាយ" },
        { "item_shoes_orange_future", "ស្បែកជើងទឹកក្រូចអនាគត" },
        { "item_shoes_red_tactical", "ស្បែកជើងក្រហមយោធា" },
        { "item_shoes_teal_khmer", "ស្បែកជើងខ្មែរខៀវមាស" },
        { "unequipped", "ដោះចេញហើយ" },
        // Wave-3 gun skins (shop Guns tab, slot "gun").
        { "shop_guns_tab", "កាំភ្លើង" },
        { "item_gun_default", "កាំភ្លើងធម្មតា" },
        { "item_gun_desert", "កាំភ្លើងពណ៌ខ្សាច់" },
        { "item_gun_jungle", "កាំភ្លើងព្រៃ" },
        { "item_gun_crimson", "កាំភ្លើងក្រហម" },
        { "item_gun_gold", "កាំភ្លើងមាសពេជ្រ" },
        { "item_gun_violet", "កាំភ្លើងស្វាយ" },
        { "item_gun_teal", "កាំភ្លើងខៀវបៃតង" },
        { "item_gun_neon", "កាំភ្លើងភ្លើងខៀវកុសល" },
        { "item_gun_red_shotgun", "កាំភ្លើងបាញ់រាយក្រហម" },
        { "item_gun_blue_sniper", "កាំភ្លើងឆ្មក់ខៀវ" },
        { "item_gun_orange_rifle", "កាំភ្លើងវែងទឹកក្រូច" },
        { "item_gun_teal_smg", "កាំភ្លើងខ្លីខៀវមាស" },
        { "item_gun_dragon_sniper", "កាំភ្លើងឆ្មក់នាគ" },
        { "item_gun_khmer_rifle", "កាំភ្លើងខ្មែរមាស" },
        { "item_gun_violet_rifle", "កាំភ្លើងវែងស្វាយ" },
        { "invite", "អញ្ជើញ" },
        { "invite_download", "អញ្ជើញមិត្តភក្តិទាញយកហ្គេម" },
        { "share_link", "ចែករំលែកលីងទាញយក" },
        { "download_bonus", "រង្វាន់ទាញយក +500 កាក់" },
        { "claim", "ទទួល" }, { "claimed", "ទទួលរួច" },
        { "watch_ad_gems10", "មើលពាណិជ្ជកម្ម +10 ពេជ្រ" },
        { "ad_test", "ពាណិជ្ជកម្មសាកល្បង រង្វាន់ពេលរាប់ចប់" },
        { "limit_reached", "ដល់កំណត់ប្រចាំថ្ងៃហើយ" },
        { "upload_photo", "ដាក់រូបពីទូរស័ព្ទ" },
        { "select_language", "ជ្រើសភាសា" },
    };

    public static string Get(string key)
    {
        var table = Table(Current);
        if (table.TryGetValue(key, out var v)) return v;
        return en.TryGetValue(key, out var e) ? e : key;
    }

    // English string regardless of current language. Non-English UI
    // text is shown as pre-shaped sprites (see LocalizedSprites),
    // so Text objects only ever need the English wording.
    public static string GetEnglish(string key)
        => en.TryGetValue(key, out var v) ? v : key;
}
