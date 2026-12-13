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
    "item_sokha_gold": "ឈុតមាសសុខា",
    "item_vannak_jungle": "ឈុតព្រៃវណ្ណៈ",
    "item_dara": "ឈុតក្រហមដារា", "item_coins": "កាក់ 500",
    "item_remove_ads": "ដកការផ្សាយពាណិជ្ជកម្ម",
    "run": "រត់",
    "prone": "ដេក", "crouch": "អង្គុយ",
    "snap": "គោលដៅ",
    "enemy_detected": "រកឃើញសត្រូវ",
    "quit": "ចាកចេញ",
    # Round-3 lobby chrome:
    "gems": "ត្បូង", "mail": "សំបុត្រ",
    "friends": "មិត្តភក្តិ", "new_player": "អ្នកលេងថ្មី",
    "missions": "បេសកកម្ម",
    "mission_daily": "ប្រចាំថ្ងៃ៖ បញ្ចប់ការប្រកួត 1",
    "mode_solo": "លេងម្នាក់ឯង ទល់នឹងបូត 5",
    "wardrobe": "សម្លៀកបំពាក់", "preset": "រៀបចំទុក",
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
