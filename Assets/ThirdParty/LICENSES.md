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
