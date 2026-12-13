#!/usr/bin/env python3
"""One-time v1.4.0 beauty polish for the licensed hero atlases.

The Rocketbox-derived head/body/gear atlases (customised as the six
original N Zone heroes, MIT licence in Assets/ThirdParty/LICENSES.md)
read a little washed-out under the game's golden-hour grade. This
applies a gentle S-curve, colour/contrast lift and unsharp mask so
faces, hair, outfit weave and the krama check survive ASTC + mipmaps
on the Vivo Y21. Skin on head atlases is warmed very slightly.

Run ONCE per fresh atlas set: a marker file prevents compounding the
enhancement on re-runs. Delete Tools/.hero_polish_v14_done only after
restoring pristine atlases.
"""
from pathlib import Path
from PIL import Image, ImageEnhance, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
TEX = ROOT / "Assets" / "Resources" / "Heroes" / "Textures"
MARKER = Path(__file__).resolve().parent / ".hero_polish_v14_done"


def s_curve(img: Image.Image, strength: float = 0.10) -> Image.Image:
    lut = []
    for i in range(256):
        x = i / 255.0
        y = x + strength * x * (1.0 - x) * (x - 0.5) * 2.0
        lut.append(max(0, min(255, round(y * 255))))
    return img.point(lut * len(img.getbands()))


def polish(path: Path) -> None:
    img = Image.open(path).convert("RGB")
    img = s_curve(img, 0.10)
    img = ImageEnhance.Contrast(img).enhance(1.05)
    img = ImageEnhance.Color(img).enhance(1.06)
    if "_head" in path.name:
        # Warm skin a touch; keeps per-hero skin tones distinct.
        r, g, b = img.split()
        r = r.point(lambda v: min(255, round(v * 1.02)))
        b = b.point(lambda v: round(v * 0.95))
        img = Image.merge("RGB", (r, g, b))
    img = img.filter(ImageFilter.UnsharpMask(radius=2, percent=58,
                                             threshold=2))
    img.save(path, optimize=True)
    print(path.name, img.size)


def main() -> None:
    if MARKER.exists():
        print("Already polished (marker exists); refusing to compound.")
        return
    for path in sorted(TEX.glob("*.png")):
        polish(path)
    MARKER.write_text("v1.4.0 hero atlas polish applied once.\n")
    print("DONE")


if __name__ == "__main__":
    main()
