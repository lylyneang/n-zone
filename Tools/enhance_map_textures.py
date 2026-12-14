#!/usr/bin/env python3
"""
N Zone map-beauty round: enhance scenery textures only.

Idempotent-safe: originals are copied once to
~/workspace/n-zone-builds/texture-backups-v1.10.0/ and every run enhances
FROM those backups, so re-runs never compound.

Seamlessness: every spatial operation is wrap-aware --
  * blur / unsharp / local contrast via FFT (periodic convolution),
  * added detail from integer-frequency sinusoids (exactly periodic),
  * white grain blurred with the same periodic FFT blur.
Pointwise ops (gains, saturation, S-curve) cannot create a seam.
Alpha channels are preserved exactly; transparent-pixel RGB is filled from
neighbouring opaque colour before filtering so cutout edges get no dark halo.

Never touches hero/face/skin/fabric/denim/krama/gun/eye/hair/boot/vest
textures, .meta files, dimensions, or filenames.
"""
import shutil
import zlib
from pathlib import Path

import numpy as np
from PIL import Image

PROJECT = Path(__file__).resolve().parent.parent
TEX_DIR = PROJECT / "Assets" / "Resources" / "Textures"
BACKUP_DIR = Path.home() / "workspace" / "n-zone-builds" / "texture-backups-v1.10.0"

# name -> params. sat = extra exponent in s' = 1-(1-s)^(1+sat) (vibrance-like:
# washed-out colours gain most, already-rich colours gain least, never clips).
# curve = S-curve blend, gains = RGB multipliers, bright = overall multiplier,
# local/unsharp = wrap-aware contrast amounts, noise = fine grain amplitude.
GREEN = dict(sat=0.17, curve=0.30, gains=(0.96, 1.03, 0.94), bright=1.12,
             local=0.18, unsharp=0.40, noise=0.016, special="green")
WARM = dict(sat=0.16, curve=0.30, gains=(1.04, 1.00, 0.94), bright=1.08,
            local=0.18, unsharp=0.40, noise=0.018, special="warm")

PARAMS = {
    "grass":       dict(GREEN, sat=0.21, bright=1.13, special="grass"),
    "dirt":        dict(WARM, sat=0.18, gains=(1.05, 0.995, 0.92)),
    "sand":        dict(WARM, sat=0.15, curve=0.34, gains=(1.04, 1.00, 0.94),
                        bright=1.02, noise=0.012, special="sand"),
    "rice":        dict(GREEN, sat=0.24, gains=(0.95, 1.03, 0.93), bright=1.08,
                        special="rice"),
    "leaf":        dict(GREEN, bright=1.08),
    "foliageCard": dict(GREEN, sat=0.13, bright=1.08),
    "bush":        dict(GREEN, sat=0.13, bright=1.10),
    "frond":       dict(GREEN, sat=0.18, bright=1.13),
    "grassTuft":   dict(GREEN, sat=0.14, bright=1.05, special="grass"),
    "wood":        dict(WARM, sat=0.18, gains=(1.04, 0.995, 0.93), special="streak_h"),
    "woodDark":    dict(WARM, sat=0.15, gains=(1.04, 0.99, 0.92), bright=1.14,
                        special="streak_h"),
    "roofTile":    dict(WARM, sat=0.13, gains=(1.05, 0.975, 0.91), bright=1.07),
    "thatch":      dict(WARM, sat=0.18, gains=(1.05, 1.005, 0.90), special="streak_v"),
    "wallPlaster": dict(WARM, sat=0.24, curve=0.26, gains=(1.02, 0.995, 0.93),
                        bright=1.00, noise=0.010),
    "water":       dict(sat=0.18, curve=0.30, gains=(0.88, 1.03, 0.995), bright=1.03,
                        local=0.20, unsharp=0.40, noise=0.008, special="water"),
    "rock":        dict(WARM, sat=0.36, curve=0.36, gains=(1.03, 1.00, 0.96),
                        local=0.24, unsharp=0.50, noise=0.022),
    "stone":       dict(WARM, sat=0.32, curve=0.34, gains=(1.03, 1.00, 0.955),
                        local=0.22, unsharp=0.48, noise=0.020),
    "treeBark":    dict(WARM, sat=0.20, bright=1.12, special="streak_v"),
    "palmBark":    dict(WARM, sat=0.19, gains=(1.04, 1.00, 0.93), special="streak_v"),
    "distantHill": dict(GREEN, sat=0.32, curve=0.22, gains=(0.95, 1.025, 0.97),
                        bright=1.06, local=0.12, unsharp=0.22, noise=0.008,
                        special="hill"),
    "groundPatch": dict(WARM, sat=0.18, gains=(1.01, 1.015, 0.92), special="grass"),
    "crate":       dict(WARM, sat=0.18, gains=(1.04, 0.995, 0.93), special="streak_h"),
}
CUTOUTS = {"foliageCard", "bush", "frond", "grassTuft", "groundPatch"}


# ---------------------------------------------------------------- utilities
def wrap_blur(img, sigma):
    """Periodic (toroidal) Gaussian blur via FFT. img: HxW or HxWxC float."""
    h, w = img.shape[:2]
    fy = np.fft.fftfreq(h)[:, None]
    fx = np.fft.rfftfreq(w)[None, :]
    kernel = np.exp(-2.0 * (np.pi ** 2) * (sigma ** 2) * (fx ** 2 + fy ** 2))
    if img.ndim == 3:
        kernel = kernel[:, :, None]
    return np.fft.irfft2(np.fft.rfft2(img, axes=(0, 1)) * kernel,
                         s=(h, w), axes=(0, 1))


def toroidal_noise(shape, rng, octaves):
    """Sum of integer-frequency sinusoids: exactly tileable, ~[-1, 1].
    octaves: list of (cycles_across, amplitude)."""
    h, w = shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float64)
    out = np.zeros(shape)
    total = 0.0
    for cycles, amp in octaves:
        for _ in range(6):
            theta = rng.uniform(0, 2 * np.pi)
            kx = max(1, int(round(cycles * np.cos(theta)))) if abs(np.cos(theta)) > 0.2 else 0
            ky = max(1, int(round(cycles * np.sin(theta)))) if abs(np.sin(theta)) > 0.2 else 0
            if kx == 0 and ky == 0:
                kx = cycles
            phase = rng.uniform(0, 2 * np.pi)
            out += amp * np.sin(2 * np.pi * (kx * xx / w + ky * yy / h) + phase)
            total += amp
    out /= max(total, 1e-9)
    return out / (np.abs(out).max() + 1e-9)


def streak_noise(shape, rng, vertical=True):
    """Elongated periodic streaks (blades / grain / straw)."""
    h, w = shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float64)
    out = np.zeros(shape)
    for _ in range(40):
        fast = rng.integers(24, 90)          # cycles across the streaks
        slow = rng.integers(0, 4)            # gentle drift along them
        phase = rng.uniform(0, 2 * np.pi)
        amp = rng.uniform(0.5, 1.0)
        if vertical:
            out += amp * np.sin(2 * np.pi * (fast * xx / w + slow * yy / h) + phase)
        else:
            out += amp * np.sin(2 * np.pi * (slow * xx / w + fast * yy / h) + phase)
    out /= np.abs(out).max() + 1e-9
    return out


def luminance(rgb):
    return rgb @ np.array([0.299, 0.587, 0.114])


def boost_saturation(rgb, extra):
    """HSV saturation s' = 1-(1-s)^(1+extra), value/hue untouched."""
    mx = rgb.max(axis=2)
    mn = rgb.min(axis=2)
    delta = mx - mn
    s = np.where(mx > 1e-9, delta / np.maximum(mx, 1e-9), 0.0)
    s_new = 1.0 - (1.0 - np.clip(s, 0, 1)) ** (1.0 + extra)
    # rescale distance from the max channel: keeps hue and value exact
    scale = np.where(delta > 1e-9,
                     (s_new * mx) / np.maximum(delta, 1e-9), 1.0)
    return mx[:, :, None] - (mx[:, :, None] - rgb) * scale[:, :, None]


def s_curve(rgb, t):
    x = np.clip(rgb, 0.0, 1.0)
    return (1 - t) * x + t * (x * x * (3 - 2 * x))


def soft_clip(rgb):
    """Gentle shoulder/toe so nothing hard-clips to neon or black."""
    x = rgb
    hi = x > 0.88
    x = np.where(hi, 0.88 + 0.12 * np.tanh((x - 0.88) / 0.12), x)
    lo = x < 0.02
    x = np.where(lo, 0.02 - 0.02 * np.tanh((0.02 - x) / 0.02), x)
    return np.clip(x, 0.0, 1.0)


def patch_tint(rgb, patch, deep, bright_col, deep_amt, bright_amt):
    """Lerp toward deep colour in low patches / bright colour in high patches,
    then restore per-pixel luminance so original detail survives."""
    lum0 = luminance(rgb)
    out = rgb.copy()
    neg = np.clip(-patch, 0, 1)[:, :, None] * deep_amt
    pos = np.clip(patch, 0, 1)[:, :, None] * bright_amt
    out = out * (1 - neg) + np.array(deep) * neg
    out = out * (1 - pos) + np.array(bright_col) * pos
    lum1 = np.maximum(luminance(out), 1e-6)
    ratio = np.clip(lum0 / lum1, 0.75, 1.33)
    return out * ratio[:, :, None]


# ------------------------------------------------------------------ enhance
def enhance(name, arr):
    """arr: float HxWx3 or HxWx4 in [0,1]. Returns same shape, alpha exact."""
    p = PARAMS[name]
    rng = np.random.default_rng(zlib.crc32(name.encode()))
    has_alpha = arr.shape[2] == 4
    rgb = arr[:, :, :3].copy()
    alpha = arr[:, :, 3].copy() if has_alpha else None
    h, w = rgb.shape[:2]

    if has_alpha:
        # Fill (near-)transparent RGB from opaque neighbours: no dark halo
        # when filters run across the cutout edge. Alpha itself untouched.
        a = alpha[:, :, None]
        filled = wrap_blur(rgb * a, 6.0) / np.maximum(wrap_blur(a, 6.0), 1e-6)
        keep = np.clip(alpha / 0.05, 0, 1)[:, :, None]
        rgb = rgb * keep + filled * (1 - keep)

    rgb = rgb * np.array(p["gains"]) * p["bright"]

    special = p["special"]
    if special in ("grass", "rice", "green", "hill"):
        patch = toroidal_noise((h, w), rng, [(2, 1.0), (5, 0.6), (11, 0.35)])
        if special == "rice":
            # multi-scale variation breaks the checkerboard regularity
            patch2 = toroidal_noise((h, w), rng, [(3, 1.0), (8, 0.7), (19, 0.45)])
            rgb = patch_tint(rgb, patch, (0.07, 0.30, 0.10), (0.42, 0.58, 0.16),
                             0.20, 0.15)
            rgb *= (1 + 0.075 * patch2)[:, :, None]
            rgb *= (1 + 0.045 * streak_noise((h, w), rng, vertical=True))[:, :, None]
            water_mask = np.clip((rgb[:, :, 2] - rgb[:, :, 1]) / 0.08, 0, 1)[:, :, None]
            calm = luminance(rgb)[:, :, None] * np.array([0.82, 0.96, 1.02])
            rgb = rgb * (1 - 0.45 * water_mask) + calm * 0.45 * water_mask
        elif special == "grass":
            rgb = patch_tint(rgb, patch, (0.08, 0.27, 0.07), (0.44, 0.56, 0.17),
                             0.18, 0.14)
            rgb *= (1 + 0.05 * streak_noise((h, w), rng, vertical=True))[:, :, None]
        elif special == "hill":
            rgb = patch_tint(rgb, patch, (0.10, 0.30, 0.22), (0.45, 0.60, 0.38),
                             0.14, 0.10)
        else:  # leaf / foliage: yellow-green only in the highlights
            lum = luminance(rgb)
            hi = np.clip((lum - 0.35) / 0.4, 0, 1)[:, :, None]
            rgb = rgb * (1 - 0.12 * hi) + np.array([0.40, 0.55, 0.14]) * 0.12 * hi
            rgb *= (1 + 0.04 * patch)[:, :, None]
    elif special == "sand":
        yy, xx = np.mgrid[0:h, 0:w].astype(np.float64)
        warp = toroidal_noise((h, w), rng, [(2, 1.0), (5, 0.5)])
        # integer cycles + periodic warp => ripples tile seamlessly
        ripple = np.sin(2 * np.pi * (26 * xx / w + 9 * yy / h) + 2.2 * warp)
        patch = toroidal_noise((h, w), rng, [(2, 1.0), (6, 0.5)])
        rgb = patch_tint(rgb, patch, (0.62, 0.44, 0.24), (0.92, 0.76, 0.48),
                         0.08, 0.07)
        rgb *= (1 + 0.018 * ripple)[:, :, None]
    elif special == "water":
        yy, xx = np.mgrid[0:h, 0:w].astype(np.float64)
        caustic = (np.sin(2 * np.pi * (14 * xx / w + 6 * yy / h)
                          + 1.8 * np.sin(2 * np.pi * (3 * yy / h + 2 * xx / w)))
                   * np.sin(2 * np.pi * (5 * xx / w - 17 * yy / h)
                            + 1.8 * np.sin(2 * np.pi * (4 * xx / w))))
        patch = toroidal_noise((h, w), rng, [(2, 1.0), (5, 0.6)])
        rgb = patch_tint(rgb, patch, (0.02, 0.28, 0.34), (0.16, 0.62, 0.58),
                         0.16, 0.12)
        rgb += np.clip(caustic, 0, 1)[:, :, None] ** 2 * np.array([0.03, 0.08, 0.08])
    elif special in ("streak_v", "streak_h"):
        rgb *= (1 + 0.035 * streak_noise((h, w), rng,
                                         vertical=(special == "streak_v")))[:, :, None]
        patch = toroidal_noise((h, w), rng, [(2, 1.0), (6, 0.5)])
        rgb *= (1 + 0.045 * patch)[:, :, None]
    else:  # warm generic: gentle large-scale tonal variation
        patch = toroidal_noise((h, w), rng, [(2, 1.0), (6, 0.5), (13, 0.3)])
        rgb *= (1 + 0.05 * patch)[:, :, None]

    rgb = boost_saturation(np.clip(rgb, 0, 1), p["sat"])
    rgb = s_curve(rgb, p["curve"])
    # wrap-aware local contrast + unsharp (periodic FFT blur)
    rgb = rgb + p["local"] * (rgb - wrap_blur(rgb, 10.0))
    rgb = rgb + p["unsharp"] * (rgb - wrap_blur(rgb, 1.6))
    # fine grain, periodic-blurred white noise
    grain = wrap_blur(rng.standard_normal((h, w)), 0.7)
    grain /= (np.abs(grain).max() + 1e-9)
    rgb = rgb * (1 + p["noise"] * grain)[:, :, None]
    rgb = soft_clip(rgb)

    if has_alpha:
        return np.dstack([rgb, alpha])
    return rgb


# -------------------------------------------------------------------- stats
def stats(arr):
    rgb = arr[:, :, :3]
    mask = arr[:, :, 3] > 0.05 if arr.shape[2] == 4 else np.ones(rgb.shape[:2], bool)
    px = rgb[mask]
    mx, mn = px.max(1), px.min(1)
    sat = np.where(mx > 1e-9, (mx - mn) / np.maximum(mx, 1e-9), 0)
    lum = px @ np.array([0.299, 0.587, 0.114])
    clipped = np.mean(np.any((px <= 1 / 255) | (px >= 254 / 255), axis=1)) * 100
    # seam: wrap edge step vs typical interior step (1.0 = perfectly seamless)
    edge = np.abs(rgb[:, 0] - rgb[:, -1]).mean() + np.abs(rgb[0] - rgb[-1]).mean()
    inner = (np.abs(np.diff(rgb, axis=1)).mean()
             + np.abs(np.diff(rgb, axis=0)).mean())
    return dict(sat=sat.mean(), lum=lum.mean(), std=lum.std(),
                clip=clipped, seam=edge / max(inner, 1e-9))


def main():
    BACKUP_DIR.mkdir(parents=True, exist_ok=True)
    print(f"{'texture':14s} {'sat before->after':>19s} {'contrast(std)':>17s} "
          f"{'lum':>13s} {'clip%':>12s} {'seam':>13s}")
    for name in PARAMS:
        src = TEX_DIR / f"{name}.png"
        backup = BACKUP_DIR / f"{name}.png"
        if not backup.exists():
            shutil.copy2(src, backup)
        original = Image.open(backup)
        mode, size = original.mode, original.size
        arr = np.asarray(original).astype(np.float64) / 255.0
        if arr.ndim == 2:
            arr = arr[:, :, None]
        before = stats(arr)
        out = enhance(name, arr)
        assert out.shape == arr.shape, name
        if arr.shape[2] == 4:
            assert np.array_equal(out[:, :, 3], arr[:, :, 3]), f"alpha changed: {name}"
        after = stats(out)
        Image.fromarray(np.round(out * 255).astype(np.uint8), mode=mode).save(src)
        # verify what landed on disk: size, mode, alpha byte-exact
        check = Image.open(src)
        assert check.size == size and check.mode == mode, name
        if mode == "RGBA":
            assert np.array_equal(np.asarray(check)[:, :, 3],
                                  np.asarray(original)[:, :, 3]), f"alpha on disk: {name}"
        print(f"{name:14s} {before['sat']:.3f} -> {after['sat']:.3f}      "
              f"{before['std']:.3f} -> {after['std']:.3f}   "
              f"{before['lum']:.3f}->{after['lum']:.3f} "
              f"{before['clip']:.1f}->{after['clip']:.1f}   "
              f"{before['seam']:.2f}->{after['seam']:.2f}")
    print(f"\nBackups (originals): {BACKUP_DIR}")
    print(f"Enhanced in place:   {TEX_DIR}  ({len(PARAMS)} textures)")


if __name__ == "__main__":
    main()
