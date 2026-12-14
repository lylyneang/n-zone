#!/usr/bin/env python3
"""Composite bilingual labels onto PartsShotRunner sheets.

PartsShotRunner renders the 3D sheets and writes labels.json
(file, en, km, x, y, size, align; x/y normalised, y from top).
Khmer is rendered with Pillow+libraqm (HarfBuzz shaping) via
gen_khmer_sprites.render, English with Noto Sans Bold. Labels
get a soft white halo so they read on sky/grass/dark backdrops;
on the dark gun-skin sheet the halo becomes the text colour
inversion automatically (dark text would vanish, so entries for
guns-skins.png use white text with dark halo).

Usage: python3 Tools/label_parts_sheets.py <outdir>
"""
import json
import os
import sys

from PIL import Image, ImageDraw, ImageFont

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gen_khmer_sprites import render as render_khmer

LATIN_FONT = "/usr/share/fonts/truetype/noto/NotoSans-Bold.ttf"
DARK = (18, 32, 52, 255)
LIGHT = (245, 250, 255, 255)


def draw_label(img, entry):
    w, h = img.size
    size = entry["size"]
    dark_sheet = entry["file"] == "guns-skins.png"
    fg = LIGHT if dark_sheet else DARK
    halo = (10, 16, 26, 255) if dark_sheet else (255, 255, 255, 235)
    x = entry["x"] * w
    y = entry["y"] * h
    align = entry.get("align", "center")

    lines = []
    if entry.get("en"):
        font = ImageFont.truetype(LATIN_FONT, size)
        probe = ImageDraw.Draw(Image.new("RGBA", (8, 8)))
        box = probe.textbbox((0, 0), entry["en"], font=font)
        lines.append(("text", entry["en"], font,
                      box[2] - box[0], box[3] - box[1], box))
    if entry.get("km"):
        km_img = render_khmer(entry["km"], size=int(size * 0.92),
                               pad=4)
        # Tint white sprite to fg.
        tinted = Image.new("RGBA", km_img.size, fg)
        tinted.putalpha(km_img.split()[3])
        lines.append(("img", tinted, None,
                      km_img.size[0], km_img.size[1], None))

    total_h = sum(line[4] for line in lines) + 4 * (len(lines) - 1)
    cy = y - total_h / 2
    draw = ImageDraw.Draw(img)
    for kind, content, font, lw, lh, box in lines:
        lx = x if align == "left" else x - lw / 2
        if kind == "text":
            for dx, dy in ((-2, 0), (2, 0), (0, -2), (0, 2),
                           (-2, -2), (2, 2), (-2, 2), (2, -2)):
                draw.text((lx - box[0] + dx, cy - box[1] + dy),
                          content, font=font, fill=halo)
            draw.text((lx - box[0], cy - box[1]), content,
                      font=font, fill=fg)
        else:
            halo_img = Image.new("RGBA", content.size, halo)
            halo_img.putalpha(content.split()[3])
            for dx, dy in ((-2, 0), (2, 0), (0, -2), (0, 2)):
                img.alpha_composite(halo_img,
                                    (int(lx) + dx, int(cy) + dy))
            img.alpha_composite(content, (int(lx), int(cy)))
        cy += lh + 4


def main():
    outdir = sys.argv[1]
    entries = json.load(open(os.path.join(outdir, "labels.json")))
    by_file = {}
    for e in entries:
        by_file.setdefault(e["file"], []).append(e)
    for fname, items in by_file.items():
        path = os.path.join(outdir, fname)
        img = Image.open(path).convert("RGBA")
        for e in items:
            draw_label(img, e)
        img.convert("RGB").save(path)
        print(fname, len(items), "labels")


if __name__ == "__main__":
    main()
