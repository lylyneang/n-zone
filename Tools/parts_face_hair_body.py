#!/usr/bin/env python3
"""N Zone PEOPLE PARTS wave 1 (2026-12-14, Lyly: split into teams
for body/face/hair/hat/shirt/pants/shoes; "make many and
different"). FACE + HAIR (texture side) + BODY-skin teams only.

Texture-only variety pass on the licensed Rocketbox-derived
atlases (original N Zone heroes). Builds on beautify_hero_faces.py
+ beautify_hero_faces2.py (marker-guarded, NOT re-run). Each of
the 7 people gets a clearly different face: distinct skin tone
(light cream -> warm tan -> deeper brown), brow shape, lash/eye
shape, eyeshadow, iris colour/size (eyeball island only - no
painted iris on the face, so no double-eye), lip colour/shape,
blush placement/intensity, makeup level, male jaw definition.
Hair colour/shine/strands differ per hero in the head atlas
(kit geometry styles are wave 2). Body team: hand skin in the
body atlas + neck in the head atlas remapped to the same tone
as the face, blotches evened. Gear/clothing untouched.

UV layout (from prior rounds): 1024x1024, face centre x~510,
eye sockets (441,280)/(580,280), brows y~248, lips y~415,
eyeball island bottom-left, neck sweep y~500-700, hair top and
sides; body-atlas hands are the bottom side islands (y>~800).

Run once: marker Tools/.parts_wave1_done prevents compounding.
Backups: ~/workspace/n-zone-builds/texture-backups-people-parts/
Preview: python3 Tools/parts_face_hair_body.py --preview
  writes /tmp/parts-wave1-preview/, touches nothing.
"""
import os
import shutil
import sys

import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "Assets/Resources/Heroes/Textures")
MARKER = os.path.join(ROOT, "Tools/.parts_wave1_done")
BACKUP = os.path.expanduser(
    "~/workspace/n-zone-builds/texture-backups-people-parts/wave1-before")
CX = 510.0
EYES = [(441, 280), (580, 280)]

# Per-person design. skin/hair/lip/blush/shadow/brow/iris are RGB.
# brow: (halfwidth, arch, thickness, slope) slope>0 = outer end lower
# lash: (halfwidth, height, thickness, wing)
PEOPLE = {
    # natural glow, light cream, warm brown hair, honey-brown eyes
    "Sokha": dict(female=True, skin=(248, 202, 166), hair=(84, 53, 34),
                  shine=(214, 164, 116), brow_col=(84, 56, 38),
                  brow=(54, 10, 3.6, 6), lash=(47, 26, 2.6, 0.5),
                  shadow=(232, 178, 150), shadow_amt=0.35,
                  lip=(226, 116, 128), lip_rx=66, lip_ry=24, lip_amt=0.66,
                  blush=(244, 150, 148), blush_amt=0.30,
                  blush_dx=112, blush_y=360, blush_rx=72, blush_ry=34,
                  iris=(128, 78, 40), iris_r=70, jaw=0.0),
    # handsome medium tan, black hair, deep brown eyes, straight brow
    "Vannak": dict(female=False, skin=(230, 173, 127), hair=(28, 24, 22),
                   shine=(150, 140, 132), brow_col=(34, 26, 20),
                   brow=(58, 5, 5.6, 2), lash=(46, 22, 2.8, 0.0),
                   shadow=(196, 156, 128), shadow_amt=0.18,
                   lip=(186, 122, 108), lip_rx=60, lip_ry=19, lip_amt=0.38,
                   blush=(226, 156, 128), blush_amt=0.12,
                   blush_dx=118, blush_y=366, blush_rx=80, blush_ry=38,
                   iris=(74, 46, 28), iris_r=64, jaw=0.10),
    # glam, warm golden, dark auburn hair, amber eyes, berry lips
    "Dara": dict(female=True, skin=(243, 189, 141), hair=(64, 31, 25),
                 shine=(226, 140, 104), brow_col=(52, 30, 24),
                 brow=(56, 17, 4.4, 10), lash=(52, 30, 3.4, 1.5),
                 shadow=(196, 140, 168), shadow_amt=0.75,
                 lip=(202, 62, 88), lip_rx=70, lip_ry=28, lip_amt=0.78,
                 blush=(232, 138, 146), blush_amt=0.34,
                 blush_dx=122, blush_y=340, blush_rx=66, blush_ry=30,
                 iris=(158, 96, 42), iris_r=76, jaw=0.0, mole=(582, 440)),
    # deeper warm brown, blue-black hair, grey-hazel eyes, strong brow
    "Rith": dict(female=False, skin=(206, 145, 100), hair=(20, 24, 39),
                 shine=(140, 162, 206), brow_col=(26, 24, 30),
                 brow=(57, 7, 6.0, -4), lash=(45, 21, 3.0, 0.1),
                 shadow=(168, 126, 102), shadow_amt=0.22,
                 lip=(172, 106, 92), lip_rx=62, lip_ry=21, lip_amt=0.40,
                 blush=(206, 138, 112), blush_amt=0.10,
                 blush_dx=116, blush_y=364, blush_rx=78, blush_ry=36,
                 iris=(110, 112, 96), iris_r=66, jaw=0.13, mole=(382, 384)),
    # pale cool cream, black hair + bold cyan streak, silver-cyan eyes
    "Kosal": dict(female=False, skin=(245, 201, 167), hair=(20, 22, 30),
                  shine=(130, 175, 195), brow_col=(24, 30, 38),
                  brow=(56, 9, 4.8, -7), lash=(48, 24, 3.0, 0.7),
                  shadow=(150, 200, 216), shadow_amt=0.30,
                  lip=(204, 140, 142), lip_rx=61, lip_ry=20, lip_amt=0.42,
                  blush=(240, 168, 160), blush_amt=0.13,
                  blush_dx=120, blush_y=358, blush_rx=70, blush_ry=32,
                  iris=(96, 168, 186), iris_r=68, jaw=0.11, cyan_streak=True),
    # playful warm tan, violet hair + teal shine, teal eyes, freckles
    "Maly": dict(female=True, skin=(234, 169, 119), hair=(53, 35, 80),
                 shine=(110, 226, 214), brow_col=(70, 44, 66),
                 brow=(52, 14, 4.0, 4), lash=(50, 31, 3.2, 1.2),
                 shadow=(150, 190, 204), shadow_amt=0.68,
                 lip=(242, 112, 98), lip_rx=72, lip_ry=25, lip_amt=0.72,
                 blush=(246, 140, 118), blush_amt=0.40,
                 blush_dx=104, blush_y=362, blush_rx=84, blush_ry=36,
                 iris=(36, 166, 158), iris_r=79, jaw=0.0, freckles=True),
    # medium-deep warm, navy hair + red tint, blue eyes
    "Piseth": dict(female=False, skin=(218, 157, 108), hair=(27, 33, 68),
                   shine=(150, 170, 240), brow_col=(28, 30, 48),
                   brow=(58, 6, 5.8, 3), lash=(46, 22, 3.0, 0.2),
                   shadow=(140, 156, 196), shadow_amt=0.26,
                   lip=(180, 112, 96), lip_rx=63, lip_ry=21, lip_amt=0.40,
                   blush=(220, 146, 118), blush_amt=0.11,
                   blush_dx=118, blush_y=364, blush_rx=78, blush_ry=36,
                   iris=(62, 96, 196), iris_r=70, jaw=0.12, red_tint=True),
}
BOTTOM_HAIR = {"Sokha", "Dara", "Maly"}  # brown hair island bottom-right


def blob(shape, cx, cy, rx, ry):
    yy, xx = np.mgrid[0:shape[0], 0:shape[1]]
    d = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2
    return np.exp(-d * 2.2)


def blend(a, colour, mask):
    m = np.clip(mask, 0, 1)[..., None]
    return a * (1 - m) + np.asarray(colour, np.float32) * m


def skin_mask(a, ymax=720):
    lum = a.mean(2)
    fg = np.clip((lum - 6) / 18, 0, 1)
    skin = (np.clip((a[..., 0] - a[..., 2] - 8) / 42, 0, 1) *
            np.clip((lum - 45) / 45, 0, 1) *
            np.clip((a[..., 0] - a[..., 1] + 10) / 30, 0, 1))
    skin[ymax:, :] = 0
    return gaussian_filter(skin, 4) * fg, fg, lum


def brow_mask(shape, ex, base_y, halfw, arch, thick, slope):
    yy, xx = np.mgrid[0:shape[0], 0:shape[1]]
    side = 1 if ex > CX else -1           # +1 right eye, -1 left eye
    t = (xx - ex) * side / halfw          # -1 inner .. +1 outer
    y_line = base_y - arch * np.sqrt(np.clip(1 - t ** 2, 0, None)) \
        + slope * np.clip(t, 0, 1) ** 2 - 2 * np.clip(-t, 0, 1) ** 2
    taper = np.clip(1 - np.abs(t) ** 3, 0, 1)
    return np.exp(-((yy - y_line) / (thick * (0.55 + 0.45 * taper))) ** 2) \
        * np.exp(-(np.abs(t) ** 8))


def lash_mask(shape, ex, ey, halfw, height, thick, wing):
    yy, xx = np.mgrid[0:shape[0], 0:shape[1]]
    side = 1 if ex > CX else -1
    t = (xx - ex) * side / halfw         # -1 inner .. +1 outer
    y_line = ey + 4 - height * np.sqrt(np.clip(1 - np.clip(t, -1, 1) ** 2,
                                               0, None)) \
        - wing * 11 * np.clip(t - 0.55, 0, 1) ** 2
    taper = 0.45 + 0.55 * np.clip(1 - np.abs(t), 0, 1)
    return np.exp(-((yy - y_line) / (thick * taper)) ** 2) \
        * np.exp(-(np.maximum(np.abs(t) - 0.92, 0) * 6) ** 2)


def remap_skin(a, skin, target, strength):
    """Move skin chromaticity to target tone, keep shading/detail."""
    lum = a.mean(2)
    f = np.clip(lum / 178.0, 0.42, 1.14) ** 0.88
    mapped = np.asarray(target, np.float32) * f[..., None]
    # keep a whisper of original detail
    detail = a - gaussian_filter(a, (3, 3, 0))
    mapped = mapped + detail * 0.35
    return blend(a, mapped, skin * strength)


def do_head(name, p):
    a = np.asarray(Image.open(f"{SRC}/{name}_head.png")
                   .convert("RGB")).astype(np.float32)
    shape = a.shape[:2]
    skin, fg, lum = skin_mask(a)
    yy, xx = np.mgrid[0:1024, 0:1024]

    protect = np.zeros(shape, np.float32)
    for ex, ey in EYES:
        protect = np.maximum(protect, blob(shape, ex, ey, 60, 38))
        protect = np.maximum(protect, blob(shape, ex, 248, 66, 26))
    protect = np.maximum(protect, blob(shape, CX, 415, 80, 34))
    protect = np.maximum(protect, blob(shape, CX, 362, 40, 24))
    protect = np.clip(protect, 0, 1)

    # ---- inpaint blotches / stubble / grey patches on skin ----
    sat = a.max(2) - a.min(2)
    face = blob(shape, CX, 350, 200, 190)
    blotch = (np.clip((165 - lum) / 65, 0, 1) *
              np.clip((58 - sat) / 34, 0, 1) * face * fg)
    if not p["female"]:  # jaw/chin/upper-lip stubble zone
        blotch = np.maximum(blotch, blob(shape, CX, 486, 165, 88) * 1.0)
        blotch = np.maximum(blotch, blob(shape, CX, 396, 60, 16) * 0.7)
    if name == "Kosal":  # leftover dark blotches on nose/cheek
        blotch = np.maximum(blotch, blob(shape, CX, 372, 150, 105) * 0.8)
    blotch = gaussian_filter(np.clip(blotch, 0, 1) * (1 - protect * 0.85), 3)
    clean = np.stack([gaussian_filter(a[..., c], 15) for c in range(3)], 2)
    a = blend(a, clean * 1.18, blotch * 0.94)

    # ---- soften old brows/lashes/lips so new shapes read clean ----
    brow_band = blob(shape, CX, 246, 175, 30) * fg
    lip_zone = blob(shape, CX, 415, 82, 32) * fg
    soft = np.stack([gaussian_filter(a[..., c], 10) for c in range(3)], 2)
    a = blend(a, soft, brow_band * 0.72)
    a = blend(a, soft, lip_zone * 0.45)

    # ---- distinct skin tone (face + ears + neck sweep) ----
    skin, fg, lum = skin_mask(a)
    a = remap_skin(a, skin * (1 - protect * 0.55), p["skin"], 0.64)
    if not p["female"]:  # second stubble pass on remapped skin
        jaw2 = blob(shape, CX, 488, 188, 88) * np.maximum(skin, face * 0.8)
        clean2 = np.stack([gaussian_filter(a[..., c], 17)
                           for c in range(3)], 2)
        a = blend(a, clean2 * 1.08, jaw2 * 0.82)
    grey = a.mean(2, keepdims=True)
    a = grey + (a - grey) * (1 + 0.14 * skin[..., None])
    neck = blob(shape, CX, 600, 330, 105) * skin
    a = remap_skin(a, neck, p["skin"], 0.45)
    # gentle smoothing for even, healthy skin (features protected)
    sm = np.stack([gaussian_filter(a[..., c], 5) for c in range(3)], 2)
    a = blend(a, sm, skin * (1 - protect) * 0.38)
    # soft highlights: forehead, nose bridge, chin (subtle, doll glow)
    for cx_, cy_, rx_, ry_, amt in ((CX, 202, 92, 42, 7),
                                    (CX, 322, 13, 56, 7),
                                    (CX, 470, 32, 17, 5)):
        a += (amt * blob(shape, cx_, cy_, rx_, ry_) * skin)[..., None]

    # ---- male jaw definition / female cheek softness ----
    if p["jaw"]:
        for s in (-1, 1):
            jm = blob(shape, CX + s * 132, 442, 50, 62) * skin
            a *= (1 - p["jaw"] * jm)[..., None]
            # brow-ridge shadow for depth
            a *= (1 - 0.05 * blob(shape, CX + s * 69, 264, 52, 14)
                  * skin)[..., None]
    else:
        for s in (-1, 1):
            a += (8 * blob(shape, CX + s * 104, 330, 54, 24)
                  * skin)[..., None]

    # ---- blush: distinct placement / colour / intensity ----
    for s in (-1, 1):
        bl = blob(shape, CX + s * p["blush_dx"], p["blush_y"],
                  p["blush_rx"], p["blush_ry"]) * skin
        a = blend(a, p["blush"], bl * p["blush_amt"])
    if p.get("freckles"):  # Maly: blush across nose + freckles
        a = blend(a, p["blush"],
                  blob(shape, CX, 366, 52, 18) * skin * 0.22)
        rng = np.random.default_rng(7)
        for _ in range(90):
            fx = CX + rng.normal(0, 78)
            fy = 362 + rng.normal(0, 17) - abs(fx - CX) * 0.10
            a = blend(a, (150, 96, 66),
                      blob(shape, fx, fy, 2.6, 2.6) * 0.35)
    if p.get("mole"):
        mx, my = p["mole"]
        a = blend(a, (74, 48, 36), blob(shape, mx, my, 4.2, 4.2) * 0.8)

    # ---- eyeshadow, brows, lashes: distinct shapes ----
    for ex, ey in EYES:
        sh = blob(shape, ex, ey - 30, 58, 22) * skin
        a = blend(a, p["shadow"], sh * p["shadow_amt"] * 0.55)
        # eyelid crease line above socket
        cm = lash_mask(shape, ex, ey - 34, p["lash"][0] * 0.92,
                       p["lash"][1] * 0.55, 1.7, 0)
        a = blend(a, tuple(int(c * 0.62) for c in p["skin"]),
                  cm * fg * (0.34 if p["female"] else 0.26))
        bm = brow_mask(shape, ex, 250, *p["brow"]) * fg
        a = blend(a, p["brow_col"], bm * 0.82)
        lm = lash_mask(shape, ex, ey, *p["lash"]) * fg
        a = blend(a, (26, 18, 18), lm * 0.80)
        if p["female"]:  # inner-corner sparkle
            ic = 1 if ex < CX else -1
            a += (13 * blob(shape, ex + ic * 42, ey + 6, 13, 9)
                  * fg)[..., None]

    # ---- lips: distinct colour / width / fullness ----
    lip = blob(shape, CX, 415, p["lip_rx"], p["lip_ry"]) * fg
    a = blend(a, p["lip"], lip * p["lip_amt"])
    # mouth line + corner smile shadow
    line = np.exp(-((yy - 413) / 3.2) ** 2) * \
        np.exp(-((np.abs(xx - CX) / (p["lip_rx"] * 0.92)) ** 6))
    a = blend(a, tuple(int(c * 0.55) for c in p["lip"]), line * fg * 0.55)
    for s in (-1, 1):
        a *= (1 - 0.10 * blob(shape, CX + s * p["lip_rx"] * 0.86, 410,
                              14, 8) * fg)[..., None]
    gloss = blob(shape, CX - 14, 426, p["lip_rx"] * 0.45, 8)
    a += (30 * gloss)[..., None] * (1.0 if p["female"] else 0.5)
    a += (13 * blob(shape, CX + 20, 405, 24, 6))[..., None] \
        * (0.8 if p["female"] else 0.4)

    # ---- hair: distinct colour, shine bands, strands ----
    lum = a.mean(2)
    hair_zone = np.zeros(shape, np.float32)
    hair_zone[:640, :] = 1
    if name in BOTTOM_HAIR:
        hair_zone[750:, 430:] = 1
    hair = (np.clip((118 - lum) / 42, 0, 1) *
            np.clip((lum - 5) / 13, 0, 1) * hair_zone)
    hair *= 1 - blob(shape, CX, 335, 198, 178)      # keep off face
    hair *= 1 - protect
    hair *= 1 - blob(shape, CX, 485, 205, 125)  # jaw/neck, not hair
    hair = gaussian_filter(hair, 2.2)
    # strand detail from luminance ratio
    lum_blur = gaussian_filter(lum, 6)
    strand = np.clip(lum / np.maximum(lum_blur, 1), 0.72, 1.45)
    f = np.clip(0.26 + lum / 82.0, 0.26, 1.28) * strand
    mapped = np.asarray(p["hair"], np.float32) * f[..., None]
    a = blend(a, mapped, hair * 0.78)
    # fine strand streaks
    streak = 1 + 0.07 * np.sin((xx * 0.55 + yy * 0.22) * 1.9)
    a *= (1 + (streak - 1) * hair)[..., None]
    # shine bands tinted per hero
    for cy_, amp in ((112, 0.17), (212, 0.09)):
        shine = np.exp(-(((yy - cy_) / 44.0) ** 2)) * hair
        a = blend(a, p["shine"], shine * amp)
    if name == "Maly":  # teal tips on the side hair
        tips = hair * np.clip((yy - 380) / 160, 0, 1) * np.clip((650 - yy) / 80, 0, 1) * \
            np.clip((np.abs(xx - CX) - 190) / 160, 0, 1)
        a = blend(a, (38, 150, 150), tips * 0.45)
    if p.get("red_tint"):  # Piseth: red tint sweeping one side
        side = hair * np.clip((xx - 560) / 300, 0, 1) * \
            np.clip((430 - yy) / 300, 0, 1)
        a = blend(a, (150, 52, 44), side * 0.42)
    if p.get("cyan_streak"):  # Kosal: bold cyan streak, right sweep
        d = np.abs((xx - 640) * 0.82 - (yy - 60) * 0.57)
        streak_m = np.exp(-(d / 46.0) ** 2) * hair * \
            np.clip((330 - yy) / 240, 0, 1) * np.clip((xx - 470) / 120, 0, 1)
        a = blend(a, (40, 205, 235), streak_m * 0.88)
        a = blend(a, (170, 245, 255), streak_m ** 2 * 0.55)

    # ---- eyeball island: distinct iris colour/size + catchlights ----
    lum = a.mean(2)
    fg = np.clip((lum - 6) / 18, 0, 1)
    region = a[840:1024, 140:420]
    dark = region.mean(2) < 50
    ys, xs = np.nonzero(dark)
    if len(xs) > 200:
        pcx, pcy = 140 + xs.mean(), 840 + ys.mean()
        d = np.sqrt((xx - pcx) ** 2 + (yy - pcy) ** 2)
        # brighten sclera ring around iris
        scl = np.clip((p["iris_r"] + 52 - d) / 18, 0, 1) * \
            np.clip((d - p["iris_r"] + 8) / 14, 0, 1) * fg
        a = blend(a, (246, 244, 240), scl * 0.45)
        t = np.clip(d / p["iris_r"], 0, 1)
        ang = np.arctan2(yy - pcy, xx - pcx)
        fibres = 1 + 0.15 * np.sin(ang * 36) * (1 - t)
        grad = ((1.42 - 0.82 * t ** 2) * fibres)[..., None]
        painted = np.asarray(p["iris"], np.float32) * grad
        # dark limbal ring
        ring = np.exp(-(((d - p["iris_r"] * 0.94) / 5.0) ** 2))
        painted = painted * (1 - ring[..., None] * 0.55)
        im = np.clip((p["iris_r"] - d) / 6, 0, 1) * fg
        eye_zone = np.clip((lum - 28) / 55, 0, 1) + \
            np.clip((68 - lum) / 40, 0, 1)
        im *= np.clip(eye_zone, 0, 1)
        a = blend(a, painted, im)
        pm = np.clip((28 - d) / 5, 0, 1)
        a = blend(a, (10, 8, 7), pm)
        for ox, oy, r, strength in ((-21, -23, 14, 248),
                                    (17, 19, 8, 180),
                                    (23, -13, 5, 155)):
            dd = np.sqrt((xx - (pcx + ox)) ** 2 + (yy - (pcy + oy)) ** 2)
            cm = np.clip((r - dd) / 4, 0, 1)
            a = blend(a, (strength,) * 3, cm * 0.96)
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


def do_body(name, p):
    """BODY team: hand skin (bottom side islands) matched to face
    tone, evened. Clothing/shoes/gloves untouched (zone+colour
    gated). Maly/Piseth wear gloves/shoes there - near no-op."""
    a = np.asarray(Image.open(f"{SRC}/{name}_body.png")
                   .convert("RGB")).astype(np.float32)
    zone = np.zeros(a.shape[:2], np.float32)
    zone[790:, :340] = 1
    zone[790:, 684:] = 1
    lum = a.mean(2)
    skin = (np.clip((a[..., 0] - a[..., 2] - 26) / 40, 0, 1) *
            np.clip((a[..., 0] - a[..., 1] - 8) / 30, 0, 1) *
            np.clip((a[..., 1] - a[..., 2] - 4) / 26, 0, 1) *
            np.clip((lum - 72) / 40, 0, 1) *
            np.clip((242 - lum) / 40, 0, 1) * zone)
    skin = gaussian_filter(skin, 3)
    sm = np.stack([gaussian_filter(a[..., c], 4) for c in range(3)], 2)
    a = blend(a, sm, skin * 0.35)               # even blotches
    a = remap_skin(a, skin, p["skin"], 0.80)    # match face tone
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


def main():
    preview = "--preview" in sys.argv
    if not preview and os.path.exists(MARKER):
        print("Already applied (marker exists); refusing to compound.")
        return
    out = "/tmp/parts-wave1-preview" if preview else SRC
    os.makedirs(out, exist_ok=True)
    if not preview:
        os.makedirs(BACKUP, exist_ok=True)
        for name in PEOPLE:
            for kind in ("head", "body"):
                f = f"{name}_{kind}.png"
                if not os.path.exists(os.path.join(BACKUP, f)):
                    shutil.copy2(os.path.join(SRC, f),
                                 os.path.join(BACKUP, f))
    for name, p in PEOPLE.items():
        do_head(name, p).save(os.path.join(out, f"{name}_head.png"),
                              optimize=True)
        do_body(name, p).save(os.path.join(out, f"{name}_body.png"),
                              optimize=True)
        print(name, "done")
    if not preview:
        with open(MARKER, "w") as fh:
            fh.write("people parts wave1 face/hair/body applied "
                     "once 2026-12-14.\n")
    print("DONE", "preview" if preview else "applied")


if __name__ == "__main__":
    main()
