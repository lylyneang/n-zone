#!/usr/bin/env python3
"""Darken Kosal's generated atlases into black techwear.

Reads the Blender pipeline exports (deterministic source, so this
script is safe to re-run) and writes the Unity Resources textures.
Skin pixels are preserved; clothing/camo is desaturated and
multiplied down so the outfit reads black, not grey camo.
"""
import os

import numpy as np
from PIL import Image, ImageFilter

SRC = os.path.expanduser(
    "~/workspace/n-zone-blender/exports/textures")
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets/Resources/Heroes/Textures")


def skin_mask(img):
    a = np.asarray(img).astype(np.int16)
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    m = ((r > g) & (g > b) & ((r - b) > 26) & (r > 92)
         & ((r - g) < 78))
    mask = Image.fromarray((m * 255).astype(np.uint8)).filter(
        ImageFilter.GaussianBlur(1.6))
    return np.asarray(mask).astype(np.float32) / 255.0


def darken(name, factor, desat):
    img = Image.open(os.path.join(SRC, name)).convert("RGB")
    a = np.asarray(img).astype(np.float32)
    lum = (0.299 * a[..., 0] + 0.587 * a[..., 1]
           + 0.114 * a[..., 2])[..., None]
    cloth = (lum + (a - lum) * (1.0 - desat)) * factor
    # Slight blue-black techwear cast.
    cloth *= np.array([0.92, 0.98, 1.12], np.float32)
    skin = skin_mask(img)[..., None]
    out = a * skin + cloth * (1.0 - skin)
    path = os.path.join(OUT, name)
    Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)).save(path)
    print(path)


if __name__ == "__main__":
    darken("Kosal_body.png", 0.42, 0.82)
    darken("Kosal_head.png", 0.58, 0.70)
    darken("Kosal_gear.png", 0.55, 0.55)
