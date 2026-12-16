#!/usr/bin/env python3
"""Distinct bot appearances for the 5 match bots.

Each bot gets its OWN head/body/gear textures
(Resources/Heroes/Textures/Bot<Name>_*.png) derived from its
model atlas, so selectable heroes sharing the same FBX are
untouched. Identity comes from Neang's bot portrait images
(~/workspace/imagine_media/media-generation-nzone-bot-*):

  Sokha  = bot 19  long black hair, white jacket, fair skin
  Vannak = bot 24  glasses, navy jacket, warm brown skin
  Dara   = bot 21  short black bob, pink jacket, rosy lips
  Rith   = bot 26  mohawk, muscular, red/camo, stubble, deep skin
  Kosal  = bot 18  teal hoodie, teal hair streak

Head atlas layout (from Tools/beautify_hero_faces.py): face
centre x~510, eye sockets (441,280)/(580,280), brows y~248,
lips y~415, hair = top + sides. Portrait crops are saved to
Resources/Bots/bot_<name>.jpg for reference/UI use.
"""
import glob
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TEX = os.path.join(ROOT, "Assets/Resources/Heroes/Textures")
BOTS = os.path.join(ROOT, "Assets/Resources/Bots")
MEDIA = os.path.expanduser("~/workspace/imagine_media")

# name: portrait, skin tint, hair colour, lip colour, body tint,
# gear tint, extras
SPECS = {
    "Sokha": dict(portrait=19, skin=(1.06, 1.02, 1.00),
                  hair=(0.10, 0.08, 0.09), lip=(0.85, 0.45, 0.48),
                  body=(1.18, 1.16, 1.14), gear=(0.85, 0.90, 1.05),
                  blush=0.55),
    "Vannak": dict(portrait=24, skin=(0.94, 0.84, 0.74),
                   hair=(0.16, 0.12, 0.10), lip=(0.62, 0.38, 0.34),
                   body=(0.72, 0.84, 1.30), gear=(0.80, 0.88, 1.20),
                   glasses=True, brow=1.25),
    "Dara": dict(portrait=21, skin=(1.04, 0.97, 0.93),
                 hair=(0.07, 0.06, 0.08), lip=(0.95, 0.38, 0.52),
                 body=(1.35, 0.72, 0.88), gear=(1.20, 0.78, 0.90),
                 blush=0.85),
    "Rith": dict(portrait=26, skin=(0.82, 0.68, 0.58),
                 hair=(0.05, 0.05, 0.06), lip=(0.55, 0.34, 0.30),
                 body=(1.30, 0.78, 0.66), gear=(0.92, 0.96, 0.72),
                 stubble=0.8, brow=1.45),
    "Kosal": dict(portrait=18, skin=(0.98, 0.90, 0.82),
                  hair=(0.06, 0.16, 0.18), lip=(0.66, 0.40, 0.36),
                  body=(0.66, 1.18, 1.22), gear=(0.70, 1.10, 1.18),
                  streak=True),
}


def blob(shape, cx, cy, rx, ry):
    yy, xx = np.mgrid[0:shape[0], 0:shape[1]]
    d = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2
    return np.exp(-d * 2.2)


def tint(img, rgb):
    arr = np.asarray(img).astype(np.float32)
    arr[..., :3] *= np.array(rgb, dtype=np.float32)
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))


def make_head(name, spec):
    img = Image.open(os.path.join(TEX, name + "_head.png")).convert("RGBA")
    arr = np.asarray(img).astype(np.float32)
    h, w = arr.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w]
    lum = arr[..., :3].mean(axis=2)

    # Hair region: top band + sides, dark pixels only. Recolour
    # toward the bot's hair colour keeping luminance detail.
    hair_region = ((yy < 210) | ((xx < 300) | (xx > 720)) & (yy < 470))
    hair_mask = hair_region & (lum < 150) & (arr[..., 3] > 10)
    # Feather the mask so no hard rectangle edge shows on skin.
    mask_img = Image.fromarray(
        (hair_mask * 255).astype(np.uint8)).filter(
            ImageFilter.GaussianBlur(9))
    hair_alpha = (np.asarray(mask_img).astype(np.float32) /
                  255.0)[..., None] * 0.92
    hair_col = np.array(spec["hair"], dtype=np.float32) * 255.0
    detail = np.clip(lum / 90.0, 0.45, 2.1)[..., None]
    recoloured = np.clip(hair_col[None, None, :] * detail, 0, 255)
    arr[..., :3] = (arr[..., :3] * (1 - hair_alpha) +
                    recoloured * hair_alpha)

    # Face skin tint (ellipse over the face island).
    face = blob(arr.shape, 510, 330, 190, 210)
    skin = np.array(spec["skin"], dtype=np.float32)
    arr[..., :3] *= (1.0 + (skin - 1.0)[None, None, :] *
                     face[..., None])

    # Lips: recolour the lip island.
    lip_mask = blob(arr.shape, 510, 415, 52, 20)
    lip_col = np.array(spec["lip"], dtype=np.float32) * 255.0
    arr[..., :3] = (arr[..., :3] * (1 - lip_mask[..., None] * 0.75) +
                    lip_col[None, None, :] * lip_mask[..., None] * 0.75)

    # Blush (female bots).
    if spec.get("blush"):
        for cx in (425, 595):
            m = blob(arr.shape, cx, 355, 55, 34) * spec["blush"] * 0.35
            pink = np.array([235, 130, 140], dtype=np.float32)
            arr[..., :3] = (arr[..., :3] * (1 - m[..., None]) +
                            pink[None, None, :] * m[..., None])

    # Stubble / jaw shadow (Rith).
    if spec.get("stubble"):
        m = blob(arr.shape, 510, 455, 130, 62) * spec["stubble"]
        dark = arr[..., :3] * 0.55
        arr[..., :3] = (arr[..., :3] * (1 - m[..., None] * 0.8) +
                        dark * m[..., None] * 0.8)

    # Teal streak through the hair (Kosal).
    if spec.get("streak"):
        streak = (np.abs(xx - (620 - yy * 0.35)) < 42) & (hair_alpha[..., 0] > 0.4)
        teal = np.array([0, 190, 205], dtype=np.float32)
        arr[..., :3] = np.where(
            streak[..., None],
            np.clip(teal[None, None, :] * detail, 0, 255),
            arr[..., :3])

    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))

    # Brows: darken/thicken arcs above the sockets.
    draw = ImageDraw.Draw(img, "RGBA")
    brow_w = int(13 * spec.get("brow", 1.0))
    for cx in (441, 580):
        draw.arc([cx - 52, 232, cx + 52, 272], 195, 345,
                 fill=(28, 20, 16, 210), width=brow_w)
    # Glasses (Vannak): dark frames + bridge, painted on atlas.
    if spec.get("glasses"):
        for cx in (441, 580):
            draw.rounded_rectangle([cx - 62, 248, cx + 62, 318],
                                   radius=18, outline=(18, 18, 22, 255),
                                   width=11)
        draw.line([503, 272, 517, 272], fill=(18, 18, 22, 255),
                  width=10)
        draw.line([379, 266, 340, 258], fill=(18, 18, 22, 255),
                  width=9)
        draw.line([642, 266, 680, 258], fill=(18, 18, 22, 255),
                  width=9)
    img.save(os.path.join(TEX, "Bot" + name + "_head.png"))
    print(name, "head")


def make_portrait(name, spec):
    files = glob.glob(os.path.join(
        MEDIA,
        f"media-generation-nzone-bot-{spec['portrait']}-0-*.webp"))
    if not files:
        print(name, "portrait MISSING", spec["portrait"])
        return
    im = Image.open(files[0]).convert("RGB")
    # Tight full-body crop (figure is centred), portrait card.
    w, h = im.size
    crop = im.crop((int(w * 0.22), 0, int(w * 0.78), h))
    crop.thumbnail((512, 1024))
    os.makedirs(BOTS, exist_ok=True)
    crop.save(os.path.join(BOTS, "bot_" + name.lower() + ".jpg"),
              quality=88)
    print(name, "portrait", crop.size)


def main():
    for name, spec in SPECS.items():
        make_head(name, spec)
        for part in ("body", "gear"):
            src = Image.open(os.path.join(
                TEX, f"{name}_{part}.png")).convert("RGBA")
            tint(src, spec[part]).save(os.path.join(
                TEX, f"Bot{name}_{part}.png"))
            print(name, part)
        make_portrait(name, spec)


if __name__ == "__main__":
    main()
