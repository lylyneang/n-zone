#!/usr/bin/env python3
"""N Zone PEOPLE BEAUTY round (2026-12-14, Lyly: "make the human
figures beautiful; a bit like dolls is fine").

Texture-only doll-beauty pass on the licensed Rocketbox-derived
head atlases (original N Zone heroes, MIT licence recorded in
Assets/ThirdParty/LICENSES.md): flawless smoothed skin, brighter
cream-pink tone, soft blush, glossy lips, softened/redrawn brows
and lash lines, gentle eyeshadow (female), stubble removed
(male), Kosal's dark blotches inpainted, larger brighter iris
with catchlights on the eyeball island, richer hair with shine
bands. UV layout unchanged (face centre x~510, sockets
(441,280)/(580,280), brows y~248, lips y~415, eyeball island
bottom-left).

Run once: marker Tools/.hero_beauty_doll_done prevents compounding.
Backups: ~/workspace/n-zone-builds/texture-backups-people-beauty/
Preview mode:  python3 Tools/beautify_hero_faces.py --preview
  writes /tmp/beauty-preview/<Hero>_head.png, touches nothing.
"""
import os
import sys

import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "Assets/Resources/Heroes/Textures")
MARKER = os.path.join(ROOT, "Tools/.hero_beauty_doll_done")

# makeup/blush/lip strength, skin brighten, iris colour (RGB)
HEROES = {
    "Sokha":  dict(female=True,  makeup=1.0, bright=1.045, iris=(86, 52, 30)),
    "Vannak": dict(female=False, makeup=0.0, bright=1.035, iris=(70, 44, 26)),
    "Dara":   dict(female=True,  makeup=0.9, bright=1.045, iris=(96, 56, 32)),
    "Rith":   dict(female=False, makeup=0.0, bright=1.04, iris=(64, 40, 24)),
    "Kosal":  dict(female=False, makeup=0.0, bright=1.03, iris=(58, 40, 34)),
    "Maly":   dict(female=True,  makeup=0.9, bright=1.04, iris=(40, 110, 105)),
    "Piseth": dict(female=False, makeup=0.0, bright=1.03, iris=(52, 66, 120)),
}
CX = 510.0
EYES = [(441, 280), (580, 280)]


def blob(shape, cx, cy, rx, ry):
    yy, xx = np.mgrid[0:shape[0], 0:shape[1]]
    d = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2
    return np.exp(-d * 2.2)


def arc(shape, cx, cy, rx, ry, thick, upper=True, wing=0.0):
    yy, xx = np.mgrid[0:shape[0], 0:shape[1]]
    t = (xx - cx) / rx
    if upper:
        y_line = cy - ry * np.sqrt(np.clip(1 - t ** 2, 0, None)) \
            - wing * np.abs(t) ** 3 * 8
    else:
        y_line = cy + ry * np.sqrt(np.clip(1 - t ** 2, 0, None))
    return np.exp(-((yy - y_line) / thick) ** 2) * np.exp(-(np.abs(t) ** 6))


def beautify(name, p):
    a = np.asarray(Image.open(f"{SRC}/{name}_head.png")
                   .convert("RGB")).astype(np.float32)
    lum = a.mean(2)
    fg = np.clip((lum - 6) / 18, 0, 1)
    skin = (np.clip((a[..., 0] - a[..., 2] - 10) / 45, 0, 1) *
            np.clip((lum - 45) / 45, 0, 1) *
            np.clip((a[..., 0] - a[..., 1] + 8) / 30, 0, 1))
    skin = gaussian_filter(skin, 5) * fg

    # Protected feature zones (eyes/brows/lips/nostrils keep detail)
    protect = np.zeros_like(lum)
    for ex, ey in EYES:
        protect = np.maximum(protect, blob(lum.shape, ex, ey, 62, 40))
        protect = np.maximum(protect, blob(lum.shape, ex, 248, 66, 26))
    protect = np.maximum(protect, blob(lum.shape, CX, 415, 78, 34))
    protect = np.maximum(protect, blob(lum.shape, CX, 360, 42, 26))
    protect = np.clip(protect, 0, 1)

    # ---- flawless doll skin: strong frequency separation ----
    smooth = np.stack([gaussian_filter(a[..., c], 7) for c in range(3)], 2)
    m = (skin * (1 - protect) * 0.58)[..., None]
    a = a * (1 - m) + smooth * m
    # second, gentler pass incl. near features
    smooth2 = np.stack([gaussian_filter(a[..., c], 3.5) for c in range(3)], 2)
    m2 = (skin * (1 - protect * 0.75) * 0.45)[..., None]
    a = a * (1 - m2) + smooth2 * m2

    # ---- blotch / blemish inpaint: dark low-sat spots on skin ----
    lum2 = a.mean(2)
    sat = a.max(2) - a.min(2)
    blotch = (np.clip((150 - lum2) / 60, 0, 1) *
              np.clip((55 - sat) / 35, 0, 1) * skin * (1 - protect))
    blotch = gaussian_filter(blotch, 3)
    blotch = np.maximum(blotch, np.clip((140 - lum2) / 55, 0, 1) * np.clip((60 - sat) / 35, 0, 1) * blob(lum.shape, CX, 370, 170, 130) * fg)
    clean = np.stack([gaussian_filter(a[..., c], 14) for c in range(3)], 2)
    bm = np.clip(blotch * 1.6, 0, 0.92)[..., None]
    a = a * (1 - bm) + clean * bm

    # ---- stubble removal (male jaw/chin/upper lip) ----
    if not p["female"]:
        jaw = blob(lum.shape, CX, 492, 168, 92) * skin
        jaw = np.maximum(jaw, blob(lum.shape, CX, 398, 62, 18) * skin)
        clean2 = np.stack([gaussian_filter(a[..., c], 16)
                           for c in range(3)], 2) * 1.16
        jm = (jaw * 0.9)[..., None]
        a = a * (1 - jm) + clean2 * jm

    # ---- bright cream-pink doll tone ----
    tone = np.array([1.015, 0.995, 0.985], np.float32) * p["bright"]
    if p["female"]:
        tone *= np.array([1.02, 0.99, 0.99], np.float32)
    a = a * (1 - skin[..., None]) + a * tone * skin[..., None]
    # soft glow: lift shadows on skin
    x = a / 255.0
    lift = (np.clip(1 - x, 0, 1) ** 2) * 0.10 * skin[..., None]
    a = 255 * np.clip(x + lift, 0, 1)
    # gentle saturation on skin
    grey = a.mean(2, keepdims=True)
    a = grey + (a - grey) * (1 + 0.10 * skin[..., None])

    # ---- blush (doll cheeks) ----
    blush_amt = 11 if p["female"] else 6
    for s in (-1, 1):
        bl = blob(lum.shape, CX + s * 118, 356, 78, 36) * skin
        a[..., 0] += blush_amt * bl
        a[..., 1] -= blush_amt * 0.45 * bl
        a[..., 2] -= blush_amt * 0.25 * bl
        # cheekbone + nose-bridge doll highlight
        hl = blob(lum.shape, CX + s * 104, 330, 56, 26) * skin
        a += (9 * hl)[..., None]
    a += (7 * blob(lum.shape, CX, 322, 15, 58) * skin)[..., None]
    a += (6 * blob(lum.shape, CX, 205, 92, 44) * skin)[..., None]

    # ---- eyeshadow + softened brows/lashes, redrawn pretty ----
    for ex, ey in EYES:
        if p["female"]:
            sh = blob(lum.shape, ex, ey - 26, 58, 22) * skin
            a[..., 0] += 4 * sh * p["makeup"]
            a[..., 1] -= 7 * sh * p["makeup"]
            a[..., 2] -= 4 * sh * p["makeup"]
        # soften existing heavy brow/lash paint toward smooth skin
        for zone_y, ry in ((248, 24), (ey - 16, 20)):
            zone = blob(lum.shape, ex, zone_y, 64, ry) * skin
            sm = np.stack([gaussian_filter(a[..., c], 9)
                           for c in range(3)], 2)
            zm = (zone * 0.55)[..., None]
            a = a * (1 - zm) + sm * zm
        # redraw: arched soft brow
        brow_col = np.array([52, 36, 26], np.float32) if p["female"] \
            else np.array([42, 30, 22], np.float32)
        arch = 13 if p["female"] else 8
        bm2 = arc(lum.shape, ex, 252, 56, arch,
                  4.2 if p["female"] else 5.2) * fg
        a = a * (1 - bm2[..., None] * 0.58) + brow_col * bm2[..., None] * 0.58
        # redraw: upper lash line with tiny wing (female)
        lm = arc(lum.shape, ex, ey + 2, 48, 27, 2.7,
                 wing=0.7 if p["female"] else 0.0) * fg
        lash_col = np.array([30, 20, 18], np.float32)
        a = a * (1 - lm[..., None] * 0.55) + lash_col * lm[..., None] * 0.55
        # lower lash whisper
        lm2 = arc(lum.shape, ex, ey - 2, 46, 30, 2.6, upper=False) * fg
        a = a * (1 - lm2[..., None] * 0.18) + lash_col * lm2[..., None] * 0.18

    # ---- glossy pretty lips ----
    lip = blob(lum.shape, CX, 415, 72, 27)
    lip_col = np.array([196, 96, 104], np.float32) if p["female"] \
        else np.array([172, 104, 96], np.float32)
    lstr = 0.42 if p["female"] else 0.26
    a = a * (1 - lip[..., None] * lstr) + lip_col * lip[..., None] * lstr
    gloss = blob(lum.shape, CX - 14, 426, 34, 9)
    a += (26 * gloss)[..., None] * (0.9 if p["female"] else 0.5)
    # gentle smile shadow at mouth corners
    for s in (-1, 1):
        cm = blob(lum.shape, CX + s * 58, 410, 16, 8)
        a *= (1 - 0.10 * cm)[..., None]

    # ---- hair: richer colour + shine bands ----
    hair_zone = np.zeros_like(lum)
    hair_zone[:470, :] = 1
    hair_zone[620:, 470:] = 1
    hair = np.clip((105 - lum) / 40, 0, 1) * np.clip((lum - 6) / 14, 0, 1) \
        * hair_zone
    hair *= 1 - blob(lum.shape, CX, 330, 185, 165)
    hair = gaussian_filter(hair, 2.5)
    grey = a.mean(2, keepdims=True)
    a = grey + (a - grey) * (1 + 0.22 * hair[..., None])
    yy, xx = np.mgrid[0:lum.shape[0], 0:lum.shape[1]]
    shine = np.exp(-(((yy - 150) / 55.0) ** 2)) * hair
    a += (16 * shine)[..., None] * np.array([1.0, 0.92, 0.82], np.float32)
    a *= (1 + 0.06 * hair)[..., None]

    # ---- eyeball island: bigger brighter iris + catchlights ----
    region = a[840:1024, 140:420]
    dark = (region.mean(2) < 45)
    ys, xs = np.nonzero(dark)
    if len(xs) > 200:
        pcx, pcy = 140 + xs.mean(), 840 + ys.mean()
        yy, xx = np.mgrid[0:1024, 0:1024]
        d = np.sqrt((xx - pcx) ** 2 + (yy - pcy) ** 2)
        iris_r = 66
        iris_col = np.array(p["iris"], np.float32)
        # radial iris: dark limbal ring -> bright inner
        t = np.clip(d / iris_r, 0, 1)
        grad = (1.25 - 0.75 * t ** 2)[..., None]
        painted = iris_col * grad
        im = np.clip((iris_r - d) / 6, 0, 1) * fg
        # only where eyeball white/iris already is (bright or dark pupil)
        eye_zone = np.clip((lum - 30) / 60, 0, 1) + np.clip((60 - lum) / 40, 0, 1)
        im *= np.clip(eye_zone, 0, 1)
        a = a * (1 - im[..., None]) + painted * im[..., None]
        # pupil
        pm = np.clip((27 - d) / 5, 0, 1)
        a = a * (1 - pm[..., None]) + np.array([12, 9, 8], np.float32) * pm[..., None]
        # catchlights: big + small
        for ox, oy, r, strength in ((-20, -22, 13, 235), (16, 18, 7, 150)):
            dd = np.sqrt((xx - (pcx + ox)) ** 2 + (yy - (pcy + oy)) ** 2)
            cm = np.clip((r - dd) / 4, 0, 1)
            a = a * (1 - cm[..., None] * 0.95) + strength * cm[..., None] * 0.95

    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


def main():
    preview = "--preview" in sys.argv
    if not preview and os.path.exists(MARKER):
        print("Already applied (marker exists); refusing to compound.")
        return
    out = "/tmp/beauty-preview" if preview else SRC
    os.makedirs(out, exist_ok=True)
    for name, p in HEROES.items():
        img = beautify(name, p)
        img.save(os.path.join(out, f"{name}_head.png"), optimize=True)
        print(name, "done")
    if not preview:
        with open(MARKER, "w") as f:
            f.write("doll-beauty face pass applied once 2026-12-14.\n")
    print("DONE", "preview" if preview else "applied")


if __name__ == "__main__":
    main()
