# N Zone — realistic human movement research (ដេក ដើរ រត់ ឈរ អង្គុយ)

**Prepared:** 2026-12-14 (secret research team)
**For:** Lyly's command "ស្រាវជ្រាវ បច្ចេកទេស ធ្វើចលនាអោយដូចមនុស្សពិត ដេក ដើរ រត់ ឈរ អង្គុយ"
**Target:** Unity 2022.3, Rocketbox Bip01 Generic-rig heroes, 1 player + 5 bots, Vivo Y21.
Builds on `CHARACTER_ANIMATION_RESEARCH.md` and `RUN_CONTROL_RESEARCH.md` — read those first.

## Verdict

Real-looking movement on a weak phone comes from four cheap layers, in order:
1. **Mocap base clips** (already have Rocketbox Walk/Run/AimIdle, MIT).
2. **Velocity contract** — animation driven by measured ground speed/direction,
   playback rate matched to stride so feet don't skate (already in driver).
3. **Procedural pose layer** (this round) — real joint bends for crouch/prone
   instead of squash/rotate tricks, idle weight-shift + breathing, gait-phase
   bob/counter-rotation, crawl limb alternation, lean into accel/turns/strafe.
4. **IK grounding** — analytic two-bone foot IK + left-hand foregrip IK
   (already in driver; Generic rig cannot use Unity Humanoid IK).

## Techniques surveyed

| Technique | Cost on Y21 | Verdict |
|---|---|---|
| Mocap clip libraries (below) | clip memory only | Later: bake crouch/prone/crawl clips onto Bip01 in Blender |
| Directional blend trees (2D freeform) | ~0 | Partially: MoveX/MoveZ fed; strafe lean + travel-facing now; full 8-dir clips later |
| Speed-matched stride / phase-locked bob | ~0 | **Applied**: distance-based gait phase drives bob, pelvis/chest counter-yaw, crawl cycle |
| Accel/turn lean, banking | ~0 | **Applied** (existing lean + strafe roll + forward pitch) |
| Upper-body aim layering | small | Already: spine-distributed aim pitch/yaw, ADS damping, foregrip IK |
| Stance transition clips | clip memory | Procedural now: smoothstep pose blend 0.28 s crouch / 0.65–0.85 s prone, camera+capule follow same blend |
| Prone crawl cycle | ~0 | **Applied**: alternating elbow reach + opposite knee drive, pelvis roll, head up |
| Idle breathing / weight shift | ~0 | **Applied**: breathing + slow pelvis weight-shift, head look via aim yaw |
| Head look-at | ~0 | Already (aim pitch/yaw distributed, bot scan) |
| Foot IK / ground adaptation | 2 raycasts/hero tiered | Already; crouch now bends knees so IK plants feet in a real crouch |
| Secondary motion (krama/backpack sway) | ~0 | Krama tail sway exists; spring-bone hair/straps later |
| Animation compression/culling | saves CPU | Already: distance-tiered CullUpdateTransforms for far bots |
| Motion matching / learned locomotion | high tooling+CPU | Later/not yet — database cost unjustified for 6 characters |
| Full-body IK / active ragdoll | high risk | Later/not yet |

## Licensed clip sources (verified 2026-12-14)

| Source | Licence | Use |
|---|---|---|
| Quaternius Universal Animation Library | **CC0** — free personal/educational/commercial, no credit required. 120+ clips incl. 8-direction locomotion, crouch enter/exit/loops, crawl enter/exit/loops, death. https://quaternius.com/packs/universalanimationlibrary.html | **Best next step**: bake Crouch/Crawl clips onto Bip01 in Blender, replace procedural stance poses |
| Mixamo (Adobe) | Royalty-free commercial incl. video games; free with Adobe ID; **do not redistribute raw files** or train ML. https://community.adobe.com/questions-696/mixamo-faq-licensing-royalties-ownership-eula-and-tos-589400 | Best rifle-specific crouch/prone/reload clips if account access arranged |
| Microsoft Rocketbox | MIT (already recorded in `Assets/ThirdParty/LICENSES.md`) | Current heroes + Walk/Run/AimIdle |
| 100STYLE dataset (Mason/Starke/Komura 2022) | **CC BY 4.0** — commercial OK with credit. Crouched walk/run/back/sideways styles. https://kinemiq.app/animations/walk-crouched/ | Directional crouch locomotion variants; attribution required |
| ACCAD Open Motion Project | CC BY 3.0, attribution | Crawl / get-up transitions backup |
| KayKit / Mesh2Motion | CC0 | Backup hit/death/crawl clips |

No new assets were downloaded this round, so no new licence entries were needed.
Before shipping any clip above: record source, licence, date, clip name and
modifications in `Assets/ThirdParty/LICENSES.md`.

## Applied this round (procedural pose layer, HeroAnimatorDriver)

- **ឈរ stand/idle:** breathing (ADS-damped), slow weight-shift pelvis roll/yaw
  with chest counter-sway, head follows aim; no frozen statue.
- **ដើរ/រត់ walk/run:** distance-based gait phase (stride length scales with
  speed) drives vertical bob, pelvis yaw vs chest counter-yaw, head
  stabilisation; lean into acceleration/turns; strafe roll from MoveX;
  playback rate matched to ground speed (existing clamp 0.80–1.28×).
- **អង្គុយ crouch:** real joint pose — thighs flex, knees bend, ankles flex,
  pelvis drops ~0.34 m, torso pitches; squash reduced 0.24→0.10; foot IK
  plants feet; crouch-walk adds alternating thigh swing + pelvis roll.
- **ដេក prone:** body flat, legs extended with slight spread + pointed toes,
  elbows bent under shoulders, forearms forward, head lifted looking ahead,
  rifle forward; crawl = alternating arm reach / opposite knee drive,
  pelvis roll ±6°, bob; camera height follows stance blend (existing).
- **Transitions:** smoothstep pose easing on PlayerController/BotAI stance
  blends (crouch ~0.28 s, prone down 0.65 s, up 0.85 s); no pops, no stuck
  states; bots share the same driver/poses with per-bot speed variation.
- **Perf:** allocation-free LateUpdate math, no new draw calls, IK/culling
  tiers unchanged.

## Later

1. Bake Quaternius CC0 crouch/crawl/transition clips onto Bip01 (Blender),
   cross-fade with procedural layer; Mixamo rifle clips if account arranged.
2. 8-direction blend trees once directional clips exist.
3. Spring-bone krama/hair/strap secondary motion; footstep audio from gait phase.
4. Humanoid Avatar migration only as a separate regression-tested project.
