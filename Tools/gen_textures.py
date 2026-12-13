#!/usr/bin/env python3
"""
N Zone - original procedural texture generator (v1.2.0 realism pass).
All textures are generated from scratch with PIL/numpy (seeded periodic noise
+ drawing). No third-party assets, no downloads.
Output: Assets/Resources/Textures/*.png
Tiling textures use periodic (wrap-around) value noise / periodic patterns so
edges tile seamlessly. Alpha sprites (cloud, foliageCard, groundPatch,
pathEdge, cloudShadow, frond, grassTuft, bush) are non-tiling cards/decals.

v1.5.0 scenery beauty: desaturated grass/foliage, gentler sand
ripples, softer clouds/sky, house glass without painted cross
mullions, new dedicated vehicleGlass.png, and alpha-coverage
dilation on cutout sprites (paired with mipMapsPreserveCoverage
importer metas + the cutout shader's footprint-eased clip).
Selective regeneration: `python3 Tools/gen_textures.py grass cloud`
regenerates only the named textures; no arguments = everything.

Resolution policy (v1.4.0; Lyly lifted the app-size cap, Vivo Y21
performance still governs):
  1024: hero atlases + large scenery surfaces (grass/dirt/wood/
        roof/thatch/leaf/sand/rice/water/rock/stone/bark/plaster)
  512 : clothing/gun detail, faces, alpha foliage cards
  Android imports use ASTC + mipmaps; source PNG size is no longer
  a reason to blur or coarsely quantise detail away.
"""
import os, math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageEnhance, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Resources", "Textures")
os.makedirs(OUT, exist_ok=True)

# ---------- helpers ----------
def hx(c):
    c = c.lstrip('#'); return tuple(int(c[i:i+2], 16) for i in (0, 2, 4))

def fbm(size, cells=4, octaves=5, seed=0, cells_y=None):
    """Periodic value-noise fbm in [0,1]. size: int (square) or (h,w). Tiles."""
    if isinstance(size, tuple): H, W = size
    else: H = W = size
    rng = np.random.default_rng(seed)
    cy = cells_y if cells_y is not None else cells
    total = np.zeros((H, W), dtype=np.float64); amp = 1.0; norm = 0.0
    cx, cyy = cells, cy
    ys, xs = np.mgrid[0:H, 0:W].astype(np.float64)
    for _ in range(octaves):
        grid = rng.random((cyy, cx))
        u = xs / W * cx; v = ys / H * cyy
        x0 = np.floor(u).astype(int); y0 = np.floor(v).astype(int)
        fx = u - x0; fy = v - y0
        sx = fx * fx * (3 - 2 * fx); sy = fy * fy * (3 - 2 * fy)
        x1 = (x0 + 1) % cx; y1 = (y0 + 1) % cyy; x0 %= cx; y0 %= cyy
        top = grid[y0, x0] * (1 - sx) + grid[y0, x1] * sx
        bot = grid[y1, x0] * (1 - sx) + grid[y1, x1] * sx
        total += amp * (top * (1 - sy) + bot * sy); norm += amp
        amp *= 0.55; cx *= 2; cyy *= 2
    total /= norm
    lo, hi = total.min(), total.max()
    return (total - lo) / max(hi - lo, 1e-9)

def ramp(t, stops):
    """t: array [0,1]; stops: list of (pos, hex). Returns uint8 RGB array."""
    pos = np.array([s[0] for s in stops]); cols = np.array([hx(s[1]) for s in stops], dtype=float)
    out = np.zeros(t.shape + (3,))
    for ch in range(3):
        out[..., ch] = np.interp(t, pos, cols[:, ch])
    return np.clip(out, 0, 255).astype(np.uint8)

def smoothstep(a, b, t):
    t = np.clip((t - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)

def blend_color(arr, mask, color, strength=1.0):
    """arr float HxWx3, mask HxW in [0,1] -> blended toward color."""
    m = (mask * strength)[..., None]
    return arr * (1 - m) + np.array(color, dtype=float) * m

def shade_mul(arr, factor):
    return arr * factor[..., None]

def save(img, name):
    # PNG-size control: phone minification + ETC2 hide a whisper of blur and
    # coarse quantisation, but they roughly halve source PNG size.
    # Faces get only step-2 quantisation; sky/soft-alpha sprites untouched.
    soft_alpha = name in ('blobShadow.png', 'sunGlow.png', 'cloudShadow.png', 'cloud.png')
    if name.startswith('face_'):
        arr = np.asarray(img).astype(float)
        img = Image.fromarray((np.round(arr / 2) * 2).clip(0, 255).astype(np.uint8))
    elif name == 'sky.png' or soft_alpha:
        pass
    elif img.mode == 'RGB' and min(img.size) >= 256:
        m = min(img.size)
        blur, step = (0.32, 3) if m >= 1024 else (0.30, 3) if m >= 512 else (0.25, 2)
        img = img.filter(ImageFilter.GaussianBlur(blur))
        arr = np.asarray(img).astype(float)
        img = Image.fromarray((np.round(arr / step) * step).clip(0, 255).astype(np.uint8))
    elif img.mode == 'RGBA' and min(img.size) >= 256:
        arr = np.asarray(img).astype(float)
        arr[..., :3] = np.round(arr[..., :3] / 2) * 2
        arr[..., 3] = np.round(arr[..., 3] / 3) * 3
        img = Image.fromarray(arr.clip(0, 255).astype(np.uint8), 'RGBA')
    img.save(os.path.join(OUT, name), optimize=True, compress_level=9)
    print(name, img.size, img.mode, os.path.getsize(os.path.join(OUT, name)))

def coverage_dilate(img, cutoff=0.45, sharpen=1.3):
    """Alpha-cutout mip-coverage help (v1.5.0), applied at source:
    1) dilate RGB into transparent texels (blurred colour bleed) so
       mip/ASTC filtering never mixes black into leaf edges;
    2) sharpen alpha away from the 0.45 clip threshold so edge
       texels survive minification as coverage, not grey mush.
    The importer metas (mipMapsPreserveCoverage) do the rest."""
    img = img.convert('RGBA')
    arr = np.asarray(img).astype(float)
    alpha = arr[..., 3] / 255.0
    blurred = np.asarray(
        img.convert('RGB').filter(ImageFilter.GaussianBlur(6))).astype(float)
    bleed = np.clip(1.0 - alpha, 0, 1)[..., None]
    arr[..., :3] = arr[..., :3] * (1 - bleed) + blurred * bleed
    a = np.clip((alpha - cutoff) * sharpen + cutoff, 0, 1)
    arr[..., 3] = a * 255
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), 'RGBA')

def grade(img, sat=1.0, contrast=1.0, bright=1.0):
    if sat != 1.0: img = ImageEnhance.Color(img).enhance(sat)
    if contrast != 1.0: img = ImageEnhance.Contrast(img).enhance(contrast)
    if bright != 1.0: img = ImageEnhance.Brightness(img).enhance(bright)
    return img

def grain(img, amount=6, seed=7):
    """Per-pixel luminance grain (breaks banding / flat CG look)."""
    amount *= 0.30  # keep PNG entropy sane; detail carries the realism
    rng = np.random.default_rng(seed)
    arr = np.asarray(img.convert('RGB')).astype(float)
    n = rng.normal(0, amount, arr.shape[:2])
    # slight chroma grain too
    arr += n[..., None]
    arr[..., 0] += rng.normal(0, amount * 0.35, arr.shape[:2])
    arr[..., 2] += rng.normal(0, amount * 0.35, arr.shape[:2])
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))

def _wrapped(img, draw_fn):
    """Run draw_fn(d, dx, dy) on an overlay at 9 wrap offsets, composite."""
    W, H = img.size
    ov = Image.new('RGBA', img.size, (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
    for dx in (-W, 0, W):
        for dy in (-H, 0, H):
            draw_fn(d, dx, dy)
    return Image.alpha_composite(img.convert('RGBA'), ov).convert('RGB')

def speckle(img, n, colors, rmin=1, rmax=3, seed=1, alpha=160):
    rng = np.random.default_rng(seed); W, H = img.size
    items = [(rng.random() * W, rng.random() * H, rng.uniform(rmin, rmax),
              colors[rng.integers(len(colors))], int(alpha * rng.uniform(0.4, 1.0)))
             for _ in range(n)]
    def fn(d, dx, dy):
        for x, y, r, c, a in items:
            d.ellipse([x + dx - r, y + dy - r, x + dx + r, y + dy + r], fill=c + (a,))
    return _wrapped(img, fn)

def streaks(img, n, colors, length=(8, 30), width=1, seed=2, alpha=120, angle=90, spread=25):
    rng = np.random.default_rng(seed); W, H = img.size
    items = []
    for _ in range(n):
        x, y = rng.random() * W, rng.random() * H
        L = rng.uniform(*length); ang = math.radians(angle + rng.uniform(-spread, spread))
        items.append((x, y, x + L * math.cos(ang), y + L * math.sin(ang),
                      colors[rng.integers(len(colors))], int(alpha * rng.uniform(0.4, 1))))
    def fn(d, dx, dy):
        for x, y, x2, y2, c, a in items:
            d.line([x + dx, y + dy, x2 + dx, y2 + dy], fill=c + (a,), width=width)
    return _wrapped(img, fn)

def blades(img, n, colors, length=(10, 26), seed=3, alpha=210, width=2, lean=0.45):
    """Curved tapered grass blades (2-segment strokes), wrapped for tiling."""
    rng = np.random.default_rng(seed); W, H = img.size
    items = []
    for _ in range(n):
        x, y = rng.random() * W, rng.random() * H
        L = rng.uniform(*length); bend = rng.uniform(-lean, lean) * L
        c = colors[rng.integers(len(colors))]; a = int(alpha * rng.uniform(0.55, 1))
        dark = tuple(int(v * 0.62) for v in c)
        items.append((x, y, bend, L, c, dark, a))
    def fn(d, dx, dy):
        for x, y, bend, L, c, dark, a in items:
            mx, my = x + bend * 0.3, y - L * 0.55
            tx, ty = x + bend, y - L
            d.line([x + dx, y + dy, mx + dx, my + dy], fill=dark + (a,), width=width)
            d.line([mx + dx, my + dy, tx + dx, ty + dy], fill=c + (a,), width=max(1, width - 1))
    return _wrapped(img, fn)

def pebbles(img, n, seed=4, rmin=2.5, rmax=7, tones=('#8d8578', '#7a7264', '#9c9484', '#6b6357')):
    """Small stones with baked shadow + top highlight, wrapped."""
    rng = np.random.default_rng(seed); W, H = img.size
    items = []
    for _ in range(n):
        x, y = rng.random() * W, rng.random() * H
        rx = rng.uniform(rmin, rmax); ry = rx * rng.uniform(0.6, 0.85)
        c = hx(tones[rng.integers(len(tones))])
        items.append((x, y, rx, ry, c))
    def fn(d, dx, dy):
        for x, y, rx, ry, c in items:
            d.ellipse([x + dx - rx, y + dy - ry + ry * 0.45, x + dx + rx, y + dy + ry + ry * 0.45],
                      fill=(28, 22, 16, 120))                                   # contact shadow
            d.ellipse([x + dx - rx, y + dy - ry, x + dx + rx, y + dy + ry], fill=c + (255,))
            hi = tuple(min(255, int(v * 1.35 + 16)) for v in c)
            d.ellipse([x + dx - rx * 0.55, y + dy - ry * 0.75, x + dx + rx * 0.25, y + dy - ry * 0.05],
                      fill=hi + (170,))                                          # top light
            lo = tuple(int(v * 0.55) for v in c)
            d.arc([x + dx - rx, y + dy - ry, x + dx + rx, y + dy + ry], 15, 165,
                  fill=lo + (160,), width=2)                                     # underside shade
    return _wrapped(img, fn)

def cracks(img, n, seed=5, color=(40, 32, 24), alpha=120, steps=(6, 16), step_len=(6, 16), width=1):
    """Random-walk cracks / roots, wrapped."""
    rng = np.random.default_rng(seed); W, H = img.size
    paths = []
    for _ in range(n):
        x, y = rng.random() * W, rng.random() * H
        ang = rng.uniform(0, 2 * math.pi); pts = [(x, y)]
        for _ in range(rng.integers(*steps)):
            ang += rng.uniform(-0.7, 0.7); L = rng.uniform(*step_len)
            x += L * math.cos(ang); y += L * math.sin(ang); pts.append((x, y))
        paths.append((pts, int(alpha * rng.uniform(0.5, 1))))
    def fn(d, dx, dy):
        for pts, a in paths:
            d.line([(x + dx, y + dy) for x, y in pts], fill=color + (a,), width=width, joint='curve')
    return _wrapped(img, fn)

def leaf_poly(cx, cy, L, Wd, ang):
    pts = []
    for k in range(9):
        f = k / 8; pts.append(((f - .5) * L, math.sin(f * math.pi) ** 0.8 * Wd / 2))
    for k in range(7, -1, -1):
        f = k / 8; pts.append(((f - .5) * L, -math.sin(f * math.pi) ** 0.8 * Wd / 2))
    ca, sa = math.cos(ang), math.sin(ang)
    return [(cx + a * ca - b * sa, cy + a * sa + b * ca) for a, b in pts]

S = 1024  # v1.4.0: key scenery surfaces at full detail
# ---------- ground / nature tiling ----------
def grass():
    G = 1024
    # multi-scale base: broad patchiness + mid clumps + fine mottle (olive, desaturated)
    t = 0.42 * fbm(G, 5, 5, 11) + 0.34 * fbm(G, 22, 4, 12) + 0.24 * fbm(G, 90, 3, 15)
    arr = ramp(t, [(0, '#33491f'), (.32, '#445c28'), (.58, '#576f33'),
                   (.82, '#6d8440'), (1, '#869a52')]).astype(float)
    # dry / sun-scorched patches
    dry = smoothstep(0.58, 0.82, fbm(G, 4, 4, 16))
    arr = blend_color(arr, dry, hx('#8a7f45'), 0.55)
    dry2 = smoothstep(0.62, 0.88, fbm(G, 14, 4, 17))
    arr = blend_color(arr, dry2, hx('#9c8f52'), 0.4)
    # bare earth showing through in worn spots
    bare = smoothstep(0.66, 0.9, fbm(G, 9, 4, 18))
    arr = blend_color(arr, bare, hx('#5d4a30'), 0.5)
    # cool shadowed hollows
    hollow = smoothstep(0.6, 0.9, 1 - fbm(G, 6, 4, 19))
    arr = blend_color(arr, hollow, hx('#2c4020'), 0.45)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    # thatch of dead blades lying flat (under the live blades)
    img = streaks(img, 5200, [hx('#7d7242'), hx('#6b6136'), hx('#94865a')],
                  length=(8, 22), width=2, seed=20, alpha=120, angle=0, spread=180)
    # live blades: dark base layer then lit tips layer
    img = blades(img, 15000, [hx('#3a5526'), hx('#465f2c'), hx('#2f4a20')],
                 length=(13, 30), seed=13, alpha=215, width=3)
    img = blades(img, 11000, [hx('#5d7838'), hx('#6f8a44'), hx('#829a50'), hx('#97a95c')],
                 length=(11, 26), seed=21, alpha=200, width=2)
    img = blades(img, 2600, [hx('#a89a5c'), hx('#b8a86a'), hx('#8f8348')],
                 length=(10, 24), seed=22, alpha=190, width=2)   # dry blades
    # clover / broadleaf weeds + tiny wildflowers (sparse)
    img = speckle(img, 900, [hx('#4a6e34'), hx('#5c8040')], 2, 4.5, seed=23, alpha=150)
    img = speckle(img, 90, [hx('#e8e4d2'), hx('#e3c95e'), hx('#d8a7b8')], 1.2, 2.2, seed=24, alpha=220)
    img = pebbles(img, 130, seed=25, rmin=2, rmax=5)
    img = speckle(img, 1600, [hx('#4c3d28'), hx('#6b5636')], 0.8, 2.2, seed=26, alpha=110)
    img = grade(grain(img, 5, 27), sat=0.80, contrast=1.02)
    save(img, 'grass.png')

def dirt():
    G = 1024
    t = 0.4 * fbm(G, 5, 5, 31) + 0.36 * fbm(G, 26, 4, 32) + 0.24 * fbm(G, 110, 3, 33)
    arr = ramp(t, [(0, '#453322'), (.35, '#5b4430'), (.62, '#71563c'),
                   (.85, '#86684a'), (1, '#9a7c58')]).astype(float)
    # subtle longitudinal wear bands (periodic in x: two wheel/foot lines,
    # lighter compacted centre) - gentle so generic ground use still reads fine
    xs = np.mgrid[0:G, 0:G][1].astype(float)
    rut = np.exp(-((np.sin(2 * np.pi * xs / G)) ** 2) / 0.10)          # dark lines x=0,.5
    centre = np.exp(-((np.cos(2 * np.pi * xs / G)) ** 2) / 0.16)       # light x=.25,.75
    arr = shade_mul(arr, 1 - 0.13 * rut)
    arr = blend_color(arr, centre, hx('#a5855e'), 0.16)
    # damp darker patches + pale dusty patches
    damp = smoothstep(0.6, 0.88, fbm(G, 4, 4, 34))
    arr = blend_color(arr, damp, hx('#3c2c1e'), 0.5)
    dust = smoothstep(0.62, 0.9, fbm(G, 8, 4, 35))
    arr = blend_color(arr, dust, hx('#ab8d64'), 0.42)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    img = cracks(img, 90, seed=36, color=(44, 32, 20), alpha=130, steps=(5, 13), step_len=(8, 22))
    img = cracks(img, 46, seed=37, color=(84, 64, 40), alpha=150, steps=(4, 9),
                 step_len=(10, 26), width=2)                            # roots / twigs
    img = pebbles(img, 520, seed=38, rmin=2.5, rmax=8)
    img = speckle(img, 5200, [hx('#3a2a1a'), hx('#7d5f3e'), hx('#977950'), hx('#b08d5e')],
                  0.8, 2.6, seed=39, alpha=165)
    img = streaks(img, 1500, [hx('#8a6f4a'), hx('#6b5136')], length=(10, 34), width=2,
                  seed=40, alpha=80, angle=90, spread=30)               # dragged / scuffed marks
    img = blades(img, 900, [hx('#6d7a3e'), hx('#8a8a4c')], length=(8, 18), seed=41, alpha=170, width=2)
    img = grade(grain(img, 6, 42), sat=0.9, contrast=1.04)
    save(img, 'dirt.png')

def sand():
    t = 0.4 * fbm(S, 4, 4, 51) + 0.34 * fbm(S, 30, 4, 52) + 0.26 * fbm(S, 120, 3, 53)
    ys, xs = np.mgrid[0:S, 0:S].astype(float)
    warp = fbm(S, 3, 3, 54)
    ripple = 0.5 + 0.5 * np.sin(2 * np.pi * (ys * 9 + 26 * warp) / S)
    ripple_shade = 0.955 + 0.075 * ripple ** 1.6  # v1.5: no corduroy
    arr = ramp(t, [(0, '#b08e5c'), (.4, '#c8a874'), (.72, '#dec08e'), (1, '#eed6a6')]).astype(float)
    arr = shade_mul(arr, ripple_shade)
    wet = smoothstep(0.62, 0.9, fbm(S, 3, 4, 55))
    arr = blend_color(arr, wet, hx('#9a7c52'), 0.45)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    img = speckle(img, 15000, [hx('#a07c4c'), hx('#e8cd97'), hx('#f7e8c2'), hx('#8a6c44')],
                  0.6, 1.7, seed=56, alpha=160)
    img = pebbles(img, 190, seed=57, rmin=1.8, rmax=4.5,
                  tones=('#cbb490', '#b39a72', '#e2d2ae', '#9a8562'))
    img = speckle(img, 140, [hx('#f2e6d4'), hx('#e6cdb4'), hx('#d9b8a0')], 2, 4, seed=58, alpha=200)  # shell bits
    img = streaks(img, 1100, [hx('#9c7f52')], length=(14, 40), width=1, seed=59, alpha=60,
                  angle=0, spread=14)                                   # wind streaks
    img = grade(grain(img, 5, 60), sat=0.86, contrast=1.01)
    save(img, 'sand.png')

def rice():
    t = 0.55 * fbm(S, 5, 5, 71) + 0.45 * fbm(S, 36, 4, 72)
    arr = ramp(t, [(0, '#3a5f58'), (.45, '#527d72'), (.78, '#7ba294'), (1, '#aecabd')]).astype(float)
    ys, xs = np.mgrid[0:S, 0:S].astype(float)
    sheen = np.clip(np.sin(2 * np.pi * (xs * 2 + ys * 3) / S + 5 * fbm(S, 4, 3, 73)), 0, 1) ** 3
    arr += sheen[..., None] * np.array([34, 40, 42])                    # sky reflection
    mud = smoothstep(0.6, 0.9, fbm(S, 6, 4, 74))
    arr = blend_color(arr, mud, hx('#5c5138'), 0.4)
    band = np.exp(-((ys % 128) - 64) ** 2 / (2 * 22 ** 2))              # muddy row bands
    arr = blend_color(arr, band, hx('#4e4430'), 0.42)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    rng = np.random.default_rng(75)
    greens = [hx('#3d7028'), hx('#4f8a34'), hx('#679c42'), hx('#82b356'), hx('#2f6024')]
    items = []
    for row in range(8):
        y0 = row * 128 + 64
        for cx in range(0, S, 64):
            bx = cx + rng.uniform(-14, 14)
            items.append(('shadow', bx, y0, 0, 0, None))
            for _ in range(13):
                items.append(('shoot', bx + rng.uniform(-14, 14), y0 + rng.uniform(-6, 6),
                              rng.uniform(48, 92), rng.uniform(-22, 22),
                              greens[rng.integers(len(greens))]))
    def fn(d, dx, dy):
        for kind, x, y, L, lean, c in items:
            if kind == 'shadow':
                d.ellipse([x + dx - 18, y + dy - 8, x + dx + 18, y + dy + 10], fill=(26, 48, 40, 130))
                d.ellipse([x + dx - 12, y + dy + 6, x + dx + 12, y + dy + 14], fill=(190, 220, 205, 60))
            else:
                mx, my = x + lean * 0.35, y - L * 0.55
                d.line([x + dx, y + dy, mx + dx, my + dy], fill=tuple(int(v * 0.7) for v in c) + (255,), width=5)
                d.line([mx + dx, my + dy, x + lean + dx, y - L + dy], fill=c + (255,), width=4)
    img = _wrapped(img, fn)
    img = speckle(img, 1600, [hx('#cfe4d8'), hx('#8fb8a4')], 0.7, 2, seed=76, alpha=110)  # sparkle
    img = grade(grain(img, 4, 77), sat=0.74, contrast=1.02)
    save(img, 'rice.png')

def water():
    G = 1024  # v1.4.0: finer wave glints/foam (ASTC on device)
    ys, xs = np.mgrid[0:G, 0:G].astype(float)
    n = fbm(G, 6, 5, 81)
    wave = 0.5 + 0.5 * np.sin(2 * np.pi * (xs * 7 + ys * 3) / G + 8 * n)
    wave2 = 0.5 + 0.5 * np.sin(2 * np.pi * (xs * -4 + ys * 9) / G + 7 * fbm(G, 5, 4, 82))
    wave3 = 0.5 + 0.5 * np.sin(2 * np.pi * (xs * 13 + ys * -6) / G + 9 * fbm(G, 9, 4, 83))
    t = np.clip(0.34 * n + 0.26 * wave + 0.22 * wave2 + 0.18 * wave3, 0, 1)
    arr = ramp(t, [(0, '#14414f'), (.35, '#1d5a68'), (.65, '#2c7a86'),
                   (.88, '#4b9aa4'), (1, '#7fb8bc')]).astype(float)
    # sun glints: sharp sparkle where wave crests cross
    glint = np.clip(wave * wave2 * wave3 * 3.4 - 1.35, 0, 1) ** 2
    arr += glint[..., None] * np.array([52, 60, 58])
    # soft foam / scum streaks in troughs
    foam = smoothstep(0.72, 0.95, fbm(G, 18, 4, 84, cells_y=6)) * smoothstep(0.55, 0.3, wave)
    arr = blend_color(arr, foam, hx('#cfe0da'), 0.35)
    # murky green-brown shallows patches
    murk = smoothstep(0.6, 0.9, fbm(G, 4, 4, 85))
    arr = blend_color(arr, murk, hx('#3d5c4c'), 0.38)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    img = streaks(img, 5600, [hx('#a8ccd0'), hx('#e4f0ec')], length=(6, 26), width=2,
                  seed=86, alpha=90, angle=18, spread=22)               # ripple highlights
    img = streaks(img, 3400, [hx('#123842'), hx('#1c4c58')], length=(8, 30), width=2,
                  seed=87, alpha=80, angle=18, spread=22)               # trough shade
    img = grade(grain(img, 4, 88), sat=0.94, contrast=1.04)
    save(img, 'water.png')

def leaf():
    G = 1024
    t = fbm(G, 8, 5, 91)
    arr = ramp(t, [(0, '#142f12'), (.5, '#21471c'), (1, '#315e28')]).astype(float)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    rng = np.random.default_rng(92)
    greens = [hx('#1f4519'), hx('#2a5a22'), hx('#376c2c'), hx('#477c36'),
              hx('#5a8c42'), hx('#152f11'), hx('#3f7232'), hx('#557f38')]
    # three depth layers: shadow leaves, mid leaves, lit top leaves with veins
    for layer, (count, lmin, lmax, bright) in enumerate(
            [(2200, 26, 52, 0.52), (3000, 20, 42, 0.8), (2400, 15, 34, 1.0)]):
        items = []
        for _ in range(count):
            x, y = rng.random() * G, rng.random() * G
            L = rng.uniform(lmin, lmax); Wd = L * rng.uniform(0.34, 0.48)
            ang = rng.uniform(0, 2 * math.pi)
            base = greens[rng.integers(len(greens))]
            c = tuple(min(255, int(v * bright * rng.uniform(0.85, 1.15))) for v in base)
            items.append((x, y, L, Wd, ang, c))
        def fn(d, dx, dy, items=items, layer=layer):
            for x, y, L, Wd, ang, c in items:
                if layer == 2:  # drop shadow under top leaves
                    d.polygon([(px + dx + 3, py + dy + 4) for px, py in leaf_poly(x, y, L, Wd, ang)],
                              fill=(10, 26, 10, 110))
                d.polygon([(px + dx, py + dy) for px, py in leaf_poly(x, y, L, Wd, ang)],
                          fill=c + (255,))
                if layer >= 1:  # midrib + side veins on upper layers
                    ca, sa = math.cos(ang), math.sin(ang)
                    vein = tuple(min(255, int(v * 1.3 + 14)) for v in c)
                    x1, y1 = x - ca * L * 0.46, y - sa * L * 0.46
                    x2, y2 = x + ca * L * 0.48, y + sa * L * 0.48
                    d.line([x1 + dx, y1 + dy, x2 + dx, y2 + dy], fill=vein + (150,), width=2)
                    if layer == 2:
                        for f in (-0.28, -0.1, 0.08, 0.26):
                            bx, by = x + ca * L * f, y + sa * L * f
                            for sgn in (-1, 1):
                                vx = bx + (ca * 0.55 - sgn * sa * 0.8) * Wd * 0.42
                                vy = by + (sa * 0.55 + sgn * ca * 0.8) * Wd * 0.42
                                d.line([bx + dx, by + dy, vx + dx, vy + dy],
                                       fill=vein + (80,), width=1)
        img = _wrapped(img, fn)
    img = speckle(img, 700, [hx('#8a9a4a'), hx('#a89a58')], 1.5, 4, seed=93, alpha=90)   # yellowing
    img = speckle(img, 500, [hx('#122c0e'), hx('#9ccb6e')], 1, 3, seed=94, alpha=100)
    img = grade(grain(img, 5, 95), sat=0.74, contrast=1.03)
    save(img, 'leaf.png')

def rock():
    t = 0.42 * fbm(S, 7, 6, 101) + 0.33 * fbm(S, 34, 4, 102) + 0.25 * fbm(S, 110, 3, 103)
    t = np.clip(t * 0.72 + np.round(t * 8) / 8 * 0.28, 0, 1)           # faceted planes
    arr = ramp(t, [(0, '#45423d'), (.38, '#625e56'), (.68, '#7f7a6f'),
                   (.88, '#9a9588'), (1, '#b2ac9e')]).astype(float)
    ys = np.mgrid[0:S, 0:S][0].astype(float)
    strata = 0.95 + 0.08 * np.sin(2 * np.pi * ys * 5 / S + 4 * fbm(S, 4, 3, 104))
    arr = shade_mul(arr, strata)
    moss = smoothstep(0.58, 0.85, fbm(S, 10, 5, 105)) * smoothstep(0.45, 0.75, 1 - t)
    arr = blend_color(arr, moss, hx('#4c6034'), 0.55)
    lichen = smoothstep(0.7, 0.92, fbm(S, 22, 4, 106))
    arr = blend_color(arr, lichen, hx('#a8ad8e'), 0.4)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    img = cracks(img, 120, seed=107, color=(34, 32, 28), alpha=150, steps=(5, 14), step_len=(8, 24))
    img = cracks(img, 70, seed=108, color=(150, 144, 130), alpha=90, steps=(4, 9), step_len=(8, 20))
    img = streaks(img, 1900, [hx('#3c3a34'), hx('#a39d90')], length=(10, 46), width=1,
                  seed=109, alpha=85, angle=72, spread=45)
    img = speckle(img, 5600, [hx('#55524a'), hx('#9d978a'), hx('#6e6a5e')], 0.7, 2.4, seed=110, alpha=140)
    img = grade(grain(img, 6, 111), sat=0.85, contrast=1.05)
    save(img, 'rock.png')

# ---------- built surfaces ----------
def wood(name, base_stops, seed, size=1024, plank_w=256, weather=0.35):
    G = size
    ys, xs = np.mgrid[0:G, 0:G].astype(float)
    grain_n = fbm(G, 110, 3, seed, cells_y=4)
    rings = 0.5 + 0.5 * np.sin(2 * np.pi * (xs % plank_w) / 23.0 + 6 * grain_n
                               + (xs // plank_w) * 2.1)
    fine = fbm(G, 220, 2, seed + 5, cells_y=10)
    t = np.clip(0.42 * grain_n + 0.40 * rings + 0.18 * fine, 0, 1)
    arr = ramp(t, base_stops).astype(float)
    rng = np.random.default_rng(seed + 1)
    plank_tint = rng.uniform(0.84, 1.12, size=G // plank_w)
    arr *= plank_tint[(xs // plank_w).astype(int)][..., None]
    # grey weathered / sun-bleached patches
    grey = smoothstep(0.55, 0.88, fbm(G, 6, 4, seed + 6))
    arr = blend_color(arr, grey, hx('#8d8578'), weather)
    # dark water staining near plank gaps
    gap_dist = np.minimum(xs % plank_w, plank_w - (xs % plank_w))
    arr = shade_mul(arr, 1 - 0.30 * np.exp(-gap_dist / 9.0))
    gap = gap_dist < 3
    joint = np.zeros_like(gap)
    for i in range(G // plank_w):
        jy = (i * (G // 4) + G // 8) % G
        joint |= (xs // plank_w == i) & (np.abs(((ys - jy + G // 2) % G) - G // 2) < 3)
    arr[gap | joint] *= 0.32
    # bevel highlight beside gaps (AO-ish edge light)
    bev = (gap_dist >= 3) & (gap_dist < 7)
    arr[bev] *= 1.13
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    # long grain streaks + cracks along planks
    img = streaks(img, 2400, [hx('#4e3418'), hx('#a67c4a')], length=(30, 130), width=1,
                  seed=seed + 2, alpha=70, angle=90, spread=4)
    img = cracks(img, 34, seed=seed + 3, color=(42, 28, 14), alpha=150,
                 steps=(6, 14), step_len=(14, 34), width=2)
    # knots with concentric rings + grain deflection
    knots = []
    for _ in range(14):
        x = rng.integers(0, G // plank_w) * plank_w + rng.uniform(40, plank_w - 40)
        knots.append((x, rng.random() * G, rng.uniform(0.8, 1.5)))
    def kfn(d, dx, dy):
        for x, y, sc in knots:
            for r, a in [(26, 60), (19, 90), (13, 120), (8, 160), (4, 220)]:
                d.ellipse([x + dx - r * sc, y + dy - r * 1.55 * sc,
                           x + dx + r * sc, y + dy + r * 1.55 * sc],
                          outline=(46, 29, 14, a), width=max(2, int(2.4 * sc)))
            d.ellipse([x + dx - 3.4 * sc, y + dy - 5 * sc, x + dx + 3.4 * sc, y + dy + 5 * sc],
                      fill=(34, 20, 10, 255))
    img = _wrapped(img, kfn)
    # nail heads + rust weep below them
    nails = []
    for i in range(G // plank_w):
        for nx in (26, plank_w - 26):
            for ny in ((i * (G // 4) + G // 8) % G + 26, (i * (G // 4) + G // 8) % G - 26):
                nails.append((i * plank_w + nx, ny % G))
    def nfn(d, dx, dy):
        for x, y in nails:
            d.line([x + dx, y + dy + 5, x + dx + rng.uniform(-2, 2), y + dy + rng.uniform(26, 58)],
                   fill=(112, 62, 34, 80), width=5)
            d.ellipse([x + dx - 5, y + dy - 5, x + dx + 5, y + dy + 5], fill=(52, 48, 46, 255))
            d.ellipse([x + dx - 3, y + dy - 3.4, x + dx + 1, y + dy + 0.4], fill=(128, 124, 118, 255))
    img = _wrapped(img, nfn)
    img = grade(grain(img, 5, seed + 4), sat=0.9, contrast=1.04)
    save(img, name)

def thatch():
    G = 1024
    t = 0.55 * fbm(G, 60, 3, 121, cells_y=6) + 0.45 * fbm(G, 10, 4, 122)
    arr = ramp(t, [(0, '#5d4822'), (.4, '#7d6230'), (.72, '#9c7f42'), (1, '#b89a58')]).astype(float)
    # layered courses: shadow under each 128px course lip, light on its face
    ys = np.mgrid[0:G, 0:G][0].astype(float)
    course = (ys % 128) / 128
    arr = shade_mul(arr, 0.72 + 0.38 * smoothstep(0.0, 0.35, course))
    moss = smoothstep(0.62, 0.9, fbm(G, 8, 4, 123))
    arr = blend_color(arr, moss, hx('#5c6636'), 0.4)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    rng = np.random.default_rng(124)
    cols = [hx('#7d6230'), hx('#a38343'), hx('#c2a35e'), hx('#5d471f'),
            hx('#d3b878'), hx('#8a6f38'), hx('#6e6a3a')]
    items = []
    for _ in range(19000):
        x, y = rng.random() * G, rng.random() * G
        items.append((x, y, rng.uniform(55, 140), rng.uniform(-8, 8),
                      cols[rng.integers(len(cols))], int(rng.uniform(110, 215))))
    def fn(d, dx, dy):
        for x, y, L, lean, c, a in items:
            mx, my = x + lean * 0.4, y + L * 0.55
            d.line([x + dx, y + dy, mx + dx, my + dy],
                   fill=tuple(int(v * 0.72) for v in c) + (a,), width=3)
            d.line([mx + dx, my + dy, x + lean + dx, y + L + dy], fill=c + (a,), width=2)
    img = _wrapped(img, fn)
    # binding ropes across each course
    arr = np.asarray(img).astype(float)
    for k in range(8):
        y0 = k * 128 + 108
        arr[y0:y0 + 5] *= 0.74
        arr[y0 + 5:y0 + 8] *= 1.18
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    img = grade(grain(img, 5, 125), sat=0.9, contrast=1.04)
    save(img, 'thatch.png')

def roof_tile():
    G = 1024
    ys, xs = np.mgrid[0:G, 0:G].astype(float)
    col_w, rows = 128, 8
    phase = (xs % col_w) / col_w
    cyl = np.sin(phase * math.pi) ** 0.75
    row_phase = (ys % (G / rows)) / (G / rows)
    lip = np.clip(1 - row_phase * 6, 0, 1)
    n = 0.6 * fbm(G, 40, 4, 131) + 0.4 * fbm(G, 160, 3, 132)
    t = np.clip(0.10 + 0.80 * cyl + 0.34 * (n - 0.5), 0, 1)
    arr = ramp(t, [(0, '#6e3420'), (.4, '#94492c'), (.72, '#b05f3a'),
                   (.92, '#c67a4c'), (1, '#d69364')]).astype(float)
    rng = np.random.default_rng(133)
    tile_tint = rng.uniform(0.82, 1.14, size=(rows, G // col_w))
    arr *= tile_tint[(ys // (G / rows)).astype(int) % rows,
                     (xs // col_w).astype(int) % (G // col_w)][..., None]
    arr = shade_mul(arr, 1 - 0.5 * lip)                                  # overlap AO
    arr = shade_mul(arr, 0.94 + 0.10 * row_phase)                        # face gradient
    gap = (phase < 0.04) | (phase > 0.96)
    arr[gap] *= 0.42
    # moss + dark algae in valleys, pale lichen on crests
    valley = smoothstep(0.45, 0.15, cyl)
    moss = smoothstep(0.55, 0.85, fbm(G, 14, 4, 134)) * valley
    arr = blend_color(arr, moss, hx('#54663a'), 0.55)
    lich = smoothstep(0.68, 0.92, fbm(G, 30, 4, 135)) * smoothstep(0.6, 0.95, cyl)
    arr = blend_color(arr, lich, hx('#b8b294'), 0.35)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    img = speckle(img, 9000, [hx('#5e2c1a'), hx('#e0a173'), hx('#8a4a2e')],
                  0.8, 2.6, seed=136, alpha=120)
    img = cracks(img, 26, seed=137, color=(70, 36, 20), alpha=140, steps=(4, 9), step_len=(8, 22))
    # chipped tile corners: pale clay flecks near row lips
    img = speckle(img, 240, [hx('#d8b294')], 1.5, 4, seed=138, alpha=170)
    img = grade(grain(img, 5, 139), sat=0.9, contrast=1.04)
    save(img, 'roofTile.png')

def wall_plaster():
    t = 0.5 * fbm(S, 4, 5, 141) + 0.3 * fbm(S, 28, 4, 142) + 0.2 * fbm(S, 110, 3, 143)
    arr = ramp(t, [(0, '#c9ae84'), (.45, '#dec79e'), (.78, '#eedcb8'), (1, '#f7ecd2')]).astype(float)
    stain = smoothstep(0.55, 0.88, fbm(S, 3, 4, 144))
    arr = blend_color(arr, stain, hx('#a8875c'), 0.42)
    damp = smoothstep(0.62, 0.92, fbm(S, 6, 4, 145))
    arr = blend_color(arr, damp, hx('#8a7a5c'), 0.38)
    mould = smoothstep(0.7, 0.95, fbm(S, 16, 4, 146))
    arr = blend_color(arr, mould, hx('#6e7050'), 0.3)
    # faint ghost of brick courses under thin plaster
    ys, xs = np.mgrid[0:S, 0:S].astype(float)
    row = (ys // 84).astype(int); off = (row % 2) * 128
    mortar = ((ys % 84) < 6) | (((xs + off) % 256) < 6)
    ghost = smoothstep(0.58, 0.85, fbm(S, 3, 3, 147))
    arr = blend_color(arr, mortar * ghost, hx('#9a7a5a'), 0.3)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    img = cracks(img, 72, seed=148, color=(120, 96, 66), alpha=130, steps=(6, 16), step_len=(7, 20))
    img = streaks(img, 260, [hx('#a8895e'), hx('#8a7050')], length=(26, 110), width=2,
                  seed=149, alpha=55, angle=90, spread=5)               # rain streaks
    img = speckle(img, 7200, [hx('#b89a6e'), hx('#fff6de'), hx('#cbb287')],
                  0.6, 2, seed=150, alpha=105)
    # pitted holes
    img = speckle(img, 520, [hx('#8a7050')], 1.2, 3, seed=151, alpha=150)
    img = grade(grain(img, 5, 152), sat=0.88, contrast=1.03)
    save(img, 'wallPlaster.png')

def stone():
    ys, xs = np.mgrid[0:S, 0:S].astype(float)
    row = (ys // 128).astype(int); off = (row % 2) * 128
    col = ((xs + off) // 256).astype(int)
    rng = np.random.default_rng(161)
    tint = rng.uniform(0.78, 1.16, size=(8, 8))
    warm = rng.uniform(-8, 10, size=(8, 8))
    n = 0.45 * fbm(S, 10, 5, 162) + 0.35 * fbm(S, 44, 4, 163) + 0.2 * fbm(S, 130, 3, 164)
    arr = ramp(n, [(0, '#4e4b44'), (.45, '#6f6a60'), (.78, '#8d877a'), (1, '#a8a294')]).astype(float)
    arr *= tint[row % 8, col % 8][..., None]
    arr[..., 0] += warm[row % 8, col % 8]
    # per-block face shading: light top, shade bottom (bevel/AO)
    fy = (ys % 128) / 128; fx = ((xs + off) % 256) / 256
    arr = shade_mul(arr, 1.10 - 0.22 * fy)
    arr = shade_mul(arr, 1 - 0.16 * (np.exp(-fx / 0.05) + np.exp(-(1 - fx) / 0.05)))
    mortar_y = (ys % 128) < 10; mortar_x = ((xs + off) % 256) < 10
    mortar_n = 0.6 + 0.4 * fbm(S, 60, 3, 165)
    arr[mortar_y | mortar_x] = np.array([74, 68, 58]) * mortar_n[mortar_y | mortar_x][:, None]
    moss = smoothstep(0.6, 0.88, fbm(S, 12, 4, 166)) * (mortar_y | mortar_x | (fy > 0.8))
    arr = blend_color(arr, moss, hx('#52663a'), 0.6)
    stain = smoothstep(0.62, 0.9, fbm(S, 5, 4, 167))
    arr = blend_color(arr, stain, hx('#5c5648'), 0.4)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    img = cracks(img, 54, seed=168, color=(52, 48, 42), alpha=120, steps=(4, 10), step_len=(7, 18))
    img = speckle(img, 4200, [hx('#45423c'), hx('#b5afa2'), hx('#7d786c')],
                  0.7, 2.4, seed=169, alpha=135)
    img = grade(grain(img, 6, 170), sat=0.85, contrast=1.05)
    save(img, 'stone.png')

def palm_bark():
    """Tiling palm trunk: stacked ring scars + fibrous vertical strands."""
    ys, xs = np.mgrid[0:S, 0:S].astype(float)
    ring_phase = (ys % 128) / 128
    ring_shade = 0.68 + 0.42 * smoothstep(0.05, 0.45, ring_phase) - 0.18 * smoothstep(0.8, 1.0, ring_phase)
    fibre = fbm(S, 90, 3, 171, cells_y=5)
    t = np.clip(0.45 * fbm(S, 12, 4, 172) + 0.55 * fibre, 0, 1)
    arr = ramp(t, [(0, '#4a3a28'), (.4, '#66523a'), (.72, '#7f6a4c'), (1, '#99825e')]).astype(float)
    arr = shade_mul(arr, ring_shade)
    # diamond leaf-scar pattern (offset rows)
    row = (ys // 128).astype(int); off = (row % 2) * 64
    dx = np.abs(((xs + off) % 128) - 64) / 64
    dy = np.abs(ring_phase - 0.5) * 2
    scar = smoothstep(0.85, 0.45, dx + dy * 0.8)
    arr = blend_color(arr, scar, hx('#8f7a56'), 0.27)
    arr = shade_mul(arr, 1 - 0.2 * smoothstep(0.92, 1.0, dx + dy * 0.8))
    moss = smoothstep(0.64, 0.9, fbm(S, 9, 4, 173))
    arr = blend_color(arr, moss, hx('#55663c'), 0.42)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    img = streaks(img, 6800, [hx('#3e3020'), hx('#a38a62'), hx('#6b5638')],
                  length=(18, 60), width=2, seed=174, alpha=110, angle=90, spread=7)
    img = cracks(img, 68, seed=175, color=(40, 30, 18), alpha=130, steps=(5, 11), step_len=(9, 24))
    img = speckle(img, 3400, [hx('#332818'), hx('#b09a70')], 0.7, 2.2, seed=176, alpha=120)
    img = grade(grain(img, 6, 177), sat=0.88, contrast=1.05)
    save(img, 'palmBark.png')

def tree_bark():
    """Tiling broadleaf trunk bark: vertical fissured ridges, grey-brown
    plates, moss in the cracks. Original procedural work."""
    fibre = fbm(S, 64, 4, 181, cells_y=4)
    plates = fbm(S, 18, 4, 182, cells_y=7)
    t = np.clip(0.55 * fibre + 0.45 * plates, 0, 1)
    arr = ramp(t, [(0, '#33261a'), (.4, '#4f3b28'), (.72, '#6b5138'),
                   (1, '#8a6f4e')]).astype(float)
    crack = smoothstep(0.30, 0.12, fibre)
    arr = shade_mul(arr, 1 - 0.45 * crack)
    ridge = smoothstep(0.72, 0.95, fibre)
    arr = blend_color(arr, ridge, hx('#9a7f5c'), 0.35)
    moss = smoothstep(0.62, 0.88, fbm(S, 8, 4, 183, cells_y=3))
    arr = blend_color(arr, moss, hx('#4c5e36'), 0.4)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    img = streaks(img, 5600, [hx('#2c1f14'), hx('#8a6f4e'), hx('#5d4630')],
                  length=(26, 90), width=2, seed=184, alpha=120, angle=90,
                  spread=6)
    img = cracks(img, 78, seed=185, color=(30, 22, 14), alpha=140,
                 steps=(6, 13), step_len=(9, 26))
    img = speckle(img, 3200, [hx('#241a10'), hx('#a38a62')],
                  0.7, 2.2, seed=186, alpha=120)
    img = grade(grain(img, 6, 187), sat=0.85, contrast=1.06)
    save(img, 'treeBark.png')


def distant_hill():
    """Hazy tree-covered hill: canopy blobs under atmospheric haze.
    Top of texture = ridge/haze, bottom = nearer darker canopy."""
    ys, xs = np.mgrid[0:S, 0:S].astype(float)
    canopy = 0.5 * fbm(S, 26, 5, 181) + 0.5 * fbm(S, 90, 4, 182)
    canopy = np.clip(canopy * 0.7 + np.round(canopy * 9) / 9 * 0.3, 0, 1)
    arr = ramp(canopy, [(0, '#2c4a34'), (.45, '#3f6144'), (.75, '#5a7f58'), (1, '#7d9a74')]).astype(float)
    v = ys / S  # 0 top .. 1 bottom
    haze = np.clip(1 - v * 1.25, 0, 1) ** 1.4
    arr = blend_color(arr, haze, hx('#b4ccd2'), 0.72)                   # blue haze at ridge
    arr = shade_mul(arr, 0.82 + 0.28 * v)                               # darker foreground base
    # sunlit canopy patches
    sun = smoothstep(0.6, 0.9, fbm(S, 7, 4, 183))
    arr = blend_color(arr, sun, hx('#8aa868'), 0.32 * (1 - haze))
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    img = speckle(img, 11000, [hx('#24402c'), hx('#6d945e'), hx('#93b47c')],
                  1.2, 3.6, seed=184, alpha=120)
    # a few pale emergent tree crowns
    img = speckle(img, 320, [hx('#b4c494')], 3, 7, seed=185, alpha=90)
    img = img.filter(ImageFilter.GaussianBlur(0.8))
    img = grade(grain(img, 3.5, 186), sat=0.9, contrast=1.02)
    save(img, 'distantHill.png')

# ---------- clothing / small tiling ----------
def fabric(name, stops, seed, size=256, weave=2):
    s = size; ys, xs = np.mgrid[0:s, 0:s].astype(float)
    n = 0.55 * fbm(s, 7, 4, seed) + 0.45 * fbm(s, 40, 3, seed + 3)
    w = ((xs // weave + ys // weave) % 2) * 0.5 + 0.25 * np.sin(2 * np.pi * xs / (weave * 2))
    t = np.clip(0.32 + 0.5 * n + 0.22 * (w - 0.5), 0, 1)
    arr = ramp(t, stops).astype(float)
    # soft fold shading (periodic broad bands)
    fold = 0.96 + 0.06 * np.sin(2 * np.pi * (xs * 3 + ys * 1) / s + 3 * fbm(s, 4, 3, seed + 4))
    arr = shade_mul(arr, fold)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    img = streaks(img, 1400, [hx('#000000'), hx('#ffffff')], length=(8, 30), width=1,
                  seed=seed + 1, alpha=22, angle=90, spread=10)
    img = speckle(img, 900, [hx('#000000'), hx('#ffffff')], 0.5, 1.3, seed=seed + 2, alpha=26)
    save(grain(img, 3.5, seed + 5), name)

def denim():
    s = 512; ys, xs = np.mgrid[0:s, 0:s].astype(float)
    # diagonal twill weave
    twill = 0.5 + 0.5 * np.sin(2 * np.pi * (xs + ys * 0.5) / 5.0)
    n = 0.55 * fbm(s, 8, 4, 191) + 0.45 * fbm(s, 48, 3, 192)
    t = np.clip(0.30 + 0.42 * n + 0.28 * (twill - 0.5), 0, 1)
    arr = ramp(t, [(0, '#2c3e54'), (.45, '#42597a'), (.78, '#5a7396'), (1, '#7c94b2')]).astype(float)
    fade = smoothstep(0.58, 0.9, fbm(s, 5, 4, 193))
    arr = blend_color(arr, fade, hx('#93a9c2'), 0.28)                   # worn fading
    fold = 0.92 + 0.12 * np.sin(2 * np.pi * (xs * 3) / s + 3 * fbm(s, 4, 3, 194))
    arr = shade_mul(arr, fold)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    img = streaks(img, 2600, [hx('#22334a'), hx('#8fa6c0')], length=(6, 22), width=1,
                  seed=195, alpha=60, angle=63, spread=8)
    img = speckle(img, 800, [hx('#1e2c40'), hx('#a8bcd2')], 0.5, 1.4, seed=196, alpha=60)
    save(grade(grain(img, 4, 197), sat=0.92, contrast=1.03), 'denim.png')

def skin_tex():
    s = 512
    t = 0.5 * fbm(s, 5, 5, 201) + 0.3 * fbm(s, 30, 4, 202) + 0.2 * fbm(s, 110, 3, 203)
    arr = ramp(t, [(0, '#bfb2a6'), (.45, '#d3c6b8'), (.78, '#e2d6c8'), (1, '#eee2d4')]).astype(float)  # neutral: engine tints true tone
    blush = smoothstep(0.6, 0.9, fbm(s, 7, 4, 204))
    arr = blend_color(arr, blush, hx('#d8a58e'), 0.30)                  # blood-flow mottling
    vein = smoothstep(0.72, 0.95, fbm(s, 14, 4, 205))
    arr = blend_color(arr, vein, hx('#b8a8a4'), 0.24)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    img = speckle(img, 5200, [hx('#c9b8a8'), hx('#fbf4ea'), hx('#d8c4b2')],
                  0.5, 1.5, seed=206, alpha=80)                         # pores
    img = speckle(img, 220, [hx('#a89078')], 0.8, 1.8, seed=207, alpha=80)  # freckle-ish
    img = cracks(img, 26, seed=208, color=(178, 160, 146), alpha=55,
                 steps=(5, 11), step_len=(8, 20))                       # fine creases
    save(grain(img, 3.5, 209), 'skin.png')

def hair_tex():
    s = 512; ys, xs = np.mgrid[0:s, 0:s].astype(float)
    flow = fbm(s, 16, 3, 211, cells_y=3)
    strand = 0.5 + 0.5 * np.sin(2 * np.pi * xs * 64 / s + 7 * flow)
    strand2 = 0.5 + 0.5 * np.sin(2 * np.pi * xs * 23 / s + 5 * fbm(s, 8, 3, 212, cells_y=2))
    t = np.clip(0.26 + 0.42 * strand + 0.24 * strand2
                + 0.3 * (fbm(s, 30, 3, 213, cells_y=3) - 0.5), 0, 1)
    arr = ramp(t, [(0, '#232326'), (.45, '#4c4c50'), (.78, '#7e7e84'), (1, '#acacb2')]).astype(float)
    # root (top of texture = crown) darker, tips lighter; the
    # anisotropic shader highlight replaces the old baked sheen band
    arr = shade_mul(arr, 0.68 + 0.42 * (ys / s))
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    img = streaks(img, 5200, [hx('#262628'), hx('#c6c6ca'), hx('#747478')],
                  length=(40, 150), width=1, seed=214, alpha=95, angle=90, spread=5)
    img = streaks(img, 500, [hx('#e2e2e6')], length=(30, 90), width=1,
                  seed=215, alpha=70, angle=90, spread=4)               # flyaway highlights
    save(grain(img, 4, 216), 'hair.png')

def stripes():
    s = 256; ys, xs = np.mgrid[0:s, 0:s].astype(float)
    band = ((xs // 32) % 2).astype(float)
    n = 0.6 * fbm(s, 8, 4, 221) + 0.4 * fbm(s, 60, 3, 222)
    weave = 0.5 + 0.5 * np.sin(2 * np.pi * ys / 4)
    t = np.clip(0.24 + 0.62 * band + 0.16 * (n - 0.5) + 0.07 * (weave - 0.5), 0, 1)
    t[(xs % 32) < 3] = 0.10
    arr = ramp(t, [(0, '#8e8e92'), (.5, '#c9c9cc'), (1, '#f4f4f4')]).astype(float)
    fold = 0.93 + 0.1 * np.sin(2 * np.pi * xs * 2 / s + 2 * fbm(s, 3, 3, 223))
    img = Image.fromarray(np.clip(shade_mul(arr, fold), 0, 255).astype(np.uint8))
    save(grain(img, 3.5, 224), 'stripes.png')

def crate():
    s = 512
    ys, xs = np.mgrid[0:s, 0:s].astype(float)
    grain_n = fbm(s, 80, 3, 231, cells_y=4)
    rings = 0.5 + 0.5 * np.sin(2 * np.pi * ys / 19.0 + 5 * fbm(s, 3, 3, 232, cells_y=60))
    t = np.clip(0.5 * grain_n + 0.5 * rings, 0, 1)
    arr = ramp(t, [(0, '#6e4e2c'), (.5, '#91683c'), (1, '#b0824e')]).astype(float)
    slat = (ys % 128) / 128
    arr = shade_mul(arr, 0.86 + 0.2 * slat)
    arr[(ys % 128) < 4] *= 0.38
    grey = smoothstep(0.58, 0.9, fbm(s, 5, 4, 233))
    arr = blend_color(arr, grey, hx('#8d8272'), 0.35)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    d = ImageDraw.Draw(img, 'RGBA')
    frame = hx('#7d5830'); dark = hx('#453016'); lite = hx('#a67c46')
    d.polygon([(56, 456), (456, 56), (512, 56), (512, 112), (112, 512), (56, 512)], fill=hx('#866034'))
    d.line([56, 456, 456, 56], fill=dark, width=5); d.line([112, 512, 512, 112], fill=dark, width=5)
    for (x0, y0, x1, y1) in [(0, 0, 512, 58), (0, 454, 512, 512), (0, 0, 58, 512), (454, 0, 512, 512)]:
        d.rectangle([x0, y0, x1, y1], fill=frame)
        d.rectangle([x0, y0, x1, y1], outline=dark, width=5)
    d.line([0, 7, 512, 7], fill=lite, width=5); d.line([7, 0, 7, 512], fill=lite, width=5)
    d.line([0, 505, 512, 505], fill=dark, width=5); d.line([505, 0, 505, 512], fill=dark, width=5)
    rng = np.random.default_rng(234)
    for _ in range(260):
        x, y = rng.random() * 512, rng.random() * 512
        if x < 58 or x > 454 or y < 58 or y > 454:
            d.line([x, y, x + rng.uniform(20, 70), y + rng.uniform(-3, 3)],
                   fill=(96, 66, 34, 160), width=2)
    # stencilled marking (original text) with worn paint
    try:
        font = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf', 54)
        font2 = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf', 30)
        d.text((118, 196), 'N ZONE', font=font, fill=(52, 44, 36, 185))
        d.text((122, 262), 'SUPPLY  07', font=font2, fill=(52, 44, 36, 150))
    except Exception:
        pass
    for nx, ny in [(29, 29), (483, 29), (29, 483), (483, 483), (256, 29), (256, 483), (29, 256), (483, 256)]:
        d.ellipse([nx - 7, ny - 7, nx + 7, ny + 7], fill=(54, 50, 46), outline=(28, 26, 24), width=2)
        d.ellipse([nx - 4, ny - 4.6, nx + 1, ny - 0.4], fill=(132, 128, 120))
    img = speckle(img, 900, [hx('#4e371c'), hx('#c2985f')], 0.8, 2.4, seed=235, alpha=100)
    img = cracks(img, 16, seed=236, color=(58, 40, 20), alpha=130, steps=(4, 9), step_len=(10, 26), width=2)
    save(grade(grain(img, 5, 237), sat=0.9, contrast=1.04), 'crate.png')

def metal():
    s = 256
    t = 0.45 * fbm(s, 8, 5, 241) + 0.35 * fbm(s, 90, 3, 242, cells_y=7) + 0.2 * fbm(s, 160, 2, 243)
    arr = ramp(t, [(0, '#22252a'), (.45, '#343a42'), (.78, '#4c545e'), (1, '#666f7a')]).astype(float)
    rust = smoothstep(0.68, 0.92, fbm(s, 18, 4, 244))
    arr = blend_color(arr, rust, hx('#6e4a30'), 0.5)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    img = streaks(img, 700, [hx('#181b1f'), hx('#78828e')], length=(30, 150), width=1,
                  seed=245, alpha=42, angle=0, spread=3)                # brushed grain
    img = streaks(img, 90, [hx('#9aa4ae'), hx('#14161a')], length=(16, 90), width=1,
                  seed=246, alpha=110, angle=0, spread=26)              # scratches
    img = speckle(img, 1100, [hx('#1a1d21'), hx('#7a828d'), hx('#7d5636')],
                  0.6, 2, seed=247, alpha=85)
    save(grade(grain(img, 4.5, 248), sat=0.85, contrast=1.05), 'metal.png')

def glass():
    s = 256; ys, xs = np.mgrid[0:s, 0:s].astype(float)
    t = np.clip(0.58 - 0.38 * (ys / s) + 0.3 * (fbm(s, 4, 4, 251) - 0.5)
                + 0.14 * (fbm(s, 26, 3, 252) - 0.5), 0, 1)
    arr = ramp(t, [(0, '#1c2c38'), (.55, '#38566a'), (1, '#6a8a9c')]).astype(float)
    diag = (xs + ys) % 128
    streak = np.exp(-((diag - 40) ** 2) / (2 * 9 ** 2)) + 0.6 * np.exp(-((diag - 78) ** 2) / (2 * 5 ** 2))
    arr += streak[..., None] * np.array([54, 64, 68])
    dirt_m = smoothstep(0.62, 0.9, fbm(s, 9, 4, 253))
    arr = blend_color(arr, dirt_m, hx('#5c6658'), 0.32)                 # grime film
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    d = ImageDraw.Draw(img, 'RGBA')
    # rain spots / dust
    rng = np.random.default_rng(254)
    for _ in range(170):
        x, y, r = rng.random() * s, rng.random() * s, rng.uniform(0.8, 2.6)
        d.ellipse([x - r, y - r, x + r, y + r], fill=(190, 205, 210, int(rng.uniform(18, 55))))
    # Thin inset border only: house geometry already builds real
    # frames + cross mullions, the painted cross doubled them.
    d.rectangle([0, 0, 255, 255], outline=(16, 24, 30), width=5)
    d.line([4, 4, 252, 4], fill=(110, 130, 142), width=2)
    save(grain(img, 3.5, 255), 'glass.png')

def vehicle_glass():
    """Dedicated vehicle glass 512x256 (v1.5.0): reflective
    blue-grey, bright sky band up top, dark interior below,
    diagonal reflection streaks, NO window frame/mullions.
    One shared material for every vehicle in MapBuilder."""
    W, H = 512, 256
    ys, xs = np.mgrid[0:H, 0:W].astype(float)
    v = ys / H  # 0 top (sky) .. 1 bottom (interior)
    t = np.clip(0.92 - 0.78 * v + 0.16 * (fbm((H, W), 5, 4, 257, cells_y=3) - 0.5), 0, 1)
    arr = ramp(t, [(0, '#16222c'), (.42, '#33505f'), (.72, '#6d93a8'),
                   (1, '#b9d4e2')]).astype(float)
    # horizon reflection band (bright line where sky meets ground)
    band = np.exp(-((v - 0.38) ** 2) / (2 * 0.045 ** 2))
    arr += band[..., None] * np.array([28, 33, 35])
    # diagonal sky streaks
    diag = (xs * 0.72 + ys) % 190
    streak = np.exp(-((diag - 55) ** 2) / (2 * 13 ** 2)) \
        + 0.65 * np.exp(-((diag - 118) ** 2) / (2 * 7 ** 2))
    arr += (streak * (1 - v * 0.55))[..., None] * np.array([30, 36, 39])
    # faint dust/grime low down
    grime = smoothstep(0.55, 0.95, v) * smoothstep(0.55, 0.9, fbm((H, W), 9, 4, 258, cells_y=5))
    arr = blend_color(arr, grime, hx('#4c5548'), 0.30)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    d = ImageDraw.Draw(img, 'RGBA')
    rng = np.random.default_rng(259)
    for _ in range(130):  # dust spots
        x, y, r = rng.random() * W, rng.random() * H, rng.uniform(0.8, 2.4)
        d.ellipse([x - r, y - r, x + r, y + r],
                  fill=(200, 216, 222, int(rng.uniform(14, 42))))
    save(grain(img, 3.0, 260), 'vehicleGlass.png')

# ---------- alpha sprites / cards / decals ----------
def frond():
    W, H = 512, 256; SS = 2
    img = Image.new('RGBA', (W * SS, H * SS), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
    rng = np.random.default_rng(261)
    def stem_y(x): return (H * 0.42 + 58 * (x / W) ** 2) * SS
    pts = [(x * SS, stem_y(x)) for x in range(0, W, 8)]
    d.line(pts, fill=(66, 86, 34, 255), width=8 * SS)
    greens = [(30, 66, 28), (38, 82, 34), (48, 96, 40), (60, 112, 46),
              (42, 86, 42), (72, 126, 56), (56, 104, 50), (88, 134, 64)]
    dry = [(140, 132, 74), (122, 114, 60)]
    for i in range(118):
        f = i / 117; x = 10 + f * (W - 30); y = stem_y(x) / SS
        L = (138 * math.sin(math.pi * (0.10 + 0.82 * f)) + 22) * (1 - 0.28 * f)
        for side in (-1, 1):
            ang = math.radians(side * rng.uniform(46, 64) - 8)
            p = [(x, y)]; cxp, cyp = x, y; a = ang
            for seg in range(4):
                step = L / 4; cxp += step * math.cos(a); cyp += step * math.sin(a)
                p.append((cxp, cyp)); a += math.radians(side * 11)
            c = dry[rng.integers(2)] if rng.random() < 0.07 else greens[rng.integers(len(greens))]
            wdt = max(2.2, 5.2 * (1 - f * 0.5))
            for k in range(len(p) - 1):
                shade = 0.78 + 0.11 * k
                cc = tuple(min(255, int(v * shade)) for v in c)
                d.line([p[k][0] * SS, p[k][1] * SS, p[k + 1][0] * SS, p[k + 1][1] * SS],
                       fill=cc + (255,), width=max(1, int(wdt * SS * (1 - k * 0.22))))
            # pale midrib highlight
            d.line([(px * SS, py * SS - SS) for px, py in p],
                   fill=tuple(min(255, int(v * 1.45 + 18)) for v in c) + (110,), width=SS)
    d.line(pts, fill=(92, 116, 48, 255), width=3 * SS)
    d.line([(x, y - 2 * SS) for x, y in pts], fill=(130, 152, 76, 160), width=SS)
    img = img.resize((W, H), Image.LANCZOS)
    save(coverage_dilate(img), 'frond.png')

def grass_tuft():
    s = 256; SS = 2
    img = Image.new('RGBA', (s * SS, s * SS), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
    rng = np.random.default_rng(271)
    greens = [(44, 90, 38), (60, 112, 48), (76, 132, 58), (96, 150, 70),
              (38, 76, 36), (112, 166, 82)]
    dry = [(156, 140, 80), (134, 120, 66), (172, 154, 92)]
    # dark soil mound at base
    d.ellipse([(s/2 - 62) * SS, (s - 26) * SS, (s/2 + 62) * SS, (s + 8) * SS],
              fill=(52, 42, 28, 190))
    for _ in range(170):
        bx = s / 2 + rng.normal(0, 40); by = s - rng.uniform(2, 16)
        h = rng.uniform(90, 232) * (1 - abs(bx - s / 2) / 300)
        lean = (bx - s / 2) * rng.uniform(0.55, 1.25) + rng.uniform(-20, 20)
        c = dry[rng.integers(3)] if rng.random() < 0.16 else greens[rng.integers(len(greens))]
        tip = (bx + lean, by - h)
        mid = (bx + lean * 0.32, by - h * 0.55); wdt = rng.uniform(2.6, 5.0)
        dark = tuple(int(v * 0.6) for v in c)
        poly = [(bx - wdt, by), (mid[0] - wdt * 0.45, mid[1]), tip,
                (mid[0] + wdt * 0.45, mid[1]), (bx + wdt, by)]
        d.polygon([(x * SS, y * SS) for x, y in poly], fill=c + (255,))
        d.line([bx * SS, by * SS, mid[0] * SS, mid[1] * SS], fill=dark + (200,),
               width=max(1, int(wdt * 0.7 * SS)))
        if rng.random() < 0.10:  # seed head
            for k in range(6):
                a = rng.uniform(-0.7, 0.7)
                d.line([tip[0] * SS, tip[1] * SS,
                        (tip[0] + math.sin(a) * 13) * SS, (tip[1] - math.cos(a) * 13) * SS],
                       fill=(186, 168, 104, 235), width=max(1, SS))
    img = img.resize((s, s), Image.LANCZOS)
    save(coverage_dilate(img), 'grassTuft.png')

def bush():
    s = 256; SS = 2
    img = Image.new('RGBA', (s * SS, s * SS), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
    rng = np.random.default_rng(281)
    blobs = [(128, 140, 94), (72, 164, 58), (184, 164, 58), (98, 102, 56),
             (160, 98, 54), (128, 178, 68), (52, 128, 40), (206, 126, 40)]
    for (x, y, r) in blobs:
        d.ellipse([(x - r) * SS, (y - r * 0.82) * SS, (x + r) * SS, (y + r * 0.82) * SS],
                  fill=(28, 68, 26, 255))
    greens = [(32, 68, 30), (42, 86, 38), (56, 102, 46), (72, 122, 56),
              (24, 52, 26), (84, 138, 66), (62, 108, 58)]
    def inside(x, y, m=0.94):
        return any(((x - bx) / r) ** 2 + ((y - by) / (r * 0.82)) ** 2 < m for bx, by, r in blobs)
    placed = 0
    while placed < 2400:
        x, y = rng.uniform(4, 252), rng.uniform(14, 246)
        if not inside(x, y): continue
        L = rng.uniform(11, 27); Wd = L * rng.uniform(0.38, 0.5); ang = rng.uniform(0, 2 * math.pi)
        light = np.clip(1.22 - y / 230, 0.42, 1.18) * rng.uniform(0.8, 1.2)
        base = greens[rng.integers(len(greens))]
        c = tuple(min(255, int(v * light)) for v in base)
        d.polygon([(px * SS, py * SS) for px, py in leaf_poly(x, y, L, Wd, ang)], fill=c + (255,))
        if placed % 3 == 0:  # vein on some leaves
            ca, sa = math.cos(ang), math.sin(ang)
            vein = tuple(min(255, int(v * 1.35 + 12)) for v in c)
            d.line([(x - ca * L * 0.42) * SS, (y - sa * L * 0.42) * SS,
                    (x + ca * L * 0.44) * SS, (y + sa * L * 0.44) * SS],
                   fill=vein + (130,), width=max(1, SS))
        placed += 1
    for _ in range(18):
        x, y = rng.uniform(26, 230), rng.uniform(44, 224)
        if inside(x, y, 0.8):
            r = rng.uniform(2.2, 3.6)
            d.ellipse([(x - r) * SS, (y - r) * SS, (x + r) * SS, (y + r) * SS],
                      fill=(188, 78, 64, 255))
            d.ellipse([(x - r * 0.4) * SS, (y - r * 0.6) * SS, (x + r * 0.2) * SS, (y - r * 0.1) * SS],
                      fill=(232, 150, 132, 255))
    img = img.resize((s, s), Image.LANCZOS)
    save(coverage_dilate(img), 'bush.png')

def foliage_card():
    """Alpha leaf-cluster card (512) for tree canopies: irregular silhouette,
    dark interior, lit outer leaves with veins."""
    s = 512; SS = 2
    img = Image.new('RGBA', (s * SS, s * SS), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
    rng = np.random.default_rng(291)
    blobs = [(256, 262, 196), (138, 300, 118), (378, 296, 122), (188, 158, 112),
             (330, 150, 108), (256, 372, 128), (96, 206, 84), (420, 200, 86)]
    for (x, y, r) in blobs:
        d.ellipse([(x - r) * SS, (y - r * 0.88) * SS, (x + r) * SS, (y + r * 0.88) * SS],
                  fill=(22, 54, 20, 255))
    greens = [(30, 64, 28), (40, 82, 36), (52, 100, 44), (66, 118, 52),
              (24, 52, 26), (78, 132, 62), (60, 108, 58), (94, 146, 74)]
    def depth(x, y):
        return min(((x - bx) / r) ** 2 + ((y - by) / (r * 0.88)) ** 2 for bx, by, r in blobs)
    placed = 0
    while placed < 7600:
        x, y = rng.uniform(6, 506), rng.uniform(10, 502)
        dep = depth(x, y)
        if dep > 0.96: continue
        L = rng.uniform(14, 36); Wd = L * rng.uniform(0.36, 0.5); ang = rng.uniform(0, 2 * math.pi)
        light = (0.5 + 0.62 * dep) * np.clip(1.18 - y / 560, 0.55, 1.15) * rng.uniform(0.82, 1.18)
        base = greens[rng.integers(len(greens))]
        c = tuple(min(255, int(v * light)) for v in base)
        d.polygon([(px * SS, py * SS) for px, py in leaf_poly(x, y, L, Wd, ang)], fill=c + (255,))
        if placed % 2 == 0:
            ca, sa = math.cos(ang), math.sin(ang)
            vein = tuple(min(255, int(v * 1.35 + 12)) for v in c)
            d.line([(x - ca * L * 0.42) * SS, (y - sa * L * 0.42) * SS,
                    (x + ca * L * 0.45) * SS, (y + sa * L * 0.45) * SS],
                   fill=vein + (120,), width=max(1, SS))
        placed += 1
    # sun-kissed rim leaves on top edge
    for _ in range(420):
        x, y = rng.uniform(40, 472), rng.uniform(30, 220)
        if depth(x, y) > 0.98 or depth(x, y) < 0.35: continue
        L = rng.uniform(16, 34); ang = rng.uniform(0, 2 * math.pi)
        c = (112, 162, 82) if rng.random() < 0.6 else (90, 144, 70)
        d.polygon([(px * SS, py * SS) for px, py in leaf_poly(x, y, L, L * 0.42, ang)],
                  fill=c + (235,))
    img = img.resize((s, s), Image.LANCZOS)
    save(coverage_dilate(img), 'foliageCard.png')

def cloud():
    """Soft alpha cumulus 512x256: white sunlit tops, blue-grey flat-ish base."""
    W, H = 512, 256
    ys, xs = np.mgrid[0:H, 0:W].astype(float)
    rng = np.random.default_rng(301)
    density = np.zeros((H, W))
    # main puffs along a base line, taller in the middle
    for i in range(72):
        f = rng.random()
        cx = 45 + f * (W - 90)
        top_bias = math.sin(f * math.pi) ** 0.7
        cy = H * 0.68 - rng.uniform(0, 118) * top_bias - rng.uniform(0, 26)
        rx = rng.uniform(24, 68) * (0.7 + 0.5 * top_bias)
        ry = rx * rng.uniform(0.52, 0.78)
        density += np.exp(-(((xs - cx) / rx) ** 2 + ((ys - cy) / ry) ** 2) * 1.9) \
            * rng.uniform(0.45, 0.95)
    detail = fbm((H, W), 18, 6, 302, cells_y=9)
    density *= 0.45 + 0.95 * detail
    # soften (not flatten) the base: v1.4 clouds had a ruler-flat
    # bottom edge that read as a rectangle
    base_cut = smoothstep(1.02, 0.72, ys / H + (detail - 0.5) * 0.20)
    density *= 0.48 + 0.52 * base_cut
    # fade to zero at all borders, wide feather
    win = (smoothstep(0, 96, xs) * smoothstep(W, W - 96, xs)
           * smoothstep(0, 58, ys) * smoothstep(H, H - 52, ys))
    alpha = smoothstep(0.16, 1.12, density) * win
    # shading: lit by height + density; warm-white top, cool grey-blue base
    v = ys / H
    shade = np.clip(1.08 - 0.60 * v + 0.30 * (detail - 0.5)
                    + 0.22 * smoothstep(0.3, 0.95, density), 0, 1.15)
    top = np.array([255, 253, 248], float); base = np.array([206, 216, 230], float)
    m = np.clip(v * 1.25 - 0.12, 0, 1)[..., None]
    col = (top * (1 - m) + base * m) * shade[..., None]
    arr = np.zeros((H, W, 4))
    arr[..., :3] = np.clip(col, 0, 255)
    arr[..., 3] = alpha * 255
    save(Image.fromarray(arr.astype(np.uint8), 'RGBA'), 'cloud.png')

def cloud_shadow():
    """Very soft dark blotch alpha (256) for drifting cloud shadows."""
    s = 256
    ys, xs = np.mgrid[0:s, 0:s].astype(float)
    r = np.sqrt(((xs - 127.5) / 124) ** 2 + ((ys - 127.5) / 104) ** 2)
    blob = np.clip(1 - r, 0, 1) ** 1.7
    blob *= 0.65 + 0.5 * fbm(s, 5, 4, 311)
    arr = np.zeros((s, s, 4), dtype=np.uint8)
    arr[..., 0], arr[..., 1], arr[..., 2] = 18, 26, 30
    arr[..., 3] = np.clip(blob * 150, 0, 255).astype(np.uint8)
    save(Image.fromarray(arr, 'RGBA'), 'cloudShadow.png')

def ground_patch():
    """Alpha irregular dry-grass / bare-earth patch decal (512), feathered edge."""
    s = 512
    ys, xs = np.mgrid[0:s, 0:s].astype(float)
    r = np.sqrt(((xs - 255.5) / 248) ** 2 + ((ys - 255.5) / 248) ** 2)
    edge_noise = fbm(s, 7, 5, 321)
    alpha = smoothstep(1.02, 0.72, r + (edge_noise - 0.5) * 0.55)
    alpha *= 0.75 + 0.35 * fbm(s, 26, 4, 322)
    alpha = np.clip(alpha, 0, 1)
    t = 0.45 * fbm(s, 12, 4, 323) + 0.55 * fbm(s, 60, 3, 324)
    arr = ramp(t, [(0, '#5c4c2e'), (.38, '#77643c'), (.68, '#94824e'), (1, '#b09c62')]).astype(float)
    bare = smoothstep(0.58, 0.88, fbm(s, 6, 4, 325))
    arr = blend_color(arr, bare, hx('#5d4630'), 0.55)
    green = smoothstep(0.62, 0.9, fbm(s, 9, 4, 326))
    arr = blend_color(arr, green, hx('#5c7038'), 0.45)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    img = streaks(img, 4200, [hx('#8a7a44'), hx('#a8945c'), hx('#6e6136')],
                  length=(9, 26), width=2, seed=327, alpha=150, angle=0, spread=180)
    img = blades(img, 2600, [hx('#7d8a44'), hx('#97a052'), hx('#b3a468')],
                 length=(10, 24), seed=328, alpha=200, width=2)
    img = pebbles(img, 90, seed=329, rmin=2, rmax=5.5)
    img = speckle(img, 1400, [hx('#4c3a24'), hx('#c2ae78')], 0.8, 2.4, seed=330, alpha=130)
    img = grade(grain(img, 5, 331), sat=0.9, contrast=1.03)
    out = np.zeros((s, s, 4), dtype=np.uint8)
    out[..., :3] = np.asarray(img)
    out[..., 3] = (alpha * 255).astype(np.uint8)
    save(Image.fromarray(out, 'RGBA'), 'groundPatch.png')

def path_edge():
    """Alpha dirt-edge strip 512x256. ORIENTATION: dirt fills the BOTTOM of
    the image (PNG bottom = v=0 side); irregular feathered edge at top with
    grass blades poking through. Tileable along x (edge noise is periodic)."""
    W, H = 512, 256
    ys, xs = np.mgrid[0:H, 0:W].astype(float)
    # periodic 1-D edge profile from fbm row
    prof = fbm((8, W), 7, 4, 341, cells_y=2)[3]
    prof2 = fbm((8, W), 26, 3, 342, cells_y=2)[3]
    edge_y = H * 0.34 + (prof - 0.5) * 74 + (prof2 - 0.5) * 30
    dist = ys - edge_y[None, :]                       # >0 inside dirt
    alpha = smoothstep(-16, 26, dist)
    alpha *= 0.82 + 0.3 * fbm((H, W), 30, 3, 343, cells_y=15)
    alpha = np.clip(alpha, 0, 1)
    t = 0.45 * fbm((H, W), 10, 4, 344, cells_y=5) + 0.55 * fbm((H, W), 60, 3, 345, cells_y=30)
    arr = ramp(t, [(0, '#4c3824'), (.4, '#654a30'), (.72, '#7f5f3e'), (1, '#997550')]).astype(float)
    # darker damp line right at the edge, pale dust deeper in
    arr = blend_color(arr, np.exp(-np.abs(dist) / 15.0), hx('#3e2d1c'), 0.45)
    arr = blend_color(arr, smoothstep(40, 130, dist), hx('#a8895e'), 0.3)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    # detail drawn on square-ish canvas then cropped (wrap in x preserved by
    # drawing items twice offset by W)
    ov = Image.new('RGBA', (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
    rng = np.random.default_rng(346)
    for _ in range(150):  # pebbles, denser near edge
        x = rng.random() * W
        ey = H * 0.34 + (prof[int(x) % W] - 0.5) * 74
        y = ey + rng.normal(26, 42)
        if y < 2 or y > H - 4: continue
        rx = rng.uniform(2.2, 6); ry = rx * 0.7
        c = hx(['#8d8578', '#7a7264', '#9c9484'][rng.integers(3)])
        for dx in (-W, 0, W):
            d.ellipse([x + dx - rx, y - ry + 2, x + dx + rx, y + ry + 2], fill=(28, 22, 16, 110))
            d.ellipse([x + dx - rx, y - ry, x + dx + rx, y + ry], fill=c + (255,))
            d.ellipse([x + dx - rx * 0.5, y - ry * 0.7, x + dx + rx * 0.2, y],
                      fill=tuple(min(255, int(v * 1.3 + 14)) for v in c) + (160,))
    for _ in range(2600):  # grit
        x, y = rng.random() * W, rng.random() * H
        c = [hx('#3a2a1a'), hx('#977950'), hx('#b08d5e')][rng.integers(3)]
        r = rng.uniform(0.7, 2.2)
        for dx in (-W, 0, W):
            d.ellipse([x + dx - r, y - r, x + dx + r, y + r], fill=c + (150,))
    # grass blades poking through the edge (drawn into colour; alpha boosted below)
    blade_alpha = np.zeros((H, W))
    greens = [hx('#546e32'), hx('#6d8a40'), hx('#869a4e'), hx('#a89a5c')]
    for _ in range(620):
        x = rng.random() * W
        ey = H * 0.34 + (prof[int(x) % W] - 0.5) * 74 + (prof2[int(x) % W] - 0.5) * 30
        y = ey + rng.normal(4, 15)
        L = rng.uniform(13, 34); bend = rng.uniform(-9, 9)
        c = greens[rng.integers(len(greens))]
        for dx in (-W, 0, W):
            d.line([x + dx, y, x + bend * 0.3 + dx, y - L * 0.55],
                   fill=tuple(int(v * 0.65) for v in c) + (255,), width=3)
            d.line([x + bend * 0.3 + dx, y - L * 0.55, x + bend + dx, y - L],
                   fill=c + (255,), width=2)
    img = Image.alpha_composite(img.convert('RGBA'), ov).convert('RGB')
    img = grade(grain(img, 5, 347), sat=0.9, contrast=1.03)
    # blades must be opaque: take alpha from overlay where blade-green drawn
    ov_a = np.asarray(ov)[..., 3].astype(float) / 255
    # only boost alpha in the edge band (above dirt) where blades live
    band = smoothstep(46, 6, dist)
    alpha = np.clip(np.maximum(alpha, ov_a * band), 0, 1)
    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., :3] = np.asarray(img)
    out[..., 3] = (alpha * 255).astype(np.uint8)
    save(Image.fromarray(out, 'RGBA'), 'pathEdge.png')

def blob_shadow():
    s = 128; ys, xs = np.mgrid[0:s, 0:s].astype(float)
    r = np.sqrt(((xs - 63.5) / 62) ** 2 + ((ys - 63.5) / 62) ** 2)
    a = np.clip(1 - r, 0, 1) ** 1.6 * 200
    arr = np.zeros((s, s, 4), dtype=np.uint8); arr[..., 3] = a.astype(np.uint8)
    save(Image.fromarray(arr, 'RGBA'), 'blobShadow.png')

def sun_glow():
    s = 256; ys, xs = np.mgrid[0:s, 0:s].astype(float)
    r = np.sqrt(((xs - 127.5) / 126) ** 2 + ((ys - 127.5) / 126) ** 2)
    core = np.clip(1 - r * 2.6, 0, 1) ** 1.5
    halo = np.clip(1 - r, 0, 1) ** 2.4
    arr = np.zeros((s, s, 4), dtype=float)
    arr[..., 0] = 255; arr[..., 1] = 205 + 42 * core; arr[..., 2] = 130 + 105 * core
    arr[..., 3] = np.clip(halo * 190 + core * 120, 0, 255)
    save(Image.fromarray(arr.astype(np.uint8), 'RGBA'), 'sunGlow.png')

def sky():
    # 1024x1024 gradient dome texture. Orientation preserved from v1.1.0:
    # top row (v=1) = zenith, bottom row (v=0) = warm hazy horizon.
    W = H = 1024
    stops = [(0.0, '#3a6cb4'), (0.30, '#578fd0'), (0.55, '#86b6e2'),
             (0.74, '#b2d4ec'), (0.87, '#dcebf0'), (0.95, '#f2e4c4'), (1.0, '#f7d6a6')]
    t = np.linspace(0, 1, H)[:, None] * np.ones((1, W))
    arr = ramp(t, stops).astype(float)
    # subtle horizontal haze banding + faint high cirrus wisps (periodic in x)
    ys, xs = np.mgrid[0:H, 0:W].astype(float)
    haze = np.exp(-((ys / H - 0.90) ** 2) / (2 * 0.045 ** 2))
    arr = blend_color(arr, haze, hx('#f4e6c8'), 0.35)
    cirrus = smoothstep(0.62, 0.92, fbm((H, W), 5, 4, 351, cells_y=16)) \
        * smoothstep(0.05, 0.3, ys / H) * smoothstep(0.62, 0.42, ys / H)
    arr = blend_color(arr, cirrus, hx('#ffffff'), 0.20)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    save(img, 'sky.png')

# ---------- clothing / gear detail (neutral, tintable) ----------
def _cloth_base(s, seed, tone=172, weave=3):
    ys, xs = np.mgrid[0:s, 0:s].astype(float)
    n = 0.55 * fbm(s, 7, 4, seed) + 0.45 * fbm(s, 42, 3, seed + 1)
    w = ((xs // weave + ys // weave) % 2) * 0.5
    t = np.clip(0.30 + 0.52 * n + 0.18 * (w - 0.5), 0, 1)
    lo = tone * 0.62; hi = min(255, tone * 1.16)
    arr = ramp(t, [(0, '#%02x%02x%02x' % ((int(lo),) * 3)),
                   (1, '#%02x%02x%02x' % ((int(hi),) * 3))]).astype(float)
    # no baked cylindrical form shading (double-shades vs the sun);
    # occlusion + fold bands only, stronger for distance read
    fold = 0.90 + 0.16 * np.sin(2 * np.pi * xs * 5 / s + 4 * fbm(s, 4, 3, seed + 2, cells_y=2))
    arr = shade_mul(arr, fold)
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))

def _stitch(d, pts, color=(90, 90, 92, 220), width=2, dash=9, gap=6):
    for (x1, y1), (x2, y2) in zip(pts, pts[1:]):
        L = math.hypot(x2 - x1, y2 - y1); steps = max(1, int(L // (dash + gap)))
        for k in range(steps + 1):
            f0 = k * (dash + gap) / max(L, 1); f1 = min(1, f0 + dash / max(L, 1))
            d.line([x1 + (x2 - x1) * f0, y1 + (y2 - y1) * f0,
                    x1 + (x2 - x1) * f1, y1 + (y2 - y1) * f1], fill=color, width=width)

def _wrinkles(img, n, seed, region=(0, 0, 512, 512), alpha=46):
    rng = np.random.default_rng(seed)
    ov = Image.new('RGBA', img.size, (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
    x0, y0, x1, y1 = region
    for _ in range(n):
        x, y = rng.uniform(x0, x1), rng.uniform(y0, y1)
        L = rng.uniform(30, 110); ang = rng.uniform(-0.5, 0.5) + (math.pi / 2 if rng.random() < 0.4 else 0)
        bend = rng.uniform(-14, 14)
        mx, my = x + math.cos(ang) * L / 2 - math.sin(ang) * bend, \
                 y + math.sin(ang) * L / 2 + math.cos(ang) * bend
        ex, ey = x + math.cos(ang) * L, y + math.sin(ang) * L
        d.line([x, y, mx, my, ex, ey], fill=(40, 40, 44, alpha), width=5, joint='curve')
        d.line([x + 3, y + 3, mx + 3, my + 3, ex + 3, ey + 3],
               fill=(255, 255, 255, alpha - 12), width=4, joint='curve')
    ov = ov.filter(ImageFilter.GaussianBlur(3.2))
    return Image.alpha_composite(img.convert('RGBA'), ov).convert('RGB')

def shirt_detail():
    """Neutral tintable shirt front (512): collar, placket+buttons, chest
    pockets, shoulder/side seams, hem, fold + wrinkle shading."""
    s = 512
    img = _cloth_base(s, 361, tone=208)
    img = _wrinkles(img, 52, 363, region=(40, 90, 472, 470))
    d = ImageDraw.Draw(img, 'RGBA')
    dark = (74, 74, 78, 255); mid = (128, 128, 132, 255); lite = (246, 246, 248, 255)
    # collar: V opening + collar band shadow at top centre
    d.polygon([(196, 0), (316, 0), (256, 92)], fill=(96, 96, 100, 255))
    d.polygon([(212, 0), (300, 0), (256, 74)], fill=(70, 70, 74, 255))
    d.line([196, 0, 256, 92], fill=dark, width=7); d.line([316, 0, 256, 92], fill=dark, width=7)
    d.line([204, 2, 256, 82], fill=lite, width=3); d.line([308, 2, 256, 82], fill=lite, width=3)
    _stitch(d, [(188, 4), (250, 100)]); _stitch(d, [(324, 4), (262, 100)])
    # shoulder seams + sleeve seam arcs
    d.line([30, 66, 196, 26], fill=mid, width=5); d.line([482, 66, 316, 26], fill=mid, width=5)
    _stitch(d, [(30, 76), (196, 36)]); _stitch(d, [(482, 76), (316, 36)])
    d.arc([-70, 40, 130, 300], 300, 60, fill=mid, width=5)
    d.arc([382, 40, 582, 300], 120, 240, fill=mid, width=5)
    # centre placket + buttons
    d.rectangle([240, 92, 272, 512], fill=(196, 196, 200, 120))
    d.line([240, 92, 240, 512], fill=mid, width=4); d.line([272, 92, 272, 512], fill=mid, width=4)
    _stitch(d, [(248, 100), (248, 505)]); _stitch(d, [(264, 100), (264, 505)])
    for by in range(130, 500, 62):
        d.ellipse([256 - 9, by - 9, 256 + 9, by + 9], fill=(88, 88, 92, 255))
        d.ellipse([256 - 6, by - 6.5, 256 + 1, by - 0.5], fill=(168, 168, 172, 255))
        for hx_, hy_ in [(-3, -3), (3, -3), (-3, 3), (3, 3)]:
            d.ellipse([256 + hx_ - 1.6, by + hy_ - 1.6, 256 + hx_ + 1.6, by + hy_ + 1.6],
                      fill=(40, 40, 44, 255))
    # chest pockets with flaps
    for px in (96, 320):
        d.rectangle([px, 168, px + 96, 262], fill=(188, 188, 192, 110))
        d.rectangle([px, 168, px + 96, 262], outline=mid, width=4)
        d.rectangle([px - 4, 150, px + 100, 192], fill=(178, 178, 182, 160))
        d.rectangle([px - 4, 150, px + 100, 192], outline=mid, width=4)
        d.line([px - 4, 196, px + 100, 196], fill=(70, 70, 74, 130), width=5)
        _stitch(d, [(px + 8, 176), (px + 8, 254), (px + 88, 254), (px + 88, 176)])
        d.ellipse([px + 40, 162, px + 56, 178], fill=(88, 88, 92, 255))
    # side seams + hem
    d.line([36, 120, 30, 512], fill=mid, width=4); d.line([476, 120, 482, 512], fill=mid, width=4)
    d.rectangle([0, 468, 512, 512], fill=(120, 120, 124, 70))
    d.line([0, 468, 512, 468], fill=mid, width=4)
    _stitch(d, [(4, 482), (508, 482)])
    # armpit / waist crease shading
    img = _wrinkles(img, 12, 364, region=(30, 200, 180, 380), alpha=54)
    img = _wrinkles(img, 12, 365, region=(332, 200, 482, 380), alpha=54)
    save(grain(img, 3.5, 366), 'shirtDetail.png')

def pants_detail():
    """Neutral tintable trousers front (512): waistband, belt loops, fly,
    front pockets, leg centre seam, knee creases, cuffs."""
    s = 512
    img = _cloth_base(s, 371, tone=196)
    img = _wrinkles(img, 42, 373, region=(40, 150, 472, 470))
    d = ImageDraw.Draw(img, 'RGBA')
    dark = (66, 66, 70, 255); mid = (118, 118, 122, 255); lite = (240, 240, 242, 255)
    # waistband
    d.rectangle([0, 0, 512, 62], fill=(150, 150, 154, 140))
    d.line([0, 62, 512, 62], fill=dark, width=5)
    d.line([0, 6, 512, 6], fill=lite, width=3)
    _stitch(d, [(4, 16), (508, 16)]); _stitch(d, [(4, 50), (508, 50)])
    for lx in (70, 176, 322, 428):  # belt loops
        d.rectangle([lx, 2, lx + 26, 74], fill=(168, 168, 172, 255))
        d.rectangle([lx, 2, lx + 26, 74], outline=mid, width=4)
        d.line([lx + 4, 6, lx + 4, 70], fill=lite, width=3)
    # button + fly
    d.ellipse([242, 16, 270, 44], fill=(96, 96, 100, 255))
    d.ellipse([247, 20, 257, 30], fill=(176, 176, 180, 255))
    d.line([256, 62, 256, 196], fill=mid, width=5)
    d.arc([206, 62, 306, 212], 0, 90, fill=mid, width=4)
    _stitch(d, [(266, 70), (266, 188), (288, 206)])
    # front pockets (curved openings + pocket bag shading)
    for sgn in (-1, 1):
        # curved pocket opening from waistband side sweeping to centre hip
        pts = []
        for k in range(21):
            f = k / 20
            x = 256 + sgn * (196 - 118 * f)
            y = 64 + 108 * (f ** 1.6)
            pts.append((x, y))
        bag = [(x, y + 16) for x, y in pts]
        d.polygon(pts + bag[::-1], fill=(128, 128, 132, 95))
        d.line(pts, fill=dark, width=6, joint='curve')
        d.line([(x, y + 7) for x, y in pts], fill=lite, width=3, joint='curve')
        _stitch(d, [(x, y + 15) for x, y in pts[::2]])
    # crotch + leg separation shading, inseam seams
    d.polygon([(226, 512), (256, 212), (286, 512)], fill=(72, 72, 76, 120))
    d.line([256, 212, 240, 512], fill=mid, width=4)
    d.line([256, 212, 272, 512], fill=mid, width=4)
    _stitch(d, [(248, 240), (234, 505)]); _stitch(d, [(264, 240), (278, 505)])
    # outer seams
    d.line([30, 70, 24, 512], fill=mid, width=4); d.line([482, 70, 488, 512], fill=mid, width=4)
    _stitch(d, [(42, 80), (36, 505)]); _stitch(d, [(470, 80), (476, 505)])
    # knee creases + thigh fade
    img = _wrinkles(img, 14, 374, region=(50, 300, 220, 420), alpha=56)
    img = _wrinkles(img, 14, 375, region=(292, 300, 462, 420), alpha=56)
    d = ImageDraw.Draw(img, 'RGBA')
    for cx in (128, 384):
        d.ellipse([cx - 74, 190, cx + 74, 330], fill=(255, 255, 255, 26))  # thigh fade
    # cuffs
    d.rectangle([0, 462, 512, 512], fill=(128, 128, 132, 90))
    d.line([0, 462, 512, 462], fill=dark, width=5)
    _stitch(d, [(4, 478), (508, 478)])
    save(grain(img, 3.5, 376), 'pantsDetail.png')

def vest():
    """Neutral tintable tactical vest front (512): shoulder straps, MOLLE
    webbing, magazine pouches, centre zip, buckles."""
    s = 512
    img = _cloth_base(s, 381, tone=172, weave=4)
    d = ImageDraw.Draw(img, 'RGBA')
    dark = (52, 52, 54, 255); mid = (104, 104, 106, 255); lite = (224, 224, 224, 255)
    # neckline scoop + shoulder straps
    d.pieslice([188, -150, 324, 92], 0, 180, fill=(88, 88, 90, 255))
    d.arc([188, -150, 324, 92], 0, 180, fill=dark, width=7)
    for sx in (58, 362):
        d.rectangle([sx, 0, sx + 92, 128], fill=(146, 146, 148, 170))
        d.rectangle([sx, 0, sx + 92, 128], outline=mid, width=5)
        d.rectangle([sx + 14, 34, sx + 78, 84], outline=dark, width=7)   # buckle
        d.line([sx + 14, 59, sx + 78, 59], fill=dark, width=6)
        _stitch(d, [(sx + 8, 6), (sx + 8, 122)]); _stitch(d, [(sx + 84, 6), (sx + 84, 122)])
    # armhole curves
    # MOLLE webbing rows (upper chest)
    for row in range(4):
        y = 132 + row * 44
        d.rectangle([52, y, 460, y + 30], fill=(122, 122, 124, 185))
        d.line([52, y + 3, 460, y + 3], fill=lite, width=3)
        d.line([52, y + 29, 460, y + 29], fill=dark, width=4)
        for vx in range(52, 461, 52):
            d.line([vx, y, vx, y + 30], fill=dark, width=5)
            _stitch(d, [(vx + 7, y + 4), (vx + 7, y + 26)], width=2, dash=5, gap=4)
    # centre zip over webbing
    d.rectangle([246, 96, 266, 512], fill=(70, 70, 72, 255))
    for zy in range(104, 508, 14):
        d.line([248, zy, 264, zy + 7], fill=(170, 170, 172, 255), width=4)
    d.rectangle([244, 120, 268, 158], fill=(120, 120, 122, 255))          # zip pull housing
    d.rectangle([250, 152, 262, 186], outline=dark, width=5)
    # three magazine pouches
    for px in (56, 196, 336):
        if px == 196: px = 186
        wdt = 128 if px != 186 else 140
        d.rectangle([px, 330, px + wdt, 496], fill=(152, 152, 154, 220))
        d.rectangle([px, 330, px + wdt, 496], outline=dark, width=5)
        d.rectangle([px - 3, 318, px + wdt + 3, 376], fill=(138, 138, 140, 255))  # flap
        d.rectangle([px - 3, 318, px + wdt + 3, 376], outline=dark, width=5)
        d.line([px - 3, 380, px + wdt + 3, 380], fill=(40, 40, 42, 140), width=6)
        _stitch(d, [(px + 10, 388), (px + 10, 486), (px + wdt - 10, 486), (px + wdt - 10, 388)])
        # snap button + vertical strap
        cx = px + wdt // 2
        d.rectangle([cx - 15, 318, cx + 15, 430], fill=(124, 124, 126, 255))
        d.rectangle([cx - 15, 318, cx + 15, 430], outline=mid, width=4)
        d.ellipse([cx - 10, 392, cx + 10, 412], fill=(84, 84, 86, 255))
        d.ellipse([cx - 6, 395, cx + 1, 402], fill=(180, 180, 182, 255))
        d.line([px + 6, 486, px + wdt - 6, 486], fill=lite, width=3)
    # side adjustment straps
    for sx in (0, 452):
        d.rectangle([sx, 268, sx + 60, 304], fill=(120, 120, 122, 255))
        d.rectangle([sx, 268, sx + 60, 304], outline=dark, width=4)
    img = _wrinkles(img, 28, 383, region=(40, 120, 472, 330), alpha=40)
    save(grain(img, 4, 384), 'vest.png')

def boot():
    """Boot detail (256): leather upper, toe cap, lace panel + eyelets,
    stitching, rubber sole band with tread, scuffs. Wraps the boot."""
    s = 256
    t = 0.5 * fbm(s, 8, 4, 391) + 0.5 * fbm(s, 60, 3, 392)
    arr = ramp(t, [(0, '#4c3a28'), (.5, '#66503a'), (1, '#7f6650')]).astype(float)
    ys, xs = np.mgrid[0:s, 0:s].astype(float)
    form = 0.82 + 0.24 * np.exp(-((xs / s - 0.5) ** 2) / (2 * 0.32 ** 2))
    arr = shade_mul(arr, form)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    d = ImageDraw.Draw(img, 'RGBA')
    dark = (40, 30, 20, 255); stitch = (196, 164, 116, 230)
    # padded collar top
    d.rectangle([0, 0, 256, 34], fill=(84, 66, 48, 255))
    d.line([0, 34, 256, 34], fill=dark, width=4)
    _stitch(d, [(4, 26), (252, 26)], color=stitch, width=2, dash=7, gap=5)
    # lace panel centre
    d.rectangle([96, 34, 160, 196], fill=(58, 44, 32, 255))
    d.line([96, 34, 96, 196], fill=dark, width=4); d.line([160, 34, 160, 196], fill=dark, width=4)
    _stitch(d, [(88, 40), (88, 192)], color=stitch, width=2, dash=7, gap=5)
    _stitch(d, [(168, 40), (168, 192)], color=stitch, width=2, dash=7, gap=5)
    for i in range(6):
        y = 52 + i * 24
        d.line([104, y, 152, y + 17], fill=(36, 30, 24, 255), width=7)
        d.line([152, y, 104, y + 17], fill=(48, 40, 30, 255), width=7)
        d.line([104, y - 2, 152, y + 15], fill=(110, 96, 76, 160), width=2)
        for ex in (102, 154):
            d.ellipse([ex - 5, y - 5, ex + 5, y + 5], fill=(90, 88, 84, 255))
            d.ellipse([ex - 2.4, y - 2.4, ex + 2.4, y + 2.4], fill=(24, 22, 20, 255))
    # toe cap arc + heel counter seams
    d.arc([52, 146, 204, 264], 205, 335, fill=(52, 40, 28, 190), width=3)
    _stitch(d, [(52, 196), (92, 168), (128, 160), (164, 168), (204, 196)],
            color=stitch, width=2, dash=7, gap=5)
    d.line([14, 60, 14, 206], fill=dark, width=4); d.line([242, 60, 242, 206], fill=dark, width=4)
    # sole band + tread
    d.rectangle([0, 206, 256, 256], fill=(34, 32, 30, 255))
    d.line([0, 206, 256, 206], fill=(150, 128, 96, 255), width=5)        # welt
    _stitch(d, [(4, 216), (252, 216)], color=stitch, width=2, dash=7, gap=5)
    for tx in range(0, 256, 24):
        d.polygon([(tx + 4, 256), (tx + 12, 234), (tx + 20, 256)], fill=(46, 44, 42, 255))
    d.line([0, 228, 256, 228], fill=(70, 68, 64, 255), width=3)
    img = speckle(img, 700, [hx('#3c2c1e'), hx('#8a7052')], 0.6, 1.8, seed=393, alpha=110)
    img = streaks(img, 60, [hx('#a68a66'), hx('#2e2114')], length=(8, 34), width=1,
                  seed=394, alpha=90, angle=20, spread=50)               # scuffs
    img = cracks(img, 22, seed=395, color=(52, 38, 26), alpha=90, steps=(3, 7), step_len=(5, 13))
    save(grade(grain(img, 4.5, 396), sat=0.9, contrast=1.04), 'boot.png')

def gun_metal():
    """Scratched blued steel (512): brushed grain, wear, oil sheen, faint rust."""
    s = 512; ys, xs = np.mgrid[0:s, 0:s].astype(float)
    t = 0.42 * fbm(s, 9, 5, 401) + 0.36 * fbm(s, 120, 3, 402, cells_y=8) + 0.22 * fbm(s, 200, 2, 403)
    arr = ramp(t, [(0, '#1c2026'), (.4, '#2b313a'), (.72, '#3d454f'), (1, '#565f6a')]).astype(float)
    arr[..., 2] += 7                                                     # blue tint
    wear = smoothstep(0.66, 0.92, fbm(s, 16, 4, 404))
    arr = blend_color(arr, wear, hx('#7d868f'), 0.5)                     # worn bright steel
    rust = smoothstep(0.74, 0.95, fbm(s, 26, 4, 405))
    arr = blend_color(arr, rust, hx('#6b4630'), 0.45)
    sheen = np.exp(-(((xs + ys) / s - 0.85) ** 2) / (2 * 0.16 ** 2))    # oil sheen diagonal
    arr = shade_mul(arr, 0.94 + 0.20 * sheen)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    img = streaks(img, 1100, [hx('#14181e'), hx('#6a747f')], length=(40, 200), width=1,
                  seed=406, alpha=40, angle=0, spread=2.5)               # brushing
    img = streaks(img, 150, [hx('#aeb6bf'), hx('#101318')], length=(14, 110), width=1,
                  seed=407, alpha=130, angle=0, spread=20)               # scratches
    img = streaks(img, 40, [hx('#c8cfd6')], length=(8, 44), width=2,
                  seed=408, alpha=150, angle=0, spread=34)               # bright gouges
    img = speckle(img, 900, [hx('#12151a'), hx('#7d5636'), hx('#8a939c')],
                  0.6, 2, seed=409, alpha=90)
    save(grade(grain(img, 4, 410), sat=0.8, contrast=1.06), 'gunMetal.png')

def gun_polymer():
    """Textured polymer (512): fine stipple, moulded panel seams, grip ribs."""
    s = 512; ys, xs = np.mgrid[0:s, 0:s].astype(float)
    stipple = fbm(s, 200, 2, 421)
    t = np.clip(0.34 + 0.4 * fbm(s, 10, 4, 422) + 0.42 * (stipple - 0.5), 0, 1)
    arr = ramp(t, [(0, '#1e1f22'), (.5, '#2e3034'), (1, '#43464c')]).astype(float)
    # diagonal grip-rib zone in lower half (periodic)
    rib = 0.5 + 0.5 * np.sin(2 * np.pi * (xs * 6 + ys * 6) / s * 4)
    zone = smoothstep(0.52, 0.62, ys / s)
    arr = shade_mul(arr, 1 + zone * (rib - 0.5) * 0.30)
    wear = smoothstep(0.68, 0.94, fbm(s, 14, 4, 423))
    arr = blend_color(arr, wear, hx('#5c5f64'), 0.4)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    d = ImageDraw.Draw(img, 'RGBA')
    # moulded panel seams
    for y in (128, 262):
        d.line([0, y, 512, y], fill=(20, 21, 23, 200), width=4)
        d.line([0, y + 5, 512, y + 5], fill=(92, 95, 100, 200), width=2)
    for x in (170, 342):
        d.line([x, 0, x, 262], fill=(16, 17, 19, 220), width=4)
        d.line([x + 4, 0, x + 4, 262], fill=(92, 95, 100, 170), width=2)
    # screw heads
    for cx, cy in [(64, 64), (448, 64), (64, 196), (448, 196)]:
        d.ellipse([cx - 13, cy - 13, cx + 13, cy + 13], fill=(58, 60, 64, 255))
        d.ellipse([cx - 13, cy - 13, cx + 13, cy + 13], outline=(18, 19, 21, 255), width=3)
        d.line([cx - 8, cy, cx + 8, cy], fill=(20, 21, 23, 255), width=5)
        d.arc([cx - 10, cy - 10, cx + 10, cy + 10], 180, 300, fill=(140, 144, 148, 255), width=3)
    img = speckle(img, 5200, [hx('#17181b'), hx('#55585e')], 0.6, 1.6, seed=424, alpha=110)
    img = streaks(img, 70, [hx('#7a7d82'), hx('#141518')], length=(10, 60), width=1,
                  seed=425, alpha=90, angle=0, spread=30)
    save(grade(grain(img, 4.5, 426), sat=0.75, contrast=1.05), 'gunPolymer.png')

# ---------- faces ----------
def draw_face(name, skin, female, eye_dx, eye_w, eye_h, brow_t, brow_arch,
              nose_w, lip, lip_full, blush, stubble, seed, iris='#3a2415',
              cheek=0.5, jaw_shadow=0.35, asym=1.2, freckles=0, mole=None,
              age=0.0, mouth_tilt=0.012):
    # Realistic-humans pass: landmarks are ANATOMICAL. The head UV
    # remap (MeshGen.Head) gives the front 90 degrees ~40% of the
    # texture width, so eye centres sit at +-68px (interpupil
    # 0.062m), eye line at y=257 (halfway crown-chin), nose base
    # ~326, mouth ~356. Painted directional shading is halved;
    # angle-true AO stays. Eyes/ears are geometry now — sockets,
    # lash line and fold are painted, eyeballs are separate.
    SS = 3; s = 512 * SS
    rng = np.random.default_rng(seed)
    skin_c = hx(skin)
    shadow = tuple(int(v * 0.82) for v in skin_c)
    deep = tuple(int(v * 0.64) for v in skin_c)
    lite = tuple(min(255, int(v * 1.09 + 10)) for v in skin_c)
    # base with mottled skin: blood-flow blotches, forehead/nose sheen zones
    ys, xs = np.mgrid[0:512, 0:512].astype(float)
    shade = 1.0 - 0.13 * ((xs - 256) / 320) ** 2 - 0.10 * np.clip((ys - 360) / 152, 0, 1) \
            + 0.03 * np.exp(-((ys - 150) ** 2) / (2 * 90 ** 2))
    base = np.array(skin_c)[None, None, :] * shade[..., None]
    mottle = fbm(512, 18, 4, seed + 31)
    base = blend_color(base, smoothstep(0.55, 0.9, mottle),
                       tuple(int(v * 1.02) for v in (skin_c[0] + 14, skin_c[1] - 12, skin_c[2] - 16)), 0.27)
    base = blend_color(base, smoothstep(0.6, 0.92, 1 - mottle),
                       tuple(int(v * 0.9) for v in skin_c), 0.35)
    fine = fbm(512, 90, 3, seed + 32)
    base = shade_mul(base, 0.97 + 0.06 * fine)
    img = Image.fromarray(np.clip(base, 0, 255).astype(np.uint8)).resize((s, s), Image.BILINEAR).convert('RGBA')
    def L(v): return v * SS
    def layer():
        im = Image.new('RGBA', (s, s), (0, 0, 0, 0)); return im, ImageDraw.Draw(im)
    def comp(im, blur=0):
        nonlocal img
        if blur: im = im.filter(ImageFilter.GaussianBlur(blur * SS))
        img = Image.alpha_composite(img, im)

    # face-plane modelling: forehead, cheekbones, temples, jaw, chin
    im, d = layer()
    d.ellipse([L(150), L(70), L(362), L(222)], fill=lite + (52,))
    for cx, sc in [(256 - 108, 1.0), (256 + 108, 0.92)]:                 # cheekbones
        d.ellipse([L(cx - 52), L(268), L(cx + 52), L(340)], fill=lite + (int(40 * sc),))
        d.ellipse([L(cx - 48), L(326), L(cx + 48), L(386)], fill=shadow + (int(44 * cheek * sc),))
        d.ellipse([L(cx - 36), L(334), L(cx + 36), L(392)], fill=shadow + (int(28 * cheek),))
    d.ellipse([L(180), L(398), L(332), L(472)], fill=shadow + (int(112 * jaw_shadow),))
    d.ellipse([L(220), L(380), L(292), L(430)], fill=lite + (36,))
    for tx in (138, 374):
        d.ellipse([L(tx - 34), L(150), L(tx + 34), L(272)], fill=shadow + (40,))
    d.ellipse([L(200), L(108), L(312), L(182)], fill=lite + (30,))      # forehead sheen
    comp(im, 16)

    if blush:
        im, d = layer()
        for cx in (256 - 100, 256 + 100):
            d.ellipse([L(cx - 42), L(292), L(cx + 42), L(338)], fill=(216, 118, 100, 44))
            d.ellipse([L(cx - 24), L(302), L(cx + 24), L(330)], fill=(224, 132, 110, 30))
        comp(im, 12)

    # nasolabial folds + chin crease (depth scales with age)
    im, d = layer()
    fold_a = int(46 + 70 * age)
    for sgn in (-1, 1):
        pts = [(256 + sgn * (nose_w + 10 + k * 3.4), 326 + k * 6.6) for k in range(7)]
        d.line([(L(x), L(y)) for x, y in pts], fill=shadow + (fold_a,), width=int(3 * SS), joint='curve')
        pts2 = [(x + sgn * 4, y + 2) for x, y in pts]
        d.line([(L(x), L(y)) for x, y in pts2], fill=lite + (int(fold_a * 0.55),),
               width=int(2.4 * SS), joint='curve')
    d.arc([L(228), L(384), L(284), L(418)], 20, 160, fill=shadow + (int(40 + 40 * age),),
          width=int(2.6 * SS))
    if age > 0.25:  # forehead lines + crow's feet
        for k, fy in enumerate((150, 166, 182)):
            d.arc([L(196 + k * 8), L(fy - 16), L(316 - k * 8), L(fy + 22)], 195, 345,
                  fill=shadow + (int(52 * age),), width=int(2.2 * SS))
        for sgn in (-1, 1):
            ex = 256 + sgn * (eye_dx + eye_w * 0.55)
            for k in range(3):
                d.line([L(ex), L(252 + k * 6), L(ex + sgn * 17), L(246 + k * 8)],
                       fill=shadow + (int(66 * age),), width=int(1.9 * SS))
    comp(im, 3.2)

    # eye sockets, under-eye / tear trough
    im, d = layer()
    for sgn in (-1, 1):
        ex = 256 + sgn * eye_dx; ey = 257 + (asym if sgn < 0 else -asym * 0.6)
        d.ellipse([L(ex - eye_w * 0.74), L(ey - eye_h * 1.3), L(ex + eye_w * 0.74), L(ey + eye_h * 1.1)],
                  fill=shadow + (62,))
        d.arc([L(ex - eye_w * 0.44), L(ey + eye_h * 0.28), L(ex + eye_w * 0.44), L(ey + eye_h * 1.25)],
              25, 155, fill=shadow + (int(58 + 36 * age),), width=int(2.6 * SS))
        d.ellipse([L(ex - eye_w * 0.4), L(ey + eye_h * 0.62), L(ex + eye_w * 0.4), L(ey + eye_h * 1.3)],
                  fill=lite + (30,))
    comp(im, 6)

    # nose modelling
    im, d = layer()
    d.polygon([(L(256 - 8), L(262)), (L(256 + 8), L(262)), (L(256 + 10), L(304)), (L(256 - 10), L(304))],
              fill=lite + (84,))
    for sgn in (-1, 1):
        d.polygon([(L(256 + sgn * 9), L(266)), (L(256 + sgn * (nose_w * 0.62)), L(310)),
                   (L(256 + sgn * (nose_w * 0.98)), L(326)), (L(256 + sgn * 11), L(318))],
                  fill=shadow + (76,))
    d.ellipse([L(256 - 15), L(298), L(256 + 15), L(326)], fill=lite + (54,))
    d.ellipse([L(256 - 8), L(304), L(256 + 8), L(320)], fill=lite + (46,))   # tip sheen
    comp(im, 5)
    im, d = layer()
    for sgn in (-1, 1):
        d.ellipse([L(256 + sgn * nose_w - 13), L(308), L(256 + sgn * nose_w + 13), L(334)],
                  fill=shadow + (70,))
        d.arc([L(256 + sgn * nose_w - 14), L(306), L(256 + sgn * nose_w + 14), L(336)],
              300 if sgn < 0 else 150, 90 if sgn < 0 else 240,
              fill=deep + (96,), width=int(2.4 * SS))                        # alar crease
    comp(im, 3.2)
    im, d = layer()
    for sgn in (-1, 1):
        nx = 256 + sgn * nose_w * 0.68
        d.ellipse([L(nx - 6.4), L(318), L(nx + 6.4), L(328)], fill=deep + (215,))
        d.ellipse([L(nx - 6.4), L(315), L(nx + 6.4), L(321)], fill=lite + (64,))  # nostril rim light
    d.ellipse([L(256 - nose_w * 0.9), L(328), L(256 + nose_w * 0.9), L(340)], fill=shadow + (72,))
    comp(im, 2.0)

    # eye sockets: painted AO, lash line, lid fold and waterline
    # only — the eyeball itself is geometry (moving catchlight,
    # blink). A dark socket ring behind the eyeball sells depth.
    for sgn in (-1, 1):
        ex = 256 + sgn * eye_dx
        ey = 257 + (asym if sgn < 0 else -asym * 0.6)
        ew = eye_w * (1.0 if sgn < 0 else 0.965)
        eh = eye_h * (1.0 if sgn < 0 else 0.95)
        im, d = layer()
        # socket shadow ellipse behind the eyeball
        d.ellipse([L(ex - ew * 0.62), L(ey - eh * 0.95),
                   L(ex + ew * 0.62), L(ey + eh * 0.95)],
                  fill=deep + (120,))
        d.ellipse([L(ex - ew * 0.52), L(ey - eh * 0.80),
                   L(ex + ew * 0.52), L(ey + eh * 0.80)],
                  fill=shadow + (90,))
        comp(im, 2.2)
        im, d = layer()
        pts_top, pts_bot = [], []
        for k in range(25):
            f = k / 24; x = ex - ew / 2 + f * ew
            bulge = math.sin(f * math.pi) ** 0.75
            pts_top.append((L(x), L(ey - eh * 0.62 * bulge)))
            pts_bot.append((L(x), L(ey + eh * 0.42 * bulge)))
        # eyelid fold shadow above crease
        fold = [(L(ex - ew * 0.46 + (k / 20) * ew * 0.92),
                 L(ey - eh * 1.05 - math.sin(k / 20 * math.pi) * eh * 0.4)) for k in range(21)]
        d.line(fold, fill=shadow + (80,), width=int(5 * SS))
        crease = [(L(ex - ew * 0.42 + (k / 20) * ew * 0.84),
                   L(ey - eh * 0.97 - math.sin(k / 20 * math.pi) * eh * 0.34)) for k in range(21)]
        d.line(crease, fill=deep + (130,), width=int(2.1 * SS))
        # lash line + individual lashes
        lash_w = 5.0 if female else 3.8
        d.line(pts_top, fill=(30, 20, 14, 255), width=int(lash_w * SS), joint='curve')
        n_lash = 26 if female else 18
        for k in range(n_lash):
            f = 0.06 + 0.88 * k / max(n_lash - 1, 1)
            x = ex - ew / 2 + f * ew
            y = ey - eh * 0.62 * math.sin(f * math.pi) ** 0.75
            ll = (7.0 if female else 4.4) * (0.55 + 0.65 * math.sin(f * math.pi)) \
                * rng.uniform(0.8, 1.2)
            out = (f - 0.5) * 2 * sgn
            d.line([L(x), L(y), L(x + out * ll * 0.42), L(y - ll)],
                   fill=(26, 18, 12, 225), width=int(1.6 * SS))
        d.line(pts_bot, fill=tuple(int(v * 0.68) for v in skin_c) + (175,), width=int(2 * SS))
        comp(im, 0.65)

    # brows: hundreds of individual hair strokes along an asymmetric curve
    im, d = layer()
    brow_base = (44, 30, 20) if female else (34, 24, 16)
    for sgn in (-1, 1):
        ex = 256 + sgn * eye_dx
        ey = 257 + (asym if sgn < 0 else -asym * 0.6)
        arch = brow_arch * (1.0 if sgn < 0 else 0.88)
        for _ in range(520):
            f = rng.random() ** 0.92                       # inner -> outer
            x = ex + sgn * (-eye_w * 0.52 + f * eye_w * 1.16)
            y = ey - eye_h - 16 - math.sin(f * math.pi * 0.92) * arch + f * (3 if female else 1)
            thick = brow_t * math.sin(f * math.pi * 0.85 + 0.14)
            y += rng.normal(0, thick * 0.30)
            hl = rng.uniform(5, 10.5)
            ang = math.radians(sgn * rng.uniform(18, 52) - 90 + f * sgn * 38)
            c = tuple(min(255, int(v * rng.uniform(0.75, 1.45))) for v in brow_base)
            taper = math.sin(min(1.0, f * 1.15) * math.pi * 0.62 + 0.12)
            d.line([L(x), L(y), L(x + hl * math.cos(ang)), L(y + hl * math.sin(ang))],
                   fill=c + (int(rng.uniform(150, 255) * taper),), width=int(1.7 * SS))
    comp(im, 0.8)

    # lips with tilt, vertical wrinkles, sheen
    lip_c = hx(lip); lip_dark = tuple(int(v * 0.6) for v in lip_c)
    lip_lite = tuple(min(255, int(v * 1.2 + 16)) for v in lip_c)
    mw = 50 + lip_full * 8; my = 356
    def tilt_y(x, y): return y + (x - 256) * mouth_tilt
    im, d = layer()
    d.ellipse([L(256 - mw * 0.7), L(my + 13 + lip_full * 5), L(256 + mw * 0.7), L(my + 27 + lip_full * 5)],
              fill=shadow + (62,))
    d.line([L(250), L(338), L(250), L(my - 12)], fill=shadow + (50,), width=int(2.4 * SS))
    d.line([L(262), L(338), L(262), L(my - 12)], fill=shadow + (50,), width=int(2.4 * SS))
    comp(im, 4)
    im, d = layer()
    upper_h = 8 + lip_full * 4.5; lower_h = 10 + lip_full * 6
    up, low_edge, low = [], [], []
    for k in range(33):
        f = k / 32; x = 256 - mw + f * 2 * mw
        bow = math.exp(-((f - 0.38) ** 2) / 0.012) + math.exp(-((f - 0.62) ** 2) / 0.012)
        dip = math.exp(-((f - 0.5) ** 2) / 0.004)
        y = my - upper_h * (math.sin(f * math.pi) ** 0.7) * (0.72 + 0.38 * bow) + dip * 2.6
        up.append((L(x), L(tilt_y(x, y))))
        low_edge.append((L(x), L(tilt_y(x, my + 2.2 * math.sin(f * math.pi)))))
        xl = 256 - mw * 0.94 + f * 2 * mw * 0.94
        low.append((L(xl), L(tilt_y(xl, my + 1 + lower_h * (math.sin(f * math.pi) ** 0.8)))))
    d.polygon(up + low_edge[::-1], fill=lip_c + (255,))
    d.polygon(low_edge + low[::-1],
              fill=tuple(min(255, int(v * 1.08 + 7)) for v in lip_c) + (255,))
    comp(im, 1.3)
    im, d = layer()
    d.line(low_edge, fill=lip_dark + (255,), width=int(2.6 * SS))
    d.ellipse([L(256 - mw * 0.44), L(my + lower_h * 0.34), L(256 + mw * 0.4), L(my + lower_h * 0.8)],
              fill=lip_lite + (92,))
    d.ellipse([L(256 - mw * 0.3), L(my - upper_h * 0.72), L(256 + mw * 0.3), L(my - upper_h * 0.2)],
              fill=lip_lite + (44,))
    for _ in range(46):  # lip wrinkles
        f = rng.uniform(0.12, 0.88); x = 256 - mw + f * 2 * mw
        top = rng.random() < 0.42
        y0 = my - upper_h * 0.55 if top else my + lower_h * 0.25
        ln = rng.uniform(4, 9)
        d.line([L(x), L(tilt_y(x, y0)), L(x + rng.uniform(-1.5, 1.5)), L(tilt_y(x, y0 + ln))],
               fill=lip_dark + (86,), width=int(1.3 * SS))
    for sgn in (-1, 1):
        cx = 256 + sgn * mw
        d.ellipse([L(cx - 5), L(tilt_y(cx, my) - 3), L(cx + 5), L(tilt_y(cx, my) + 5)],
                  fill=lip_dark + (128,))
    comp(im, 1.4)

    if stubble:
        im, d = layer()
        for _ in range(7200):
            x = rng.normal(256, 80); y = rng.uniform(334, 450)
            if abs(x - 256) < mw + 5 and abs(y - my) < 18: continue
            jaw = np.clip((y - 342) / 88, 0.14, 1)
            if rng.random() > jaw: continue
            a = int(rng.uniform(60, 160))
            d.line([L(x), L(y), L(x + rng.uniform(-1.2, 1.2)), L(y + rng.uniform(1.6, 3))],
                   fill=(36, 29, 23, a), width=int(1.1 * SS))
        comp(im, 0.7)
        im, d = layer()  # beard shadow wash
        d.ellipse([L(172), L(344), L(340), L(464)], fill=(52, 42, 34, 48))
        comp(im, 14)

    # pores (denser on nose/cheeks/forehead), freckles, mole
    im, d = layer()
    for _ in range(3600):
        zone = rng.random()
        if zone < 0.34:
            x, y = rng.normal(256, 30), rng.normal(306, 32)
        elif zone < 0.72:
            x = 256 + rng.choice([-1, 1]) * rng.normal(100, 34); y = rng.normal(314, 36)
        else:
            x, y = rng.normal(256, 62), rng.normal(150, 42)
        c = shadow if rng.random() < 0.62 else lite
        d.point((L(x), L(y)), fill=c + (int(rng.uniform(14, 38)),))
    comp(im, 0.55)
    if freckles:
        im, d = layer()
        for _ in range(freckles):
            x = rng.normal(256, 74); y = rng.normal(312, 22)
            r = rng.uniform(0.7, 1.5)
            d.ellipse([L(x - r), L(y - r), L(x + r), L(y + r)],
                      fill=(130, 88, 58, int(rng.uniform(34, 78))))
        comp(im, 0.8)
    if mole:
        mx_, my_ = mole
        im, d = layer()
        d.ellipse([L(mx_ - 3.4), L(my_ - 3.4), L(mx_ + 3.4), L(my_ + 3.4)],
                  fill=(62, 40, 28, 235))
        d.ellipse([L(mx_ - 1.6), L(my_ - 2.2), L(mx_ + 0.6), L(my_ - 0.2)],
                  fill=(140, 104, 80, 200))
        comp(im, 0.9)

    im, d = layer()  # hairline shadow arc + under-jaw shadow
    d.arc([L(124), L(6), L(388), L(208)], 185, 355,
          fill=deep + (96,), width=int(13 * SS))
    d.ellipse([L(168), L(432), L(344), L(510)], fill=deep + (84,))
    d.ellipse([L(140), L(466), L(372), L(530)], fill=deep + (60,))
    comp(im, 9)
    img = img.resize((512, 512), Image.LANCZOS).convert('RGB')
    img = img.filter(ImageFilter.GaussianBlur(0.15))
    img = grain(img, 2.6, seed + 40)
    save(img, name)

def faces():
    # Anatomical landmarks: eye_dx ~68px (interpupil 0.062m through
    # the UV remap), eye width ~42px (0.030m), nose_w = alar
    # half-width in px. Female: arched brows, fuller lips, blush.
    draw_face('face_f1.png', '#c98d64', True,  68, 42, 15, 4.6, 9,  46, '#a85a50', 1.0,
              True, False, 431, freckles=70, mole=(340, 338), asym=1.4)
    draw_face('face_f2.png', '#e0aa7e', True,  66, 44, 16, 4.1, 11, 43, '#b26a5c', 1.25,
              True, False, 432, iris='#2e1c10', freckles=140, asym=0.9, mouth_tilt=-0.016)
    draw_face('face_f3.png', '#a96f47', True,  70, 41, 14, 5.0, 8,  49, '#8f4c44', 0.85,
              True, False, 433, cheek=0.72, mole=(172, 324), asym=1.8, age=0.22)
    # male: straighter heavy brows, narrower lips; m2 older + stubble
    draw_face('face_m1.png', '#b57e56', False, 68, 42, 13.5, 7.4, 4, 47, '#8a584c', 0.45,
              False, False, 434, jaw_shadow=0.55, asym=1.1, age=0.3)
    draw_face('face_m2.png', '#96603c', False, 70, 43, 13.5, 8.0, 3, 50, '#76463e', 0.4,
              False, True, 435, jaw_shadow=0.68, asym=2.0, age=0.85, mole=(352, 372))
    draw_face('face_m3.png', '#d29a6e', False, 66, 40, 14, 6.8, 5, 45, '#966254', 0.55,
              False, False, 436, iris='#402a18', freckles=50, asym=0.8, mouth_tilt=0.02)

def eye_tex():
    """Eyeball texture (256): warm sclera, iris centred on +Z
    (u=0.5), limbal ring, radial fibres, pupil. NO painted
    catchlight — the shader specular provides the moving glint."""
    s = 256; SS = 3; S = s * SS
    img = Image.new('RGB', (S, S), (232, 224, 214))
    d = ImageDraw.Draw(img, 'RGBA')
    rng = np.random.default_rng(441)
    # sclera shading: pinker/darker toward the sides (corners)
    for cx in (0, S):
        d.ellipse([cx - 90 * SS, S // 2 - 70 * SS, cx + 90 * SS, S // 2 + 70 * SS],
                  fill=(222, 206, 196, 80))
    for _ in range(46):  # faint veins
        vx = rng.uniform(0, S); vy = S / 2 + rng.uniform(-46, 46) * SS
        d.line([vx, vy, vx + rng.uniform(-26, 26) * SS, vy + rng.uniform(-7, 7) * SS],
               fill=(198, 142, 134, 70), width=max(1, int(0.8 * SS)))
    # Sphere UV: u spans 360deg, v spans 180deg, so a round iris
    # is an ellipse in texture space (half as wide as tall).
    cx = cy = S // 2; irx = int(16 * SS); iry = int(31 * SS)
    iris_c = (58, 36, 21)
    d.ellipse([cx - irx, cy - iry, cx + irx, cy + iry], fill=iris_c + (255,))
    d.ellipse([cx - irx, cy - iry, cx + irx, cy + iry],
              outline=(24, 15, 9, 255), width=int(3 * SS))       # limbal ring
    for ang in range(0, 360, 7):                                   # fibres
        a = math.radians(ang + rng.uniform(-3, 3))
        c = tuple(min(255, int(v * rng.uniform(1.2, 2.0) + 14)) for v in iris_c)
        d.line([cx + irx * 0.36 * math.cos(a), cy + iry * 0.36 * math.sin(a),
                cx + irx * 0.92 * math.cos(a), cy + iry * 0.92 * math.sin(a)],
               fill=c + (120,), width=int(1.6 * SS))
    prx = int(irx * 0.44); pry = int(iry * 0.44)
    d.ellipse([cx - prx, cy - pry, cx + prx, cy + pry], fill=(8, 6, 5, 255))
    img = img.resize((s, s), Image.LANCZOS)
    save(img, 'eye.png')

# ---------- hero outfit textures (original, tintable) ----------
def krama():
    """Neutral tintable krama-style check weave (256): near-white ground,
    mid-grey checks, dark border stripes. Tinting gives a coloured
    checked scarf (traditional Cambodian krama, original drawing)."""
    s = 256
    ys, xs = np.mgrid[0:s, 0:s].astype(float)
    check = (((xs // 32) + (ys // 32)) % 2).astype(float)
    fine = (((xs // 8) + (ys // 8)) % 2).astype(float)
    weave = ((xs // 2 + ys // 2) % 2) * 0.05
    v = 0.94 - 0.42 * check - 0.07 * fine - weave
    v *= 0.96 + 0.07 * fbm(s, 24, 3, 551)
    border = (ys < 14) | (ys > s - 15) | ((ys > 26) & (ys < 34)) | ((ys > s - 35) & (ys < s - 27))
    v = np.where(border, v * 0.42, v)
    arr = np.clip(v * 255, 0, 255)
    img = Image.fromarray(np.dstack([arr] * 3).astype(np.uint8), 'RGB')
    save(grain(img, 3.0, 553), 'krama.png')

def camo():
    """Neutral tintable camouflage blotches (512): layered soft blobs in
    four grey values over cloth weave. Tint = outfit base colour."""
    s = 512
    img = _cloth_base(s, 561, tone=196)
    ov = Image.new('RGBA', (s, s), (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
    rng = np.random.default_rng(563)
    for tone, count, rmin, rmax in [(150, 90, 26, 74), (104, 80, 20, 58),
                                    (66, 64, 14, 42), (226, 46, 12, 34)]:
        for _ in range(count):
            cx, cy = rng.uniform(0, s), rng.uniform(0, s)
            r = rng.uniform(rmin, rmax)
            pts = []
            for k in range(9):
                a = k / 9 * 2 * math.pi
                rr = r * rng.uniform(0.55, 1.25)
                pts.append((cx + math.cos(a) * rr * 1.5, cy + math.sin(a) * rr * 0.72))
            for dx in (-s, 0, s):
                for dy in (-s, 0, s):
                    d.polygon([(x + dx, y + dy) for x, y in pts],
                              fill=(tone, tone, tone, 235))
    ov = ov.filter(ImageFilter.GaussianBlur(2.2))
    img = Image.alpha_composite(img.convert('RGBA'), ov).convert('RGB')
    save(grain(img, 3.5, 565), 'camo.png')

def jacket_detail():
    """Neutral tintable tactical jacket front (512): stand collar, centre
    zip, chest + waist pockets, shoulder seams, hem band, sleeve stripe
    shading, wrinkles. Wraps the torso lathe (front centred u=0.5)."""
    s = 512
    img = _cloth_base(s, 571, tone=210)
    img = _wrinkles(img, 46, 573, region=(36, 100, 476, 460))
    d = ImageDraw.Draw(img, 'RGBA')
    dark = (66, 66, 70, 255); mid = (118, 118, 124, 255); lite = (248, 248, 250, 255)
    # stand collar band + inner shadow
    d.rectangle([0, 0, s, 46], fill=(150, 150, 156, 255))
    d.rectangle([196, 0, 316, 52], fill=(84, 84, 90, 255))
    d.line([0, 48, s, 48], fill=dark, width=5)
    _stitch(d, [(0, 60), (s, 60)])
    # centre zip with teeth + pull
    d.rectangle([246, 46, 266, 470], fill=(88, 88, 94, 255))
    for zy in range(56, 462, 14):
        d.line([248, zy, 264, zy + 6], fill=lite, width=3)
    d.rectangle([248, 118, 264, 150], fill=(52, 52, 56, 255))
    d.rectangle([252, 150, 260, 176], fill=(170, 170, 176, 255))
    # chest pockets with flaps (front, either side of zip)
    for x0 in (128, 306):
        d.rectangle([x0, 150, x0 + 78, 238], fill=(176, 176, 182, 110))
        d.rectangle([x0, 150, x0 + 78, 182], fill=(140, 140, 146, 200))
        d.line([x0, 182, x0 + 78, 182], fill=dark, width=4)
        _stitch(d, [(x0 + 5, 188), (x0 + 5, 232), (x0 + 73, 232), (x0 + 73, 188)])
        d.ellipse([x0 + 32, 158, x0 + 46, 172], fill=dark)
    # waist pockets, angled
    for x0, flip in ((96, 1), (338, -1)):
        d.polygon([(x0, 356), (x0 + 78 * flip, 330), (x0 + 78 * flip, 356),
                   (x0, 384)], fill=(120, 120, 126, 220))
        _stitch(d, [(x0, 362), (x0 + 78 * flip, 336)])
    # shoulder + side seams
    d.line([24, 84, 196, 52], fill=mid, width=5); d.line([488, 84, 316, 52], fill=mid, width=5)
    _stitch(d, [(24, 94), (196, 62)]); _stitch(d, [(488, 94), (316, 62)])
    d.line([58, 120, 58, 470], fill=mid, width=4); d.line([454, 120, 454, 470], fill=mid, width=4)
    # hem band with ribbing
    d.rectangle([0, 462, s, s], fill=(138, 138, 144, 255))
    for hx_ in range(0, s, 16):
        d.line([hx_, 464, hx_, s], fill=(104, 104, 110, 255), width=5)
    d.line([0, 462, s, 462], fill=dark, width=5)
    save(grain(img, 3.5, 575), 'jacketDetail.png')

SELECTIVE = {
    'grass': grass, 'dirt': dirt, 'sand': sand, 'rice': rice,
    'water': water, 'leaf': leaf, 'rock': rock, 'thatch': thatch,
    'roofTile': roof_tile, 'wallPlaster': wall_plaster,
    'stone': stone, 'palmBark': palm_bark, 'treeBark': tree_bark,
    'distantHill': distant_hill, 'denim': denim, 'skin': skin_tex,
    'hair': hair_tex, 'stripes': stripes, 'crate': crate,
    'metal': metal, 'glass': glass, 'vehicleGlass': vehicle_glass,
    'frond': frond, 'grassTuft': grass_tuft, 'bush': bush,
    'foliageCard': foliage_card, 'cloud': cloud,
    'cloudShadow': cloud_shadow, 'groundPatch': ground_patch,
    'pathEdge': path_edge, 'blobShadow': blob_shadow,
    'sunGlow': sun_glow, 'sky': sky,
}

def main(argv=None):
    import sys
    names = list(argv if argv is not None else sys.argv[1:])
    if names:
        for name in names:
            fn = SELECTIVE.get(name)
            if fn is None:
                raise SystemExit(f'unknown texture {name!r}; '
                                 f'known: {sorted(SELECTIVE)}')
            fn()
        print('DONE (selective) ->', OUT)
        return
    grass(); dirt(); sand(); rice(); water(); leaf(); rock()
    wood('wood.png', [(0, '#63452a'), (.45, '#85603a'), (.8, '#a37a4c'), (1, '#bb9160')], 441)
    wood('woodDark.png', [(0, '#34220f'), (.45, '#4e341c'), (.8, '#684626'), (1, '#7f5a34')],
         443, size=1024, plank_w=256, weather=0.28)
    thatch(); roof_tile(); wall_plaster(); stone(); palm_bark(); tree_bark(); distant_hill()
    fabric('fabric.png', [(0, '#bdbdbd'), (.5, '#e2e2e2'), (1, '#fbfbfb')], 447, size=512, weave=4)
    denim(); skin_tex(); hair_tex(); stripes(); crate(); metal(); glass(); vehicle_glass()
    shirt_detail(); pants_detail(); vest(); boot(); gun_metal(); gun_polymer()
    krama(); camo(); jacket_detail()
    frond(); grass_tuft(); bush(); foliage_card(); cloud(); cloud_shadow()
    ground_patch(); path_edge(); blob_shadow(); sun_glow(); sky()
    faces(); eye_tex()
    print('DONE ->', OUT)

if __name__ == '__main__':
    main()
