#!/usr/bin/env python3
# CANDIDATES ONLY (2026-12-13, PEOPLE round 3). Reads project atlases read-only,
# writes candidates to /tmp/street-textures/candidates/ for parent review.
# DO NOT RE-RUN on already-restyled atlases; restore the saturated round-2
# atlases first. Parent copies candidates into the project after review.
"""
N Zone PEOPLE round 3 - realistic streetwear texture restyle (original outfits).
Style language only from Lyly's reference: muted-realistic palette with one
accent, natural hair/skin, detailed fabric (denim rips, hoodie cotton, jacket).
Never copies the reference character/outfit/assets.

UV conventions (Rocketbox, verified visually against round-2 atlases+renders):
  head: face centre ~(512,350), eyes (445,288)/(579,288), mouth (512,416),
        eyeball island ~(272,942), ponytail bottom-right (females),
        collar/scarf island bottom centre/right (males), teeth bottom-left.
  body: pants = top side panels, sleeves = lower side panels, torso = centre,
        shoes = bottom-centre islands, hands = bottom corners.
  gear: krama check rectangle x512-768/y512-1024, rest = cap/vest/backpack.
UV-safe: every paint op clipped to original island mask (luminance>9);
black padding restored exactly. Segmentation is spatial + colour; seams and
fabric detail preserved via luminance-ratio tinting (median-referenced).
"""
import json
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

SRC = os.path.expanduser("~/workspace/n-zone-unity/Assets/Resources/Heroes/Textures")
OUT = "/tmp/street-textures/candidates"
os.makedirs(OUT, exist_ok=True)

# Muted-realistic streetwear palettes: one accent per hero, original outfits.
PAL = {
    # grey-blue denim jacket, off-white tee, dark indigo jeans, orange krama
    "Sokha": dict(female=True, hoodie=False,
                  jacket=(112, 124, 138), inner=(230, 226, 216),
                  jeans=(38, 50, 72), krama=(188, 104, 52), accent=(188, 104, 52),
                  hair=(52, 40, 32), skin=(198, 146, 108),
                  iris=(74, 48, 30), lip=(178, 110, 102)),
    # charcoal jacket, muted red hoodie, tan ripped jeans, rust krama
    "Vannak": dict(female=False, hoodie=True,
                   jacket=(82, 84, 88), inner=(164, 52, 48),
                   jeans=(148, 118, 88), krama=(170, 84, 58), accent=(176, 62, 54),
                   hair=(40, 34, 30), skin=(186, 134, 98),
                   iris=(66, 44, 28), lip=(164, 104, 92)),
    # cream-olive jacket, crimson hoodie, mid-blue jeans, mustard krama
    "Dara": dict(female=True, hoodie=True,
                 jacket=(160, 154, 130), inner=(150, 48, 58),
                 jeans=(72, 94, 128), krama=(186, 142, 72), accent=(162, 58, 66),
                 hair=(46, 36, 30), skin=(194, 142, 106),
                 iris=(70, 46, 28), lip=(182, 104, 100)),
    # navy jacket, amber hoodie, grey jeans, steel-blue krama
    "Rith": dict(female=False, hoodie=True,
                 jacket=(54, 68, 96), inner=(186, 126, 58),
                 jeans=(104, 108, 112), krama=(84, 112, 150), accent=(200, 142, 68),
                 hair=(38, 30, 24), skin=(182, 130, 96),
                 iris=(72, 48, 30), lip=(160, 100, 88)),
}
HEROES = ["Sokha", "Vannak", "Dara", "Rith"]  # 4 selectable; bots untouched
EYE_L, EYE_R, EYE_Y = 445, 579, 288
MOUTH = (512, 416)


def arr(im): return np.asarray(im).astype(np.float32)
def img(a): return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))
def lum(a): return a @ np.array([0.299, 0.587, 0.114], np.float32)
def blur(a, r): return arr(img(a).filter(ImageFilter.GaussianBlur(r)))

def mask_blur(m, r):
    return np.asarray(Image.fromarray((np.clip(m, 0, 1) * 255).astype(np.uint8))
                      .filter(ImageFilter.GaussianBlur(r))).astype(np.float32) / 255.0

def hsv(a):
    h = np.asarray(img(a).convert("HSV")).astype(np.float32)
    return h[..., 0] * 360 / 255, h[..., 1] / 255, h[..., 2] / 255

def skin_mask(a):
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    return ((r > 70) & (r > g + 12) & (g > b + 4) &
            (r - b > 35) & (r - b < 190)).astype(np.float32)

def island_mask(a):
    return (lum(a) > 9).astype(np.float32)

def ellipse_mask(shape, cx, cy, rx, ry, feather=8):
    m = Image.new("L", (shape[1], shape[0]), 0)
    ImageDraw.Draw(m).ellipse([cx - rx, cy - ry, cx + rx, cy + ry], fill=255)
    return np.asarray(m.filter(ImageFilter.GaussianBlur(feather))).astype(np.float32) / 255.0

def blend(a, colour, m):
    c = np.array(colour, np.float32)
    return a * (1 - m[..., None]) + c * m[..., None]

def tint_ratio(a, a0, colour, m, strength=0.94, detail_pow=0.7, lo=0.38, hi=1.55):
    """Recolour to `colour`; median-luminance pixel of the mask maps to the
    colour exactly, original shading/seams survive as a compressed ratio."""
    L0 = lum(a0)
    sel = m > 0.5
    if sel.sum() < 50:
        return a
    ref = max(float(np.median(L0[sel])), 12.0)
    ratio = np.clip((L0 / ref) ** detail_pow, lo, hi)
    target = np.array(colour, np.float32)[None, None, :] * ratio[..., None]
    w = np.clip(m, 0, 1) * strength
    return a * (1 - w[..., None]) + np.clip(target, 0, 255) * w[..., None]

def fabric(a, m, seed, amp=0.03, twill=0.0, weave=0.0):
    """Deterministic fabric micro-detail, clipped to mask m."""
    rng = np.random.default_rng(seed)
    H, W = a.shape[:2]
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    noise = rng.normal(0, 1, (H, W)).astype(np.float32)
    noise = np.asarray(Image.fromarray(
        ((noise - noise.min()) / (noise.ptp() + 1e-6) * 255).astype(np.uint8))
        .filter(ImageFilter.GaussianBlur(0.7))).astype(np.float32) / 255.0 - 0.5
    f = 1.0 + amp * 2 * noise
    if twill:
        f = f + twill * np.sin((xx + yy) * 1.7)          # denim diagonal twill
    if weave:
        f = f + weave * np.sin(xx * 2.1) * np.sin(yy * 2.1)  # cotton weave
    return a * (1 - m[..., None]) + np.clip(a * f[..., None], 0, 255) * m[..., None]

def desat_cap(a, m, cap=0.52, strength=0.85):
    """Pull any residual toy saturation above `cap` toward luminance grey."""
    _, sat, _ = hsv(a)
    w = np.clip((sat - cap) / 0.35, 0, 1) * m * strength
    grey = lum(a)[..., None]
    return a * (1 - w[..., None]) + grey * w[..., None]


# ---------------------------------------------------------------- head
def restyle_head(hero, a0):
    p = PAL[hero]; H, W = a0.shape[:2]
    a = a0.copy()
    isl = island_mask(a0)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    L0 = lum(a0); hue, sat, _ = hsv(a0)
    skin = mask_blur(skin_mask(a0), 3) * isl
    face = ellipse_mask(a0.shape, 512, 355, 205, 215, 12) * isl
    mouth_zone = ellipse_mask(a0.shape, MOUTH[0], MOUTH[1], 72, 32, 6)

    # 1) natural skin: warm Cambodian tone, luminance shading preserved.
    #    Also washes out blush / orange oversaturation.
    grey = lum(a)[..., None]
    natural = np.clip((grey + (a - grey) * 0.78) *
                      np.array([1.02, 0.97, 0.92], np.float32), 0, 255)
    a = a * (1 - skin[..., None]) + natural * skin[..., None]
    a = tint_ratio(a, a0, p["skin"], skin, strength=0.22, detail_pow=0.85,
                   lo=0.45, hi=1.35)
    sm = blur(a, 3)
    a = a * (1 - 0.22 * skin[..., None]) + sm * (0.22 * skin[..., None])

    # 2) remove round-2 makeup: saturated eyeshadow/blush inside face -> skin;
    #    soften thick painted brows/liner before redrawing thinner ones.
    makeup = face * np.clip((sat - 0.34) / 0.3, 0, 1) * (1 - mouth_zone)
    a = tint_ratio(a, a0, p["skin"], mask_blur(makeup, 4), strength=0.55,
                   detail_pow=0.8, lo=0.5, hi=1.3)
    brow_band = ((yy > 222) & (yy < 282) & (xx > 365) & (xx < 660)).astype(np.float32)
    sockets = np.maximum(ellipse_mask(a0.shape, EYE_L, EYE_Y, 60, 36, 6),
                         ellipse_mask(a0.shape, EYE_R, EYE_Y, 60, 36, 6))
    dark_paint = np.clip((105 - L0) / 70, 0, 1) * np.maximum(brow_band, sockets) * isl
    a = tint_ratio(a, a0, p["skin"], mask_blur(dark_paint, 2), strength=0.72,
                   detail_pow=0.7, lo=0.55, hi=1.2)

    sock_col = tuple(int(c * 0.84) for c in p["skin"])
    a = tint_ratio(a, a0, sock_col, sockets * isl, strength=0.45,
                   detail_pow=0.8, lo=0.5, hi=1.25)

    # 3) natural hair: dark brown/black, per-hero tint, strand contrast kept.
    #    Spatial zone (crown/sides/ponytail) minus face and ears; catches the
    #    blue/green/magenta/orange dye streaks by luminance, not hue.
    ears = np.maximum(ellipse_mask(a0.shape, 252, 362, 58, 72, 8),
                      ellipse_mask(a0.shape, 772, 362, 58, 72, 8))
    crown = np.clip((500 - yy) / 70, 0, 1) * isl  # feathered, no neck band
    pony = (np.clip((yy - 580) / 70, 0, 1) * np.clip((xx - 330) / 70, 0, 1)) \
        if p["female"] else np.zeros_like(yy)
    hair_zone = np.maximum(crown, pony) * isl * (1 - face) * (1 - ears)
    hair = hair_zone * np.clip((185 - L0) / 90, 0, 1) \
        * (1 - mask_blur(skin_mask(a0), 2) * np.clip((yy - 300) / 80, 0, 1))
    # saturated dye streaks inside the hair zone are hair whatever their L
    hair = np.maximum(hair, hair_zone * np.clip((sat - 0.45) / 0.3, 0, 1))
    hair = mask_blur(np.clip(hair, 0, 1), 2)
    a = tint_ratio(a, a0, p["hair"], hair, strength=0.97, detail_pow=0.9,
                   lo=0.32, hi=1.55)
    # strand contrast from original local luminance detail
    detail = np.clip(L0 / np.maximum(lum(blur(a0, 3)), 1), 0.6, 1.5)
    a = a * (1 - hair[..., None]) + np.clip(
        a * (0.86 + 0.26 * detail)[..., None], 0, 255) * hair[..., None]

    # 4) collar/scarf island bottom centre-right (males: hoodie collar;
    #    Sokha: jacket collar) + Dara's striped ribbon -> muted krama.
    collar_col = p["inner"] if (p["hoodie"] and not p["female"]) else p["jacket"]
    collar = np.clip((yy - 555) / 70, 0, 1) * np.clip((xx - 205) / 70, 0, 1) \
        * isl * (1 - skin) * (1 - hair)
    a = tint_ratio(a, a0, collar_col, mask_blur(collar, 3), strength=0.97,
                   detail_pow=0.22)
    ribbon = ((yy > 620) & (yy < 880) & (xx > 110) & (xx < 250)).astype(np.float32) \
        * isl * np.clip((sat - 0.25) / 0.3, 0, 1)
    a = tint_ratio(a, a0, p["krama"], mask_blur(ribbon, 3), strength=0.88,
                   detail_pow=0.75)
    # teeth/mouth island: gentle desaturation only
    teeth = ((yy > 590) & (xx < 380)).astype(np.float32) * isl
    a = desat_cap(a, teeth, cap=0.30, strength=0.5)

    # 5) subtle painted face detail (natural, not graphic)
    ov = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
    soft = Image.new("RGBA", (W, H), (0, 0, 0, 0)); sd = ImageDraw.Draw(soft)
    brow_col = (58, 44, 36, 90 if p["female"] else 110)
    for cx, sgn in [(EYE_L, -1), (EYE_R, 1)]:
        pts = [(cx + sgn * t, EYE_Y - 36 - 7 * np.sin(np.pi * (t + 50) / 100))
               for t in range(-50, 51, 5)]
        d.line(pts, fill=brow_col, width=4 if p["female"] else 5, joint="curve")
        d.arc([cx - 40, EYE_Y - 23, cx + 40, EYE_Y + 23], 185, 355,
              fill=(46, 34, 28, 95), width=3)                     # upper lash line
        d.arc([cx - 40, EYE_Y - 21, cx + 40, EYE_Y + 23], 20, 160,
              fill=(60, 44, 36, 55), width=2)                     # lower lash
        if p["female"]:  # neutral taupe eyeshadow, barely there
            sd.ellipse([cx - 36, EYE_Y - 36, cx + 36, EYE_Y - 14],
                       fill=(150, 118, 96, 30))
            sd.ellipse([cx - sgn * 58 - 40, 332, cx - sgn * 58 + 40, 376],
                       fill=(214, 138, 118, 20))                  # faint blush
    mx, my = MOUTH
    d.ellipse([mx - 48, my - 13, mx + 48, my + 15],
              fill=p["lip"] + (88 if p["female"] else 55,))
    d.line([(mx - 46, my), (mx + 46, my)], fill=(128, 72, 66, 105), width=3)
    d.ellipse([mx - 24, my + 4, mx + 24, my + 14], fill=(255, 224, 214, 42))
    if not p["female"]:  # light stubble speckle on jaw/chin
        rng = np.random.default_rng(abs(hash(hero)) % 10000)
        jaw = ellipse_mask(a0.shape, 512, 462, 150, 78, 14)
        speck = (rng.random((H, W)) > 0.62).astype(np.float32) * jaw * skin
        a = blend(a, (74, 58, 48), mask_blur(speck, 0.8) * 0.20)
    ov = Image.alpha_composite(soft.filter(ImageFilter.GaussianBlur(14)), ov)
    ov = ov.filter(ImageFilter.GaussianBlur(1.8))
    ova = np.asarray(ov).astype(np.float32)
    alpha = (ova[..., 3] / 255.0) * isl
    a = a * (1 - alpha[..., None]) + ova[..., :3] * alpha[..., None]

    # 6) eyeball island: natural brown iris, warm sclera, modest catchlight,
    #    no accent limbal ring.
    region = ellipse_mask(a0.shape, 272, 942, 80, 94, 5) * isl
    cx, cy = 262.0, 940.0
    dist = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
    scl = np.clip(240 - dist * 0.5, 198, 240)
    eye = np.stack([scl, scl * 0.965, scl * 0.93], -1)
    iris_m = np.clip((40 - dist) / 6, 0, 1)
    iris_col = np.array(p["iris"], np.float32) * \
        (0.72 + 0.6 * np.clip(1 - dist / 40, 0, 1))[..., None]
    eye = eye * (1 - iris_m[..., None]) + iris_col * iris_m[..., None]
    eye = blend(eye, (42, 28, 20), np.clip(1 - np.abs(dist - 38) / 4, 0, 1) * 0.55)
    eye = blend(eye, (10, 8, 8), np.clip((17 - dist) / 5, 0, 1))
    for hx, hy, hr, ha in [(cx - 13, cy - 15, 6.5, 0.9), (cx + 11, cy + 10, 3.5, 0.55)]:
        hd = np.sqrt((xx - hx) ** 2 + (yy - hy) ** 2)
        eye = blend(eye, (255, 255, 255), np.clip((hr - hd) / 3, 0, 1) * ha)
    a = a * (1 - region[..., None]) + eye * region[..., None]

    a = desat_cap(a, isl * (1 - mouth_zone), cap=0.55, strength=0.8)
    return np.clip(a, 0, 255)


# ---------------------------------------------------------------- body
def restyle_body(hero, a0):
    p = PAL[hero]; H, W = a0.shape[:2]
    a = a0.copy()
    isl = island_mask(a0)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    _, sat, _ = hsv(a0)
    side = ((xx < 308) | (xx > 716)).astype(np.float32)
    hand_zone = ((yy > 820) & ((xx < 275) | (xx > 749))).astype(np.float32) * isl
    # body skin lives only at the hands; tan cloth (Rith) must not read as skin
    skin = mask_blur(skin_mask(a0), 3) * hand_zone
    cloth = isl * (1 - mask_blur(hand_zone, 2))
    grey = lum(a)[..., None]
    natural = np.clip((grey + (a - grey) * 0.68) *
                      np.array([1.0, 0.95, 0.90], np.float32) * 0.98, 0, 255)
    a = a * (1 - skin[..., None]) + natural * skin[..., None]
    a = tint_ratio(a, a0, p["skin"], skin, strength=0.32, detail_pow=0.85,
                   lo=0.45, hi=1.35)
    painted_hand = hand_zone * np.clip((sat - 0.22) / 0.3, 0, 1)
    a = tint_ratio(a, a0, p["skin"], mask_blur(painted_hand, 3), strength=0.9,
                   detail_pow=0.8, lo=0.5, hi=1.3)

    # garment zones (spatial, from verified UV layout)
    jeans = cloth * side * (yy < 472)
    inner = (cloth * (xx >= 438) * (xx <= 586) * (yy >= 150)
             * (yy <= 720)).astype(np.float32)
    soles = np.maximum(ellipse_mask(a0.shape, 305, 795, 50, 98, 6),
                       ellipse_mask(a0.shape, 719, 795, 50, 98, 6)) * cloth
    shoe_top = cloth * (yy > 862) * (xx >= 225) * (xx <= 455)
    shoe_top = np.maximum(shoe_top,
                          cloth * (yy > 862) * (xx >= 585) * (xx <= 810))
    centre_shoe = cloth * (yy > 905) * (xx >= 330) * (xx <= 694)
    shoes = np.clip(np.maximum(np.maximum(soles, shoe_top.astype(np.float32)),
                               centre_shoe.astype(np.float32)), 0, 1)
    jacket = np.clip(cloth - jeans - inner - shoes, 0, 1)

    jeans_m, inner_m = mask_blur(jeans, 3), mask_blur(inner, 6)
    jacket_m, shoes_m = mask_blur(jacket, 3), mask_blur(shoes, 3)

    # detail_pow compresses round-2 camo/graphic luminance into fabric shading
    a = tint_ratio(a, a0, p["jeans"], jeans_m, strength=0.95, detail_pow=0.45)
    a = tint_ratio(a, a0, p["inner"], inner_m, strength=0.93, detail_pow=0.6)
    a = tint_ratio(a, a0, p["jacket"], jacket_m, strength=0.95, detail_pow=0.68)
    # sneakers: dark upper, warm off-white sole, muted accent stripe
    a = tint_ratio(a, a0, (46, 46, 50), shoes_m, strength=0.94, detail_pow=0.7)
    a = tint_ratio(a, a0, (196, 188, 174), mask_blur(soles, 3), strength=0.9,
                   detail_pow=0.6, lo=0.5, hi=1.05)
    stripe = shoes * ((yy > 922) & (yy < 954)).astype(np.float32)
    a = tint_ratio(a, a0, p["accent"], mask_blur(stripe, 2), strength=0.85,
                   detail_pow=0.65)

    # fabric micro-detail per garment
    seed = abs(hash(hero)) % 100000
    a = fabric(a, jeans_m, seed + 1, amp=0.030, twill=0.026)     # denim
    a = fabric(a, jacket_m, seed + 2, amp=0.024, weave=0.014)    # jacket cloth
    a = fabric(a, inner_m, seed + 3, amp=0.020, weave=0.010)     # hoodie/tee cotton

    # denim wear: knee fade + frayed rips on the leg panels
    fray_col = tuple(int(c + (208 - c) * 0.62) for c in p["jeans"])
    for cx, cy, rx, ry, st in [(150, 252, 64, 36, 0.78), (874, 252, 64, 36, 0.78),
                                (168, 148, 46, 25, 0.60), (856, 148, 46, 25, 0.60)]:
        rip = ellipse_mask(a0.shape, cx, cy, rx, ry, 9) * jeans
        strands = 0.55 + 0.45 * (np.sin(yy * 2.4) > 0.1)
        a = blend(a, fray_col, rip * strands * st)
    for cx in (150, 874):  # broad knee fade
        fade = ellipse_mask(a0.shape, cx, 255, 105, 95, 26) * jeans
        a = blend(a, fray_col, fade * 0.13)

    # stitching + hoodie drawstrings (soft overlay, clipped to cloth)
    ov = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
    stitch = (202, 168, 116, 150)
    for x0 in (44, 740):  # jeans pocket arcs
        for t in range(0, 181, 14):
            ang = np.radians(t)
            px, py = x0 + 118 + 108 * np.cos(ang), 96 + 88 * np.sin(ang)
            d.ellipse([px - 3, py - 2, px + 3, py + 2], fill=stitch)
    for sx in (290, 734):  # inseam stitch dashes
        for y0 in range(70, 440, 26):
            d.line([(sx, y0), (sx, y0 + 13)], fill=stitch, width=3)
    jstitch = tuple(min(255, int(c * 1.45) + 28) for c in p["jacket"]) + (105,)
    for sx in (428, 596):  # jacket front opening stitch
        for y0 in range(150, 700, 26):
            d.line([(sx, y0), (sx, y0 + 13)], fill=jstitch, width=3)
    if p["hoodie"]:
        for sx in (488, 536):
            d.line([(sx, 176), (sx + (6 if sx < 512 else -6), 302)],
                   fill=(238, 234, 226, 150), width=5)
            d.ellipse([sx - 4, 300, sx + 6, 312], fill=(210, 204, 194, 170))
    ov = ov.filter(ImageFilter.GaussianBlur(1.2))
    ova = np.asarray(ov).astype(np.float32)
    alpha = (ova[..., 3] / 255.0) * cloth
    a = a * (1 - alpha[..., None]) + ova[..., :3] * alpha[..., None]

    a = desat_cap(a, cloth, cap=0.52, strength=0.85)
    return np.clip(a, 0, 255)


# ---------------------------------------------------------------- gear
def restyle_gear(hero, a0):
    p = PAL[hero]; H, W = a0.shape[:2]
    a = a0.copy()
    isl = island_mask(a0)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    L0 = lum(a0); _, sat, _ = hsv(a0)

    krama_rect = ((xx >= 512) & (xx < 768) & (yy >= 512)).astype(np.float32) * isl
    rest = isl * (1 - krama_rect)

    # cap / vest / backpack: darkened jacket tone (dark cap reads streetwear)
    gear_col = tuple(int(c * 0.78) for c in p["jacket"])
    a = tint_ratio(a, a0, gear_col, mask_blur(rest, 2), strength=0.95,
                   detail_pow=0.65)
    # keep small original accent bits (logo/stripe) as the muted accent
    accent_bits = rest * np.clip((sat - 0.5) / 0.3, 0, 1) * np.clip((L0 - 70) / 60, 0, 1) \
        * ((yy > 900) | ((xx > 900) & (yy > 512))).astype(np.float32)
    a = tint_ratio(a, a0, p["accent"], mask_blur(accent_bits, 2), strength=0.85,
                   detail_pow=0.7)
    # krama: check pattern kept, colour muted; white grid stays near-white
    white_grid = np.clip((L0 - 185) / 55, 0, 1)
    a = tint_ratio(a, a0, p["krama"], mask_blur(krama_rect, 1),
                   strength=0.92, detail_pow=0.8, lo=0.42, hi=1.3)
    a = blend(a, (238, 234, 226), krama_rect * white_grid * 0.35)

    a = fabric(a, isl, abs(hash(hero)) % 100000 + 7, amp=0.022, weave=0.012)
    a = desat_cap(a, isl, cap=0.52, strength=0.85)
    return np.clip(a, 0, 255)


def main():
    stats = {}
    for hero in HEROES:
        for kind in ("head", "body", "gear"):
            src = Image.open(f"{SRC}/{hero}_{kind}.png").convert("RGB")
            a0 = arr(src)
            fn = {"head": restyle_head, "body": restyle_body,
                  "gear": restyle_gear}[kind]
            out = fn(hero, a0)
            pad = (a0.max(2) < 10)[..., None]  # restore black padding exactly
            out = np.where(pad, a0, out)
            img(out).save(f"{OUT}/{hero}_{kind}.png")
            isl = island_mask(a0) > 0
            d = np.abs(out - a0)
            stats[f"{hero}_{kind}"] = dict(
                mean_abs_change=round(float(d[isl].mean()), 2),
                pct_island_changed=round(float((d.max(2)[isl] > 18).mean() * 100), 1),
                sat_before=round(float(hsv(a0)[1][isl].mean()), 3),
                sat_after=round(float(hsv(out)[1][isl].mean()), 3),
                padding_unchanged=bool(np.array_equal(
                    out[a0.max(2) < 10], a0[a0.max(2) < 10])))
            print(hero, kind, stats[f"{hero}_{kind}"])
    # contact sheet: rows = heroes, cols = head/body/gear
    cell = 341
    sheet = Image.new("RGB", (cell * 3, cell * 4), (24, 24, 24))
    for r, hero in enumerate(HEROES):
        for c, kind in enumerate(("head", "body", "gear")):
            im = Image.open(f"{OUT}/{hero}_{kind}.png").resize((cell, cell))
            sheet.paste(im, (c * cell, r * cell))
    sheet.save("/tmp/street-textures/contact_sheet.png")
    json.dump(stats, open("/tmp/street-textures/stats.json", "w"), indent=1)
    print("candidates ->", OUT)


if __name__ == "__main__":
    main()
