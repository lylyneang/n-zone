#!/usr/bin/env python3
"""Finish N Zone button icons.

Input : raw transparent renders from IconRenderRunner
        (-rendericons <dir> in the Linux test player).
Output: Assets/Resources/ButtonIcons/icon_<name>.png (+ .meta)
        384x384 sprites with trimmed subject, soft drop shadow,
        gentle gloss highlight and colour pop, so the buttons
        read as real rendered objects/people on the Vivo Y21
        (Lyly rejected flat pictograms: "buttons don't look
        real at all").

Usage: python3 Tools/finish_button_icons.py [raw_dir]
"""
import hashlib
import os
import sys

from PIL import Image, ImageEnhance, ImageFilter

NAMES = ["fire", "prone", "crouch", "snap", "reload", "wall",
         "settings", "shop", "mail", "wardrobe", "preset",
         "friends", "invite", "coins", "gems", "clothes", "shoes", "ad"]
SIZE = 384
PAD = 18          # px breathing room inside the sprite
SHADOW_OFF = (0, 10)
SHADOW_BLUR = 9
SHADOW_ALPHA = 150

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Resources", "ButtonIcons")

META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 512
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 1
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 0
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 512
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    physicsShape: []
    bones: []
    spriteID: 5e97eb03825dee720800000000000000
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {{}}
  spritePackingTag:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""

FOLDER_META = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def guid_for(name):
    return hashlib.md5(("nzone-button-icon-" + name).encode()).hexdigest()


def finish(raw_path):
    im = Image.open(raw_path).convert("RGBA")
    bbox = im.getchannel("A").getbbox()
    if bbox is None:
        raise SystemExit("empty render: " + raw_path)
    im = im.crop(bbox)
    # Colour pop so subjects read on saturated round buttons.
    rgb = ImageEnhance.Color(im.convert("RGB")).enhance(1.18)
    rgb = ImageEnhance.Contrast(rgb).enhance(1.06)
    rgb = ImageEnhance.Brightness(rgb).enhance(1.05)
    im = rgb.convert("RGBA")
    im.putalpha(Image.open(raw_path).convert("RGBA").crop(bbox)
                .getchannel("A"))
    # Fit inside the sprite with padding (shadow room included).
    avail = SIZE - PAD * 2
    scale = min(avail / im.width, avail / im.height)
    nw = max(1, round(im.width * scale))
    nh = max(1, round(im.height * scale))
    im = im.resize((nw, nh), Image.LANCZOS)
    im = ImageEnhance.Sharpness(im).enhance(1.35)

    canvas = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    x = (SIZE - nw) // 2
    y = (SIZE - nh) // 2
    # Soft drop shadow from the subject alpha.
    shadow = Image.new("RGBA", (nw, nh), (0, 0, 0, 0))
    shadow.putalpha(im.getchannel("A").point(
        lambda a: a * SHADOW_ALPHA // 255))
    shadow = shadow.filter(ImageFilter.GaussianBlur(SHADOW_BLUR))
    canvas.alpha_composite(shadow,
                           (x + SHADOW_OFF[0], y + SHADOW_OFF[1]))
    canvas.alpha_composite(im, (x, y))
    # Gentle top gloss, masked by subject alpha.
    gloss = Image.new("L", (SIZE, SIZE), 0)
    px = gloss.load()
    for j in range(SIZE):
        v = max(0, 46 - int(46 * j / (SIZE * 0.55)))
        for i in range(SIZE):
            px[i, j] = v
    alpha = canvas.getchannel("A")
    gloss = Image.composite(gloss, Image.new("L", (SIZE, SIZE), 0),
                            alpha.point(lambda a: 255 if a > 200 else 0))
    white = Image.new("RGBA", (SIZE, SIZE), (255, 255, 255, 0))
    white.putalpha(gloss)
    canvas.alpha_composite(white)
    return canvas


def main():
    raw_dir = sys.argv[1] if len(sys.argv) > 1 else "/tmp/icon-raw"
    os.makedirs(OUT, exist_ok=True)
    folder_meta = OUT + ".meta"
    if not os.path.exists(folder_meta):
        with open(folder_meta, "w") as f:
            f.write(FOLDER_META.format(guid=guid_for("folder")))
    names = sys.argv[2:] or NAMES
    for name in names:
        raw = os.path.join(raw_dir, name + ".png")
        icon = finish(raw)
        out = os.path.join(OUT, "icon_" + name + ".png")
        icon.save(out, optimize=True)
        with open(out + ".meta", "w") as f:
            f.write(META_TEMPLATE.format(guid=guid_for(name)))
        print("wrote", out, os.path.getsize(out), "bytes")


if __name__ == "__main__":
    main()
