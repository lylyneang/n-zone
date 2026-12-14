#!/usr/bin/env python3
"""N Zone PEOPLE BEAUTY round 2 (2026-12-14, Lyly: "make it even
more beautiful"). Builds on round 1 (beautify_hero_faces.py,
marker-guarded, NOT re-run): de-oranged glowing doll skin,
bigger sparkling eyes, longer lashes, pinker blush/lips,
shimmer eyeshadow, shinier gradient hair, bolder Kosal cyan
streak, fresher saturated outfits with fabric detail, stronger
Kosal neon in body/gear atlases. UV layout unchanged.

Run once: marker Tools/.hero_beauty2_done. Backups:
~/workspace/n-zone-builds/texture-backups-people-beauty2/
Preview: python3 Tools/beautify_hero_faces2.py --preview
"""
import os
import shutil
import sys

import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "Assets/Resources/Heroes/Textures")
MARKER = os.path.join(ROOT, "Tools/.hero_beauty2_done")
BACKUP = os.path.expanduser(
    "~/workspace/n-zone-builds/texture-backups-people-beauty2")

HEROES = {
    "Sokha":  dict(female=True,  iris=(104, 60, 34)),
    "Vannak": dict(female=False, iris=(84, 52, 30)),
    "Dara":   dict(female=True,  iris=(116, 66, 38)),
    "Rith":   dict(female=False, iris=(78, 50, 30)),
    "Kosal":  dict(female=False, iris=(70, 52, 44)),
    "Maly":   dict(female=True,  iris=(44, 132, 124)),
    "Piseth": dict(female=False, iris=(62, 80, 146)),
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
            - wing * np.abs(t) ** 3 * 10
    else:
        y_line = cy + ry * np.sqrt(np.clip(1 - t ** 2, 0, None))
    return np.exp(-((yy - y_line) / thick) ** 2) * np.exp(-(np.abs(t) ** 6))


def skin_mask(a):
    lum = a.mean(2)
    fg = np.clip((lum - 6) / 18, 0, 1)
    skin = (np.clip((a[..., 0] - a[..., 2] - 8) / 42, 0, 1) *
            np.clip((lum - 45) / 45, 0, 1) *
            np.clip((a[..., 0] - a[..., 1] + 10) / 30, 0, 1))
    return gaussian_filter(skin, 5) * fg, fg, lum


def beautify_head(name, p):
    a = np.asarray(Image.open(f"{SRC}/{name}_head.png")
                   .convert("RGB")).astype(np.float32)
    skin, fg, lum = skin_mask(a)
    face = blob(lum.shape, CX, 340, 190, 175) * fg
    skin_face = np.maximum(skin * face, skin * 0.55)

    # ---- de-orange: round 1 skin read yellow-orange in studio.
    # Cool the balance toward porcelain pink, keep warmth.
    tone = np.array([0.955, 0.995, 1.075], np.float32)
    if p["female"]:
        tone *= np.array([1.01, 0.995, 1.01], np.float32)
    a = a * (1 - skin_face[..., None]) + a * tone * skin_face[..., None]
    # porcelain glow: lift + soft highlight bloom on face
    x = a / 255.0
    lift = (np.clip(1 - x, 0, 1) ** 2) * 0.07 * skin_face[..., None]
    a = 255 * np.clip(x + lift, 0, 1)
    glow = gaussian_filter(a, (6, 6, 0))
    gm = (skin_face * 0.22)[..., None]
    a = a * (1 - gm) + np.maximum(a, glow * 1.04) * gm
    # gentle pink saturation on skin only
    grey = a.mean(2, keepdims=True)
    a = grey + (a - grey) * (1 + 0.06 * skin_face[..., None])

    # ---- doll blush, pinker and more visible ----
    blush_amt = 11 if p["female"] else 6
    for s in (-1, 1):
        bl = blob(lum.shape, CX + s * 116, 358, 88, 52) * skin
        a[..., 0] += blush_amt * bl
        a[..., 1] -= blush_amt * 0.52 * bl
        a[..., 2] -= blush_amt * 0.30 * bl
        # cheekbone + under-eye doll highlight
        a += (11 * blob(lum.shape, CX + s * 102, 328, 58, 26) * skin)[..., None]
        a += (7 * blob(lum.shape, CX + s * 70, 312, 40, 16) * skin)[..., None]
    # nose bridge/tip + forehead + chin highlight, jaw definition
    a += (9 * blob(lum.shape, CX, 320, 14, 60) * skin)[..., None]
    a += (8 * blob(lum.shape, CX, 362, 20, 14) * skin)[..., None]
    a += (7 * blob(lum.shape, CX, 202, 95, 46) * skin)[..., None]
    a += (6 * blob(lum.shape, CX, 472, 34, 18) * skin)[..., None]
    if not p["female"]:
        for s in (-1, 1):  # handsome jaw shading
            jm = blob(lum.shape, CX + s * 128, 448, 52, 58) * skin
            a *= (1 - 0.07 * jm)[..., None]

    # ---- eyes: shimmer shadow, longer lashes, defined brows ----
    for ex, ey in EYES:
        if p["female"]:
            sh = blob(lum.shape, ex, ey - 28, 60, 24) * skin
            a[..., 0] += 9 * sh      # rosy shimmer
            a[..., 1] -= 5 * sh
            a[..., 2] += 3 * sh
            # inner-corner sparkle
            ic = 1 if ex < CX else -1
            a += (14 * blob(lum.shape, ex + ic * 44, ey + 4, 14, 10)
                  * fg)[..., None]
        brow_col = np.array([46, 32, 24], np.float32) if p["female"] \
            else np.array([38, 27, 20], np.float32)
        bm = arc(lum.shape, ex, 252, 58, 15 if p["female"] else 9,
                 4.6 if p["female"] else 5.6) * fg
        a = a * (1 - bm[..., None] * 0.42) + brow_col * bm[..., None] * 0.42
        lm = arc(lum.shape, ex, ey + 2, 50, 28, 3.1,
                 wing=1.1 if p["female"] else 0.25) * fg
        lash_col = np.array([24, 15, 14], np.float32)
        a = a * (1 - lm[..., None] * 0.62) + lash_col * lm[..., None] * 0.62
        lm2 = arc(lum.shape, ex, ey - 2, 48, 31, 2.8, upper=False) * fg
        a = a * (1 - lm2[..., None] * 0.26) + lash_col * lm2[..., None] * 0.26

    # ---- glossy pinker lips ----
    lip = blob(lum.shape, CX, 415, 74, 28)
    lip_col = np.array([214, 96, 116], np.float32) if p["female"] \
        else np.array([182, 108, 100], np.float32)
    lstr = 0.5 if p["female"] else 0.3
    a = a * (1 - lip[..., None] * lstr) + lip_col * lip[..., None] * lstr
    gloss = blob(lum.shape, CX - 15, 427, 36, 9)
    a += (34 * gloss)[..., None] * (1.0 if p["female"] else 0.55)
    a += (16 * blob(lum.shape, CX + 22, 406, 26, 7))[..., None] \
        * (0.8 if p["female"] else 0.4)
    for s in (-1, 1):
        cm = blob(lum.shape, CX + s * 60, 409, 16, 8)
        a *= (1 - 0.12 * cm)[..., None]

    # ---- hair: gradient colour, strong shine, strand detail ----
    hair_zone = np.zeros_like(lum)
    hair_zone[:470, :] = 1
    hair_zone[620:, 470:] = 1
    hair = np.clip((110 - lum) / 40, 0, 1) * np.clip((lum - 6) / 14, 0, 1) \
        * hair_zone
    hair *= 1 - blob(lum.shape, CX, 330, 188, 168)
    hair = gaussian_filter(hair, 2.5)
    grey = a.mean(2, keepdims=True)
    a = grey + (a - grey) * (1 + 0.30 * hair[..., None])
    yy, xx = np.mgrid[0:lum.shape[0], 0:lum.shape[1]]
    for cy, amp in ((120, 26), (215, 15)):
        shine = np.exp(-(((yy - cy) / 46.0) ** 2)) * hair
        a += (amp * shine)[..., None] * np.array([1.0, 0.93, 0.84],
                                                 np.float32)
    # strand streaks: fine vertical detail in hair
    detail = a - gaussian_filter(a, (1.2, 6, 0))
    a += detail * (0.55 * hair)[..., None]
    a *= (1 + 0.05 * hair)[..., None]
    # Kosal: bolder cyan streak (boost existing cyan pixels)
    if name == "Kosal":
        cyan = np.clip((a[..., 2] - a[..., 0] - 25) / 60, 0, 1) \
            * np.clip((a[..., 1] - a[..., 0] - 15) / 60, 0, 1)
        cyan = gaussian_filter(cyan, 2)
        a[..., 1] += 42 * cyan
        a[..., 2] += 55 * cyan
        a[..., 0] -= 18 * cyan

    # ---- eyeball island: bigger sparkling iris ----
    region = a[840:1024, 140:420]
    dark = (region.mean(2) < 50)
    ys, xs = np.nonzero(dark)
    if len(xs) > 200:
        pcx, pcy = 140 + xs.mean(), 840 + ys.mean()
        d = np.sqrt((xx - pcx) ** 2 + (yy - pcy) ** 2)
        iris_r = 76
        iris_col = np.array(p["iris"], np.float32)
        t = np.clip(d / iris_r, 0, 1)
        # radial fibres + bright inner ring
        ang = np.arctan2(yy - pcy, xx - pcx)
        fibres = 1 + 0.16 * np.sin(ang * 36) * (1 - t)
        grad = ((1.45 - 0.85 * t ** 2) * fibres)[..., None]
        painted = iris_col * grad
        im = np.clip((iris_r - d) / 6, 0, 1) * fg
        eye_zone = np.clip((lum - 30) / 60, 0, 1) \
            + np.clip((65 - lum) / 40, 0, 1)
        im *= np.clip(eye_zone, 0, 1)
        a = a * (1 - im[..., None]) + painted * im[..., None]
        pm = np.clip((29 - d) / 5, 0, 1)
        a = a * (1 - pm[..., None]) + np.array([10, 8, 7],
                                               np.float32) * pm[..., None]
        for ox, oy, r, strength in ((-22, -24, 15, 245),
                                    (18, 20, 8, 175),
                                    (24, -14, 5, 150)):
            dd = np.sqrt((xx - (pcx + ox)) ** 2 + (yy - (pcy + oy)) ** 2)
            cm = np.clip((r - dd) / 4, 0, 1)
            a = a * (1 - cm[..., None] * 0.96) \
                + strength * cm[..., None] * 0.96
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


def freshen_outfit(name, kind):
    """Body/gear atlas: fresher colour, fabric detail, neon pop."""
    path = f"{SRC}/{name}_{kind}.png"
    a = np.asarray(Image.open(path).convert("RGB")).astype(np.float32)
    lum = a.mean(2)
    fg = np.clip((lum - 6) / 18, 0, 1)
    grey = a.mean(2, keepdims=True)
    a = grey + (a - grey) * (1 + 0.20 * fg[..., None])   # saturation
    x = a / 255.0                                        # mild S-curve
    a = 255 * np.clip(x + 0.10 * np.sin((x - 0.5) * np.pi) * fg[..., None],
                      0, 1)
    a *= (1 + 0.045 * fg)[..., None]                     # brightness
    detail = a - gaussian_filter(a, (2.2, 2.2, 0))       # fabric detail
    a += detail * (0.5 * fg)[..., None]
    if name == "Kosal":                                  # neon stronger
        cyan = np.clip((a[..., 2] - a[..., 0] - 20) / 55, 0, 1) \
            * np.clip((a[..., 1] - a[..., 0] - 10) / 55, 0, 1)
        cyan = gaussian_filter(cyan, 1.6)
        a[..., 1] += 48 * cyan
        a[..., 2] += 62 * cyan
        a[..., 0] -= 20 * cyan
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


def main():
    preview = "--preview" in sys.argv
    if not preview and os.path.exists(MARKER):
        print("Already applied (marker exists); refusing to compound.")
        return
    out = "/tmp/beauty2-preview" if preview else SRC
    os.makedirs(out, exist_ok=True)
    if not preview:
        os.makedirs(BACKUP, exist_ok=True)
        for f in os.listdir(SRC):
            if f.endswith(".png"):
                shutil.copy2(os.path.join(SRC, f),
                             os.path.join(BACKUP, f))
    for name, p in HEROES.items():
        beautify_head(name, p).save(
            os.path.join(out, f"{name}_head.png"), optimize=True)
        for kind in ("body", "gear"):
            freshen_outfit(name, kind).save(
                os.path.join(out, f"{name}_{kind}.png"), optimize=True)
        print(name, "done")
    if not preview:
        with open(MARKER, "w") as f:
            f.write("people beauty round 2 applied once 2026-12-14.\n")
    print("DONE", "preview" if preview else "applied")


if __name__ == "__main__":
    main()
