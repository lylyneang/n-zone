#!/usr/bin/env python3
"""N Zone cutout puppet parts generator (Neang order 2026-12-27).

Cuts each hero/bot picture into articulated parts (head, eyes,
hair, torso, upper arm / forearm / hand / fingers, thigh / shin /
foot, rifle) and packs them into one atlas per character under
Assets/Resources/Cutouts/, plus a generated C# layout table
(Assets/Scripts/CutoutLayout.cs) with part UVs, image-space rects,
pivots and parents for CutoutCharacter.cs.

Heroes already have alpha cutouts (hero_*_full.png). Bots are dark-
background jpgs: alpha is recovered with a row-span fill clipped to
a body-core silhouette (black clothes have the same value as the
background, so plain flood fill eats them).
"""
import os, uuid
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.join(os.path.dirname(__file__), "..")
RES = os.path.join(ROOT, "Assets", "Resources")
OUT = os.path.join(RES, "Cutouts")

# joints in (u,v): u = (x-cx)/H, v = (y-top)/H, H = character height px
JOINTS = {
    "hero": dict(
        neck=(0, .150), head=(0, .078),
        shL=(-.088, .190), shR=(.088, .190),
        elL=(-.104, .345), elR=(.104, .345),
        wrL=(-.074, .452), wrR=(.094, .472),
        hipC=(0, .478), hipL=(-.052, .478), hipR=(.052, .478),
        kneeL=(-.062, .695), kneeR=(.062, .695),
        ankL=(-.068, .888), ankR=(.068, .888)),
    "bot": dict(
        neck=(0, .150), head=(0, .078),
        shL=(-.066, .190), shR=(.066, .190),
        elL=(-.080, .345), elR=(.080, .345),
        wrL=(-.068, .452), wrR=(.076, .472),
        hipC=(0, .478), hipL=(-.032, .478), hipR=(.032, .478),
        kneeL=(-.034, .695), kneeR=(.034, .695),
        ankL=(-.038, .888), ankR=(.038, .888)),
}
WIDTH = {  # half-widths (u units)
    "hero": dict(upper=.034, fore=.030, hand=.025, thigh=.040, shin=.033,
                 torso=.075, head=.047, rifle=.021),
    "bot": dict(upper=.027, fore=.024, hand=.020, thigh=.026, shin=.022,
                torso=.066, head=.045, rifle=.017),
}

# name -> (kind, source, cx or None, hair half-width, hair style,
#          rifle stock (u,v), rifle tip (u,v))
CHARS = {
    "Lyfa":   ("hero", "hero_lyfa_full.png", 225, .050, "ponytail",
               (-.115, .345), (.195, .670)),
    "Roby":   ("hero", "hero_roby_full.png", 218, .048, "short",
               (-.105, .340), (-.040, .800)),
    "Tongfa": ("hero", "hero_tongfa_full.png", 235, .052, "cap",
               (-.110, .345), (-.030, .790)),
    "Bot20":  ("hero", "hero_bot20_full.png", 242, .046, "short",
               (-.110, .340), (-.035, .785)),
    "Sokha":     ("bot", "Bots/bot_sokha.jpg", 147, .070, "long",
                  (-.095, .360), (-.055, .790)),
    "Vannak":    ("bot", "Bots/bot_vannak.jpg", 146, .054, "short",
                  (-.090, .350), (-.050, .780)),
    "Dara":      ("bot", "Bots/bot_dara.jpg", 149, .068, "bob",
                  (-.095, .360), (-.055, .785)),
    "Rith":      ("bot", "Bots/bot_rith.jpg", 143, .045, "mohawk",
                  (-.090, .350), (-.055, .760)),
    "Kosal":     ("bot", "Bots/bot_kosal.jpg", 144, .047, "short",
                  (-.090, .350), (-.050, .785)),
    "Maly":      ("bot", "Bots/bot_maly.jpg", 149, .068, "bob",
                  (-.095, .360), (-.055, .785)),
    "Piseth":    ("bot", "Bots/bot_piseth.jpg", 144, .047, "short",
                  (-.090, .350), (-.050, .785)),
    "Sreyneang": ("bot", "Bots/bot_sreyneang.jpg", 147, .070, "long",
                  (-.095, .360), (-.055, .790)),
    "Vuthy":     ("bot", "Bots/bot_vuthy.jpg", 143, .045, "mohawk",
                  (-.090, .350), (-.055, .760)),
    "Chenda":    ("bot", "Bots/bot_chenda.jpg", 146, .054, "short",
                  (-.090, .350), (-.050, .780)),
}


def bot_alpha(im, cx, hair_w):
    """Recover alpha for dark-background bot jpgs."""
    a = np.asarray(im).astype(int)
    h, w, _ = a.shape
    mx, mn = a.max(2), a.min(2)
    cand = (mx < 58) & ((mx - mn) < 20)
    seed = ~cand
    ys, _ = np.where(seed)
    top, bot = int(ys.min()), int(ys.max())
    H = bot - top
    span = np.zeros((h, w), bool)
    L = np.full(h, -1); R = np.full(h, -1)
    for y in range(h):
        xs = np.where(seed[y])[0]
        if len(xs) >= 3:
            L[y], R[y] = xs.min(), xs.max()
    for arr in (L, R):
        src = arr.copy()
        for y in range(h):
            vals = [src[yy] for yy in range(max(0, y - 5), min(h, y + 6))
                    if src[yy] >= 0]
            if vals:
                arr[y] = int(np.median(vals))
    for y in range(h):
        if L[y] >= 0:
            span[y, L[y]:R[y] + 1] = True
    # body core silhouette
    m = Image.new('L', (w, h), 0); d = ImageDraw.Draw(m)
    X = lambda u: cx + u * H
    Y = lambda v: top + v * H
    d.ellipse([X(-hair_w), Y(-0.01), X(hair_w), Y(0.17)], fill=255)
    d.polygon([(X(-.070), Y(.14)), (X(.070), Y(.14)),
               (X(.060), Y(.53)), (X(-.060), Y(.53))], fill=255)
    for s in (-1, 1):
        for (u1, v1, u2, v2, wd) in [(s*.072, .18, s*.086, .35, .036),
                                     (s*.086, .35, s*.074, .52, .032),
                                     (s*.033, .47, s*.034, .70, .045),
                                     (s*.034, .70, s*.037, .90, .037)]:
            d.line([(X(u1), Y(v1)), (X(u2), Y(v2))], fill=255,
                   width=int(wd * H))
        d.polygon([(X(s*.039-.024), Y(.88)), (X(s*.039+.024), Y(.88)),
                   (X(s*.039+.029), Y(1.005)), (X(s*.039-.029), Y(1.005))],
                  fill=255)
    core = np.asarray(m) > 0
    seed_dil = np.asarray(Image.fromarray((seed * 255).astype(np.uint8))
                          .filter(ImageFilter.MaxFilter(7))) > 0
    alpha = core | seed | (span & seed_dil)
    # head/hair ellipse is solid (fringe rows have no seed span)
    hm = Image.new('L', (w, h), 0)
    ImageDraw.Draw(hm).ellipse(
        [X(-hair_w), Y(-0.01), X(hair_w), Y(0.17)], fill=255)
    alpha = alpha | (np.asarray(hm) > 0)
    alpha = np.asarray(Image.fromarray((alpha * 255).astype(np.uint8))
                       .filter(ImageFilter.MinFilter(3)))
    return alpha, top, H


def inpaint(rgb, mask):
    """Diffusion-fill masked pixels (underlay beneath arms/rifle)."""
    img = rgb.astype(np.float32).copy()
    hole = mask.copy()
    # seed holes with nearest-ish colour via repeated dilation blur
    for _ in range(60):
        if not hole.any():
            break
        acc = np.zeros_like(img); cnt = np.zeros(hole.shape, np.float32)
        known = ~hole
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            sh_img = np.roll(img, (dy, dx), (0, 1))
            sh_kn = np.roll(known, (dy, dx), (0, 1))
            acc += sh_img * sh_kn[:, :, None]
            cnt += sh_kn
        fill = hole & (cnt > 0)
        img[fill] = acc[fill] / cnt[fill][:, None]
        hole = hole & ~fill
    # smooth the filled area a little
    out = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8))
    blur = out.filter(ImageFilter.GaussianBlur(2))
    m = Image.fromarray((mask * 255).astype(np.uint8)) \
        .filter(ImageFilter.GaussianBlur(2))
    return np.asarray(Image.composite(blur, out, m))


def build_char(name, cfg):
    kind, src, cx, hair_w, hair_style, stock, tip = cfg
    J = JOINTS[kind]; W = WIDTH[kind]
    im = Image.open(os.path.join(RES, src)).convert('RGBA')
    w, h = im.size
    if kind == "hero":
        alpha = np.asarray(im)[:, :, 3].copy()
        ys, _ = np.where(alpha > 40)
        top, bot = int(ys.min()), int(ys.max())
        H = bot - top
    else:
        alpha, top, H = bot_alpha(im.convert('RGB'), cx, hair_w)
    rgb = np.asarray(im)[:, :, :3].copy()
    X = lambda u: cx + u * H
    Y = lambda v: top + v * H
    P = lambda uv: (X(uv[0]), Y(uv[1]))

    def mask_draw(fn):
        m = Image.new('L', (w, h), 0)
        fn(ImageDraw.Draw(m))
        return np.asarray(m) > 0

    def limb(a, b, half, ext=.022):
        ax, ay = P(a); bx, by = P(b)
        dx, dy = bx - ax, by - ay
        ln = max(1.0, (dx * dx + dy * dy) ** .5)
        ux, uy = dx / ln, dy / ln
        e = ext * H
        return mask_draw(lambda d: d.line(
            [(ax - ux * e, ay - uy * e), (bx + ux * e, by + uy * e)],
            fill=255, width=int(2 * half * H)))

    def poly(pts):
        return mask_draw(lambda d: d.polygon([P(p) for p in pts], fill=255))

    def ellipse(c, ru, rv):
        return mask_draw(lambda d: d.ellipse(
            [X(c[0] - ru), Y(c[1] - rv), X(c[0] + ru), Y(c[1] + rv)],
            fill=255))

    def rect(u0, v0, u1, v1):
        return mask_draw(lambda d: d.rectangle(
            [X(u0), Y(v0), X(u1), Y(v1)], fill=255))

    tw = W['torso']
    masks = {}
    masks['torso'] = poly([(-.030, .118), (.030, .118),
                           (tw + .006, .175), (tw - .004, .340),
                           (tw - .016, .450), (tw - .022, .505),
                           (-tw + .022, .505), (-tw + .016, .450),
                           (-tw + .004, .340), (-tw - .006, .175)])
    masks['head'] = ellipse(J['head'], W['head'], .086) | \
        rect(-.026, .120, .026, .175)
    # hair overlay (duplicate of hair area; sways over the head)
    hair = ellipse((0, .042), hair_w, .056)
    if hair_style in ("long", "bob"):
        for s in (-1, 1):
            hair |= rect(min(s * (hair_w - .020), s * hair_w), .030,
                         max(s * (hair_w - .020), s * hair_w),
                         .175 if hair_style == "long" else .150)
    if hair_style == "ponytail":
        hair |= poly([(-.015, -.005), (-.095, .015), (-.155, .095),
                      (-.168, .200), (-.120, .225), (-.058, .140),
                      (-.028, .055)])
    if hair_style == "cap":
        hair |= rect(-hair_w, .052, hair_w, .078)
    if hair_style == "mohawk":
        hair |= rect(-.016, -.012, .016, .060)
    masks['hair'] = hair
    masks['eyes'] = rect(-.031, .079, .031, .105)
    for side in ('L', 'R'):
        masks['upperArm' + side] = limb(J['sh' + side], J['el' + side],
                                        W['upper'])
        masks['forearm' + side] = limb(J['el' + side], J['wr' + side],
                                       W['fore'])
        wr = J['wr' + side]; hw = W['hand']
        masks['hand' + side] = poly([
            (wr[0] - hw, wr[1] - .012), (wr[0] + hw, wr[1] - .012),
            (wr[0] + hw * .88, wr[1] + .058), (wr[0] - hw * .88,
                                                 wr[1] + .058)])
        for i in range(3):
            u0 = wr[0] - hw * .88 + i * (2 * hw * .88 / 3)
            u1 = u0 + (2 * hw * .88 / 3) * .92
            masks[f'finger{side}{i}'] = rect(u0, wr[1] + .040, u1,
                                             wr[1] + .088)
        masks['thigh' + side] = limb(J['hip' + side], J['knee' + side],
                                     W['thigh'], ext=.030)
        masks['shin' + side] = limb(J['knee' + side], J['ank' + side],
                                    W['shin'], ext=.022)
        ank = J['ank' + side]
        masks['foot' + side] = poly([
            (ank[0] - W['shin'], ank[1] - .018),
            (ank[0] + W['shin'], ank[1] - .018),
            (ank[0] + W['shin'] + .014, 1.004),
            (ank[0] - W['shin'] - .014, 1.004)])
    grip = (J['wrL'][0], J['wrL'][1] + .018)
    masks['rifle'] = limb(stock, grip, W['rifle'], ext=.010) | \
        limb(grip, tip, W['rifle'] * .82, ext=.006)

    # underlay: torso/legs sampled from inpainted image so the
    # arm/rifle pixels they were hiding do not ghost when parts move
    cover = np.zeros((h, w), bool)
    for k in ('upperArmL', 'upperArmR', 'forearmL', 'forearmR',
              'handL', 'handR', 'rifle'):
        cover |= masks[k]
    cover_dil = np.asarray(Image.fromarray((cover * 255).astype(np.uint8))
                           .filter(ImageFilter.MaxFilter(25))) > 0
    under = inpaint(rgb, cover_dil & (alpha > 40))
    # part table: name, parent bone, pivot joint, z, source
    parts = [
        ('thighL', 'hipL', 'hipL', -.010, 'under'),
        ('thighR', 'hipR', 'hipR', -.010, 'under'),
        ('shinL', 'kneeL', 'kneeL', -.012, 'under'),
        ('shinR', 'kneeR', 'kneeR', -.012, 'under'),
        ('footL', 'ankL', 'ankL', -.008, 'orig'),
        ('footR', 'ankR', 'ankR', -.008, 'orig'),
        ('torso', 'hipC', 'hipC', 0.0, 'under'),
        ('upperArmL', 'shL', 'shL', .014, 'orig'),
        ('upperArmR', 'shR', 'shR', .014, 'orig'),
        ('forearmL', 'elL', 'elL', .018, 'orig'),
        ('forearmR', 'elR', 'elR', .018, 'orig'),
        ('handL', 'wrL', 'wrL', .024, 'orig'),
        ('handR', 'wrR', 'wrR', .024, 'orig'),
        ('rifle', 'wrL', 'wrL', .030, 'orig'),
        ('head', 'neck', 'neck', .010, 'orig'),
        ('hair', 'neck', 'neck', .020, 'orig'),
        # eyes pivot at eye centre so the blink squash closes
        # the eyes in place instead of sliding them to the chin
        ('eyes', 'neck', (0, .092), .026, 'orig'),
    ]
    for side in ('L', 'R'):
        for i in range(3):
            # finger pivot at the knuckle (top of the finger strip)
            wr = J['wr' + side]; hw = W['hand']
            fu = wr[0] - hw * .88 + (i + .5) * (2 * hw * .88 / 3)
            parts.append((f'finger{side}{i}', 'wr' + side,
                          (fu, wr[1] + .040), .028, 'orig'))

    scale = .72 if kind == "hero" else 1.0
    crops = []
    for pname, parent, pivot, z, source in parts:
        m = masks[pname] & (alpha > 40)
        ys, xs = np.where(m)
        if len(xs) == 0 and pname.startswith('finger'):
            # dark hand against dark bg: synthesise the finger strip
            # from the hand's average colour so fingers still exist
            hm = masks['hand' + pname[6]] & (alpha > 40)
            skin = hm & (rgb[:, :, 0] > 90) & (rgb[:, :, 0] > rgb[:, :, 2])
            col = rgb[skin].mean(0) if skin.any() else \
                (rgb[hm].mean(0) if hm.any() else np.array([180, 140, 110]))
            m = masks[pname]
            ys, xs = np.where(m)
            x0, x1, y0, y1 = xs.min(), xs.max() + 1, ys.min(), ys.max() + 1
            rgba = np.zeros((y1 - y0, x1 - x0, 4), np.uint8)
            rgba[:, :, :3] = col.astype(np.uint8)
            rgba[:, :, 3] = 255
            img = Image.fromarray(rgba, 'RGBA')
            if scale != 1.0:
                img = img.resize((max(2, int(img.width * scale)),
                                  max(2, int(img.height * scale))),
                                 Image.LANCZOS)
            rect_uv = ((x0 - cx) / H, (y0 - top) / H,
                       (x1 - cx) / H, (y1 - top) / H)
            crops.append(dict(name=pname, parent=parent,
                          pivot=J[pivot] if isinstance(pivot, str) else pivot,
                              z=z, img=img, rect=rect_uv))
            continue
        if len(xs) == 0:
            raise RuntimeError(f"{name}/{pname}: empty part")
        x0, x1, y0, y1 = xs.min(), xs.max() + 1, ys.min(), ys.max() + 1
        src_rgb = under if source == 'under' else rgb
        a = np.where(m, alpha, 0).astype(np.uint8)
        a = np.asarray(Image.fromarray(a).filter(
            ImageFilter.GaussianBlur(.7)))
        rgba = np.dstack([src_rgb, a])[y0:y1, x0:x1]
        img = Image.fromarray(rgba, 'RGBA')
        if scale != 1.0:
            img = img.resize((max(2, int(img.width * scale)),
                              max(2, int(img.height * scale))),
                             Image.LANCZOS)
        rect_uv = ((x0 - cx) / H, (y0 - top) / H,
                   (x1 - cx) / H, (y1 - top) / H)
        crops.append(dict(name=pname, parent=parent,
                          pivot=J[pivot] if isinstance(pivot, str) else pivot,
                          z=z, img=img, rect=rect_uv))

    # shelf-pack atlas
    atlas_w = 1024 if kind == "hero" else 512
    pad = 4
    order = sorted(crops, key=lambda c: -c['img'].height)
    x = y = pad; shelf_h = 0
    for c in order:
        iw, ih = c['img'].size
        if x + iw + pad > atlas_w:
            x = pad; y += shelf_h + pad; shelf_h = 0
        c['ax'], c['ay'] = x, y
        x += iw + pad; shelf_h = max(shelf_h, ih)
    atlas_h = y + shelf_h + pad
    atlas = Image.new('RGBA', (atlas_w, atlas_h), (0, 0, 0, 0))
    for c in crops:
        atlas.paste(c['img'], (c['ax'], c['ay']))
        c['uv'] = (c['ax'] / atlas_w, 1 - (c['ay'] + c['img'].height) / atlas_h,
                   (c['ax'] + c['img'].width) / atlas_w,
                   1 - c['ay'] / atlas_h)
    os.makedirs(OUT, exist_ok=True)
    atlas.save(os.path.join(OUT, name + ".png"))
    write_meta(os.path.join(OUT, name + ".png.meta"))
    print(f"{name}: atlas {atlas_w}x{atlas_h} parts {len(crops)} "
          f"cx={cx} top={top} H={H}")
    return dict(name=name, joints=J, parts=crops)


def write_meta(path):
    guid = uuid.uuid4().hex
    if os.path.exists(path):
        for line in open(path):
            if line.startswith("guid:"):
                guid = line.split()[1]
                break
    tpl = open(os.path.join(RES, "hero_lyfa_full.png.meta")).read()
    lines = []
    for line in tpl.splitlines():
        if line.startswith("guid:"):
            line = "guid: " + guid
        elif "mipMapsPreserveCoverage:" in line:
            line = line.replace("0", "1")
        elif "alphaTestReferenceValue:" in line:
            line = "    alphaTestReferenceValue: 0.45"
        elif "wrapU:" in line or "wrapV:" in line or "wrapW:" in line:
            line = line.split(":")[0] + ": 1"  # Clamp (atlas)
        elif "maxTextureSize:" in line and "Set" not in line:
            line = line.split(":")[0] + ": 2048"
        lines.append(line)
    open(path, "w").write("\n".join(lines) + "\n")


def f(v):
    return f"{v:.4f}f"


def write_layout(chars):
    out = []
    out.append("// GENERATED by Tools/make_cutout_parts.py — do not edit.")
    out.append("// Cutout puppet layout: part UVs in the character atlas,")
    out.append("// image-space rects/pivots in (u,v) where u=(x-cx)/H,")
    out.append("// v=(y-top)/H. Bones are the named joints.")
    out.append("using System.Collections.Generic;")
    out.append("")
    out.append("public static class CutoutLayout")
    out.append("{")
    out.append("    public struct Part")
    out.append("    {")
    out.append("        public string Name, Parent;")
    out.append("        public float U0, V0, U1, V1;      // image rect")
    out.append("        public float Pu, Pv;              // pivot")
    out.append("        public float Tu0, Tv0, Tu1, Tv1;  // atlas uv")
    out.append("        public float Z;")
    out.append("    }")
    out.append("    public class Char")
    out.append("    {")
    out.append("        public string Atlas;")
    out.append("        public Dictionary<string, (float, float)> Joints;")
    out.append("        public Part[] Parts;")
    out.append("    }")
    out.append("    public static readonly Dictionary<string, Char> All =")
    out.append("        new Dictionary<string, Char>")
    out.append("    {")
    for c in chars:
        out.append(f'        ["{c["name"]}"] = new Char')
        out.append("        {")
        out.append(f'            Atlas = "Cutouts/{c["name"]}",')
        out.append("            Joints = new Dictionary<string, (float, float)>{")
        for jn, (ju, jv) in c['joints'].items():
            out.append(f'                ["{jn}"] = ({f(ju)}, {f(jv)}),')
        out.append("            },")
        out.append("            Parts = new[]")
        out.append("            {")
        for p in c['parts']:
            r, uv, pv = p['rect'], p['uv'], p['pivot']
            out.append(
                f'                new Part {{ Name = "{p["name"]}", '
                f'Parent = "{p["parent"]}", '
                f'U0 = {f(r[0])}, V0 = {f(r[1])}, U1 = {f(r[2])}, '
                f'V1 = {f(r[3])}, Pu = {f(pv[0])}, Pv = {f(pv[1])}, '
                f'Tu0 = {f(uv[0])}, Tv0 = {f(uv[1])}, Tu1 = {f(uv[2])}, '
                f'Tv1 = {f(uv[3])}, Z = {f(p["z"])} }},')
        out.append("            },")
        out.append("        },")
    out.append("    };")
    out.append("}")
    path = os.path.join(ROOT, "Assets", "Scripts", "CutoutLayout.cs")
    open(path, "w").write("\n".join(out) + "\n")
    print("wrote", path)


if __name__ == "__main__":
    chars = [build_char(n, c) for n, c in CHARS.items()]
    write_layout(chars)
    # folder meta so Unity imports Cutouts/ cleanly
    meta = os.path.join(RES, "Cutouts.meta")
    if not os.path.exists(meta):
        open(meta, "w").write(
            "fileFormatVersion: 2\nguid: " + uuid.uuid4().hex +
            "\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n"
            "  userData: \n  assetBundleName: \n  assetBundleVariant: \n")
