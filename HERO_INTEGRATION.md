# N Zone — sculpted/licensed hero integration

Pipeline prepared 2026-12-13 (v1.3.0-prep). The scripted Blender
Sokha in `Assets/Resources/Heroes/Sokha.fbx` is a **pipeline test
placeholder only** (Lyly rejected its look); final heroes are
licensed professional models customised as the six original N Zone
heroes. Everything below is designed so swapping them in is a file
drop plus one editor command.

## Where things live

- `Assets/Resources/Heroes/<Name>.fbx` — hero models, loaded by name
  at runtime (`HeroFactory`: `Resources.Load<GameObject>("Heroes/" +
  asset)`; asset = `CharacterData.heroAsset` or the character name:
  Sokha, Vannak, Dara, Rith, Maly, Piseth).
- `Assets/Resources/Heroes/Textures/` — hero textures.
- `Assets/Resources/Heroes/HeroAnimator.controller` — shared
  Animator controller (generated, see below): 1D blend tree on the
  `Speed` parameter (m/s): AimIdle @ 0, Walk @ 2.0, Run @ 5.0.
- `Assets/Scripts/HeroFactory.cs` — builds player/bot/lobby/preview
  models. `Assets/Scripts/HeroAnimatorDriver.cs` — speed-driven
  animation, recoil, weapon-switch rifle visual.
- `Assets/Editor/HeroImportTools.cs` — import postprocessor +
  `PrepareAllHeroes` / `BuildController` / `ValidateAll`.

## Fallback chain (game can never break)

1. `Heroes/<Name>.fbx` — the real hero.
2. `Heroes/Sokha.fbx` — placeholder, tinted per hero (distinct
   jacket/pants/cap/backpack/vest colours) and scaled to the hero's
   height.
3. Procedural `CharacterBuilder` model — if no FBX loads, or any
   exception during sculpted build (logged as a warning).

## Rig handling

- Import postprocessor defaults every hero FBX to **Generic** rig,
  no Avatar, animations imported, root motion locked, blend shapes/
  cameras/lights off, tangents off, mesh compression off,
  `isReadable=false`, materials imported in-prefab with texture
  search Everywhere.
- `PrepareAllHeroes` detects **Humanoid-compatible** bone naming
  (Hips/LeftUpperArm/… or `mixamorig:`) and upgrades those FBXs to
  Humanoid + `CreateFromThisModel` Avatar, so licensed clips
  retarget. Generic heroes play their authored clips by transform
  path.
- At runtime each hero gets an `AnimatorOverrideController` over the
  shared blend tree with its **own** clips swapped in by name —
  flexible matching: AimIdle/Aim/Idle, Walk/Walking, Run/Running/
  Sprint. Missing clips keep the placeholder's (same-rig Generic
  only; Humanoid heroes must ship all three clips).
- Clip looping is set in the importer by `PrepareAllHeroes`
  (Walk/Run/AimIdle takes loop, root XZ/Y locked) and re-asserted
  at runtime via `wrapMode`. `Animator.applyRootMotion=false` —
  gameplay steering owns movement.
- **Scale normalisation:** authored height outside 1.45–1.95 m is
  rescaled to `CharacterData.height` (cm-export guard); correctly
  authored heroes are untouched.
- **Orientation:** placeholder faces −Z (rotated 180°); licensed
  models default +Z; toe bones auto-detect facing when present;
  `CharacterData.heroYawOffset` is the manual override.
- **Hand bone** lookup accepts `hand.R`, `RightHand`,
  `mixamorig:RightHand`, etc. Chest bone accepts chest/upperchest/
  spine2/spine. The rifle is parented to the hand bone with
  lossy-scale compensation (FBX unit scale) and scaled per weapon
  type on `WeaponSystem.Equip`; a merged-in rifle submesh (material
  name containing Rifle/Gun/Weapon) is hidden with a transparent
  material, a separate rifle object is disabled — never a double
  rifle.

## Materials / textures

- Runtime remap onto the dependency-free `NZone/Diffuse` shader
  (vertex-colour AO multiply already in the shader, hemisphere
  ambient floor — cannot render black, `Fallback "Unlit/Color"`).
  Surface parameters (skin SSS/wrap, eye gloss, hair anisotropy,
  cloth sheen, leather, metal) are picked from material names
  (Face/Skin/Eye/Lips/Hair/Jacket/Sleeve/Vest/Pants/Krama/Cap/
  Backpack/Boots/Rifle/cloth/glove/hat/…), so both 15-material
  placeholder and ≤3-material atlased heroes get material
  separation. Materials are cached/shared across all 12 characters.
- If an FBX material carries no texture (Blender FBX writes no
  texture paths), `HeroFactory.ResolveTexture` finds it by material
  name in `Heroes/Textures/` (aliases: Sleeve→jacket,
  FabricDark→fabric_dark, …) with atlas-pattern fallback.
- Texture import (postprocessor): sRGB, mipmaps, trilinear, aniso
  4, Clamp wrap; Android **ASTC** — 4×4 for face/jacket/atlas/body
  (max 1024), 6×6 for the rest (max 512).

## LOD

`LODGroup` is always added. If the FBX contains `*_LOD1`/`*_LOD2`
(or `LOD_1`/`LOD_2`) renderers they become LOD1/LOD2 at screen
heights 0.22 / 0.0 (LOD0 at 0.5); rifle + blob shadow ride LOD0.
Single-mesh heroes get one LOD at threshold 0 (never distance-
culled). Blob shadows kept; no real-time shadows.

## Coordinator swap-in steps (six final heroes)

1. Drop `Sokha.fbx … Piseth.fbx` into `Assets/Resources/Heroes/`
   (replace the placeholder Sokha) and their textures into
   `Assets/Resources/Heroes/Textures/` (delete placeholder textures
   no longer referenced). Each hero: ≤3 materials (atlased),
   LOD0/1/2 meshes if available, Walk/Run/AimIdle clips in the FBX.
2. Run **N Zone → Prepare All Heroes** in the editor, or headless:
   `Unity -batchmode -nographics -quit -projectPath <project>
   -executeMethod HeroImportTools.PrepareAllHeroes`
   (force-reimports with postprocessor settings, detects Humanoid
   rigs, sets clip looping, rebuilds the controller, validates and
   logs hierarchy/renderers/materials/clips/bounds per hero).
3. Check the `[Heroes]` validation log: textures resolved (no
   `NO-TEXTURE` for textured materials), clips looping, bounds
   height ≈ authored height, hand bone found at runtime
   (`hand=…` in the play log, not `MISSING`).
4. Record the model licence in `Assets/ThirdParty/LICENSES.md`.
5. Bump version to 1.3.0/code 8, run the play test (headless + GL),
   inspect lobby/lineup screenshots, then push + build.

## Draw calls (placeholder, measured)

Per character: 1 skinned renderer × 15 submeshes (1 invisible rifle
submesh) + 2 rifle + 1 blob = 18 draw calls; ×12 characters = 216.
Final atlased heroes at ≤3 materials: ≤6 per character, ≤72 total.
Placeholder count is the main Vivo Y21 risk until the real heroes
land; skinning 19–65 bones × 12 and 17k tris × 12 are not a concern
at Very Low quality.
