#!/usr/bin/env python3
"""Generate pre-shaped Khmer UI sprites for N Zone.

Unity 2022.3 legacy Text/TMP cannot shape Khmer complex script, so
every Khmer UI string is pre-rendered here with Pillow + libraqm
(HarfBuzz shaping) in Noto Sans Khmer Bold and saved as a white-on-
transparent PNG under Assets/Resources/KhmerText/<key>.png. The UI
tints the sprite; English stays as normal Text.

Usage: python3 Tools/gen_khmer_sprites.py [key ...]
With no arguments, (re)generates only the keys in SPRITES below
(the v1.3.0 bilingual-completeness additions). Existing sprites are
not touched unless their key is named explicitly.
"""
import os
import sys

from PIL import Image, ImageDraw, ImageFont, features

assert features.check("raqm"), "Pillow built without libraqm — Khmer would not shape"

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FONT = os.path.join(ROOT, "Assets/Fonts/NotoSansKhmer-Bold.ttf")
OUT = os.path.join(ROOT, "Assets/Resources/KhmerText")

# key -> Khmer text. Keep in sync with Localization.cs (km table).
SPRITES = {
    "subtitle": "ភ្នំ • លេងម្នាក់ឯង ទល់នឹងបូត 5",
    "easy": "ងាយ",
    "normal": "ធម្មតា",
    "hard": "លំបាក",
    "menu": "ម៉ឺនុយ",
    "continue": "បន្ត",
    "fire": "បាញ់",
    "sound_on": "សំឡេង៖ បើក",
    "sound_off": "សំឡេង៖ បិទ",
    "vibrate_on": "រំញ័រ៖ បើក",
    "vibrate_off": "រំញ័រ៖ បិទ",
    "play_again": "លេងម្ដងទៀត",
    "step_start": "ចាប់ផ្តើម",
    "step_map": "ផែនទី",
    "step_loot": "របស់របរ",
    "step_player": "តួអង្គ",
    "step_bots": "បូត",
    "step_setup": "រៀបចំ",
    "step_done": "រួចរាល់",
    "weapon_pistol": "កាំភ្លើងខ្លី",
    "weapon_ar": "កាំភ្លើងវែង",
    "weapon_smg": "កាំភ្លើង SMG",
    "weapon_shotgun": "កាំភ្លើងបាញ់រាយ",
    "weapon_sniper": "កាំភ្លើងឆ្មក់",
    "weapon_ranger": "កាំភ្លើង Ranger",
    "weapon_carbine": "កាំភ្លើង Carbine",
    "weapon_lmg": "កាំភ្លើង LMG",
    "weapon_dmr": "កាំភ្លើង DMR",
    "weapon_revolver": "កាំភ្លើងបង្វិល",
    "profile": "ប្រវត្តិរូប", "shop": "ហាង",
    "settings": "ការកំណត់", "invite_friends": "អញ្ជើញមិត្តភក្តិ",
    "close": "បិទ", "level": "កម្រិត", "coins": "កាក់",
    "matches": "ការប្រកួត", "wins": "ឈ្នះ",
    "selected_hero": "តួអង្គដែលបានជ្រើស",
    "coming_soon": "នឹងមកដល់ឆាប់ៗ",
    "quality": "គុណភាព", "quality_low": "ទាប",
    "quality_medium": "មធ្យម", "language": "ភាសា",
    "invite_body": "អញ្ជើញមិត្តភក្តិមកលេងជាមួយគ្នា",
    "char_lyfa": "លីហ្វា", "char_roby": "រ៉ូប៊ី",
    "char_tongfa": "តុងហ្វា", "char_bot20": "តូយហ្វា",
    "inventory": "កាបូបរបស់",
    "item_sokha_gold": "ឈុតមាសសុខា",
    "item_orange_hoodie_set": "ឈុតអាវទឹកក្រូច",
    "item_olive_military_set": "ឈុតទាហានបៃតង",
    "item_denim_jacket_set": "ឈុតអាវជីនខៀវ",
    "item_vannak_jungle": "ឈុតព្រៃវណ្ណៈ",
    "item_dara": "ឈុតក្រហមដារា", "item_coins": "កាក់ 500",
    "item_remove_ads": "ដកការផ្សាយពាណិជ្ជកម្ម",
    "run": "រត់",
    "auto_run": "រត់ស្វ័យប្រវត្តិ",
    "prone": "ដេក", "crouch": "អង្គុយ",
    "snap": "គោលដៅ",
    "wall_empty": "អស់ជញ្ជាំងការពារហើយ",
    "enemy_detected": "រកឃើញសត្រូវ",
    "quit": "ចាកចេញ",
    # Round-3 lobby chrome:
    "gems": "ត្បូង", "mail": "សំបុត្រ",
    "friends": "មិត្តភក្តិ",
    "mail_friends": "សំបុត្រ / មិត្តភក្តិ",
    "no_mail": "មិនទាន់មានសំបុត្រទេ", "new_player": "អ្នកលេងថ្មី",
    "missions": "បេសកកម្ម",
    "mission_daily": "ប្រចាំថ្ងៃ៖ បញ្ចប់ការប្រកួត 1",
    "mode_solo": "លេងម្នាក់ឯង ទល់នឹងបូត 5",
    "wardrobe": "សម្លៀកបំពាក់", "preset": "រៀបចំទុក",
    # v1.9.0 full screens:
    "best": "ល្អបំផុត", "achievements": "សមិទ្ធផល",
    "favourite_hero": "តួអង្គសំណព្វ", "edit_name": "ប្តូរឈ្មោះ",
    "sound_volume": "កម្រិតសំឡេង", "music_volume": "សំឡេងភ្លេង",
    "sensitivity": "ល្បឿនបង្វិល", "vibration": "រំញ័រ",
    "fps_display": "បង្ហាញ FPS", "on": "បើក", "off": "បិទ",
    "featured": "ពិសេស", "buy": "ទិញ", "equip": "ពាក់",
    "equipped": "កំពុងពាក់", "owned": "មានហើយ",
    "not_enough_coins": "កាក់មិនគ្រប់",
    "room_code": "លេខបន្ទប់", "copy": "ចម្លង", "copied": "ចម្លងរួច",
    "join": "ចូល", "create_room": "បង្កើតបន្ទប់",
    "enter_code": "បញ្ចូលលេខបន្ទប់",
    "online": "កំពុងលេង", "in_lobby": "រង់ចាំ",
    "invite_notice": "លេងជាមួយមិត្តភក្តិ នឹងមកដល់ឆាប់ៗ",
    "item_rith_amber": "ឈុតលឿងរិទ្ធ",
    "item_krama_red": "ក្រមាក្រហម", "item_krama_gold": "ក្រមាមាស",
    "item_krama_teal": "ក្រមាខៀវ", "item_weapon_gold": "កាំភ្លើងមាស",
    "ach_first_win": "ឈ្នះលើកដំបូង", "ach_kills10": "សម្លាប់ 10",
    "ach_matches5": "ប្រកួត 5 ដង", "ach_champion": "ជើងឯក",
    "locked": "ចាក់សោ", "xp": "XP",
    "shop_coins_tab": "ទិញកាក់",
    "shop_gems_tab": "ទិញពេជ្រ",
    "shop_clothes_tab": "សម្លៀកបំពាក់",
    "shop_shoes_tab": "ស្បែកជើង",
    "shop_free_tab": "ឥតគិតថ្លៃ",
    "buy_coins": "ទិញកាក់",
    "buy_gems": "ទិញពេជ្រ",
    "watch_ad_coins": "មើលពាណិជ្ជកម្ម +50 កាក់",
    "watch_ad_gems": "មើលពាណិជ្ជកម្ម +5 ពេជ្រ",
    "daily_limit": "កំណត់ប្រចាំថ្ងៃ",
    "today": "ថ្ងៃនេះ",
    "free_rewards": "រង្វាន់ឥតគិតថ្លៃ",
    "not_enough_gems": "ពេជ្រមិនគ្រប់",
    "shop_notice": "ការទិញ និងពាណិជ្ជកម្ម នឹងមកដល់ឆាប់ៗ",
    "balance": "សមតុល្យ",
    "price": "តម្លៃ",
    "item_shoes_red": "ស្បែកជើងរត់ក្រហម",
    "item_shoes_teal": "ស្បែកជើងខៀវ",
    "item_shoes_gold": "ស្បែកជើងមាស",
    "item_shoes_violet": "ស្បែកជើងស្វាយ",
    "item_jacket_blue": "អាវខៀវ",
    "item_jacket_green": "អាវព្រៃ",
    "pack_coins_100": "កាក់ 100",
    "pack_coins_550": "កាក់ 550",
    "pack_coins_1200": "កាក់ 1,200",
    "pack_coins_3000": "កាក់ 3,000",
    "pack_gems_10": "ពេជ្រ 10",
    "pack_gems_60": "ពេជ្រ 60",
    "pack_gems_140": "ពេជ្រ 140",
    "pack_gems_360": "ពេជ្រ 360",
    "best_value": "តម្លៃល្អបំផុត",
    "popular": "ពេញនិយម",
    "back": "ត្រឡប់",
    "save": "រក្សាទុក",
    "sample_friends": "បញ្ជីមិត្តភក្តិគំរូ",
    "control_buttons": "ប៊ូតុងបញ្ជា",
    "button_size": "ទំហំប៊ូតុង",
    "reset_default": "ត្រឡប់ដើម",
    "drag_hint": "អូសប៊ូតុងដើម្បីរើទីតាំង",
    "minimap": "ផែនទី",
    "joystick": "រង្វង់ដើរ",
    "selected_button": "ប៊ូតុងដែលបានជ្រើស",
    "char_kosal": "កុសល • ប្រុស",
    "item_kosal_neon": "ឈុតខ្មៅភ្លើងខៀវកុសល",
    # Wave-2 shop variety: hats/hair/shirts/pants/shoes.
    "item_hat_cap_red": "មួកក្រហម",
    "item_hat_cap_blue": "មួកខៀវ",
    "item_hat_cap_black": "មួកខ្មៅ",
    "item_hat_cap_white": "មួកស",
    "item_hat_cap_back": "មួកបែរក្រោយ",
    "item_hat_bucket_khaki": "មួកធុងខាគី",
    "item_hat_bucket_black": "មួកធុងខ្មៅ",
    "item_hat_band_crimson": "ក្រវ៉ាត់ក្បាលក្រហម",
    "item_hat_band_teal": "ក្រវ៉ាត់ក្បាលខៀវ",
    "item_hat_krama_red": "ក្រមារុំក្បាលក្រហម",
    "item_hat_krama_gold": "ក្រមារុំក្បាលមាស",
    "item_hat_krama_teal": "ក្រមារុំក្បាលខៀវ",
    "item_hat_boonie": "មួកព្រៃ",
    "item_hair_black": "សក់ខ្មៅ",
    "item_hair_brown": "សក់ត្នោត",
    "item_hair_auburn": "សក់ក្រហមត្នោត",
    "item_hair_blonde": "សក់មាស",
    "item_hair_violet": "សក់ស្វាយ",
    "item_hair_teal": "សក់ខៀវលាយ",
    "item_hair_silver": "សក់ប្រាក់",
    "item_shirt_denim": "អាវជីន",
    "item_shirt_olive": "អាវបៃតងចាស់",
    "item_shirt_crimson": "អាវក្រហមមានមួក",
    "item_shirt_amber": "អាវលឿងមានមួក",
    "item_shirt_violet": "អាវស្វាយ",
    "item_shirt_teal": "អាវខៀវបៃតង",
    "item_shirt_white_tee": "អាវយឺតស",
    "item_shirt_black_tech": "អាវខ្មៅទំនើប",
    "item_shirt_pink_tee": "អាវយឺតផ្កាឈូក",
    "item_shirt_camo": "អាវព្រៃ",
    "item_pants_indigo": "ខោជីនខៀវ",
    "item_pants_black": "ខោជីនខ្មៅ",
    "item_pants_khaki": "ខោខាគី",
    "item_pants_cargo": "ខោបៃតងចាស់",
    "item_pants_grey": "ខោប្រផេះ",
    "item_pants_white": "ខោស",
    "item_pants_red_stripe": "ខោឆ្នូតក្រហម",
    "item_pants_camo": "ខោព្រៃ",
    "item_pants_shorts": "ខោខ្លីខៀវ",
    "item_shoes_white": "ស្បែកជើងស",
    "item_shoes_black": "ស្បែកជើងខ្មៅ",
    "item_shoes_blue": "ស្បែកជើងខៀវរលក",
    "item_shoes_orange": "ស្បែកជើងទឹកក្រូច",
    "item_shoes_pink": "ស្បែកជើងផ្កាឈូក",
    "item_shoes_green": "ស្បែកជើងបៃតង",
    "item_shoes_silver": "ស្បែកជើងប្រាក់",
    "item_shoes_glow": "ស្បែកជើងភ្លើងខៀវ",
    "unequipped": "ដោះចេញហើយ",
    # Wave-3 gun skins (shop Guns tab).
    "shop_guns_tab": "កាំភ្លើង",
    "item_gun_default": "កាំភ្លើងធម្មតា",
    "item_gun_desert": "កាំភ្លើងពណ៌ខ្សាច់",
    "item_gun_jungle": "កាំភ្លើងព្រៃ",
    "item_gun_crimson": "កាំភ្លើងក្រហម",
    "item_gun_gold": "កាំភ្លើងមាសពេជ្រ",
    "item_gun_violet": "កាំភ្លើងស្វាយ",
    "item_gun_teal": "កាំភ្លើងខៀវបៃតង",
    "item_gun_neon": "កាំភ្លើងភ្លើងខៀវកុសល",
    "invite": "អញ្ជើញ",
    "invite_download": "អញ្ជើញមិត្តភក្តិទាញយកហ្គេម",
    "share_link": "ចែករំលែកលីងទាញយក",
    "download_bonus": "រង្វាន់ទាញយក +500 កាក់",
    "claim": "ទទួល", "claimed": "ទទួលរួច",
    "watch_ad_gems10": "មើលពាណិជ្ជកម្ម +10 ពេជ្រ",
    "ad_test": "ពាណិជ្ជកម្មសាកល្បង រង្វាន់ពេលរាប់ចប់",
    "limit_reached": "ដល់កំណត់ប្រចាំថ្ងៃហើយ",
    "upload_photo": "ដាក់រូបពីទូរស័ព្ទ",
    "select_language": "ជ្រើសភាសា",
}


# Noto Sans Khmer has no Latin/digits/bullet glyphs (tofu boxes), so
# ASCII runs are rendered in Noto Sans Bold and composited in order.
LATIN_FONT = "/usr/share/fonts/truetype/noto/NotoSans-Bold.ttf"


def _runs(text):
    runs, current, latin = [], "", None
    for ch in text:
        is_latin = not (0x1780 <= ord(ch) <= 0x17FF)  # outside Khmer block
        if latin is None or is_latin == latin:
            current += ch
        else:
            runs.append((current, latin))
            current = ch
        latin = is_latin
    if current:
        runs.append((current, latin))
    return runs


def render(text, size=72, pad=14):
    khmer = ImageFont.truetype(FONT, size)
    latin = ImageFont.truetype(LATIN_FONT, int(size * 0.92))
    probe = ImageDraw.Draw(Image.new("RGBA", (8, 8)))
    parts = []
    total_w, top, bottom = 0, 0, 0
    for run, is_latin in _runs(text):
        font = latin if is_latin else khmer
        box = probe.textbbox((0, 0), run, font=font)
        parts.append((run, font, box))
        total_w += box[2] - box[0]
        top = min(top, box[1])
        bottom = max(bottom, box[3])
    img = Image.new("RGBA", (total_w + pad * 2, bottom - top + pad * 2),
                    (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    x = pad
    for run, font, box in parts:
        draw.text((x - box[0], pad - top), run, font=font,
                  fill=(255, 255, 255, 255))
        x += box[2] - box[0]
    return img


def main():
    keys = sys.argv[1:] or list(SPRITES)
    os.makedirs(OUT, exist_ok=True)
    for key in keys:
        img = render(SPRITES[key])
        path = os.path.join(OUT, key + ".png")
        img.save(path)
        print(f"{key}.png {img.size[0]}x{img.size[1]}  {SPRITES[key]}")


if __name__ == "__main__":
    main()
