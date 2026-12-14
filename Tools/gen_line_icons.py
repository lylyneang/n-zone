#!/usr/bin/env python3
"""Line-figure HUD icons (Lyly): prone / crouch / auto-run.

Crisp white line figures with round joints on transparent
background, drawn at 4x and downscaled to 384x384 sprites in
Assets/Resources/ButtonIcons/icon_<name>.png (filenames kept so
HUD + Control Buttons editor wiring stays intact). Original
stick-figure drawings; stance-icon style language only.
"""
import os
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Resources", "ButtonIcons")
S = 4                      # supersample
W = 384 * S
WHITE = (255, 255, 255, 255)
GOLD = (255, 196, 64, 255)
FAINT = (255, 255, 255, 150)


def P(x, y):
    return (x * S, y * S)


def line(d, pts, width=21, fill=WHITE):
    d.line([P(*p) for p in pts], fill=fill, width=width * S,
           joint="curve")
    for p in pts:  # round joints / caps
        r = width * S / 2
        x, y = P(*p)
        d.ellipse([x - r, y - r, x + r, y + r], fill=fill)


def head(d, cx, cy, r=29):
    d.ellipse([P(cx - r, cy - r), P(cx + r, cy + r)],
              outline=WHITE, width=20 * S)


def rifle(d, x0, y0, x1, y1):
    # Barrel/body, stock, magazine, sight — one clean shape.
    line(d, [(x0, y0), (x1, y1)], 17)
    line(d, [(x0, y0), (x0 - 26, y0 + 16)], 15)          # stock
    mx = x0 + (x1 - x0) * 0.62
    my = y0 + (y1 - y0) * 0.62
    line(d, [(mx, my), (mx - 6, my + 34)], 14)           # magazine
    sx = x0 + (x1 - x0) * 0.45
    sy = y0 + (y1 - y0) * 0.45
    line(d, [(sx, sy), (sx + 2, sy - 20)], 11)           # sight post
    line(d, [(x1, y1), (x1 + 14, y1 - 2)], 12, GOLD)     # muzzle tip


def ground(d, y, x0=36, x1=348):
    line(d, [(x0, y), (x1, y)], 9, FAINT)


def save(img, name):
    img = img.resize((384, 384), Image.LANCZOS)
    path = os.path.join(OUT, f"icon_{name}.png")
    img.save(path)
    print(path)


def prone():
    img = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    ground(d, 272)
    # Far leg + near leg trailing left, body low, head right.
    line(d, [(158, 208), (102, 234), (56, 216)], 20, FAINT)
    line(d, [(262, 172), (156, 194)], 23)                # torso
    line(d, [(156, 194), (94, 210), (48, 182)], 21)      # near leg
    line(d, [(252, 180), (298, 216), (330, 206)], 20)    # arm
    head(d, 296, 146)
    rifle(d, 232, 198, 358, 188)
    save(img, "prone")


def crouch():
    img = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    ground(d, 322)
    line(d, [(182, 196), (146, 254), (100, 306)], 20, FAINT)  # back leg
    line(d, [(232, 122), (184, 198)], 23)                     # torso
    line(d, [(184, 198), (252, 228), (254, 306)], 21)         # front leg
    line(d, [(226, 134), (282, 168), (322, 154)], 20)         # arm
    head(d, 242, 82)
    rifle(d, 228, 156, 358, 142)
    save(img, "crouch")


def autorun():
    img = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    ground(d, 330, 60, 330)
    # Speed lines behind.
    for y, x0, x1 in [(120, 28, 92), (168, 18, 84), (216, 34, 96)]:
        line(d, [(x0, y), (x1, y)], 11, FAINT)
    # Running figure leaning forward (right).
    line(d, [(196, 162), (138, 214), (150, 292)], 20, FAINT)  # back leg
    line(d, [(238, 104), (198, 164)], 23)                     # torso
    line(d, [(198, 164), (262, 206), (246, 288)], 21)         # front leg
    line(d, [(232, 116), (188, 158), (214, 196)], 19, FAINT)  # back arm
    line(d, [(232, 116), (282, 142), (262, 184)], 20)         # front arm
    head(d, 258, 68)
    # Forward chevrons (play arrows) top-right.
    for ox in (0, 44):
        line(d, [(292 + ox, 34), (326 + ox, 62), (292 + ox, 90)],
             17, GOLD)
    save(img, "autorun")


if __name__ == "__main__":
    prone()
    crouch()
    autorun()
