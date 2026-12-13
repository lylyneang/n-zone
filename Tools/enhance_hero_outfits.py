#!/usr/bin/env python3
# APPLIED 2026-12-13: candidate blended 86% over original body/gear atlases. Do not re-run on already-enhanced atlases.
"""
N Zone outfit+gear candidate enhancement (people team, /tmp only).
Reads body/gear atlases from the Unity project READ-ONLY, writes enhanced
candidates + contact sheets to /tmp/people-team-outfit/enhanced/.
No project files are modified.

Method (UV-safe: no shape is repainted across islands; every operation is
per-pixel or local-neighbourhood, so island layout/seams are respected):
 1. Skin protection mask (hands on body atlas) -> only a whisper of grade.
 2. Shadow lift for dark cloth so navy/black outfits read at phone distance
    (Sokha/Piseth/Dara pants+vests were near-black in v1.4.0 screenshots).
 3. Vibrance (boosts muted colours most, caps already-saturated ones)
    instead of blanket saturation.
 4. Per-hero hue story: primary jacket hue nudged/boosted, accent/krama hue
    boosted, cool shadows / warm highlights split-tone.
 5. Local contrast (large-radius unsharp = fold AO/highlight) + fine
    unsharp (pockets, zips, MOLLE rows, krama check survive mips/ASTC).
 6. Edge AO: strong existing edges (seams/pocket flaps/straps) darkened on
    the crease side -> stitching/seam read without drawing new seams.
 7. Micro fabric weave (4px period, luminance-modulated, cloth only,
    never on skin or black UV padding).
Gear atlases get a stronger dose (flat procedural MOLLE/krama tiles).
Deterministic: no randomness.
"""
import colorsys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

SRC = Path.home() / "workspace/n-zone-unity/Assets/Resources/Heroes/Textures"
OUT = Path("/tmp/people-team-outfit/enhanced")
OUT.mkdir(parents=True, exist_ok=True)

# hue in degrees. primary=jacket story, accent=krama/accent story.
HEROES = {
    #          primary  accent  lift  vibr  hue_nudge(deg toward primary)
    "Sokha":  dict(primary=212, accent=28,  lift=0.20, vibr=0.55, nudge=6),   # cobalt + amber krama
    "Vannak": dict(primary=105, accent=8,   lift=0.13, vibr=0.48, nudge=4),   # jungle green + red krama/khaki
    "Dara":   dict(primary=352, accent=42,  lift=0.16, vibr=0.43, nudge=4),   # crimson + gold krama
    "Rith":   dict(primary=32,  accent=212, lift=0.11, vibr=0.44, nudge=3),   # burnt orange + slate-blue krama
    "Maly":   dict(primary=272, accent=172, lift=0.15, vibr=0.41, nudge=5),   # violet + teal krama
    "Piseth": dict(primary=218, accent=4,   lift=0.18, vibr=0.50, nudge=5),   # steel navy + crimson krama
}


def rgb_to_hsv(a):
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    mx, mn = a.max(-1), a.min(-1)
    d = mx - mn
    h = np.zeros_like(mx)
    m = d > 1e-6
    idx = (mx == r) & m; h[idx] = ((g - b)[idx] / d[idx]) % 6
    idx = (mx == g) & m; h[idx] = (b - r)[idx] / d[idx] + 2
    idx = (mx == b) & m; h[idx] = (r - g)[idx] / d[idx] + 4
    h /= 6.0
    s = np.where(mx > 1e-6, d / np.maximum(mx, 1e-6), 0)
    return h, s, mx


def hsv_to_rgb(h, s, v):
    h6 = (h % 1.0) * 6
    i = np.floor(h6).astype(int) % 6
    f = h6 - np.floor(h6)
    p, q, t = v * (1 - s), v * (1 - s * f), v * (1 - s * (1 - f))
    out = np.empty(h.shape + (3,))
    conds = [i == k for k in range(6)]
    vals = [(v, t, p), (q, v, p), (p, v, t), (p, q, v), (t, p, v), (v, p, q)]
    for c, val in zip(conds, vals):
        for ch in range(3):
            out[..., ch] = np.where(c, val[ch], out[..., ch])
    return out


def hue_dist_deg(h, target_deg):
    d = np.abs(h * 360.0 - target_deg) % 360.0
    return np.minimum(d, 360.0 - d)


def blur(a, radius):
    single = a.ndim == 3 and a.shape[-1] == 1
    arr = a[..., 0] if single else a
    im = Image.fromarray((np.clip(arr, 0, 1) * 255).astype(np.uint8))
    out = np.asarray(im.filter(ImageFilter.GaussianBlur(radius))).astype(np.float32) / 255.0
    return out[..., None] if single else out


def enhance(path: Path, hero: str, kind: str) -> tuple[np.ndarray, np.ndarray]:
    cfg = HEROES[hero]
    orig = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255.0
    a = orig.copy()
    gear = kind == "gear"
    lum = a @ np.array([0.2126, 0.7152, 0.0722], np.float32)

    # --- masks -----------------------------------------------------------
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    skin = ((r > 0.35) & (r > g * 1.12) & (g > b * 1.05) & (r - b > 0.12)).astype(np.float32)
    skin = blur(skin[..., None], 3)[..., 0]
    padding = (lum < 0.02).astype(np.float32)          # black UV padding
    cloth = np.clip(1.0 - skin, 0, 1) * (1.0 - padding)

    # --- 1. shadow lift (dark cloth only, fades out by midtone) ----------
    lift_amt = cfg["lift"] * (1.25 if gear else 1.0)
    lift = lift_amt * np.exp(-lum / 0.22) * cloth
    a = a + lift[..., None] * (1.0 - a) * 0.85

    # --- 2. gentle S-curve for fold depth --------------------------------
    a = np.clip(a + 0.10 * a * (1 - a) * (a - 0.5) * 2 * cloth[..., None], 0, 1)

    # small exposure lift so S-curve/edge-AO do not darken midtones
    a = np.clip(a * (1.0 + 0.05 * cloth[..., None]), 0, 1)

    # --- 3. vibrance + hue story -----------------------------------------
    h, s, v = rgb_to_hsv(a)
    vibr = cfg["vibr"] * (1.15 if gear else 1.0)
    s = np.clip(s * (1.0 + vibr * (1.0 - s) * cloth), 0, 1)
    for target, gain in ((cfg["primary"], 0.30), (cfg["accent"], 0.38)):
        band = np.exp(-(hue_dist_deg(h, target) / 38.0) ** 2) * cloth
        s = np.clip(s * (1.0 + gain * band * (1.0 - s)), 0, 1)
        v = np.clip(v * (1.0 + 0.06 * band), 0, 1)
    # nudge primary-band hues a few degrees toward the story hue
    band = np.exp(-(hue_dist_deg(h, cfg["primary"]) / 45.0) ** 2) * cloth
    diff = ((cfg["primary"] / 360.0 - h + 0.5) % 1.0) - 0.5
    h = (h + diff * np.clip(cfg["nudge"] / 45.0, 0, 1) * band) % 1.0
    a = hsv_to_rgb(h, s, v)

    # --- 4. split tone: cool shadows, warm highlights (cloth only) -------
    lum = a @ np.array([0.2126, 0.7152, 0.0722], np.float32)
    shadow_w = np.clip(1 - lum * 2.2, 0, 1) * cloth
    high_w = np.clip((lum - 0.55) * 2.0, 0, 1) * cloth
    a[..., 0] += (-0.012 * shadow_w + 0.020 * high_w)
    a[..., 2] += (0.022 * shadow_w - 0.016 * high_w)
    a = np.clip(a, 0, 1)

    # --- 5. local contrast / fold AO + fine detail -----------------------
    big = blur(a, 9)
    a = np.clip(a + (a - big) * (0.42 if gear else 0.36) * cloth[..., None], 0, 1)
    small = blur(a, 1.4)
    a = np.clip(a + (a - small) * 0.55 * cloth[..., None], 0, 1)

    # --- 6. edge AO (seams / pocket flaps / MOLLE / straps) --------------
    lum = a @ np.array([0.2126, 0.7152, 0.0722], np.float32)
    gx = np.zeros_like(lum); gy = np.zeros_like(lum)
    gx[:, 1:-1] = lum[:, 2:] - lum[:, :-2]
    gy[1:-1, :] = lum[2:, :] - lum[:-2, :]
    edge = np.clip(np.hypot(gx, gy) * 3.2, 0, 1)
    edge = blur(edge[..., None], 1.2)[..., 0] * cloth
    a = np.clip(a * (1.0 - 0.16 * edge[..., None]), 0, 1)

    # --- 7. micro fabric weave (4px, cloth only) --------------------------
    yy, xx = np.mgrid[0:a.shape[0], 0:a.shape[1]]
    weave = ((np.sin(xx * np.pi / 2.0) + np.sin(yy * np.pi / 2.0)) / 2.0)
    lum = a @ np.array([0.2126, 0.7152, 0.0722], np.float32)
    weave_w = cloth * np.clip(1.0 - np.abs(lum - 0.38) * 1.6, 0.25, 1.0)
    a = np.clip(a + (weave * 0.016 * weave_w)[..., None], 0, 1)

    # --- skin: blend back to near-original (tiny warm/contrast only) -----
    skin_grade = np.clip(orig * np.array([1.03, 1.01, 0.99], np.float32), 0, 1)
    a = a * (1 - skin[..., None]) + skin_grade * skin[..., None]
    # padding stays exactly as authored (no bleed/noise in UV gaps)
    a = a * (1 - padding[..., None]) + orig * padding[..., None]
    return orig, np.clip(a, 0, 1)


def stats(a):
    lum = a @ np.array([0.2126, 0.7152, 0.0722], np.float32)
    sat = a.max(-1) - a.min(-1)
    return lum.mean(), sat.mean(), float((a > 0.985).mean()), float((a < 0.015).mean())


def main():
    rows = []
    for hero in HEROES:
        for kind in ("body", "gear"):
            src = SRC / f"{hero}_{kind}.png"
            orig, enh = enhance(src, hero, kind)
            Image.fromarray((enh * 255).round().astype(np.uint8)).save(
                OUT / f"{hero}_{kind}.png", optimize=True)
            o, e = stats(orig), stats(enh)
            rows.append((hero, kind, o, e))
            print(f"{hero:7s} {kind:4s} lum {o[0]:.3f}->{e[0]:.3f}  "
                  f"sat {o[1]:.3f}->{e[1]:.3f}  clipHi {e[2]*100:.2f}%  black {o[3]*100:.1f}->{e[3]*100:.1f}%")

    # contact sheet: per hero, body before|after, gear before|after (256px)
    T = 256
    sheet = Image.new("RGB", (T * 4, T * 6 + 30), (24, 24, 28))
    d = ImageDraw.Draw(sheet)
    d.text((8, 8), "OUTFIT+GEAR candidate: body BEFORE | AFTER | gear BEFORE | AFTER", fill=(255, 255, 255))
    for i, hero in enumerate(HEROES):
        for j, (kind, which) in enumerate([("body", "orig"), ("body", "enh"),
                                           ("gear", "orig"), ("gear", "enh")]):
            p = (SRC if which == "orig" else OUT) / f"{hero}_{kind}.png"
            sheet.paste(Image.open(p).resize((T, T)), (j * T, 30 + i * T))
        d.text((8, 34 + i * T), hero, fill=(255, 230, 120))
    sheet.save("/tmp/people-team-outfit/contact_before_after.png")
    print("contact sheet + enhanced/ written to /tmp/people-team-outfit/")


if __name__ == "__main__":
    main()
