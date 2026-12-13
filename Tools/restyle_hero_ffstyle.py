#!/usr/bin/env python3
# APPLIED 2026-12-13 to Sokha/Vannak/Dara/Rith atlases. Do not re-run on already-restyled atlases; restore originals first.
"""
N Zone PEOPLE round 2 - Free Fire STYLE texture restyle (original designs only).
Reads project atlases read-only, writes candidates to /tmp/ffstyle-textures/candidates/.
UV-safe: every paint op is clipped to the original non-black island mask;
segmentation is colour-based, seams/detail preserved via luminance ratio.
"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

SRC = os.path.expanduser("~/workspace/n-zone-unity/Assets/Resources/Heroes/Textures")
OUT = "/tmp/ffstyle-textures/candidates"
os.makedirs(OUT, exist_ok=True)

# primary, accent, hair_dark, hair_streak, iris, lip
PAL = {
    "Sokha":  dict(female=True,  primary=(20, 80, 224),  accent=(255, 122, 26),
                   hair=(24, 38, 110),    streak=(0, 200, 240),  secondary=(0, 190, 240), iris=(90, 50, 25),  lip=(214, 92, 102)),
    "Vannak": dict(female=False, primary=(0, 166, 81),   accent=(232, 38, 45),
                   hair=(14, 66, 38),    streak=(143, 224, 0),  secondary=(150, 225, 20), iris=(70, 45, 22),  lip=(176, 96, 84)),
    "Dara":   dict(female=True,  primary=(216, 17, 58),  accent=(255, 184, 26),
                   hair=(84, 14, 42),     streak=(232, 62, 158), secondary=(232, 62, 158), iris=(80, 42, 20),  lip=(206, 64, 84)),
    "Rith":   dict(female=False, primary=(245, 154, 0),  accent=(20, 100, 255),
                   hair=(74, 40, 14),    streak=(255, 140, 20), secondary=(20, 100, 255), iris=(96, 58, 26),  lip=(172, 92, 76)),
    "Maly":   dict(female=True,  primary=(123, 47, 224), accent=(0, 194, 184),
                   hair=(56, 22, 104),    streak=(0, 210, 200),  iris=(84, 48, 28),  lip=(198, 88, 120)),
    "Piseth": dict(female=False, primary=(36, 84, 200),  accent=(232, 38, 45),
                   hair=(20, 30, 76),    streak=(220, 40, 50),  iris=(66, 44, 24),  lip=(168, 92, 82)),
}
HEROES = ["Sokha", "Vannak", "Dara", "Rith"]  # scope: 4 selectable heroes

EYE_L, EYE_R, EYE_Y = 445, 579, 288      # socket centres (shared Rocketbox UV)
MOUTH = (512, 416)


def arr(im): return np.asarray(im).astype(np.float32)
def img(a): return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))
def lum(a): return a @ np.array([0.299, 0.587, 0.114], np.float32)
def blur(a, r): return arr(img(a).filter(ImageFilter.GaussianBlur(r)))
def mask_blur(m, r):
    return np.asarray(Image.fromarray((m * 255).astype(np.uint8))
                      .filter(ImageFilter.GaussianBlur(r))).astype(np.float32) / 255.0

def hsv(a):
    h = np.asarray(img(a).convert("HSV")).astype(np.float32)
    return h[..., 0] * 360 / 255, h[..., 1] / 255, h[..., 2] / 255

def skin_mask(a):
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    return ((r > 80) & (r > g + 12) & (g > b + 4) & (r - b > 35) & (r - b < 150)).astype(np.float32)

def island_mask(a):
    return (lum(a) > 9).astype(np.float32)

def blend(a, colour, m):
    c = np.array(colour, np.float32)
    return a * (1 - m[..., None]) + c * m[..., None]

def tint_keep_detail(a, colour, m, lo=0.30, hi=1.25):
    """Recolour to `colour`, preserving luminance detail/seams of original."""
    L = lum(a)
    scale = np.clip(lo + (L / 255.0) * (hi - lo), 0, 1.6)
    target = np.array(colour, np.float32) * scale[..., None]
    return a * (1 - m[..., None]) + np.clip(target, 0, 255) * m[..., None]

def ellipse_mask(shape, cx, cy, rx, ry, feather=10):
    m = Image.new("L", (shape[1], shape[0]), 0)
    ImageDraw.Draw(m).ellipse([cx - rx, cy - ry, cx + rx, cy + ry], fill=255)
    return np.asarray(m.filter(ImageFilter.GaussianBlur(feather))).astype(np.float32) / 255.0


# ---------------------------------------------------------------- head
def restyle_head(hero, a):
    p = PAL[hero]; H, W = a.shape[:2]
    isl = island_mask(a)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    L = lum(a); hue, sat, val = hsv(a)
    skin = mask_blur(skin_mask(a), 3) * isl

    # 1) clean smooth skin: blend toward blurred self, lift + warm slightly
    sm = blur(a, 4)
    a = a * (1 - 0.55 * skin[..., None]) + sm * (0.55 * skin[..., None])
    lift = np.array([1.06, 1.03, 0.99], np.float32)
    a = a * (1 - skin[..., None]) + np.clip(a * lift + 7, 0, 255) * skin[..., None]

    # 2) soften stubble / photo speckle on lower face: dark specks -> local average
    lower = ((yy > 350) & (yy < 540) & (xx > 330) & (xx < 695)).astype(np.float32)
    local = blur(a, 7); speck = np.clip((lum(local) - lum(a) - 14) / 45, 0, 1) * lower * isl
    a = a * (1 - 0.8 * speck[..., None]) + local * (0.8 * speck[..., None])

    # 3) hair: dark low-sat areas up top + ponytail island; exclude brows/sockets
    brow_band = ((yy > 228) & (yy < 278) & (xx > 370) & (xx < 655)).astype(np.float32)
    sockets = np.maximum(ellipse_mask(a.shape, EYE_L, EYE_Y, 58, 34, 6),
                         ellipse_mask(a.shape, EYE_R, EYE_Y, 58, 34, 6))
    hair_zone = (((yy < 440) | ((yy > 600) & (xx > 420))) & isl.astype(bool)).astype(np.float32)
    hair = np.clip((138 - L) / 85, 0, 1) * np.clip(1 - sat * 1.6, 0, 1) * hair_zone
    hair *= (1 - brow_band) * (1 - sockets)
    hair = mask_blur(hair, 2)
    # base tint, then streaks follow strand highlights (brighter hair -> streak colour)
    a = tint_keep_detail(a, p["hair"], hair * 0.92, lo=0.85, hi=2.6)
    streak = hair * np.clip((L - 26) / 48, 0, 1) ** 1.2
    # add diagonal graphic streak bands on the crown / ponytail
    band = (np.sin((xx * 0.55 + yy * 1.35) / 26.0) > 0.72).astype(np.float32)
    streak = np.maximum(streak, hair * mask_blur(band, 5) * 0.8)
    a = tint_keep_detail(a, p["streak"], np.clip(streak, 0, 1) * 0.88, lo=0.45, hi=1.25)

    # 4) painted face detail on an overlay, composited soft
    ov = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
    soft = Image.new("RGBA", (W, H), (0, 0, 0, 0)); sd = ImageDraw.Draw(soft)
    dark = (44, 28, 22, 178)
    for cx, sgn in [(EYE_L, -1), (EYE_R, 1)]:
        # bold stylised brow: thick arched stroke
        pts = [(cx + sgn * t, EYE_Y - 37 - 8 * np.sin(np.pi * (t + 54) / 108))
               for t in range(-54, 55, 6)]
        d.line(pts, fill=dark, width=6 if p["female"] else 8, joint="curve")
        # eye rim / lash line around socket, heavier on top, outer wing for females
        d.arc([cx - 42, EYE_Y - 24, cx + 42, EYE_Y + 24], 180, 360,
              fill=dark, width=7 if p["female"] else 6)
        d.arc([cx - 42, EYE_Y - 22, cx + 42, EYE_Y + 24], 15, 165,
              fill=(42, 26, 20, 110), width=4)
        if p["female"]:
            d.line([(cx + sgn * 40, EYE_Y - 8), (cx + sgn * 52, EYE_Y - 17)],
                   fill=dark, width=6)
            # soft accent eyeshadow (on soft layer)
            sd.ellipse([cx - 38, EYE_Y - 38, cx + 38, EYE_Y - 12],
                       fill=p["primary"] + (46,))
    # lips: fuller colour + centre line + highlight
    mx, my = MOUTH
    d.ellipse([mx - 50, my - 14, mx + 50, my + 16], fill=p["lip"] + (105 if p["female"] else 70,))
    d.line([(mx - 48, my), (mx + 48, my)], fill=(120, 52, 54, 170), width=5)
    d.ellipse([mx - 26, my + 4, mx + 26, my + 15], fill=(255, 210, 205, 70))
    # blush
    ba = 52 if p["female"] else 24
    for cx in (398, 626):
        sd.ellipse([cx - 46, 326, cx + 46, 378], fill=(244, 120, 110, ba))
    ov = Image.alpha_composite(soft.filter(ImageFilter.GaussianBlur(16)), ov)
    ov = ov.filter(ImageFilter.GaussianBlur(2.4))
    ova = np.asarray(ov).astype(np.float32)
    alpha = (ova[..., 3] / 255.0) * isl
    a = a * (1 - alpha[..., None]) + ova[..., :3] * alpha[..., None]

    # 5) eyeball island (bottom-left): bigger iris, clean sclera, catchlight
    region = ellipse_mask(a.shape, 272, 942, 80, 94, 5) * isl
    cx, cy = 262.0, 940.0
    dist = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
    sclera = np.clip(246 - dist * 0.55, 196, 246)
    eye = np.stack([sclera, sclera * 0.93, sclera * 0.90], -1)
    iris_m = np.clip((46 - dist) / 7, 0, 1)
    ring = np.clip(1 - np.abs(dist - 41) / 5, 0, 1)
    iris_col = np.array(p["iris"], np.float32) * (0.75 + 0.55 * np.clip(1 - dist / 46, 0, 1))[..., None]
    eye = eye * (1 - iris_m[..., None]) + iris_col * iris_m[..., None]
    eye = blend(eye, p["accent"], ring * 0.28)
    eye = blend(eye, (8, 6, 6), np.clip((20 - dist) / 6, 0, 1))
    for hx, hy, hr in [(cx - 15, cy - 17, 9), (cx + 13, cy + 12, 5)]:
        hd = np.sqrt((xx - hx) ** 2 + (yy - hy) ** 2)
        eye = blend(eye, (255, 255, 255), np.clip((hr - hd) / 4, 0, 1))
    a = a * (1 - region[..., None]) + eye * region[..., None]
    # scarf island in head atlas: busy desaturated pattern -> hero colour (eye/mouth excluded)
    scarf_zone = ((yy > 610) & (yy < 870) & (xx > 185) & (xx < 540)).astype(np.float32) * isl
    var = np.abs(lum(a) - lum(blur(a, 5)))
    scarf_m = scarf_zone * np.clip((var - 6) / 20, 0, 1) * np.clip((0.55 - sat) / 0.4, 0, 1)
    a = tint_keep_detail(a, p["primary"], mask_blur(scarf_m, 3) * 0.85, lo=0.5, hi=1.1)
    return np.clip(a, 0, 255)



# ---------------------------------------------------------------- body / gear
def restyle_cloth(hero, a, gear=False):
    p = PAL[hero]
    isl = island_mask(a)
    L = lum(a); hue, sat, val = hsv(a)
    skin = mask_blur(skin_mask(a), 3) * isl
    cloth = isl * (1 - skin)

    # clean skin (hands/neck) like face
    sm = blur(a, 3)
    a = a * (1 - 0.45 * skin[..., None]) + sm * (0.45 * skin[..., None])
    a = a * (1 - skin[..., None]) + np.clip(a * 1.05 + 6, 0, 255) * skin[..., None]

    muddy = cloth * np.clip((0.55 - sat) / 0.40, 0, 1)
    bright = np.clip((L - 142) / 55, 0, 1)                  # -> clean white panels
    dark = np.clip((78 - L) / 60, 0, 1)                     # -> deep hero colour, not black mud
    warm = ((hue > 12) & (hue < 62)).astype(np.float32)     # brown/olive/tan -> accent story
    greenish = ((hue >= 62) & (hue < 175)).astype(np.float32)

    # camo / muddy mid-tones: two-tone graphic split by luminance band
    band = ((L // 34) % 2).astype(np.float32)
    camo = muddy * np.clip(1 - bright - dark, 0, 1)
    a = tint_keep_detail(a, p["primary"], camo * (1 - band) * 0.88, lo=0.42, hi=1.05)
    a = tint_keep_detail(a, p["accent"], camo * band * warm * 0.80, lo=0.40, hi=0.95)
    a = tint_keep_detail(a, p["primary"], camo * band * (1 - warm) * 0.55, lo=0.75, hi=1.30)
    # dark tactical panels -> deep saturated primary (gear: primary; body same)
    a = tint_keep_detail(a, p["primary"], muddy * dark * 0.92, lo=0.58 if gear else 0.88, hi=1.5)
    # bright desaturated -> graphic white with detail
    a = tint_keep_detail(a, (246, 248, 252), muddy * bright * 0.92, lo=0.72, hi=1.02)



    # flat brown/tan cloth panels -> accent colour-blocking (skin excluded)
    warm_panel = cloth * ((hue > 10) & (hue < 48) & (sat > 0.22) & (sat < 0.68) & (L < 138)).astype(np.float32)
    a = tint_keep_detail(a, p["accent"], mask_blur(warm_panel, 2) * 0.78, lo=0.5, hi=1.05)
    # camo flatten: busy green/brown/olive pattern -> clean graphic two-tone
    Lb = lum(blur(a, 14)); var = np.abs(L - lum(blur(a, 5)))
    camo_hue = ((hue > 18) & (hue < 175) & (sat > 0.12) & (sat < 0.72)).astype(np.float32)
    # exclude krama-like saturated checks in gear (very high sat / primary-colour grid)
    camo_m = cloth * camo_hue * np.clip((var - 4) / 16, 0, 1) * (0.55 if gear else 0.9)
    camo_m = mask_blur(camo_m, 6)
    band2 = np.clip((Lb - 88) / 46, 0, 1)
    flat_p = np.array(p["primary"], np.float32) * (0.60 + Lb[..., None] / 255 * 0.46)
    flat_a = np.array(p.get("secondary", p["accent"]), np.float32) * (0.56 + Lb[..., None] / 255 * 0.42)
    flat = flat_p * (1 - band2[..., None] * 0.62) + flat_a * (band2[..., None] * 0.62)
    # keep a whisper of original detail so it is not dead flat
    flat = np.clip(flat * (0.88 + 0.24 * L[..., None] / np.maximum(Lb[..., None], 1)), 0, 255)
    a = a * (1 - camo_m[..., None]) + flat * camo_m[..., None]

    # already-saturated cloth (incl. krama checks): keep hue, push saturation/brightness
    sat_m = cloth * np.clip((sat - 0.30) / 0.35, 0, 1)
    grey = lum(a)[..., None]
    boosted = np.clip(grey + (a - grey) * 1.45, 0, 255) * 1.07 + 4
    a = a * (1 - sat_m[..., None] * 0.85) + np.clip(boosted, 0, 255) * (sat_m[..., None] * 0.85)

    # accent piping on strong cloth seams/edges (graphic outline, FF-like)
    gx = np.abs(np.gradient(lum(a), axis=1)); gy = np.abs(np.gradient(lum(a), axis=0))
    edge = np.clip((np.maximum(gx, gy) - 26) / 60, 0, 1) * cloth
    edge = mask_blur(edge, 1)
    a = blend(a, p["accent"], edge * (0.34 if gear else 0.26))
    return np.clip(a, 0, 255)


def main():
    stats = {}
    for hero in HEROES:
        for kind in ("head", "body", "gear"):
            src = Image.open(f"{SRC}/{hero}_{kind}.png").convert("RGB")
            a = arr(src)
            out = restyle_head(hero, a.copy()) if kind == "head" \
                else restyle_cloth(hero, a.copy(), gear=(kind == "gear"))
            pad = (a.max(2) < 10)[..., None]  # restore original black padding exactly
            out = np.where(pad, a, out)
            img(out).save(f"{OUT}/{hero}_{kind}.png")
            d = np.abs(out - a)
            stats[f"{hero}_{kind}"] = dict(
                mean_abs_change=round(float(d.mean()), 2),
                pct_pixels_changed=round(float((d.max(2) > 18).mean() * 100), 1),
                sat_before=round(float(hsv(a)[1].mean()), 3),
                sat_after=round(float(hsv(out)[1].mean()), 3))
            print(hero, kind, stats[f"{hero}_{kind}"])
    import json
    json.dump(stats, open("/tmp/ffstyle-textures/stats.json", "w"), indent=1)


if __name__ == "__main__":
    main()
