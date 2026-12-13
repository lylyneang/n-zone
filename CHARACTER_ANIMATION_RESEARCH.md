# N Zone — character movement & animation research

**Prepared:** 2026-12-13  
**For:** v1.4.0 builder (prone / crouch / snap-aim + beauty round)  
**Target:** Unity 2022.3, Rocketbox-derived Bip01 heroes, 1 player + 5 bots, Vivo Y21 (Helio P35 / PowerVR GE8320 / 4 GB RAM). App size is unconstrained; frame time and memory are not.

> Research only. This report does not change gameplay code or assets. The project snapshot inspected for the diagnosis had Generic-rig heroes with only `AimIdle`, `Walk`, and `Run` clips in a 1D speed blend. If the v1.4.0 builder has already changed that snapshot, keep the parameters and architecture below and re-check the diagnosis against the new state.

## Executive verdict

The fastest large quality jump is **not** a new character model. It is, in order:

1. **Fix velocity-to-animation matching** — acceleration/deceleration, local forward/strafe velocity, authored stride speeds, and playback-rate limits. The current gameplay speeds (player 6/9 m/s, bots 5/6.5 m/s) sit above the current blend-tree top threshold (5 m/s), so characters spend most of their time in one stretched run cycle.
2. **Split the body** — lower-body locomotion by stance/direction; upper-body rifle aim/reload/fire layer; small additive/procedural aim-pitch, lean, breathing, and hit reactions.
3. **Add the missing state clips** — crouch idle/walk, prone idle/crawl, stance transitions, jump/fall/land, directional hit, death, and weapon-class reloads. Quaternius CC0 is the fastest clean source for several of these; Mixamo is the best rifle-specific source if account access is available.
4. **Plant the feet and hands** — foot IK only near/visible, left-hand IK to the weapon foregrip, head/aim look-at. Current heroes are Generic/no-Avatar, so Unity's built-in Humanoid IK will not run until a valid Humanoid Avatar exists; use baked clips plus a small analytic two-bone solver or Unity Animation Rigging in the meantime.
5. **Make bots move like people** — acceleration, arrival slowdown, turn-rate limits, separation, cover/crouch behaviour, and bursty combat strafing instead of constant speed and sine strafing.
6. **Spend the saved CPU deliberately** — cull/distance-tier bot Animators, strip face/finger curves from gameplay clips, use Optimal animation compression, and test 2-bone skin weights instead of the current Very Low 1-bone setting.

---

## 1. Diagnosis: why movement likely looks stiff/fake now

### 1.1 Only three clips and one axis

The inspected controller is a single 1D blend:

- `AimIdle` at Speed 0
- `Walk` at Speed 2.0
- `Run` at Speed 5.0

There is no directional locomotion, stance state, air state, upper-body layer, reload clip, hit reaction, or death clip in that controller. A polished shooter normally separates discrete modes (stand/crouch/prone/air/dead), continuous variation inside a mode (speed/direction blend spaces), and independent body regions (upper-body aim over lower-body locomotion). Unity's 2D Freeform Directional blend type is designed for multiple speeds in multiple directions, and Avatar Masks are designed for higher layers controlling only part of the body.[^unity-blend][^unity-mask]

### 1.2 Gameplay speed and clip speed disagree

Inspected values:

- Player walk 6 m/s, sprint 9 m/s.
- Bots 5 m/s, Rusher 6.5 m/s.
- Blend tree reaches pure Run at 5 m/s.
- `HeroAnimatorDriver` then scales Animator playback up to 1.4×.

Unless the Run clip was authored for roughly 7–9 m/s ground travel, this creates foot skating: the capsule travels farther per stride than the feet appear to step. Playback-rate scaling helps only within a narrow range; beyond about ±25% the gait itself looks rushed or floaty. The builder should measure each clip's authored ground speed before root motion is stripped and store it as metadata.

### 1.3 Instant starts, stops, and turns

The player velocity is set directly from input each frame. Bots also move at constant `EffectiveSpeed` until they arrive, then stop. There is no acceleration curve, braking distance, start/stop pose, turn-in-place stepping, or arrival slowdown. This is one of the strongest “toy/robot” tells even when the clip itself is mocap.

The player body also yaws instantly with camera look. Gameplay aim can stay responsive, but the visible pelvis/feet should lag and step around large turns instead of rotating like a turret.

### 1.4 Strafing and backpedalling use a forward gait

The driver feeds only scalar speed. Moving left, right, diagonally, or backwards therefore plays the same forward walk/run. In a third-person shooter this is visible constantly. Feed the Animator **local velocity** (`MoveX`, `MoveZ`) measured after collision/steering, not requested input.

### 1.5 The rifle does not really aim with the body

Camera pitch changes, but the inspected hero driver has no aim-pitch/yaw parameter. Procedural chest motion is breathing, stride sine, recoil, lean, and a reload dip. That is useful secondary motion, but it is not an aim offset: the spine, shoulders, head, and weapon do not distribute pitch toward the crosshair, and the support hand is not IK-locked to the foregrip during locomotion/recoil.

The sine stride also is not phase-locked to foot contacts, so at some speeds it can fight the mocap instead of enhancing it.

### 1.6 Reload, hit, jump, and death are under-animated

- Reload is a chest/rifle dip; hands do not perform a magazine change.
- Jump changes vertical velocity but has no anticipation/air/land states.
- Hit feedback exists in HUD/audio/haptics, but no directional body flinch was found.
- Death registers game state; no full-body death state was found in the inspected controller. A standing/frozen corpse would read as broken.

### 1.7 Bots telegraph “AI steering”

Current bot movement is direct steering at constant speed, obstacle deflection, a timed sidestep when stuck, and sinusoidal strafing for one adaptation case. Missing tells of human movement include acceleration, corner slowdown, separation from other bots, look/head scanning, cover entry, crouch/prone choices, reload repositioning, and irregular strafe bursts with pauses.

### 1.8 Performance settings work against pose quality

- All heroes use `AnimatorCullingMode.AlwaysAnimate`, including off-screen bots.
- Gameplay clips still carry an approximately 80-bone Bip01 hierarchy with face/finger bones.
- Android default quality is Very Low with `skinWeights: 1` (one bone per vertex), which can collapse elbows, knees, shoulders, and hips. With only six characters, 2-bone weights are worth testing; the visual gain is likely larger than the cost.
- GPU skinning is off. That may be correct on PowerVR, but it should be an A/B profile decision, not an assumption.

---

## 2. Recommended Animator architecture

### 2.1 Parameters

Use hashed parameter IDs at runtime.

| Parameter | Type | Meaning |
|---|---:|---|
| `MoveX` | float | Actual local strafe velocity, m/s; right positive |
| `MoveZ` | float | Actual local forward velocity, m/s; forward positive |
| `Speed` | float | Horizontal speed magnitude, m/s |
| `TurnRate` | float | Visual body yaw rate, deg/s |
| `AimPitch` | float | -55..+55 degrees for body distribution |
| `AimYaw` | float | -40..+40 degrees before feet shuffle |
| `Stance` | int | 0 stand, 1 crouch, 2 prone |
| `ADS01` | float | 0 hip, 1 fully aimed |
| `Grounded` | bool | CharacterController/steering grounded |
| `VerticalVel` | float | m/s, up positive |
| `Lean` | float | -1..+1 lateral acceleration/turn lean |
| `Reload`, `Hit`, `Jump`, `Land`, `Death` | trigger | One-shot actions |

Measure velocity from final displacement after collision/steering. Smooth parameters with critically damped/exponential response around **10–14/s** for locomotion, **18–24/s** for ADS/aim, and **6–9/s** for lean. Do not smooth so much that feet lag behind starts/stops.

### 2.2 Layers

| Layer | Content | Mask / weight |
|---|---|---|
| 0 Base | Stand/crouch/prone locomotion, air, death | Full body, weight 1 |
| 1 Upper body | Rifle/pistol aim idle, fire, reload, weapon-ready poses | Spine1/Spine2, clavicles, arms, hands, neck/head; weight 0.85 hip, 1.0 ADS/reload |
| 2 Additive/procedural | Aim pitch/yaw distribution, lean, breathing, small hit flinch | Additive if clips exist; otherwise LateUpdate bone offsets |

Keep it to **three layers maximum** for v1.4.0. Unity notes that layer cost depends on the clips/blend trees evaluated and zero-weight layers are skipped, so fade unused upper-body weight to exactly 0 when appropriate.[^unity-perf]

For Generic rigs, build the mask from the transform hierarchy. For a later Humanoid migration, use the Humanoid body-part mask and built-in IK/look-at.

### 2.3 Blend spaces

Use **2D Freeform Directional** for stand and crouch. Include idle at `(0,0)`. Recommended authored points, in local m/s:

**Stand**

- Idle `(0, 0)`
- Walk forward `(0, 1.6)`, back `(0, -1.3)`, left/right `(±1.4, 0)`
- Jog forward `(0, 3.8)`, back `(0, -2.6)`, left/right `(±3.0, 0)`, diagonals `(±2.6, 2.6)`
- Sprint forward `(0, 6.2)` only; sprint is allowed in a forward cone of about ±35°. Outside that cone, cap to jog/strafe speeds.

**Crouch**

- Crouch idle `(0,0)`
- Crouch walk forward `(0,1.35)`, back `(0,-1.0)`, strafe `(±1.15,0)`, diagonals `(±0.95,0.95)`
- Optional crouch hustle forward `(0,2.2)` for bots repositioning, not silent player movement.

**Prone**

- Prone idle/aim `(0,0)`
- Crawl forward `(0,0.75)`, back `(0,-0.45)`, side crawl `(±0.4,0)` if clips exist; otherwise rotate body toward travel and use forward crawl.
- Prone turn is a separate slow shuffle, not instant yaw.

Retune gameplay speeds toward the clips rather than stretching clips toward arcade speeds:

| Mode | Recommended cap |
|---|---:|
| Stand tactical walk | 2.2 m/s |
| Stand jog | 4.6 m/s |
| Sprint | 7.0 m/s |
| ADS move | 2.6 m/s |
| Backpedal | 3.2 m/s |
| Strafe | 3.6 m/s |
| Crouch | 1.8 m/s |
| Prone crawl | 0.75 m/s |

If Lyly prefers the current faster feel, keep 6/9 only with a true sprint clip authored near 8–9 m/s and accept a more arcade look. Do not fake it by playing a 5 m/s run at 1.4–1.8×.

### 2.4 Acceleration, turning, starts, and stops

Implement desired velocity separately from actual velocity:

- Ground acceleration: **14–18 m/s²** to jog, **10–13 m/s²** into sprint.
- Ground deceleration: **18–24 m/s²**; stop from jog in about 0.20–0.28 s, from sprint in 0.35–0.50 s with a plant/settle pose if available.
- Direction change: rotate velocity vector at up to **540°/s** at jog, **360°/s** at sprint; sharp reversals bleed 25–40% speed.
- Air control acceleration: **3–5 m/s²**, capped at takeoff speed.
- Visual pelvis yaw: max **540°/s** standing, **360°/s** crouched, **150–210°/s** prone. Camera/gameplay yaw may remain immediate.
- Turn-in-place: trigger when speed <0.3 m/s and facing error >35°; step every 45–60° of turn; blend 0.12–0.18 s. For small errors, use aim-yaw offset plus foot shuffle rather than rotating the whole mesh.
- Start/stop clips are valuable but optional in v1.4.0 if acceleration + phase-matched blend + lean are done well. Add them in the next clip pass.

### 2.5 Foot phase and playback rate

For every loop:

1. Normalize phase so left foot contact is near 0.0 and right contact near 0.5.
2. Set cycle offsets so walk/jog/sprint/crouch blends do not cross-fade opposite feet.
3. Store `authoredSpeed` from root displacement before stripping root XZ.
4. Playback rate = `clamp(actualSpeed / authoredSpeed, 0.80, 1.25)`.
5. If the required rate is outside that range, change gait/blend position instead of stretching further.
6. Add `LeftFootPlant` / `RightFootPlant` curves (0 swing, 1 stance) for foot IK weight and footstep timing. Footsteps should fire from plant-curve peaks, not fixed distance alone.

Acceptance target: planted-foot world speed below **0.15 m/s for at least 80% of stance** on flat ground; no visible skating in a side-view capture at walk/jog/sprint.

---

## 3. Upper body, aim offset, and IK

### 3.1 Aim offset distribution

Do not rotate only the chest bone. Distribute pitch across the spine chain:

- Pelvis/Spine: 20%
- Spine1: 30%
- Spine2: 30%
- Neck/head: 20%

Clamp body pitch to **-50°..+50°**; let the camera continue beyond that. Distribute yaw similarly, clamped to **±35°** before turn-in-place/stepping. Blend ADS upper-body weight over the ADS transition, not instantly.

Breathing should be small: chest pitch ±0.4°, yaw ±0.3°, period 3.5–4.5 s at idle; reduce by 70% while moving and by 85% during scoped ADS. Remove or phase-lock the current sine stride so it does not double the mocap bob.

### 3.2 Lean

- Lateral acceleration lean: `clamp(-lateralAccel * 0.55°, -6°, +6°)`.
- Turn lean: `clamp(-turnRate * 0.012°, -5°, +5°)`, scaled by speed.
- Forward acceleration pitch: -3° braking to +5° accelerating/sprinting.
- Smooth lean at 6–9/s; apply mostly to pelvis/spine, less to head so aim stays readable.

### 3.3 Foot IK

Current Generic/no-Avatar setup cannot use Unity's built-in Humanoid IK: `OnAnimatorIK` requires a Humanoid Avatar and an IK Pass layer.[^unity-ik] Two practical routes:

**v1.4.0 route:** small analytic two-bone IK in `LateUpdate`, or Unity Animation Rigging Two Bone IK constraints. Animation Rigging is built for procedural constraints on top of Animator output.[^unity-rigging]

**Later route:** create and validate Humanoid Avatars for the Bip01 heroes, then use built-in foot/hand IK and look-at. Do this as a separate migration with visual regression tests; do not silently switch rig type during a beauty round.

Foot IK parameters:

- Raycast from ankle +0.55 m downward, length 1.10 m, ground/cover layers only.
- Ankle target height: about 0.09 m above hit point, adjusted per hero boot.
- Pelvis offset: lower by the smaller foot correction, clamp total pelvis adjustment to **±0.18 m**.
- Foot rotation: align to ground normal, clamp pitch/roll correction to **35°**.
- Weight: plant curve × distance fade. Full weight in stance, 0–0.25 in swing, 0 in air/prone/death.
- Smooth target height at 18–24/s to avoid stair jitter; snap only when correction exceeds 0.12 m.
- Player: every frame. Bots: full IK within 25 m and visible; 15–30 Hz staggered updates at 25–45 m; off beyond 45 m or off-screen.

Stairs/slopes acceptance: foot penetration/floating under **2 cm** in test captures; knees bend forward with a hint in front of the leg, never sideways/backward.

### 3.4 Hand/weapon IK

- Parent weapon to right hand as now.
- Left-hand IK target = weapon foregrip/handguard socket per weapon class.
- Left elbow hint: down and slightly outward from torso.
- Weights: **0.85–1.0 ADS**, **0.60–0.80 hip**, **0 during reload** so the reload clip owns the support hand, fade back over 0.12 s.
- Right-hand rotation stays weapon-driven; do not IK both hands rigidly or the shoulders will fight.
- Recoil: weapon + chest impulse 1.5–4.5° by class, recovery 70–120 ms; support-hand target moves with weapon so grip does not detach.

### 3.5 Head/look-at

- Player head follows aim pitch/yaw within anatomical clamps.
- Bots: head look-at weight 0.35–0.55 toward perceived target/search point; eyes/head lead body turns by 80–150 ms.
- Searching bots scan yaw ±20–30° with irregular pauses, not a perfect sine.

---

## 4. Prone, crouch, and snap-aim specifics

### 4.1 Pose and collider specs

| Stance | Capsule height | Eye/camera anchor | Hip height | Move cap | Notes |
|---|---:|---:|---:|---:|---|
| Stand | 1.75 m | 1.60–1.65 m | 0.95–1.00 m | jog 4.6 / sprint 7.0 | Rifle shouldered |
| Crouch | 1.22–1.28 m | 1.08–1.15 m | 0.68–0.75 m | 1.8 | Knees bent, heels may lift, torso pitched 12–20° |
| Prone | 0.50–0.58 m | 0.38–0.46 m | 0.22–0.30 m | 0.75 | Elbows under shoulders, chest lifted, legs extended, toes turned out |

Check headroom before standing/crouching up. Animate capsule height/centre and camera anchor with the same easing as the pose; never pop the camera first.

### 4.2 Transition timings

| Transition | Duration | Feel / rules |
|---|---:|---|
| Stand → crouch | 0.22–0.30 s | Fast, can fire after 40% |
| Crouch → stand | 0.25–0.35 s | Slight leg drive/settle |
| Stand → prone | 0.55–0.75 s | Hands/knees contact, weapon protected; no sprint |
| Crouch → prone | 0.45–0.65 s | Lower through kneel |
| Prone → crouch | 0.55–0.75 s | Push up, knees under body |
| Prone → stand | 0.75–1.00 s | Vulnerable; cancel only into crouch/prone |
| Crouch ↔ ADS | ADS timing below | Keep stance |
| Prone ADS | ADS time ×1.15 | Elbows plant, sway lowest |

Use ease-in-out with a small settle overshoot (1–2 cm pelvis) rather than linear interpolation. Foot/hand contacts should not slide during transitions; if no transition clip exists, cross-fade plus foot IK lock is better than a long generic blend.

### 4.3 Crawl animation

- Cycle length **1.6–2.2 s** at 0.75 m/s.
- Alternate elbow reach and opposite knee drive; pelvis roll ±5–7°, yaw ±4°.
- Head stays up and comparatively stable; weapon cradled across forearms or dragged close to chest, muzzle forward.
- Backward crawl slower and less coordinated; side crawl is a shuffle, not a strafe run.
- Dust/grass disturbance and fabric scrape audio sell contact more than extra bone motion.

### 4.4 Snap-aim / ADS

“Snap” should feel fast but still travel through space. Published mobile-shooter ADS benchmarks commonly fall around 145–300 ms depending on weapon class; use that as a directional range, not a rule.[^ads-benchmark]

Current base camera FOV is 63°. Recommended starting values:

| Weapon class | ADS in | ADS out | Target FOV | Look sensitivity scale | Move multiplier |
|---|---:|---:|---:|---:|---:|
| Pistol / Revolver | 0.12–0.15 s | 0.09–0.11 s | 55° | 0.78 | 0.62 |
| SMG | 0.14–0.17 s | 0.10–0.13 s | 56° | 0.80 | 0.60 |
| Carbine / AR | 0.18–0.21 s | 0.13–0.16 s | 52° | 0.72 | 0.55 |
| Ranger | 0.20–0.23 s | 0.15–0.17 s | 51° | 0.70 | 0.52 |
| Shotgun | 0.21–0.25 s | 0.15–0.18 s | 57° | 0.82 | 0.58 |
| DMR | 0.24–0.28 s | 0.17–0.20 s | 38° | 0.48 | 0.45 |
| Sniper | 0.28–0.33 s | 0.20–0.24 s | 18–24° scope | 0.28 | 0.35 |
| LMG | 0.26–0.31 s | 0.19–0.23 s | 54° | 0.68 | 0.42 |

Implementation details:

- Drive one `ADS01` with smoothstep easing; FOV, camera offset, upper-body weight, sensitivity, spread, and movement multiplier all read the same value.
- Sprint cancels ADS; firing from sprint has a 0.12–0.18 s ready delay.
- Aim assist snap: only if a visible enemy is within **4–6°** of crosshair and line of sight is clear. Rotate camera/aim at most **8° over 0.08–0.12 s**. Do not bend bullets through cover or snap to auto-detected but unseen enemies.
- Scope sway: 0.15–0.35° slow wander standing, 0.08–0.18° crouched, 0.04–0.10° prone; breathing briefly steadies it, firing disturbs it.
- Camera collision/offset must shrink during ADS so walls do not push the view into the hero's head.

---

## 5. Jump, reload, hit, and death

### 5.1 Jump / fall / land

- Anticipation crouch 0.10–0.14 s, but do not delay gameplay jump by more than 0.05 s; start vertical velocity while pose catches up.
- Air pose blends by vertical velocity: rising legs trail, apex neutral, falling legs prepare.
- Fall state after vertical velocity < -2.5 m/s or air time >0.35 s.
- Land blend 0.12–0.20 s; pelvis dip 0.04 m light, 0.08 m normal, 0.12–0.16 m hard; camera dip is 40% of body dip.
- No jump from prone. Crouch jump first rises to stand over 0.18 s or is disabled; choose one rule and animate it.

### 5.2 Reload

Use upper-body clips by weapon family: pistol/revolver, SMG/carbine/AR/Ranger, shotgun, DMR/sniper, LMG. Time-scale clip to gameplay reload duration but clamp playback to **0.80–1.25×**; if the clip is much shorter/longer, edit the clip or reload time.

Visible beats: support hand leaves foregrip → magazine out → new magazine in → charge/bolt → support hand returns. Add magazine prop visibility swaps at those beats. Lower body keeps locomoting; sprint reload either cancels sprint or uses a lower-ready pose.

### 5.3 Hit reactions

- Additive directional flinch: front/back/left/right, 0.18–0.30 s, chest/head impulse 3–7° scaled by damage.
- Cooldown 0.25 s; do not restart on every pellet/automatic hit.
- Leg hits add a brief step/stumble only if damage is high; otherwise movement interruption feels unfair.
- Bots visibly react before returning fire; player reaction is mostly camera/HUD, not loss of control.

### 5.4 Death

- Full-body death clip 1.0–1.4 s, at least two variants (fall back / fall side or forward), chosen by hit direction.
- Disable weapon fire immediately; disable body collider after 0.20–0.35 s so the corpse does not block shots unnaturally.
- Support hand releases weapon; weapon drops or settles beside body if feasible.
- Hold final pose, then fade/despawn after match-appropriate delay. Never leave a standing corpse.

---

## 6. Bot movement believability

### 6.1 Steering-to-animation contract

Bots should produce the same animation inputs as the player: actual local velocity, turn rate, stance, aim pitch/yaw, ADS01, grounded. Do not give bots a separate fake animation path.

Recommended steering:

- Desired velocity from target/path; actual velocity accelerates at **8–12 m/s²**, decelerates at **12–18 m/s²**.
- Arrival slowdown inside **2–4 m** of loot/cover/search points; stop radius 0.6–1.2 m.
- Corner slowdown: if heading change >60°, cap speed to 55–70% until aligned.
- Separation: push apart bots within 1.2 m; no two bots occupy the same cover point.
- Obstacle avoidance hysteresis: keep chosen side for at least 0.6 s; do not flip deflection every frame.
- Path smoothing: steer to a look-ahead point 1.5–3.0 m along the route; cut corners only where capsule clearance allows.
- Per-bot speed variation ±8%, stride phase offset random, reaction/look variation by personality.

### 6.2 Combat behaviour tied to pose

- **Rusher:** jog/sprint between cover, crouch only briefly, strafe bursts 0.5–0.9 s.
- **Sniper:** prone or crouched at range, slow reposition, ADS longer, stands only to relocate.
- **Looter:** crouches at loot, looks around before picking up, jogs between points.
- **Flanker:** jogs wide, pauses at corners, crouch-walks final approach.
- Combat strafing: bursts of 0.6–1.2 s, pause/aim 0.25–0.60 s, direction changes irregularly. Replace continuous sine strafing.
- Reload: move to cover or crouch; do not stand in the open playing a reload clip.
- Healing: crouch/prone behind cover with a visible action pose.
- Searching: head scan, slower walk, occasional stop/listen; aim at last-seen point only when memory justifies it.
- Hit: flinch, then either return fire, strafe, or break to cover based on HP/personality.

### 6.3 Fairness note

Auto enemy detection is a player-facing system Lyly requested. Bot animation should not secretly use live player position when unseen. Keep bot perception/memory fair; detection markers can inform the player without making bots omniscient.

---

## 7. Licensed clip sources

### 7.1 Recommended order

| Source | Licence | Best use | Cautions |
|---|---|---|---|
| Quaternius Universal Animation Library | CC0 | Crouch/crawl enter-exit-loops, 8-direction locomotion, jump, death, hit | Hand-authored/stylised; retarget and overlay rifle upper body; verify exact clip list in downloaded version |
| Mixamo | Royalty-free commercial use incl. video games | Rifle crouch/prone/reload/hit/death, directional armed locomotion | Adobe ID needed; do not redistribute raw files/asset packs; record terms/date; keep raw downloads out of any public repo |
| Rocketbox animations | MIT (project already records Rocketbox MIT) | Idle variation, gestures, sitting/social life | 417 clips are mostly avatar/social motion, not a shooter locomotion set; keep MIT notice |
| 100STYLE | CC BY 4.0 | Directional crouched locomotion styles, walk/run variants | Attribution required; no fingers/weapon hold; cleanup/loop cutting needed |
| ACCAD Open Motion Project | CC BY 3.0 | Crawl, get up, crouch transitions | Attribution required; older mocap, cleanup needed |
| CMU Mocap Database | Free incl. commercial products; may not resell data itself | Backup crawl/crouch/jump motions | Raw academic capture; conversion/cleanup/retarget cost |
| KayKit Character Animations | CC0 | Hit/death/jump/crawl backup | Stylised proportions; use only if retarget looks natural on Rocketbox bodies |
| Mesh2Motion | Art/animations CC0, code MIT | Crawl and general backup clips | Hand-keyed; quality varies; verify each clip |

Quaternius states the Universal Animation Library is CC0, Unity-compatible/retargetable, and includes 8-direction locomotion, crawling, and death animations.[^quaternius] Adobe states Mixamo characters/animations are royalty-free for commercial projects including video games; Adobe community guidance adds the important raw-file redistribution restriction.[^mixamo][^mixamo-terms] Rocketbox's repository records the MIT update and 417 animations; the existing project licence file should remain the source of truth for the shipped notice.[^rocketbox] CMU explicitly permits inclusion in commercially sold products but not direct resale of the data, even converted.[^cmu] KinemIQ's source page is a useful index for 100STYLE CC BY 4.0 and ACCAD CC BY 3.0 clips, but the builder should record the original source/licence, not just the aggregator.[^kinemiq] KayKit and Mesh2Motion both state CC0 for their animation art.[^kaykit][^mesh2motion]

### 7.2 Retargeting to Bip01

Current heroes are Generic, so external clips will not magically retarget in Unity. Bake clips onto the exact Bip01 hierarchy in Blender or convert to Humanoid properly.

Bone map:

- Pelvis → `Bip01 Pelvis`
- Spine/Chest/UpperChest → `Bip01 Spine`, `Spine1`, `Spine2`
- Neck/Head → `Bip01 Neck`, `Bip01 Head`
- Clavicle/UpperArm/Forearm/Hand → `Bip01 L/R Clavicle`, `UpperArm`, `Forearm`, `Hand`
- Thigh/Calf/Foot/Toe → `Bip01 L/R Thigh`, `Calf`, `Foot`, `Toe0`

Pipeline rules:

1. Bake at 30 fps; keep source files outside the shipped project or in a clearly licensed source folder.
2. Remove root XZ travel for gameplay loops, but record authored speed and stride length first.
3. Preserve pelvis height motion; do not flatten crouch/prone/crawl.
4. Strip face/finger curves from gameplay clips; bake a static rifle-grip finger pose per hand.
5. Add foot-plant curves and loop-pose correction.
6. Mirror left/right variants for hit/death/strafe where appropriate.
7. Scale stride/playback by leg length per hero, clamp 0.92–1.08, so Sokha/Vannak/Dara and bots do not share identical timing.
8. Record source, licence, download date, clip name, and modifications in `Assets/ThirdParty/LICENSES.md` before shipping.

### 7.3 Minimum clip set for v1.4.0

Must have:

- Stand idle aim, walk/jog/sprint forward, strafe L/R, backpedal
- Crouch idle aim, crouch walk forward/strafe/back
- Prone idle aim, crawl forward/back
- Stand↔crouch, crouch↔prone, prone→stand transitions (clips or carefully locked cross-fades)
- Jump start/air/land
- Reload rifle + pistol (other classes can share initially)
- Hit front/back/side
- Death back/side

Nice to have:

- Start/stop, turn-in-place L/R, diagonal locomotion, crouch hustle, prone turn, weapon-class reloads, injured locomotion, cover peek, heal/loot poses.

---

## 8. Performance plan for Vivo Y21

Six characters is a small count. The risk is not Animator count alone; it is evaluating many layers/curves for off-screen bots, skinning high-bone meshes with poor weights, and raycasting IK every frame for everyone.

### 8.1 Animator tiers

| Tier | Condition | Animator | IK | Notes |
|---|---|---|---|---|
| Player | Always | Every frame | Feet + left hand | AlwaysAnimate |
| Near bot | Visible and <35 m | Every frame | Feet if <25 m; hand if <20 m | Full layers |
| Mid bot | 35–70 m or briefly off-screen | 30 Hz manual update or CullUpdateTransforms | Off | Keep state/death timers in gameplay code |
| Far/off-screen bot | >70 m and not visible | CullCompletely or 15 Hz | Off | Wake before entering view/detection range |

Unity recommends Cull Completely plus disabling SkinnedMeshRenderer Update When Offscreen to avoid updating invisible characters.[^unity-perf] Use `CullUpdateTransforms` only if state-machine/root callbacks must keep running; N Zone gameplay steering is code-driven, so CullCompletely is usually safe for far bots. Ensure death/reload completion does not depend solely on Animator events that may be culled.

### 8.2 Clip and rig cost

- Animation compression: **Optimal** for Generic/Humanoid clips; start with rotation error 0.5°, position/scale error 0.5%, then inspect feet/hands. Unity describes Optimal as keyframe reduction or dense format chosen to reduce memory footprint.[^unity-compression]
- Remove scale curves, face curves, and finger curves from gameplay clips.
- Optimize transform hierarchy where possible, exposing only bones gameplay needs: pelvis, spine chain, neck/head, clavicles, upper arms, forearms, hands, thighs, calves, feet, toes, weapon socket.
- One SkinnedMeshRenderer per LOD where possible; keep ≤3 materials/hero.
- Test skin weights **2 bones** on Android Very Low/Low. One-bone skinning is a false economy if joints collapse on the hero the player watches constantly.
- LOD animation: far LOD can use the same Animator but no IK/procedural secondary motion; do not create separate far Animators unless profiling proves a need.

### 8.3 GPU skinning

Do not assume GPU skinning is faster on PowerVR GE8320. Tile-based GPUs can be vertex/transform-feedback sensitive, and the current custom shader path must be verified. A/B test on the actual Y21:

- CPU skinning + 2-bone weights
- GPU skinning + 2-bone weights
- CPU skinning + 1-bone weights (current)

Measure frame time in lobby, village fight with 5 bots visible, and beach/hill long view. Choose by sustained frame time and thermal behaviour, not editor FPS.

### 8.4 Budgets and profiling gates

Suggested v1.4.0 gates on Y21:

- Animation + skinning + IK: **≤2.5 ms/frame** average in a 6-character fight at target frame rate.
- No per-frame allocations in Animator driver/IK code.
- Foot raycasts: player 2/frame; near bots staggered, total ≤12 foot raycasts/frame.
- No Animator string parameter lookups per frame; use hashes.
- Sustained 10-minute play without thermal collapse below the performance governor's target.

---

## 9. Ranked apply-now list for the v1.4.0 builder

### P0 — do first, biggest visible gain

1. **Velocity contract:** actual local `MoveX/MoveZ/Speed/TurnRate` from final displacement; acceleration/deceleration; arrival slowdown for bots.
2. **Speed match:** measure authored clip speeds; retune gameplay caps or blend thresholds; playback rate clamp 0.80–1.25.
3. **Directional locomotion:** stand/crouch 2D blend spaces; sprint forward cone; backpedal/strafe clips.
4. **Stance states:** stand/crouch/prone with timings, capsule/camera animation, headroom checks, crawl speed/turn limits.
5. **Upper-body aim layer:** spine-distributed pitch/yaw, ADS01 driving FOV/sensitivity/spread/move speed, snap-assist limits.
6. **Missing reactions:** jump/fall/land, directional hit, death variants, rifle/pistol reload clips.
7. **Bot motion:** accel/arrival/separation/corner slowdown, bursty strafe, cover crouch/prone by personality, reload/heal repositioning.
8. **Performance basics:** bot Animator culling tiers, Optimal compression, strip face/finger curves, test 2-bone skin weights.

### P1 — same round if time allows

9. **Foot IK** for player + near bots with plant curves and pelvis offset.
10. **Left-hand weapon IK** with per-class foregrip sockets and reload fade.
11. **Turn-in-place/start/stop** clips or procedural stepping.
12. **Head look-at/scan** for bots; breathing/lean refinement phase-locked to gait.
13. **Weapon-class reloads** and magazine prop swaps.

### P2 — later / not yet

14. **Humanoid Avatar migration** for built-in IK/retargeting, after visual regression tests.
15. **Motion matching** — powerful, but database/tooling cost is unjustified for 6 characters and the current clip library.
16. **Full-body IK / active ragdoll** — high tuning and performance risk on Y21; death clips plus limited procedural settle are safer.
17. **Cloth/hair simulation** — only tiny spring bones for krama tail/straps; no full cloth solver.
18. **Facial animation in gameplay** — lobby close-ups only; strip from match clips.

---

## 10. Builder test checklist

Capture side/front video or frame strips, not only still screenshots:

- [ ] Stand idle → walk → jog → sprint → stop: no foot skate, no instant velocity pop.
- [ ] Strafe left/right, diagonal, backpedal while aiming up/down.
- [ ] Turn 45°/90°/180° stationary and while jogging: feet step, pelvis does not turret-spin.
- [ ] Stand↔crouch↔prone on flat, slope, stairs, and under low cover: capsule/camera/pose agree.
- [ ] Crawl forward/back/turn: elbows/knees alternate, weapon does not clip ground, head stable.
- [ ] Snap ADS for every weapon class: timing, FOV, sensitivity, support hand stays on foregrip.
- [ ] Reload while standing/crouching/prone/moving: support hand and magazine beats visible.
- [ ] Jump/fall/land from flat and height: anticipation, air pose, land dip.
- [ ] Hit from front/back/left/right; death variants; corpse does not stand or block shots.
- [ ] Bots loot, investigate, flank, strafe, reload, heal, crouch/prone, die: no constant-speed glide or sine strafing.
- [ ] Slope/stair foot IK: penetration/floating <2 cm, knees bend correctly.
- [ ] Y21 profile: lobby, 6-character fight, long view; CPU vs GPU skinning; 1- vs 2-bone weights; sustained thermal check.
- [ ] Licence ledger updated for every new clip before push/build.

---

## Sources

[^unity-blend]: Unity Manual, 2D Blending — Freeform Directional supports multiple motions in the same direction and uses velocity parameters such as strafing/forward speed: https://docs.unity3d.com/462/Documentation/Manual/BlendTree-2DBlending.html
[^unity-mask]: Unity Manual, Avatar Mask — body-part/transform masking for Animation Layers: https://docs.unity3d.com/2022.3/Documentation/Manual/class-AvatarMask.html
[^unity-perf]: Unity Manual, Animation performance and optimization — culling, layers, masks, hashes: https://docs.unity3D.com/2022.3/Documentation/Manual/MecanimPeformanceandOptimization.html
[^unity-ik]: Unity Manual, Inverse Kinematics — built-in IK requires a correctly configured Humanoid Avatar and IK Pass: https://docs.unity3d.com/2018.4/Documentation/Manual/InverseKinematics.html
[^unity-rigging]: Unity Animation Rigging package — procedural constraints such as Two Bone IK on top of Animator output: https://docs.unity3d.com/Packages/com.unity.animation.rigging@0.3/manual/constraints/TwoBoneIKConstraint.html
[^unity-compression]: Unity Manual, Animation tab — Optimal compression for Generic/Humanoid rigs: https://docs.unity3d.com/6000.4/Documentation/Manual/class-AnimationClip.html
[^ads-benchmark]: Directional mobile ADS timing benchmark by weapon class: https://33rdsquare.com/what-is-ads-speed-cod-mobile/
[^quaternius]: Quaternius, Universal Animation Library — CC0, retargetable, 8-direction locomotion/crawling/death: https://quaternius.com/packs/universalanimationlibrary.html
[^mixamo]: Adobe Help, Mixamo FAQ — royalty-free commercial use including video games: https://helpx.adobe.com/creative-cloud/faq/mixamo-faq.html
[^mixamo-terms]: Adobe Community, Mixamo licensing FAQ — raw-file redistribution restrictions: https://community.adobe.com/questions-696/mixamo-faq-licensing-royalties-ownership-eula-and-tos-589400
[^rocketbox]: Microsoft Rocketbox README — MIT update and 417 animations: https://raw.githubusercontent.com/microsoft/Microsoft-Rocketbox/master/README.md
[^cmu]: CMU Graphics Lab Motion Capture Database — commercial-product use permitted, direct data resale prohibited: http://mocap.cs.cmu.edu/
[^kinemiq]: KinemIQ sources index — 100STYLE CC BY 4.0 and ACCAD Open Motion Project CC BY 3.0: https://kinemiq.app/sources/
[^kaykit]: KayKit Character Animations — CC0 humanoid animation pack: https://kaylousberg.itch.io/kaykit-character-animations
[^mesh2motion]: Mesh2Motion — code MIT, art/animations CC0: https://github.com/Mesh2Motion/mesh2motion-app
