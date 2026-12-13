# N Zone — Realistic Humans Research (Secret Research Team)

**Date:** 2026-12-13 · **Command from Lyly:** "ធ្វើមនុស្សអោយដូចពិត សួរក្រុមស្រាវជ្រាវ"
(make the people realistic, ask the research team) — after reviewing v1.2.0
screenshots: "ខ្ញុំមិនដឹងថារូបនេះដូចអ្វីទេ" (I don't know what this picture
looks like / it doesn't look like anything real yet).

**Constraints:** Unity 2022.3, Android, Vivo Y21 (Helio P35, PowerVR GE8320,
4 GB RAM), 250 MB budget (current APK ~20 MB), original content only
(no copying Free Fire or any game's characters), Play Store
monetisation-safe, custom dependency-free shader that must never render
black on GLES3, no real-time shadows, 60 fps cap.

**Method:** three secret-team researchers in parallel —
(1) procedural modelling + face/skin texturing + hair,
(2) skin/material shading + clothing,
(3) animation realism + licensed-asset survey —
grounded in the actual code (`CharacterBuilder.cs`, `MeshGen.cs`,
`CharacterAnimator.cs`, `NZoneDiffuse.shader`, `Tools/gen_textures.py`)
and the v1.2.0 screenshots Lyly reviewed.

---

## Diagnosis: why the people read as dolls, not people

The builder is already detailed (shaped heads, painted faces, layered
hair, vests, backpacks, krama scarves, ~87–129 renderers/character) and
the animator already has hip sway, counter-rotation, knee bend, ankle
push, breathing and a bladed rifle carry. The problem is not missing
features; it is a stack of realism cues pointing the wrong way:

1. **Toy colour palette.** Jacket/scarf/accent colours are fully
   saturated primaries (royal blue 0.10/0.38/0.85, orange scarf,
   crimson, violet) over near-white tintable textures, then the shader
   adds +14% exposure and 1.12 saturation. Real tactical clothing is
   desaturated and darker. Saturation is the single strongest "toy"
   cue in the screenshots.
2. **Head too big.** Head height ≈ 0.276 m on a ≈1.82 m body ≈ 6.6
   heads tall. A realistic adult is ~7.5 heads; 6.5 reads as
   child/doll. Legs also short relative to torso.
3. **Face features too small and too cartoonish.** The painted face
   occupies the centre ~40% of the 512² texture that wraps the whole
   head, so eyes/brows/lips shrink on the model. Eyes show a fully
   round iris floating in bright white sclera (real upper lid covers
   ~1/4 of the iris; sclera is warm grey, mostly hidden). Brows are
   uniform caterpillars; lips over-saturated and perfectly symmetric;
   painted ear ovals double the geometry ears.
4. **Skin mismatch.** The `skin` texture is pale peach; tinted limbs
   end up lighter than the painted face, and flat — no redness
   variation, no shading form. Arms read as plastic.
5. **Flat shading form.** One wrap-diffuse term + strong hemisphere
   ambient flattens faces/bodies; no fake subsurface scattering
   (skin glow at terminator/ears/nose), no occlusion in creases
   (under chin, armpits, vest edges), specular too uniform.
6. **Animation timing tells** (researcher 3, detailed below): foot
   skating (stride length ≠ ground speed), inverted hip bob (highest
   at heel strike instead of lowest), knee bend far too small at walk
   (8° vs ~60° real), direction-blind locomotion (strafing plays a
   forward cycle), all 12 characters synchronised (global Time.time),
   rigid gun/upper body, no secondary motion in ponytail/krama/
   backpack, instant starts/stops/turns.
7. **Hands/pose:** left hand does not visibly grip the handguard;
   arms hang symmetric; elbows/shoulders too uniform.

---

## Researcher 3 — Animation realism + licensed assets (full findings)

### Animation: apply now (high impact, ~1 file, negligible CPU)
1. **Derive stride phase from stride length:** `stepLen = clamp(0.35 +
   0.25*speed, 0.4, 1.7)` m/step; `phase += π*speed/stepLen*dt`;
   leg amplitude from `asin(stepLen/(2*legLen))`. Foot travel then
   matches ground travel at every speed — kills foot skating, the
   biggest fake-motion tell. Shape stance near-constant-velocity with
   `SignPow(sin, 0.85)`.
2. **Correct bob:** COM lowest at heel strike, highest at mid-stance:
   `bob = -crouch + bobAmp*cos(2*phase)`, bobAmp ≈0.02 walk /
   0.035 run, plus small pitch dip per strike.
3. **Two-part knee:** stance flexion bump after heel strike
   (~15° walk / 25° run) + swing flexion peaking mid-swing; peaks
   ~60° walk, ~100° run (current: ~10°/58°).
4. **Ankle roll sequence:** toe-up at strike → flat through stance
   (longer flat = weight) → 30–40° plantar-flex toe-off → dorsiflex
   swing clearance.
5. **Pelvis properly:** yaw ±6° walk/±10° run; roll = swing-side
   drop 4–7°; lateral shift 2–3 cm toward stance leg peaking at
   mid-stance; chest counter-yaw 60–70% of pelvis with ~0.15 rad
   phase lag (lag, not just opposition, looks organic).
6. **Local-velocity locomotion:** velocity in character space;
   forward component drives phase (signed; backpedal reverses at
   ~70% amplitude); lateral component adds abduction, hip sway, torso
   roll into the strafe. Fixes strafing — the most-seen combat move.
7. **Desynchronise + asymmetry:** per-character random seeds for
   breathing/look/sway; L/R amplitude differs 3–5%; summed
   incommensurate sines instead of one pure sine; visible breathing
   (chest 1.5–2.5%, shoulders +3–5 mm, gun rises).
8. **Head look-at + aim pitch:** head tracks aim (clamp ±35° yaw,
   ±25° pitch, remainder to chest), stabilised vs bob; idle saccadic
   glances (new target every 2–4.5 s, fast move τ≈0.12 s, hold).
9. **Spring secondary motion** for ponytail segments, long-hair
   panels, krama tails, backpack (underdamped spring k≈40–90,
   c≈6–10, driven by parent acceleration). Huge payoff from the
   rear third-person camera.
10. **Acceleration/turn dynamics:** torso pitch from longitudinal
    accel, roll lean into turns, crouch dip on hard stops,
    step-turn shuffle when rotating on the spot.
11. **Rifle life:** recoil impulse on fire, distinct aim-raised vs
    low-ready pose, reload/flinch/death additive layers later.

Later: foot IK-lite on slopes, jump/fall/land, crouch-walk,
per-hero gait personality, blink. Not worth it: full IK, ragdolls,
facial blendshapes on painted faces, mocap retarget onto segmented
limbs.

### Licensed assets survey
| Source | Licence | Realism | Verdict |
|---|---|---|---|
| Microsoft Rocketbox (115 avatars) | MIT (ship notice) | Realistic, photo textures, blendshapes, 4.3–15.5k tris, 417 clips | Best realistic option; archived 2022, broken FBX texture paths, civilian clothes, generic faces |
| Mixamo (Adobe) | Royalty-free commercial incl. games; no raw redistribution | Realistic + best mocap (rifle locomotion) | Strongest animation source; manual downloads, Adobe terms not CC0, recognisable stock people |
| MakeHuman/MPFB | CC0 core + exports (check community packs) | Realistic parametric bodies/faces | Only route to original-looking distinct heroes, clean licence; needs Blender pipeline (decimate/clothes/hair/skinning) |
| Quaternius / Kenney / KayKit / itch.io CC0 / OpenGameArt | Mostly CC0 (check per pack; Quaternius newest = QAL) | Low-poly stylised | Licence-clean but a realism **downgrade** vs current heroes |
| Unity Asset Store freebies | EULA per seat; **Restricted Assets exist** (Adam pack = non-commercial only) | Varies | Licence/material/version traps; high risk |

**Verdict:** a skinned realistic mesh (10–15k tris, 512² textures,
1–3 materials) would cut draw calls (~87→1–3/character) and add real
proportions/photo detail — a performance win, fitting the budget
(~20–60 MB for 6 heroes + clips). But: stock faces look generic/
uncanny in menu close-up, none are Cambodian heroes with krama
scarves (identity lost unless procedural gear is bone-attached as a
hybrid), style clash with current scenery, and a new FBX/Humanoid/IK
pipeline is days of work with new failure modes vs hours for the
animation fixes.
**Apply now: nothing downloaded. Later: prototype ONE Rocketbox
(MIT) or MakeHuman (CC0) hero + Mixamo rifle clips with procedural
backpack/krama attached, 512² textures, judged by on-device
screenshots + FPS before any swap. Never: non-commercial or
unclear-licence assets.**

---

## Researcher 1 — Modelling / face / hair (full findings)

Diagnosis in numbers (current → real adult): head height 0.276 m,
6.6 heads tall → 0.235 m, 7.5 heads. Head width 0.246 m (w/h 0.89,
ball) → 0.155 m (w/h 0.66). **Interpupillary distance 0.14–0.16 m →
0.063 m** (single biggest defect: face drawn as flat portrait filling
a texture that wraps the whole head circumference, so features land
~2.3× too wide). Eye width 0.08 → 0.03 m. Mouth 0.135 → 0.05 m.
Eye line too high (skull lost). Forehead brow→hairline 0.02–0.03 →
0.06 m (hair helmet). Ears on widest part of ball → rear third,
span brow→nose-base. SoftBox gear (round 0.55) reads as pillows;
arms thin, elbow too high; neck swallowed by scarf/collar; face
skin paler than neck/arms; painted frontal shading fights the sun.
Camera reality: at 6 m/720p body ≈170 px, head ≈23 px, eye ≈3 px —
gameplay realism = silhouette, proportions, hair shape, clothing
value contrast, contact shadow, animation; face texture matters in
menu close-ups.

Apply now:
1. **Head v2 to real proportions**: ellipsoid radii ≈(0.0775,
   0.1175, 0.095) m, cross-section profile (chin/jaw/cheek/eye/
   brow/forehead/crown), flattened face plane, temple narrowing,
   jaw angle corner, fuller occiput, brow shelf, recessed sockets,
   chin point; 28×20 segments; bake scale into mesh (no non-uniform
   transform scaling); **weld normals across UV seam** in MeshGen.
2. **Face warp pipeline**: draw portrait in face space, warp to
   anatomical landmarks (hairline 0.19, brow 0.135, eye 0.117,
   nose-base 0.075, mouth 0.052 m from chin; interpupil 0.062, eye
   width 0.030, mouth 0.050, nose alar 0.036); UV remap
   `u' = 0.5+0.5·sign(θ)(|θ|/π)^0.65` gives face ~40% of texture
   width (sharpness ×1.6 free); reduce painted directional shading,
   keep angle-true AO only; unify skin colour face = skinTone,
   `skin.png` neutral tinted by same tone; faces 512 ETC2.
3. **Separate eyeballs + eyelids**: sphere r=0.012 at ±0.031,
   iris texture (limbal ring, fibres, warm sclera), gloss 64/spec
   0.6 for a **moving** catchlight; upper-lid shell, blink 120 ms
   every 2–6 s, iris clipped ~25% by lid; gaze saccades lead head.
4. **Hair**: frontPhi 1.08–1.18 → **0.88–0.95 rad**, side ~1.75,
   back 2.25–2.4; scalloped cap edge, dark root gradient + strand
   direction in V, buzz needs scalp speckle; alpha hair cards
   (existing cutout shader) 12–24/style merged 1 draw call for
   silhouette breakup; root ×0.7 / tip ×1.15; clump tint contrast
   0.88/1.10; black hair base ~#1a1512, never pure black.
5. **Body proportions**: shoulder pivots M ±0.205 / F ±0.185;
   upper arm 0.30, forearm 0.26, hand 0.19 (elbow at navel, wrist
   at crotch); visible neck chin→shoulder ≈0.11 m; thicker
   wrists/hands + merged finger mesh; gear SoftBox round 0.55→0.35,
   grid 12×8; baked AO at gear bottoms/straps.
6. **Shader**: skin scatter terminator tint; hair anisotropic
   Kajiya-Kay spec with tangent attribute.
7. **Merge parts per animated group** by material: ~87 → ~25 draws/
   char (draw calls, not tris, are the Helio P35 budget); distance
   LOD for small parts.
8. **Animation life**: blink/saccades, hair/krama lag springs,
   weight shift, foot planting (see researcher 3).

Later: vertex-colour+atlas consolidation (~10 draws/char),
derivative bump mapping, normal-mapped folds, per-hero face
geometry variants, expression morphs, contact-shadow upgrade.
Not worth it: strand hair, shell fur, cloth sim, SSS blur, 2048
faces, subdivision, scan heads. Budgets: ≤12k tris/char visible,
≤25 draws after merging, face 512 ETC2, hair atlas 512 shared.
**"Detail was never the problem — proportion is."**

## Researcher 2 — Skin / material / clothing shading (full findings)

Diagnosis: one shading model for everything (material separation is
the biggest real-vs-toy cue, currently only spec/gloss); specular
modulated by albedo luminance (backwards — dark skin/hair shine
less, bright cloth more; dielectric spec is white/albedo-
independent); ambient floor too high (0.36–0.64) + exposure 1.14 +
saturation 1.12 → no modelling/shadow side, clipped skin, no AO,
dolls float; baked directional shading in textures double-shades
against dynamic sun (painted mask/helmet). Gamma colour space, no
tangents/vertex colours, alpha channel unused.

Apply now:
1. **Per-material surface parameters** (uniforms, no variants):
   `_Surface` (wrap, SSS, sheen, fresnel scale), `_SpecColor`,
   `_WrapRGB`, set from extended `SurfaceFor()`. Skin wrap 0.55
   (RGB 0.65/0.45/0.30), spec 0.22/gloss 28 white, SSS 0.35;
   lips spec 0.45/48 SSS 0.5; eyes spec 0.9/96; hair aniso;
   cotton wrap 0.15 spec 0.03/8 sheen 0.5; denim/vest sheen 0.35;
   leather spec 0.3/30; polymer 0.08/14; metal spec 0.75/40
   tinted + diffuse ×0.35. Cloth spec 0.10/18 currently = plastic
   jacket; kill it, use sheen.
2. **Coloured wrap + backlight translucency** (fake SSS):
   per-channel wrap (red scatters furthest), Barré-Brisebois
   distorted-normal transmission, silhouette-as-thinness, uniform
   branch gate; ears SSS 0.8. Dual-lobe skin spec
   (0.10·pow8 + 0.25·pow56) vs waxy single lobe.
3. **Vertex-colour AO + thickness + spec mask** (R=AO, G=thickness,
   B=spec mask): ambient darkened more than sun; paint under chin
   0.55, sockets, hairline, armpits, crotch, strap/pouch contact,
   fingers, boot tops. Lower ambient to ~(0.28,0.26,0.22)→
   (0.34,0.42,0.55), exposure ~1.05. Texture occlusion contrast
   2–3× (4–8 px lines); remove baked form shading.
4. **Living eyes + lips geometry**: eyeball spheres, sclera
   `#e8e2d8` not white, spec 0.9/gloss 96 moving catchlight, no
   painted catchlight; lash fringe + lid AO in face texture; lips
   separate material, desaturated, dark mouth line.
5. **Hair Kajiya-Kay aniso** with tangent derived from normal
   (strands flow down), two lobes (primary near-white pow40,
   secondary tinted pow12), strand jitter from hair texture;
   replaces isotropic glint + baked sheen band; root darkening.
   Keep opaque clumps (discard breaks PowerVR HSR).
6. **Cloth sheen** (grazing brightening, desaturated albedo)
   instead of specular; two-scale detail: macro (silhouette layers,
   zip/collar/waistband 6–10 px, AO lines, dirt/wear, fold bands
   20–60 px ±8–12%) reads at distance; micro weave 4–6 px period
   ±4% max (sub-pixel stitching just shimmers); dust gradient lower
   legs, sweat darkening, worn knees/elbows.
7. **Gamma-space colour fixes**: neutral skin texture + true tint
   (kill double-saturation hack), sample face base as limb tint,
   skin albedo ratios ≈1:0.72:0.55, lower saturation than intuition
   (shader adds more), warm ground bounce / less blue split-tone,
   ±1/255 hash dither vs banding.
8. **Texture alpha as spec/AO mask** (T-zone shiny, cheeks matte).

Later: ASTC textures (6×6 beats ETC2 quality+size, alpha free;
verify Y21 / Play format targeting), shared 256 detail normal map
or derivative bump, fake-linear A/B, pre-integrated skin LUT.
Not worth it: screen-space SSS/post, BSSRDF, shell fur, parallax,
alpha hair cards (discard/HSR — note researcher 1 disagrees;
existing cutout foliage already ships on this GPU, so cards are
proven here in moderation), full PBR/IBL, cloth sim.
Perf: half precision (lowp==mediump on Rogue), avoid extra pow(),
uniform branches free, watch half banding.

---

## Ranked apply-now list for this pass

1. **Desaturate + darken the hero palette** (jackets, scarves,
   accents, pants) toward real tactical cloth; darken tintable
   clothing textures' base so tints land deeper; reduce shader
   saturation/exposure push slightly. Biggest toy-cue removal.
2. **Adult proportions:** smaller head (~7.4 heads tall), slightly
   longer legs, natural shoulder/hip widths, keep per-hero build
   variation.
3. **Face repaint:** larger features on the head UV, iris partly
   covered by upper lid, warm-grey sclera, tapered brows, natural
   lip colour, stronger nose/cheek/jaw form shading, redness zones
   (nose/cheeks/ears), remove painted ear ovals, hairline shadow
   matched to hair. Keep six distinct faces.
4. **Skin match:** retone `skin` texture + tint so limbs match face
   tone per hero; add subtle redness/mottle variation.
5. **Shader skin life:** fake subsurface scattering (warm
   translucency at terminator + back-light through ears/nose),
   per-surface specular (skin sheen vs cloth matte vs hair), keep
   brightness floor + Unlit fallback (never black).
6. **Hair:** darker natural colours, strand texture contrast,
   hairline/sideburn shaping, volume where styles need it.
7. **Animation overhaul** per researcher 3 items 1–10 (stride-matched
   phase, correct bob, two-part knee, ankle roll, pelvis/chest lag,
   strafe/backpedal, desync seeds, head look-at/saccades, spring
   secondary motion for ponytail/krama/backpack, accel/turn lean).
8. **Pose/hands:** left hand visibly on handguard, asymmetric
   shoulders/elbows, gun aligned with facing.

## Later
- Licensed-hero prototype (Rocketbox MIT / MakeHuman CC0 + Mixamo
  clips, hybrid procedural gear) judged on-device.
- Foot IK-lite, jump/fall/land, crouch, reload/flinch/death layers,
  per-hero gait personality, blink.
- Alpha hair cards with strand texture; normal-detail texture for
  cloth/skin if fragment budget allows.

## Not worth it / never
- Ray tracing, live LLM NPCs, WebXR-required, voice/gesture primary
  input (cannot run on the Vivo Y21).
- Non-commercial or unclear-licence assets; low-poly CC0 packs as a
  "realism" upgrade; copying any game's characters/outfits/names.

---

## Applied in this pass (2026-12-13, v1.2.0 local)

All eight apply-now items were implemented:

1. **Palette** — hero jackets/scarves/accents/packs/vests
   desaturated and darkened toward real tactical cloth; tintable
   clothing textures' base tone lowered (206→172), baked
   cylindrical form shading removed, fold bands strengthened;
   shader exposure 1.14→1.06, saturation 1.12→1.05.
2. **Proportions** — Head v2 (`MeshGen.Head`): real adult ellipsoid
   (half-width 0.0775 m, height 0.235 m, depth 0.19 m), flattened
   face plane, temple narrowing, jaw angle, brow shelf, recessed
   sockets, chin point, fuller occiput, welded normals, UV remap
   (front 90° ≈ 40% of texture width). Shoulders narrowed
   (male 0.46→0.41, female 0.40→0.37), visible neck, lower elbows.
   Characters now read ~7.4 heads tall instead of ~6.6.
3. **Face repaint** — anatomical landmarks through the UV remap
   (interpupil 0.062 m, eye line halfway crown–chin, nose base and
   mouth at real heights), painted eyes/ears removed (geometry
   now), socket AO + lash fringe + lid fold painted, tapered
   brows, desaturated lips, directional baked shading halved,
   angle-true AO kept. Six distinct faces preserved.
4. **Skin match** — `skin.png` neutralised (near-white luminance,
   subtle mottle), engine tints with the true tone; hero skin
   tones set exactly to each painted face's base colour; the old
   lighten-toward-white hack removed.
5. **Shader skin life** — per-surface parameters (wrap/SSS/sheen/
   fresnel/specular colour/diffuse scale as uniforms, no
   variants): coloured wrap for skin (red scatters furthest),
   backlight translucency fake SSS with vertex-colour thickness,
   dual-lobe skin specular, white dielectric specular (no longer
   albedo-modulated), cloth sheen, metal tinted specular, lower
   hemisphere ambient, vertex-colour AO, ±1/255 dither. Brightness
   floor + `Unlit/Color` fallback kept — cannot render black.
6. **Hair** — real hairline (forehead ~0.06 m), darker natural
   colours, root-to-tip gradient texture with the baked sheen
   band removed, Kajiya-Kay anisotropic highlight in the shader,
   gentler clump tint contrast, all styles rescaled to Head v2.
7. **Animation overhaul** — stride-matched phase (no foot skating),
   corrected hip bob, two-part knee (60° walk / 100° run), ankle
   roll, pelvis yaw/roll + chest counter-yaw with lag,
   local-velocity strafe/backpedal, per-character desync seeds and
   L/R asymmetry, head look-at + idle saccades, blink + gaze,
   spring secondary motion (ponytail, long hair, krama tails,
   backpack), acceleration/turn lean, rifle recoil impulse wired
   from `WeaponSystem.TryFire` (`CharacterAnimator.OnFire`).
8. **Pose/hands** — merged finger mesh, left hand supports the
   handguard, right hand wraps the grip, gear SoftBox roundness
   reduced (less pillow-like), contact AO on neck/collar/vest/
   pack/pouches/pelvis/boots/hands.

Also: separate eyeballs (warm sclera, limbal ring, radial iris
fibres, no painted catchlight — shader specular glints and moves)
with upper-lid shells; geometry ears with high SSS (backlit ears
glow); lips as separate material/geometry.

**Not applied** (later list stands): licensed-hero prototype,
draw-call merging/LOD, alpha hair cards, foot IK, ASTC textures.
No third-party assets were downloaded; everything remains original
procedural content, Play Store monetisation-safe.

**Verification:** Linux test player built exit 0; headless play
test 86/86 PASS; GL rendering (Xvfb/llvmpipe) 87/87 PASS, zero
errors/exceptions; screenshots refreshed in
`~/workspace/n-zone-builds/screenshots-v1.2.0/` (black pixels
0.00–0.50%). On-device (Vivo Y21 / PowerVR GLES3) result still to
be confirmed by Lyly after build approval — the GitHub Actions
workflow was NOT dispatched in this pass.
