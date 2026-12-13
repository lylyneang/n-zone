#!/usr/bin/env python3
# APPLIED 2026-12-13: candidate blended 68% over original + colour balance (0.965,1.0,1.055). Do not re-run on already-enhanced atlases.
"""N Zone FACE+HAIR candidate enhancement (texture-only, UV-preserving).

Reads  ~/workspace/n-zone-unity/Assets/Resources/Heroes/Textures/<Hero>_head.png
Writes /tmp/people-team-head/<Hero>_head_enhanced.png  (+ contact sheets)
No project files are touched.

Atlas facts (verified by inspection/detection, all 6 heroes share layout):
  1024x1024 Rocketbox-style unwrap; face centre x~510, eyes (441,280)/(580,280)
  are socket holes (separate eyeball geometry, island bottom-left ~ (268,925)),
  brows y~248, nostrils y~362, lips y~415, hair top/sides + ponytail islands
  bottom-right, mouth interior bottom-left, black background.
Face is stretched ~1.6x horizontally in UV, so all painted shapes are wide
ellipses. Rendering washes the atlas out (pale at phone distance), so contrast
is pushed harder than looks right in the flat atlas.
"""
import os
import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter, maximum_filter

SRC = os.path.expanduser("~/workspace/n-zone-unity/Assets/Resources/Heroes/Textures")
OUT = "/tmp/people-team-head"
HEROES = {  # skin: RGB multipliers (warm Cambodian tan, varied), makeup 0..1
    "Sokha":  dict(female=True,  skin=(0.99, 0.94, 0.89), makeup=1.0, hair_dark=0.78),
    "Vannak": dict(female=False, skin=(0.99, 0.95, 0.90), makeup=0.0, hair_dark=0.82),
    "Dara":   dict(female=True,  skin=(0.98, 0.93, 0.88), makeup=0.85, hair_dark=0.76),
    "Rith":   dict(female=False, skin=(1.00, 0.96, 0.92), makeup=0.0, hair_dark=0.72),
    "Maly":   dict(female=True,  skin=(1.00, 0.95, 0.91), makeup=1.0, hair_dark=0.78),
    "Piseth": dict(female=False, skin=(0.98, 0.93, 0.88), makeup=0.0, hair_dark=0.80),
}
CX = 510.0
EYES = [(441, 280), (580, 280)]
LIP_Y = 415


def blob(shape, cx, cy, rx, ry):
    yy, xx = np.mgrid[0:shape[0], 0:shape[1]]
    d = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2
    return np.exp(-d * 2.2)


def arc(shape, cx, cy, rx, ry, thick, upper=True, wing=0.0):
    """Soft almond arc (lash line / crease) hugging an eye socket."""
    yy, xx = np.mgrid[0:shape[0], 0:shape[1]]
    t = (xx - cx) / rx
    if upper:
        y_line = cy - ry * np.sqrt(np.clip(1 - t ** 2, 0, None)) - wing * np.abs(t) ** 3 * 6
    else:
        y_line = cy + ry * np.sqrt(np.clip(1 - t ** 2, 0, None))
    m = np.exp(-((yy - y_line) / thick) ** 2) * np.exp(-(np.abs(t) ** 6))
    return m


def enhance(name, p):
    a = np.asarray(Image.open(f"{SRC}/{name}_head.png").convert("RGB")).astype(np.float32)
    orig = a.copy()
    lum = a.mean(2)
    fg = np.clip((lum - 6) / 18, 0, 1)                      # not black background
    skin = (np.clip((a[..., 0] - a[..., 2] - 12) / 45, 0, 1) *
            np.clip((lum - 50) / 45, 0, 1) *
            np.clip((a[..., 0] - a[..., 1] + 6) / 30, 0, 1))
    skin = gaussian_filter(skin, 5) * fg
    hair_zone = np.zeros_like(lum); hair_zone[:470, :] = 1
    hair_zone[620:, 470:] = 1                                # ponytail islands
    hair = np.clip((102 - lum) / 38, 0, 1) * np.clip((lum - 6) / 14, 0, 1) * hair_zone
    hair *= 1 - blob(lum.shape, CX, 330, 185, 165)          # never claim the face
    hair = gaussian_filter(hair, 2.5)

    # ---- skin grade: deeper warm tan + saturation + S-curve (render washout)
    for c in range(3):
        a[..., c] = a[..., c] * (1 - skin) + a[..., c] * p["skin"][c] * skin
    grey = a.mean(2, keepdims=True)
    a = grey + (a - grey) * (1 + 0.12 * skin[..., None])    # saturation on skin
    x = a / 255.0
    a = 255 * np.clip(x + 0.05 * np.sin((x - 0.5) * np.pi) * skin[..., None], 0, 1)

    # ---- skin modelling: symmetric light/shadow (wide UV ellipses)
    mod = np.ones_like(lum)
    for s in (-1, 1):
        mod += 0.055 * blob(lum.shape, CX + s * 105, 335, 62, 34)   # cheekbone light
        mod -= 0.07 * blob(lum.shape, CX + s * 118, 392, 66, 30)   # under-cheek shadow
        mod -= 0.09 * blob(lum.shape, CX + s * 168, 420, 55, 78)   # jaw-side shadow
        mod -= 0.055 * blob(lum.shape, CX + s * 150, 235, 52, 55)   # temple shadow
        mod -= 0.07 * blob(lum.shape, CX + s * 34, 345, 20, 42)    # nose side shadow
        mod -= 0.08 * blob(lum.shape, CX + s * 70, 292, 44, 20)    # eye-socket depth
        if p["female"]:                                            # soft blush
            bl = blob(lum.shape, CX + s * 112, 362, 58, 26) * skin
            a[..., 0] += 6 * bl * p["makeup"]; a[..., 1] -= 4 * bl; a[..., 2] -= 2 * bl
    mod += 0.05 * blob(lum.shape, CX, 320, 17, 62)                 # nose bridge light
    mod += 0.04 * blob(lum.shape, CX, 205, 95, 48)                 # forehead light
    mod -= 0.07 * blob(lum.shape, CX, 448, 62, 20)                 # under-lip shadow
    mod += 0.06 * blob(lum.shape, CX, 478, 55, 26)                 # chin light
    mod -= 0.06 * blob(lum.shape, CX, 530, 140, 45)                # under-jaw/neck shadow
    a *= (1 + (mod - 1) * skin)[..., None]

    # nostrils
    for s in (-1, 1):
        m = blob(lum.shape, CX + s * 19, 363, 11, 7)
        a *= (1 - 0.55 * m)[..., None]

    # ---- brows: strengthen the EXISTING brow pixels (no invented placement)
    for (ex, ey) in EYES:
        band = np.zeros_like(lum); band[ey - 48:ey - 18, ex - 58:ex + 58] = 1
        dark = np.clip((128 - lum) / 70, 0, 1) * band
        dark = gaussian_filter(maximum_filter(dark, size=(3, 7)), 2.2)  # thicken
        target = np.array([26, 17, 12], np.float32)
        k = np.clip(dark * (0.75 if p["female"] else 0.7), 0, 0.75)[..., None]
        a = a * (1 - k) + target * k

    # ---- eyes: lash rim + crease on the socket edge (eyeball is geometry)
    for i, (ex, ey) in enumerate(EYES):
        wing = 1.0 if p["female"] else 0.25
        lash = arc(lum.shape, ex, ey + 2, 37, 15, 2.7, True, wing)
        k = np.clip(lash * (0.8 if p["female"] else 0.65), 0, 0.85)[..., None]
        a = a * (1 - k) + np.array([18, 11, 9], np.float32) * k
        crease = arc(lum.shape, ex, ey - 4, 40, 24, 4.5, True)
        a *= (1 - 0.20 * crease * skin)[..., None]
        lower = arc(lum.shape, ex, ey - 1, 34, 13, 2.6, False)
        a *= (1 - (0.42 if p["female"] else 0.30) * lower)[..., None]
        inner = blob(lum.shape, ex + (34 if i == 0 else -34), ey + 2, 12, 9)
        a *= (1 - 0.35 * inner)[..., None]                          # inner-corner depth

    # ---- lips: saturate existing lip colour, dark seam, lower-lip light
    lipbox = blob(lum.shape, CX, LIP_Y + 2, 58, 24)
    red = np.clip(((a[..., 0] - a[..., 2]) - 52) / 50, 0, 1) * lipbox
    red = gaussian_filter(red, 3)
    strength = 0.65 if p["female"] else 0.35
    lip_col = np.array([168, 62, 58], np.float32) if p["female"] else np.array([146, 74, 62], np.float32)
    k = np.clip(red * strength, 0, 0.6)[..., None]
    a = a * (1 - k) + lip_col * (0.55 + 0.45 * lum[..., None] / 200) * k
    seam = blob(lum.shape, CX, LIP_Y + 1, 52, 3.2)
    a *= (1 - 0.42 * seam)[..., None]
    a += (14 * blob(lum.shape, CX, LIP_Y + 15, 34, 8))[..., None] * np.array([1, .8, .7])

    # ---- male stubble: deepen existing speckle on jaw/chin/upper lip
    if not p["female"]:
        zone = blob(lum.shape, CX, 478, 150, 62) + blob(lum.shape, CX, LIP_Y - 16, 46, 10)
        hp = lum - gaussian_filter(lum, 2)
        speck = np.clip(-hp / 26, 0, 1) * np.clip(zone, 0, 1) * skin
        a *= (1 - 0.38 * speck)[..., None]
        a *= (1 - 0.06 * np.clip(zone, 0, 1) * skin)[..., None]     # beard shadow wash

    # ---- hair: near-black brown, strand contrast, sheen, defined hairline
    hp = lum - gaussian_filter(lum, 1.6)
    hair_col = orig * p["hair_dark"]
    hair_col[..., 0] *= 0.88; hair_col[..., 2] *= 1.12              # kill red-brown cast
    hair_col += (hp * 0.85)[..., None]                              # strand detail
    sheen = np.clip((lum - 55) / 90, 0, 1) * hair
    hair_col += (gaussian_filter(sheen, 6) * 15)[..., None] * np.array([.85, .9, 1.05])
    a = a * (1 - hair[..., None]) + np.clip(hair_col, 0, 255) * hair[..., None]
    edge = np.clip(gaussian_filter(hair, 5) - hair, 0, 1) * skin   # hairline fringe
    edge[:120, :] = 0
    a *= (1 - 0.22 * edge)[..., None]

    # ---- eyeball island: bigger/deeper iris, whiter sclera, catchlight
    sub = lum[845:1015, 205:360]
    bright = sub > 110
    ys, xs = np.where(bright)
    if len(xs) > 200:
        icx, icy = xs.mean() + 205, ys.mean() + 845
        yy, xx = np.mgrid[0:1024, 0:1024]
        r = np.hypot(xx - icx, yy - icy)
        # radial remap: sample closer to centre => iris reads ~1.3x larger
        sx = icx + (xx - icx) / 1.3; sy = icy + (yy - icy) / 1.3
        from scipy.ndimage import map_coordinates
        remapped = np.stack([map_coordinates(a[..., c], [sy, sx], order=1, mode="nearest")
                             for c in range(3)], -1)
        m = np.clip((62 - r) / 14, 0, 1)[..., None]
        a = a * (1 - m) + remapped * m
        iris = np.clip((30 - r) / 12, 0, 1)
        a *= (1 - 0.35 * iris)[..., None]                           # deep brown iris
        sclera = np.clip((r - 34) / 16, 0, 1) * np.clip((66 - r) / 14, 0, 1)
        a += (sclera * 26)[..., None] * np.array([1, .98, .94])     # brighten whites
        a += (blob(lum.shape, icx - 9, icy - 11, 5, 5) * 150)[..., None]  # catchlight

    # ---- final: mild unsharp on foreground only, background stays black
    blur = gaussian_filter(a, (1.1, 1.1, 0))
    a = a + (a - blur) * 0.4 * fg[..., None]
    a = np.where((lum < 6)[..., None], orig, a)
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


def main():
    os.makedirs(OUT, exist_ok=True)
    rows = []
    for name, p in HEROES.items():
        out = enhance(name, p)
        out.save(f"{OUT}/{name}_head_enhanced.png")
        before = Image.open(f"{SRC}/{name}_head.png").convert("RGB")
        crop = lambda im: im.crop((300, 90, 720, 560)).resize((420, 470))
        # phone-distance simulation: face ~84px wide then nearest-upscale
        small = lambda im: crop(im).resize((84, 94)).resize((252, 282), Image.NEAREST)
        rows.append((name, crop(before), crop(out), small(before), small(out)))
        print(name, "done")
    sheet = Image.new("RGB", (420 * 2 + 252 * 2 + 30, 470 * 3 + 90), (24, 24, 24))
    d = ImageDraw.Draw(sheet)
    for i, (name, b, a_, sb, sa) in enumerate(rows):
        x = (i % 2) * (420 + 252 + 20); y = (i // 2) * (470 + 28)
        # two heroes per row would overflow; use one hero per row instead
        y = i * 0  # placeholder, real layout below
    sheet = Image.new("RGB", (420 * 2 + 252 * 2 + 40, (470 + 26) * 6), (24, 24, 24))
    d = ImageDraw.Draw(sheet)
    for i, (name, b, a_, sb, sa) in enumerate(rows):
        y = i * (470 + 26)
        d.text((8, y + 5), f"{name}  BEFORE | AFTER | phone-dist BEFORE | AFTER", fill=(255, 220, 80))
        sheet.paste(b, (0, y + 24)); sheet.paste(a_, (428, y + 24))
        sheet.paste(sb, (856, y + 24)); sheet.paste(sa, (1116, y + 24))
    sheet.save(f"{OUT}/contact_sheet_faces.png")
    # full-atlas check for one female + one male
    pair = Image.new("RGB", (1024, 512), (0, 0, 0))
    for i, n in enumerate(["Sokha", "Vannak"]):
        pair.paste(Image.open(f"{OUT}/{n}_head_enhanced.png").resize((512, 512)), (i * 512, 0))
    pair.save(f"{OUT}/contact_sheet_atlas.png")
    print("sheets written")


if __name__ == "__main__":
    main()
