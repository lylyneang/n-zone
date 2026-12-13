#!/usr/bin/env python3
"""
N Zone - original procedural texture generator.
All textures are generated from scratch with PIL/numpy (seeded noise + drawing).
No third-party assets, no downloads. Output: Assets/Resources/Textures/*.png
Tiling textures use periodic (wrap-around) value noise / periodic patterns so
edges tile seamlessly.
"""
import os, math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Resources", "Textures")
os.makedirs(OUT, exist_ok=True)
rng_global = np.random.default_rng(20261213)

# ---------- helpers ----------
def hx(c):
    c = c.lstrip('#'); return tuple(int(c[i:i+2], 16) for i in (0, 2, 4))

def fbm(size, cells=4, octaves=5, seed=0, cells_y=None):
    """Periodic value-noise fbm in [0,1], shape (size,size). Tiles seamlessly."""
    rng = np.random.default_rng(seed)
    cy = cells_y if cells_y is not None else cells
    total = np.zeros((size, size), dtype=np.float64); amp = 1.0; norm = 0.0
    cx, cyy = cells, cy
    ys, xs = np.mgrid[0:size, 0:size].astype(np.float64)
    for _ in range(octaves):
        grid = rng.random((cyy, cx))
        u = xs / size * cx; v = ys / size * cyy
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

def mix(a, b, t):
    a = np.array(a, dtype=float); b = np.array(b, dtype=float)
    if np.isscalar(t): return tuple(int(round(v)) for v in a * (1 - t) + b * t)
    return np.clip(a * (1 - t[..., None]) + b * t[..., None], 0, 255).astype(np.uint8)

def save(img, name):
    img.save(os.path.join(OUT, name), optimize=True)
    print(name, img.size, img.mode)

def speckle(img, n, colors, rmin=1, rmax=3, seed=1, alpha=160):
    """Wrapped speckles (drawn at 9 offsets) so tiling is preserved."""
    rng = np.random.default_rng(seed); W, H = img.size
    ov = Image.new('RGBA', img.size, (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
    for _ in range(n):
        x, y = rng.random() * W, rng.random() * H
        r = rng.uniform(rmin, rmax); c = colors[rng.integers(len(colors))]
        a = int(alpha * rng.uniform(0.4, 1.0))
        for dx in (-W, 0, W):
            for dy in (-H, 0, H):
                d.ellipse([x + dx - r, y + dy - r, x + dx + r, y + dy + r], fill=c + (a,))
    return Image.alpha_composite(img.convert('RGBA'), ov).convert('RGB')

def streaks(img, n, colors, length=(8, 30), width=1, seed=2, alpha=120, angle=90, spread=25):
    """Wrapped short strokes."""
    rng = np.random.default_rng(seed); W, H = img.size
    ov = Image.new('RGBA', img.size, (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
    for _ in range(n):
        x, y = rng.random() * W, rng.random() * H
        L = rng.uniform(*length); ang = math.radians(angle + rng.uniform(-spread, spread))
        x2, y2 = x + L * math.cos(ang), y + L * math.sin(ang)
        c = colors[rng.integers(len(colors))]; a = int(alpha * rng.uniform(0.4, 1))
        for dx in (-W, 0, W):
            for dy in (-H, 0, H):
                d.line([x + dx, y + dy, x2 + dx, y2 + dy], fill=c + (a,), width=width)
    return Image.alpha_composite(img.convert('RGBA'), ov).convert('RGB')

S = 512
# ---------- ground / nature tiling ----------
def grass():
    t = 0.65 * fbm(S, 6, 5, 11) + 0.35 * fbm(S, 48, 3, 12)
    img = Image.fromarray(ramp(t, [(0, '#2e5d1e'), (.45, '#477a28'), (.75, '#63963a'), (1, '#8ab354')]))
    img = streaks(img, 9000, [hx('#2a551c'), hx('#5d9436'), hx('#7fb04c'), hx('#a4c46a')],
                  length=(6, 15), width=2, seed=13, alpha=190, angle=-90, spread=35)
    img = speckle(img, 260, [hx('#6b5a33'), hx('#8a7a45')], 1, 3, seed=14, alpha=90)
    save(img, 'grass.png')

def dirt():
    t = 0.6 * fbm(S, 5, 5, 21) + 0.4 * fbm(S, 32, 4, 22)
    img = Image.fromarray(ramp(t, [(0, '#4a3421'), (.4, '#66482c'), (.75, '#85603c'), (1, '#a37c50')]))
    img = speckle(img, 2400, [hx('#3a2817'), hx('#77552f'), hx('#97744a'), hx('#b08d5e')], 1, 3.5, seed=23, alpha=170)
    img = speckle(img, 160, [hx('#8d8578'), hx('#6e675c')], 2, 5, seed=24, alpha=200)
    save(img, 'dirt.png')

def sand():
    t = 0.55 * fbm(S, 4, 4, 31) + 0.45 * fbm(S, 64, 3, 32)
    ys, xs = np.mgrid[0:S, 0:S]
    ripple = 0.5 + 0.5 * np.sin(2 * np.pi * (ys * 6 + 18 * fbm(S, 3, 3, 33)) / S)
    t = np.clip(t * 0.85 + ripple * 0.15, 0, 1)
    img = Image.fromarray(ramp(t, [(0, '#c2a06b'), (.5, '#dcbc85'), (1, '#f0d9a8')]))
    img = speckle(img, 3000, [hx('#b28e55'), hx('#e8cd97'), hx('#fff0c8')], 0.6, 1.6, seed=34, alpha=150)
    save(img, 'sand.png')

def rice():
    # flooded paddy: reflective water + rows of green shoots (row period 64 divides 512)
    t = fbm(S, 5, 5, 41)
    arr = ramp(t, [(0, '#3d6b66'), (.5, '#5d918a'), (.8, '#8fb8ad'), (1, '#c4ddd2')]).astype(float)
    ys, xs = np.mgrid[0:S, 0:S]
    sheen = np.clip(np.sin(2 * np.pi * (xs * 2 + ys * 3) / S + 4 * fbm(S, 4, 3, 42)), 0, 1) ** 3
    arr += sheen[..., None] * np.array([38, 42, 40])
    # muddy row bands under shoots
    band = np.exp(-((ys % 64) - 32) ** 2 / (2 * 11 ** 2))
    arr = arr * (1 - 0.35 * band[..., None]) + np.array([74, 62, 40]) * (0.35 * band[..., None])
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    # shoots: clusters along each row, wrapped
    rng = np.random.default_rng(43); ov = Image.new('RGBA', (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
    greens = [hx('#3f7d24'), hx('#579c2f'), hx('#74b843'), hx('#93cc5c')]
    for row in range(8):
        y0 = row * 64 + 32
        for cx in range(0, S, 32):
            bx = cx + rng.uniform(-7, 7)
            for _ in range(9):
                x = bx + rng.uniform(-6, 6); L = rng.uniform(20, 38)
                lean = rng.uniform(-8, 8); c = greens[rng.integers(4)]
                for dx in (-S, 0, S):
                    for dy in (-S, 0, S):
                        d.line([x + dx, y0 + dy, x + lean + dx, y0 - L + dy], fill=c + (240,), width=3)
                        d.line([x + dx, y0 + dy, x - lean * .7 + dx, y0 - L * .8 + dy], fill=c + (200,), width=1)
            for dx in (-S, 0, S):
                d.ellipse([bx + dx - 7, y0 - 3, bx + dx + 7, y0 + 4], fill=(30, 55, 45, 110))
    img = Image.alpha_composite(img.convert('RGBA'), ov).convert('RGB')
    save(img, 'rice.png')

def water():
    ys, xs = np.mgrid[0:S, 0:S].astype(float)
    n = fbm(S, 6, 5, 51)
    wave = 0.5 + 0.5 * np.sin(2 * np.pi * (xs * 5 + ys * 2) / S + 7 * n)
    wave2 = 0.5 + 0.5 * np.sin(2 * np.pi * (xs * -3 + ys * 7) / S + 6 * fbm(S, 5, 4, 52))
    t = np.clip(0.45 * n + 0.3 * wave + 0.25 * wave2, 0, 1)
    arr = ramp(t, [(0, '#175263'), (.4, '#22707f'), (.75, '#348b99'), (1, '#6fb3ba')]).astype(float)
    glint = np.clip(wave * wave2 - 0.55, 0, 1) ** 2 * 1.2
    arr += glint[..., None] * np.array([70, 85, 80])
    save(Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8)), 'water.png')

def leaf():
    t = fbm(S, 8, 5, 61)
    img = Image.fromarray(ramp(t, [(0, '#1d4718'), (.5, '#2f6623'), (1, '#478233')]))
    rng = np.random.default_rng(62); ov = Image.new('RGBA', (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
    greens = [hx('#26591d'), hx('#38752a'), hx('#4c9136'), hx('#66a844'), hx('#83bd58'), hx('#1a3f15')]
    for _ in range(2600):
        x, y = rng.random() * S, rng.random() * S
        L = rng.uniform(14, 34); Wd = L * rng.uniform(0.32, 0.45); ang = rng.uniform(0, 2 * math.pi)
        c = greens[rng.integers(len(greens))]
        pts = []
        for k in range(9):
            f = k / 8; along = (f - 0.5) * L; wid = math.sin(f * math.pi) * Wd / 2
            pts.append((along, wid))
        for k in range(7, -1, -1):
            f = k / 8; along = (f - 0.5) * L; wid = math.sin(f * math.pi) * Wd / 2
            pts.append((along, -wid))
        ca, sa = math.cos(ang), math.sin(ang)
        poly = [(x + a * ca - b * sa, y + a * sa + b * ca) for a, b in pts]
        for dx in (-S, 0, S):
            for dy in (-S, 0, S):
                d.polygon([(px + dx, py + dy) for px, py in poly], fill=c + (235,))
    img = Image.alpha_composite(img.convert('RGBA'), ov).convert('RGB')
    img = speckle(img, 500, [hx('#173d12'), hx('#9ccb6e')], 1, 3, seed=63, alpha=110)
    save(img, 'leaf.png')

def rock():
    t = 0.6 * fbm(S, 7, 6, 71) + 0.4 * fbm(S, 40, 4, 72)
    # faceted feel via quantised noise blend
    t = np.clip(t * 0.75 + np.round(t * 7) / 7 * 0.25, 0, 1)
    img = Image.fromarray(ramp(t, [(0, '#4c4a46'), (.4, '#6e6a63'), (.75, '#918c82'), (1, '#b3ada1')]))
    img = streaks(img, 700, [hx('#3c3a36'), hx('#a39d90')], length=(10, 42), width=1, seed=73, alpha=90, angle=65, spread=50)
    img = speckle(img, 1200, [hx('#55524c'), hx('#9d978a')], 0.8, 2.5, seed=74, alpha=140)
    save(img, 'rock.png')

# ---------- built surfaces ----------
def wood(name, base_stops, seed, plank_w=128):
    ys, xs = np.mgrid[0:S, 0:S].astype(float)
    grain_n = fbm(S, 64, 3, seed, cells_y=3)          # fast across x, slow along y
    rings = 0.5 + 0.5 * np.sin(2 * np.pi * (xs % plank_w) / 17.0 + 5 * grain_n + (xs // plank_w) * 2.1)
    t = np.clip(0.55 * grain_n + 0.45 * rings, 0, 1)
    arr = ramp(t, base_stops).astype(float)
    rng = np.random.default_rng(seed + 1)
    plank_tint = rng.uniform(0.86, 1.1, size=S // plank_w)
    arr *= plank_tint[(xs // plank_w).astype(int)][..., None]
    # plank gaps + staggered end joints (period 256 in y)
    gap = ((xs % plank_w) < 3) | ((xs % plank_w) > plank_w - 3)
    joint = np.zeros_like(gap)
    for i in range(S // plank_w):
        jy = (i * 128 + 64) % S
        joint |= (xs // plank_w == i) & (np.abs(((ys - jy + S // 2) % S) - S // 2) < 2)
    arr[gap | joint] *= 0.35
    # knots
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    ov = Image.new('RGBA', (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
    for _ in range(10):
        x = rng.integers(0, S // plank_w) * plank_w + rng.uniform(25, plank_w - 25)
        y = rng.random() * S
        for r in (9, 6, 3):
            for dx in (-S, 0, S):
                for dy in (-S, 0, S):
                    d.ellipse([x + dx - r, y + dy - r * 1.5, x + dx + r, y + dy + r * 1.5],
                              outline=(40, 24, 12, 130), width=2)
    img = Image.alpha_composite(img.convert('RGBA'), ov).convert('RGB')
    # nail heads near joints
    d = ImageDraw.Draw(img)
    for i in range(S // plank_w):
        for nx in (14, plank_w - 14):
            for ny in ((i * 128 + 64) % S + 14, (i * 128 + 64) % S - 14):
                d.ellipse([i * plank_w + nx - 3, ny % S - 3, i * plank_w + nx + 3, ny % S + 3], fill=(52, 48, 46))
    save(img, name)

def thatch():
    t = fbm(S, 32, 3, 81, cells_y=4)
    img = Image.fromarray(ramp(t, [(0, '#6e5526'), (.5, '#93763a'), (1, '#b99a55')]))
    rng = np.random.default_rng(82); ov = Image.new('RGBA', (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
    cols = [hx('#7d6230'), hx('#a38343'), hx('#c2a35e'), hx('#5d471f'), hx('#d3b878')]
    for _ in range(6500):
        x, y = rng.random() * S, rng.random() * S
        L = rng.uniform(45, 110); lean = rng.uniform(-7, 7)
        c = cols[rng.integers(len(cols))]
        for dx in (-S, 0, S):
            for dy in (-S, 0, S):
                d.line([x + dx, y + dy, x + lean + dx, y + L + dy], fill=c + (170,), width=2)
    img = Image.alpha_composite(img.convert('RGBA'), ov).convert('RGB')
    # horizontal binding rows every 128
    arr = np.asarray(img).astype(float); ys = np.mgrid[0:S, 0:S][0]
    shadow = np.exp(-(((ys % 128) - 120) ** 2) / (2 * 7 ** 2))
    arr *= (1 - 0.24 * shadow[..., None])
    save(Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8)), 'thatch.png')

def roof_tile():
    ys, xs = np.mgrid[0:S, 0:S].astype(float)
    col_w, row_h = 64, 85.333333  # 8 cols, 6 rows tile exactly (use phase math)
    phase = (xs % col_w) / col_w
    cyl = np.sin(phase * math.pi) ** 0.8                       # barrel shading
    row_phase = ((ys % (S / 6)) / (S / 6))
    lip = np.clip(1 - row_phase * 5, 0, 1)                     # shadow under overlap
    n = fbm(S, 24, 4, 91)
    t = np.clip(0.12 + 0.78 * cyl + 0.3 * (n - 0.5), 0, 1)
    arr = ramp(t, [(0, '#7c3b26'), (.45, '#a55536'), (.8, '#c26f47'), (1, '#d98d5f')]).astype(float)
    rng = np.random.default_rng(92)
    tile_tint = rng.uniform(0.85, 1.12, size=(6, 8))
    ti = tile_tint[(ys // (S / 6)).astype(int) % 6, (xs // col_w).astype(int) % 8]
    arr *= ti[..., None]
    arr *= (1 - 0.45 * lip[..., None])
    gap = (phase < 0.045) | (phase > 0.955)
    arr[gap] *= 0.45
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    img = speckle(img, 900, [hx('#6e3420'), hx('#e0a173')], 0.8, 2.4, seed=93, alpha=110)
    save(img, 'roofTile.png')

def wall_plaster():
    t = 0.7 * fbm(S, 4, 5, 101) + 0.3 * fbm(S, 40, 3, 102)
    img = Image.fromarray(ramp(t, [(0, '#d9c39c'), (.5, '#ecd9b4'), (1, '#f7ecd2')]))
    stain = fbm(S, 3, 4, 103)
    arr = np.asarray(img).astype(float)
    arr = arr * (1 - 0.16 * np.clip(stain - 0.55, 0, 1)[..., None] * 2) \
          + np.array([150, 118, 78]) * (0.16 * np.clip(stain - 0.55, 0, 1)[..., None] * 2)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    img = speckle(img, 1600, [hx('#cbb287'), hx('#fff6de')], 0.6, 1.8, seed=104, alpha=100)
    img = streaks(img, 60, [hx('#b89a6e')], length=(20, 70), width=1, seed=105, alpha=55, angle=90, spread=8)
    save(img, 'wallPlaster.png')

def stone():
    # ashlar blocks: row h 64, block w 128, offset alternate rows
    ys, xs = np.mgrid[0:S, 0:S].astype(float)
    row = (ys // 64).astype(int); off = (row % 2) * 64
    col = ((xs + off) // 128).astype(int)
    rng = np.random.default_rng(111)
    tint = rng.uniform(0.8, 1.14, size=(8, 8))
    n = 0.6 * fbm(S, 10, 5, 112) + 0.4 * fbm(S, 48, 3, 113)
    arr = ramp(n, [(0, '#5d5a54'), (.5, '#807c73'), (1, '#a39d90')]).astype(float)
    arr *= tint[row % 8, col % 8][..., None]
    mortar_y = (ys % 64) < 4
    mortar_x = ((xs + off) % 128) < 4
    arr[mortar_y | mortar_x] = np.array([66, 62, 56])
    # bevel highlight just below top mortar
    bev = ((ys % 64) >= 4) & ((ys % 64) < 8)
    arr[bev] *= 1.14
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    img = speckle(img, 2000, [hx('#4e4b45'), hx('#b5afa2')], 0.7, 2.2, seed=114, alpha=130)
    save(img, 'stone.png')

# ---------- small tiling 256 ----------
def fabric(name, stops, seed, weave=2):
    s = 256; ys, xs = np.mgrid[0:s, 0:s]
    n = fbm(s, 6, 4, seed)
    w = ((xs // weave + ys // weave) % 2) * 0.5 + ((xs % (weave * 2)) / (weave * 2)) * 0.25
    t = np.clip(0.35 + 0.45 * n + 0.2 * (w - 0.5), 0, 1)
    img = Image.fromarray(ramp(t, stops))
    img = speckle(img, 500, [hx('#000000'), hx('#ffffff')], 0.5, 1.2, seed=seed + 1, alpha=28)
    save(img, name)

def skin_tex():
    s = 256; t = 0.65 * fbm(s, 5, 5, 131) + 0.35 * fbm(s, 40, 3, 132)
    img = Image.fromarray(ramp(t, [(0, '#e3c3a4'), (.5, '#f0d3b4'), (1, '#f9e3c8')]))
    img = speckle(img, 700, [hx('#d9ae8c'), hx('#fbe9d2')], 0.5, 1.4, seed=133, alpha=70)
    save(img, 'skin.png')

def hair_tex():
    s = 256; ys, xs = np.mgrid[0:s, 0:s].astype(float)
    strand = 0.5 + 0.5 * np.sin(2 * np.pi * xs * 42 / s + 6 * fbm(s, 20, 3, 141, cells_y=2))
    t = np.clip(0.3 + 0.5 * strand + 0.35 * (fbm(s, 24, 3, 142, cells_y=3) - 0.5), 0, 1)
    img = Image.fromarray(ramp(t, [(0, '#4a4a4c'), (.5, '#7a7a7e'), (1, '#a8a8ac')]))
    img = streaks(img, 900, [hx('#3a3a3c'), hx('#bdbdc2')], length=(30, 90), width=1,
                  seed=143, alpha=90, angle=90, spread=6)
    save(img, 'hair.png')

def stripes():
    s = 256; xs = np.mgrid[0:s, 0:s][1]
    band = ((xs // 32) % 2).astype(float)
    n = fbm(s, 8, 4, 151)
    t = np.clip(0.25 + 0.65 * band + 0.18 * (n - 0.5), 0, 1)
    # thin pinstripe at band edge
    t[(xs % 32) < 3] = 0.08
    save(Image.fromarray(ramp(t, [(0, '#9a9a9e'), (.5, '#cfcfd2'), (1, '#ffffff')])), 'stripes.png')

def crate():
    s = 256
    ys, xs = np.mgrid[0:s, 0:s].astype(float)
    grain = fbm(s, 48, 3, 161, cells_y=3)
    rings = 0.5 + 0.5 * np.sin(2 * np.pi * ys / 13.0 + 5 * fbm(s, 3, 3, 162, cells_y=40))
    t = np.clip(0.5 * grain + 0.5 * rings, 0, 1)
    arr = ramp(t, [(0, '#7d5a33'), (.5, '#a17645'), (1, '#c2985f')]).astype(float)
    # horizontal slats
    arr[(ys % 64) < 3] *= 0.4
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    d = ImageDraw.Draw(img)
    frame = hx('#8a6538'); dark = hx('#4e371c'); lite = hx('#bd9257')
    # diagonal brace (under frame)
    d.polygon([(28, 228), (228, 28), (256, 28), (256, 56), (56, 256), (28, 256)], fill=hx('#966f3d'))
    d.line([28, 228, 228, 28], fill=dark, width=3); d.line([56, 256, 256, 56], fill=dark, width=3)
    # frame border
    for (x0, y0, x1, y1) in [(0, 0, 256, 30), (0, 226, 256, 256), (0, 0, 30, 256), (226, 0, 256, 256)]:
        d.rectangle([x0, y0, x1, y1], fill=frame)
        d.rectangle([x0, y0, x1, y1], outline=dark, width=3)
    d.line([0, 4, 256, 4], fill=lite, width=3); d.line([4, 0, 4, 256], fill=lite, width=3)
    # grain lines on frame + nails
    rng = np.random.default_rng(163)
    for _ in range(120):
        x, y = rng.random() * 256, rng.random() * 256
        if x < 30 or x > 226 or y < 30 or y > 226:
            d.line([x, y, x + rng.uniform(14, 40), y + rng.uniform(-2, 2)], fill=(110, 78, 42), width=1)
    for nx, ny in [(15, 15), (241, 15), (15, 241), (241, 241), (128, 15), (128, 241), (15, 128), (241, 128)]:
        d.ellipse([nx - 4, ny - 4, nx + 4, ny + 4], fill=(58, 54, 50), outline=(30, 28, 26))
    save(img, 'crate.png')

def metal():
    s = 256; t = 0.6 * fbm(s, 8, 5, 171) + 0.4 * fbm(s, 64, 3, 172, cells_y=6)
    img = Image.fromarray(ramp(t, [(0, '#26292e'), (.5, '#3a3f46'), (1, '#565d66')]))
    img = streaks(img, 120, [hx('#1c1f23'), hx('#6b737e')], length=(20, 80), width=1,
                  seed=173, alpha=34, angle=0, spread=4)
    img = speckle(img, 350, [hx('#1e2126'), hx('#7a828d')], 0.5, 1.5, seed=174, alpha=70)
    save(img, 'metal.png')

def glass():
    s = 256; ys, xs = np.mgrid[0:s, 0:s].astype(float)
    t = np.clip(0.55 - 0.35 * (ys / s) + 0.3 * (fbm(s, 4, 4, 181) - 0.5), 0, 1)
    arr = ramp(t, [(0, '#18242e'), (.55, '#2c4252'), (1, '#4d6a7e')]).astype(float)
    # diagonal reflection streaks (periodic in x+y)
    diag = ((xs + ys) % 128)
    streak = np.exp(-((diag - 40) ** 2) / (2 * 9 ** 2)) + 0.6 * np.exp(-((diag - 78) ** 2) / (2 * 5 ** 2))
    arr += streak[..., None] * np.array([52, 62, 66])
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 255, 255], outline=(16, 22, 28), width=6)
    d.line([128, 0, 128, 256], fill=(16, 22, 28), width=5)
    d.line([0, 128, 256, 128], fill=(16, 22, 28), width=5)
    save(img, 'glass.png')

# ---------- alpha sprites ----------
def frond():
    W, H = 512, 256; SS = 2
    img = Image.new('RGBA', (W * SS, H * SS), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
    rng = np.random.default_rng(191)
    # stem: gentle arc from left-center to right, drooping
    def stem_y(x): return (H * 0.42 + 58 * (x / W) ** 2) * SS
    pts = [(x * SS, stem_y(x)) for x in range(0, W, 8)]
    d.line(pts, fill=(74, 96, 38, 255), width=7 * SS)
    greens = [(38, 96, 32), (52, 122, 38), (70, 148, 48), (92, 170, 60), (46, 110, 44)]
    for i in range(64):
        f = i / 63; x = 14 + f * (W - 40); y = stem_y(x) / SS
        L = (118 * math.sin(math.pi * (0.12 + 0.8 * f)) + 22) * (1 - 0.25 * f)
        for side in (-1, 1):
            ang = math.radians(side * rng.uniform(48, 62) - 8)
            # leaflet as tapered curved polygon, 3 segments drooping
            p = [(x, y)]; cxp, cyp = x, y; a = ang
            for seg in range(3):
                step = L / 3; cxp += step * math.cos(a); cyp += step * math.sin(a)
                p.append((cxp, cyp)); a += math.radians(side * 13)
            c = greens[rng.integers(len(greens))]
            wdt = max(2.8, 5.2 * (1 - f * 0.5))
            for k in range(len(p) - 1):
                d.line([p[k][0] * SS, p[k][1] * SS, p[k + 1][0] * SS, p[k + 1][1] * SS],
                       fill=c + (255,), width=int(wdt * SS * (1 - k * 0.28)))
    d.line(pts, fill=(92, 116, 48, 255), width=3 * SS)
    img = img.resize((W, H), Image.LANCZOS)
    save(img, 'frond.png')

def grass_tuft():
    s = 256; SS = 2
    img = Image.new('RGBA', (s * SS, s * SS), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
    rng = np.random.default_rng(201)
    greens = [(44, 104, 34), (62, 132, 42), (84, 158, 54), (110, 182, 70), (36, 88, 30)]
    for _ in range(90):
        bx = s / 2 + rng.normal(0, 34); by = s - 6
        h = rng.uniform(95, 225) * (1 - abs(bx - s / 2) / 260)
        lean = (bx - s / 2) * rng.uniform(0.5, 1.1) + rng.uniform(-16, 16)
        c = greens[rng.integers(len(greens))]
        # tapered blade: quadratic-ish polygon
        tip = (bx + lean, by - h)
        mid = (bx + lean * 0.35, by - h * 0.55); wdt = rng.uniform(3.2, 5.6)
        poly = [(bx - wdt, by), (mid[0] - wdt * 0.45, mid[1]), tip,
                (mid[0] + wdt * 0.45, mid[1]), (bx + wdt, by)]
        d.polygon([(x * SS, y * SS) for x, y in poly], fill=c + (255,))
    img = img.resize((s, s), Image.LANCZOS)
    save(img, 'grassTuft.png')

def bush():
    s = 256; SS = 2
    img = Image.new('RGBA', (s * SS, s * SS), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
    rng = np.random.default_rng(211)
    # silhouette blobs
    blobs = [(128, 138, 92), (74, 162, 58), (182, 162, 58), (100, 104, 56), (158, 100, 54), (128, 176, 66)]
    for (x, y, r) in blobs:
        d.ellipse([(x - r) * SS, (y - r * 0.82) * SS, (x + r) * SS, (y + r * 0.82) * SS],
                  fill=(34, 82, 30, 255))
    greens = [(40, 98, 34), (56, 124, 42), (76, 150, 52), (98, 174, 66), (28, 72, 26), (122, 196, 82)]
    def inside(x, y):
        return any(((x - bx) / r) ** 2 + ((y - by) / (r * 0.82)) ** 2 < 0.92 for bx, by, r in blobs)
    placed = 0
    while placed < 1500:
        x, y = rng.uniform(8, 248), rng.uniform(20, 240)
        if not inside(x, y): continue
        L = rng.uniform(11, 26); Wd = L * 0.42; ang = rng.uniform(0, 2 * math.pi)
        light = np.clip(1.15 - y / 256, 0.45, 1.1)
        base = greens[rng.integers(len(greens))]
        c = tuple(min(255, int(v * light)) for v in base)
        pts = []
        for k in range(7):
            f = k / 6; pts.append(((f - .5) * L, math.sin(f * math.pi) * Wd / 2))
        for k in range(5, -1, -1):
            f = k / 6; pts.append(((f - .5) * L, -math.sin(f * math.pi) * Wd / 2))
        ca, sa = math.cos(ang), math.sin(ang)
        d.polygon([((x + a * ca - b * sa) * SS, (y + a * sa + b * ca) * SS) for a, b in pts],
                  fill=c + (255,))
        placed += 1
    # a few tiny berries/flowers for life
    for _ in range(26):
        x, y = rng.uniform(30, 226), rng.uniform(50, 220)
        if inside(x, y):
            d.ellipse([(x - 2.6) * SS, (y - 2.6) * SS, (x + 2.6) * SS, (y + 2.6) * SS],
                      fill=(196, 84, 70, 255))
    img = img.resize((s, s), Image.LANCZOS)
    save(img, 'bush.png')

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
    W, H = 64, 512
    stops = [(0.0, '#3a7bd5'), (0.35, '#5f9ede'), (0.62, '#93c4e8'),
             (0.82, '#cfe8f2'), (0.93, '#f2e3c2'), (1.0, '#f7d9ae')]
    t = np.linspace(0, 1, H)[:, None] * np.ones((1, W))
    save(Image.fromarray(ramp(t, stops)), 'sky.png')

# ---------- faces ----------
def soft_ellipse(d, box, fill):
    d.ellipse(box, fill=fill)

def draw_face(name, skin, female, eye_dx, eye_w, eye_h, brow_t, brow_arch,
              nose_w, lip, lip_full, blush, stubble, seed, iris='#3a2415',
              cheek=0.5, jaw_shadow=0.35):
    SS = 3; s = 512 * SS
    skin_c = hx(skin)
    shadow = tuple(int(v * 0.82) for v in skin_c)
    deep = tuple(int(v * 0.66) for v in skin_c)
    lite = tuple(min(255, int(v * 1.09 + 10)) for v in skin_c)
    # base: vertical + radial shading over whole texture (wraps sphere)
    ys, xs = np.mgrid[0:512, 0:512].astype(float)
    shade = 1.0 - 0.16 * ((xs - 256) / 300) ** 2 - 0.10 * np.clip((ys - 330) / 182, 0, 1) \
            + 0.05 * np.exp(-((ys - 150) ** 2) / (2 * 90 ** 2))
    base = np.clip(np.array(skin_c)[None, None, :] * shade[..., None], 0, 255).astype(np.uint8)
    img = Image.fromarray(base).resize((s, s), Image.BILINEAR).convert('RGBA')
    def L(v): return v * SS
    def layer():
        im = Image.new('RGBA', (s, s), (0, 0, 0, 0)); return im, ImageDraw.Draw(im)
    def comp(im, blur=0):
        nonlocal img
        if blur: im = im.filter(ImageFilter.GaussianBlur(blur * SS))
        img = Image.alpha_composite(img, im)

    # ears (sides of head)
    for ex in (110, 402):
        im, d = layer()
        d.ellipse([L(ex - 16), L(230), L(ex + 16), L(286)], fill=shadow + (150,))
        d.ellipse([L(ex - 11), L(238), L(ex + 11), L(278)], fill=skin_c + (210,))
        d.arc([L(ex - 7), L(244), L(ex + 7), L(270)], 300, 130, fill=deep + (110,), width=int(2.2 * SS))
        d.ellipse([L(ex - 3), L(254), L(ex + 4), L(266)], fill=shadow + (110,))
        comp(im, 2.4)

    # soft face-plane shading: cheekbones, temples, jaw, chin, forehead light
    im, d = layer()
    d.ellipse([L(176), L(96), L(336), L(212)], fill=lite + (70,))                    # forehead
    for cx in (256 - 78, 256 + 78):
        d.ellipse([L(cx - 44), L(238), L(cx + 44), L(306)], fill=lite + (52,))        # cheeks
        d.ellipse([L(cx - 40), L(292), L(cx + 40), L(348)], fill=shadow + (int(46 * cheek),))
    d.ellipse([L(196), L(356), L(316), L(430)], fill=shadow + (int(80 * jaw_shadow),))  # under-jaw
    d.ellipse([L(228), L(338), L(284), L(384)], fill=lite + (46,))                    # chin
    for tx in (168, 344):
        d.ellipse([L(tx - 30), L(150), L(tx + 30), L(250)], fill=shadow + (40,))      # temples
    comp(im, 16)

    if blush:
        im, d = layer()
        for cx in (256 - 72, 256 + 72):
            d.ellipse([L(cx - 34), L(262), L(cx + 34), L(300)], fill=(226, 128, 108, 62))
        comp(im, 12)

    # eye sockets shadow
    im, d = layer()
    for sgn in (-1, 1):
        ex = 256 + sgn * eye_dx
        d.ellipse([L(ex - eye_w * 0.72), L(215 - eye_h * 1.25), L(ex + eye_w * 0.72), L(215 + eye_h * 1.05)],
                  fill=shadow + (66,))
    comp(im, 7)

    # nose shading (before features): bridge highlight, side shadows, tip, nostrils
    im, d = layer()
    d.polygon([(L(256 - 7), L(222)), (L(256 + 7), L(222)), (L(256 + 9), L(262)), (L(256 - 9), L(262))],
              fill=lite + (88,))
    for sgn in (-1, 1):
        d.polygon([(L(256 + sgn * 8), L(226)), (L(256 + sgn * (nose_w * 0.62)), L(268)),
                   (L(256 + sgn * (nose_w * 0.95)), L(282)), (L(256 + sgn * 10), L(274))],
                  fill=shadow + (78,))
    d.ellipse([L(256 - 13), L(258), L(256 + 13), L(282)], fill=lite + (66,))          # tip
    comp(im, 5)
    im, d = layer()
    for sgn in (-1, 1):  # nostril wings + holes
        d.ellipse([L(256 + sgn * nose_w - 11), L(268), L(256 + sgn * nose_w + 11), L(288)],
                  fill=shadow + (72,))
    comp(im, 3.5)
    im, d = layer()
    for sgn in (-1, 1):
        nx = 256 + sgn * nose_w * 0.52
        d.ellipse([L(nx - 5.2), L(277), L(nx + 5.2), L(283.5)], fill=deep + (200,))
    d.ellipse([L(256 - nose_w * 0.8), L(284), L(256 + nose_w * 0.8), L(294)], fill=shadow + (70,))
    comp(im, 2.2)

    # eyes
    for sgn in (-1, 1):
        ex, ey = 256 + sgn * eye_dx, 215
        # almond white via mask
        mask = Image.new('L', (s, s), 0); md = ImageDraw.Draw(mask)
        pts_top, pts_bot = [], []
        for k in range(25):
            f = k / 24; x = ex - eye_w / 2 + f * eye_w
            bulge = math.sin(f * math.pi) ** 0.75
            pts_top.append((L(x), L(ey - eye_h * 0.62 * bulge)))
            pts_bot.append((L(x), L(ey + eye_h * 0.42 * bulge)))
        md.polygon(pts_top + pts_bot[::-1], fill=255)
        eye_im = Image.new('RGBA', (s, s), (0, 0, 0, 0)); ed = ImageDraw.Draw(eye_im)
        ed.rectangle([0, 0, s, s], fill=(246, 244, 240, 255))
        # iris + pupil + highlight
        ir = eye_h * 0.52; iris_c = hx(iris)
        ed.ellipse([L(ex - ir), L(ey - ir), L(ex + ir), L(ey + ir)], fill=iris_c + (255,))
        ed.ellipse([L(ex - ir), L(ey - ir), L(ex + ir), L(ey + ir)],
                   outline=tuple(int(v * 0.55) for v in iris_c) + (255,), width=int(2.4 * SS))
        for ang in range(0, 360, 24):  # iris striations
            a = math.radians(ang)
            ed.line([L(ex + ir * 0.35 * math.cos(a)), L(ey + ir * 0.35 * math.sin(a)),
                     L(ex + ir * 0.92 * math.cos(a)), L(ey + ir * 0.92 * math.sin(a))],
                    fill=tuple(min(255, int(v * 1.55 + 18)) for v in iris_c) + (110,), width=int(1.6 * SS))
        pr = ir * 0.46
        ed.ellipse([L(ex - pr), L(ey - pr), L(ex + pr), L(ey + pr)], fill=(12, 9, 8, 255))
        ed.ellipse([L(ex + ir * 0.18), L(ey - ir * 0.52), L(ex + ir * 0.52), L(ey - ir * 0.18)],
                   fill=(255, 255, 255, 235))
        ed.ellipse([L(ex - ir * 0.55), L(ey + ir * 0.3), L(ex - ir * 0.3), L(ey + ir * 0.55)],
                   fill=(255, 255, 255, 90))
        # corner pink (inner)
        ix = ex - sgn * eye_w * 0.46
        ed.ellipse([L(ix - 5), L(ey - 3.5), L(ix + 5), L(ey + 3.5)], fill=(214, 150, 140, 160))
        eye_im.putalpha(mask)
        img = Image.alpha_composite(img, eye_im)
        # upper lash line + eyelid crease + lower lid
        im, d = layer()
        lash_w = 4.6 if female else 3.4
        d.line(pts_top, fill=(34, 22, 16, 255), width=int(lash_w * SS), joint='curve')
        crease = [(L(ex - eye_w * 0.42 + (k / 20) * eye_w * 0.84),
                   L(ey - eye_h * 0.95 - math.sin(k / 20 * math.pi) * eye_h * 0.34)) for k in range(21)]
        d.line(crease, fill=shadow + (150,), width=int(2.2 * SS))
        d.line(pts_bot, fill=tuple(int(v * 0.72) for v in skin_c) + (170,), width=int(2 * SS))
        if female:  # subtle lashes flicking up at outer corner
            ox = ex + sgn * eye_w * 0.48
            for k in range(5):
                fx = ex + sgn * eye_w * (0.30 + 0.045 * k)
                fy = ey - eye_h * 0.52 * math.sin((0.80 + 0.045 * k) * math.pi)
                d.line([L(fx), L(fy), L(fx + sgn * 5), L(fy - 6)], fill=(30, 20, 14, 220),
                       width=int(1.8 * SS))
        comp(im, 0.7)

    # brows
    im, d = layer()
    brow_c = (46, 32, 22) if female else (36, 26, 18)
    for sgn in (-1, 1):
        ex = 256 + sgn * eye_dx
        pts = []
        for k in range(25):
            f = k / 24  # inner -> outer
            x = ex + sgn * (-eye_w * 0.52 + f * eye_w * 1.14)
            y = 215 - eye_h - 17 - math.sin(f * math.pi * 0.92) * brow_arch + f * (3 if female else 1)
            pts.append((x, y))
        for k in range(len(pts) - 1):
            taper = math.sin((k / (len(pts) - 1)) * math.pi * 0.85 + 0.12)
            d.line([L(pts[k][0]), L(pts[k][1]), L(pts[k + 1][0]), L(pts[k + 1][1])],
                   fill=brow_c + (242,), width=max(1, int(brow_t * taper * SS)))
    comp(im, 1.1)

    # lips
    lip_c = hx(lip); lip_dark = tuple(int(v * 0.62) for v in lip_c)
    lip_lite = tuple(min(255, int(v * 1.18 + 14)) for v in lip_c)
    mw = 34 + lip_full * 7; my = 320
    im, d = layer()
    # mouth shadow under lower lip + philtrum
    d.ellipse([L(256 - mw * 0.7), L(my + 12 + lip_full * 5), L(256 + mw * 0.7), L(my + 26 + lip_full * 5)],
              fill=shadow + (64,))
    d.line([L(252), L(296), L(252), L(my - 12)], fill=shadow + (60,), width=int(2.4 * SS))
    d.line([L(260), L(296), L(260), L(my - 12)], fill=shadow + (60,), width=int(2.4 * SS))
    comp(im, 4)
    im, d = layer()
    upper_h = 8 + lip_full * 4.5; lower_h = 10 + lip_full * 6
    # upper lip (cupid's bow)
    up = []
    for k in range(33):
        f = k / 32; x = 256 - mw + f * 2 * mw
        bow = math.exp(-((f - 0.38) ** 2) / 0.012) + math.exp(-((f - 0.62) ** 2) / 0.012)
        dip = math.exp(-((f - 0.5) ** 2) / 0.004)
        y = my - upper_h * (math.sin(f * math.pi) ** 0.7) * (0.72 + 0.38 * bow) + dip * 2.6
        up.append((L(x), L(y)))
    low_edge = []
    for k in range(33):
        f = k / 32; x = 256 - mw + f * 2 * mw
        y = my + 2.2 * math.sin(f * math.pi)  # center line slight curve
        low_edge.append((L(x), L(y)))
    d.polygon(up + low_edge[::-1], fill=lip_c + (255,))
    # lower lip
    low = []
    for k in range(33):
        f = k / 32; x = 256 - mw * 0.94 + f * 2 * mw * 0.94
        y = my + 1 + lower_h * (math.sin(f * math.pi) ** 0.8)
        low.append((L(x), L(y)))
    d.polygon(low_edge + low[::-1], fill=tuple(min(255, int(v * 1.07 + 6)) for v in lip_c) + (255,))
    comp(im, 1.4)
    im, d = layer()
    d.line(low_edge, fill=lip_dark + (255,), width=int(2.6 * SS))                     # mouth line
    d.ellipse([L(256 - mw * 0.42), L(my + lower_h * 0.38), L(256 + mw * 0.42), L(my + lower_h * 0.78)],
              fill=lip_lite + (95,))                                                   # lower-lip sheen
    for sgn in (-1, 1):  # corner shadows
        d.ellipse([L(256 + sgn * mw - 5), L(my - 3), L(256 + sgn * mw + 5), L(my + 5)],
                  fill=lip_dark + (130,))
    comp(im, 1.6)

    if stubble:
        rng = np.random.default_rng(seed)
        im, d = layer()
        for _ in range(5200):
            x = rng.normal(256, 62); y = rng.uniform(292, 398)
            # keep off lips, denser on jaw/chin/upper lip
            if abs(x - 256) < mw + 4 and abs(y - my) < 17: continue
            jaw = np.clip((y - 300) / 80, 0.15, 1)
            if rng.random() > jaw: continue
            d.point((L(x), L(y)), fill=(38, 30, 24, int(rng.uniform(70, 165))))
            if rng.random() < 0.5:
                d.line([L(x), L(y), L(x + rng.uniform(-1, 1)), L(y + 2.2)],
                       fill=(38, 30, 24, 110), width=int(1.1 * SS))
        comp(im, 0.8)

    # fine skin grain + freckles/moles subtle
    rng = np.random.default_rng(seed + 7)
    im, d = layer()
    for _ in range(2600):
        x, y = rng.uniform(140, 372), rng.uniform(80, 420)
        c = shadow if rng.random() < 0.5 else lite
        d.point((L(x), L(y)), fill=c + (36,))
    comp(im, 0.6)

    img = img.resize((512, 512), Image.LANCZOS).convert('RGB')
    # gentle final softening keeps it non-cartoon
    img = img.filter(ImageFilter.GaussianBlur(0.55))
    save(img, name)

def faces():
    # female: thinner arched brows, fuller/redder lips, blush
    draw_face('face_f1.png', '#c98d64', True,  52, 46, 17, 5.2, 9,  17, '#b45a52', 1.0, True,  False, 301)
    draw_face('face_f2.png', '#e0aa7e', True,  49, 50, 19, 4.6, 11, 15, '#c46a5e', 1.25, True, False, 302, iris='#2e1c10')
    draw_face('face_f3.png', '#a96f47', True,  55, 44, 16, 5.8, 8,  19, '#9c4a44', 0.85, True, False, 303, cheek=0.7)
    # male: thicker straighter brows, narrower lips; m2 stubble
    draw_face('face_m1.png', '#b57e56', False, 53, 45, 15, 8.6, 4,  18, '#96584c', 0.45, False, False, 304, jaw_shadow=0.55)
    draw_face('face_m2.png', '#96603c', False, 56, 47, 15, 9.4, 3,  20, '#7e463c', 0.4, False, True,  305, jaw_shadow=0.65)
    draw_face('face_m3.png', '#d29a6e', False, 50, 43, 16, 7.8, 5,  16, '#a36254', 0.55, False, False, 306, iris='#402a18')

def main():
    grass(); dirt(); sand(); rice(); water(); leaf(); rock()
    wood('wood.png', [(0, '#6b4a2a'), (.45, '#8f6539'), (.8, '#ad7f4a'), (1, '#c69a5e')], 121)
    wood('woodDark.png', [(0, '#38240f'), (.45, '#54371c'), (.8, '#6e4a26'), (1, '#866034')], 123)
    thatch(); roof_tile(); wall_plaster(); stone()
    fabric('fabric.png', [(0, '#c9c9c9'), (.5, '#e8e8e8'), (1, '#ffffff')], 127)
    fabric('denim.png', [(0, '#33465e'), (.5, '#4a6282'), (1, '#6b84a4')], 129, weave=2)
    skin_tex(); hair_tex(); stripes(); crate(); metal(); glass()
    frond(); grass_tuft(); bush(); blob_shadow(); sun_glow(); sky()
    faces()
    print('DONE ->', OUT)

if __name__ == '__main__':
    main()
