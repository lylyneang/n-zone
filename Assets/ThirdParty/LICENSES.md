# Third-Party Licenses / Asset Provenance — N Zone

## Original procedural assets (no third-party content)

All textures in `Assets/Resources/Textures/` and all models/geometry built in
code for N Zone are **original procedural work generated for N Zone**. They were
created from scratch with the generator script `Tools/gen_textures.py`
(Python + PIL/numpy, seeded periodic noise and vector drawing) and the game's
own C# code. No third-party textures, models, photos, or downloaded assets are
used, and no other game's assets were copied or traced.

Textures covered: grass, dirt, sand, rice, water, wood, woodDark, thatch,
roofTile, wallPlaster, stone, rock, leaf, fabric, denim, skin, hair, stripes,
crate, metal, glass, frond, grassTuft, bush, blobShadow, sunGlow, sky,
face_f1–face_f3, face_m1–face_m3, cloud, cloudShadow, foliageCard, palmBark, treeBark,
groundPatch, pathEdge, distantHill, shirtDetail, pantsDetail, vest, boot,
gunMetal, gunPolymer, krama, camo, jacketDetail (all `.png`).
The krama checked-weave texture and all hero outfits/headgear are original
N Zone designs (Cambodian-inspired); no other game's characters, outfits,
or branding were copied.

All in-game sounds are likewise **original procedural synthesis**: 16 clips
(gunshots, footsteps, pickup, hit/kill, hurt, zone warning, heartbeat,
win/lose stingers, reload, cover wall) generated at runtime in
`Assets/Scripts/NZoneAudio.cs` with `AudioClip.Create` and computed samples.
No audio samples, recordings, or third-party sound files are used.

These original assets belong to the N Zone project owner and may be used,
modified, and shipped commercially (including Google Play / App Store) without
attribution obligations to any third party.

## Fonts (pre-existing in this project)

- **Noto Sans Khmer** (`Assets/Fonts/NotoSansKhmer-Regular.ttf`,
  `Assets/Fonts/NotoSansKhmer-Bold.ttf`) — licensed under the SIL Open Font
  License 1.1 (OFL). The full license text is included at
  `Assets/Fonts/OFL.txt`. The OFL permits bundling and commercial use in the
  game; the font files themselves must not be sold on their own.

## Engine

- Unity Engine is a development tool only; the game, its code, and its
  original assets belong to the N Zone project owner. Unity usage is governed
  by the Unity Terms of Service / EULA for the license tier in use.

## Hero character models + animations — Microsoft Rocketbox (MIT)

- Source: https://github.com/microsoft/Microsoft-Rocketbox
  (archived repository; licence verified from the repository `LICENSE.md`
  and GitHub API on 2026-12-13 — MIT since December 2020)
- What was used: 7 rigged avatar models (FBX + colour maps only; normal /
  specular maps were not downloaded or used) and 6 motion-capture animation
  files. All were modified for N Zone: recoloured uniforms, insignia and
  printed text removed, helmets/pistols removed or kept per hero, original
  krama scarves / headgear / hair / vest / backpack / rifle added, decimated
  LODs, animations retargeted with rifle-grip arm IK.
- Commercial use in a monetised Play Store / App Store game is permitted by
  the MIT licence (use, copy, modify, publish, distribute, sublicense, sell),
  provided the notice below is included.

| N Zone hero | Rocketbox source avatar |
|---|---|
| Sokha (F) | Security_Female_01 |
| Vannak (M) | Military_Male_02 |
| Dara (F) | Military_Female_02 |
| Rith (M) | Military_Male_04 |
| Maly (F) | Military_Female_01 |
| Piseth (M) | Military_Male_03 |
| Kosal (M) | Military_Male_05 |

Animations (Rocketbox `Assets/Animations`):
`f_walk_neutral`, `m_walk_neutral`, `f_run_neutral`, `m_run_neutral`
(all_animations_max_motextr_xy), `f_idle_breathe_01`, `m_idle_breathe_01`
(all_animations_max_motextr_static) — baked to Walk / Run / AimIdle.

### MIT notice (include verbatim)

```
MIT License

Copyright (c) 2020 Microsoft

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in
all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Original N Zone assets (no third-party licence)

Created for N Zone in this folder (procedural, Pillow/Blender scripts):
krama scarf check patterns and colours, headgear (boonie, bandana, headset),
added hair (long hair, spiky hair), tactical vest, backpack, rifle model and
its texture tile, all outfit colour schemes, hero names/designs. These belong
to the N Zone project.

## Not used

- Mixamo: skipped — requires an Adobe account login; no credentials were
  requested from the user.
- MakeHuman: not needed; Rocketbox provided suitable male/female models.
- No assets copied from Free Fire or any other game.

## Khmer UI sprites

`Assets/Resources/KhmerText/*.png` (50 sprites) are original text
renders generated for N Zone with Pillow + libraqm/HarfBuzz shaping
in Noto Sans Khmer Bold (OFL, above); Latin/digit runs use Noto
Sans Bold. Generator: `Tools/gen_khmer_sprites.py`.
