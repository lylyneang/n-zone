# N Zone — Run Movement / Control Research

> Secret research team, 2026-12-13. Lyly's report: "ចលនាបញ្ជារត់ មិនទាន់ត្រឹមត្រូវ"
> (the run control movement is not correct yet).
> Research only — no gameplay code changed. Snapshot inspected:
> `PlayerController.cs`, `MobileControls.cs`, `HeroAnimatorDriver.cs`,
> `MenuUI.cs` (joystick build), `GameBootstrap.cs` (capsule/camera),
> `HeroAnimator.controller`, `PlayTestRunner.cs`, plus
> `CHARACTER_ANIMATION_RESEARCH.md`. The v1.5.0 builder is editing the
> tree concurrently; re-check line-level claims before applying.

## Verdict

Lyly is right, and there is a hard bug, not just tuning: **sprint never
engages**. The RUN ring/label lights up, but the character never exceeds
walk speed. On top of that, the stick has no dead zone/curve/hysteresis,
a fixed origin inside a huge capture zone, one frame of input latency,
and the body always faces the camera so strafing/backpedalling plays a
forward run gait. Fix the bug first, then the feel parameters below.

## Diagnosis (file / parameter level)

### 1. CRITICAL BUG — sprint condition reads the wrong axis
`PlayerController.Update` builds `input = new Vector3(x, 0f, z)` and then
tests `input.y > 0.35f` for sprint and `input.y < -0.1f` for the backpedal
cap. `input.y` is always 0, so `IsRunning` is always false (joystick run
**and** desktop Shift), the backpedal cap is dead code, and top speed is
`walkSpeed = 6 m/s` no matter how far the stick is pushed. Meanwhile
`MobileControls.IsRunning` (magnitude ≥ 0.82) still lights the gold ring
+ RUN label — the UI promises run, the body doesn't. That mismatch is
exactly what a player feels as "run control is not correct."
The play test missed it: it checks `MobileControls.IsRunning` and
"moved > 1.5 m", never `PlayerController.IsRunning` or measured speed.

### 2. Binary speed step at the run threshold (once bug 1 is fixed)
Desired speed = `|input| × cap`, cap jumps 6 → 9 at magnitude 0.82.
At 0.819 stick: 4.91 m/s. At 0.820: 7.38 m/s — a **+50% speed step**
from a 1-pixel thumb move, with no hysteresis, so a thumb resting near
0.82 chatters between walk/run caps and flickers the RUN label.

### 3. Raw stick: no dead zone, no curve, fixed origin, huge capture zone
`MobileControls.UpdateStick` is pure linear `delta / radiusPx`.
- No dead zone → resting-thumb jitter drifts the character.
- Linear curve → half stick = half of a 6 m/s cap; fine positioning
  near loot/cover is twitchy.
- Fixed origin, but the capture zone is 45% × 58% of the screen: a thumb
  landing far from the drawn base instantly commands full deflection in
  whatever direction it landed. Polished mobile shooters use a floating
  origin (base appears under the thumb) or follow-mode recentering
  [^stick][^feel].
- Radius 68 canvas units (base 176) on a 1280×720 reference ≈ 76 px
  travel on the Y21's 720p landscape — reasonable size, keep.

### 4. One frame of input latency + frame-rate-dependent look
`MobileControls` samples touches in `LateUpdate`; `PlayerController`
reads `MoveStick`/`LookDelta` in `Update` — so every input is applied
one frame late (16 ms at 60 fps, 33 ms at 30 fps on the Y21).
`LookDelta = pixels × 0.05` then `× mouseSensitivity 2` ≈ 0.1°/px,
which varies with panel DPI/resolution and is not normalised.

### 5. Body facing = camera yaw, always; directional anim params unused
`transform.Rotate` yaws the whole player (camera is a child) instantly
with look input; movement is `TransformDirection(input)`, so the model
faces aim direction even while running sideways/backwards — forward run
gait, sideways travel. `HeroAnimatorDriver` computes `MoveX/MoveZ/
TurnRate` and calls `animator.SetFloat` for them, but
`HeroAnimator.controller` declares **only `Speed`** — those calls do
nothing. The blend tree is 1D thresholds 0 / 2 / 5 m/s, so at both
6 m/s walk and 9 m/s sprint the pose is pure Run clip; playback rate
`clamp(0.62 + 0.085 × speed, 0.80, 1.25)` hits the 1.25 clamp at
≈7.4 m/s, guaranteeing foot skating at sprint unless the clip was
authored near 7–9 m/s (see animation research §2.5; measure stride).

### 6. Acceleration / reversal feel
`Vector3.MoveTowards(planarVelocity, desired, accel·dt)`, accel 16,
decel 22 m/s²: 0→6 m/s takes 0.38 s, 0→9 would take 0.56 s (sluggish
start), stop from 6 takes 0.27 s. Direction reversal walks the velocity
vector through near-zero, so a 180° stick flip feels like braking to a
halt then re-accelerating, with no turn lean/anticipation.

### 7. Speeds vs animation and map scale
Walk 6 / sprint 9 m/s is very fast for a 1.8 m character (real jog
≈3, sprint ≈6–7); it reads arcade-floaty and outruns the mocap.
Animation research already recommended jog 4.6 / sprint 7.0 m/s.
Trade-off: Phnom is ~300 m across; crossing takes ~33 s at 9 m/s,
~42 s at 7 m/s, inside a 300 s match with zone pacing — 7–7.5 m/s
sprint is affordable if zone/bot speeds scale with it. Exact Free Fire
speeds are not public; do not copy numbers, match the feel targets in
§Apply-now.

### 8. Camera
Child of player: yaw is instant and rigid, position lerps at k=10/s,
FOV fixed 63° (ADS aside). No sprint FOV kick/pull-back (a major speed
cue in mobile BR), no camera collision (clips houses/trees when
backing up), no stride-locked bob. Rigid yaw + fast strafe is a motion-
sickness/jitter contributor on a small screen.

### 9. Slopes, stairs, wall sliding
Capsule (`GameBootstrap`): height 2, radius 0.45, stepOffset 0.3,
skinWidth 0.08 (18% of radius; Unity suggests ~10% — larger skin width
reduces jitter but lets the capsule sink into walls/props [^unity-cc]),
slopeLimit never set (default 45°), minMoveDistance 0. Gravity −20
with grounded pin −2: running downhill the horizontal desired velocity
is not projected onto the slope, so the character floats/bounces and
`isGrounded` flickers; running into a wall, `planarVelocity` keeps
pushing into it (sticky corners, slow slide). Stance changes rewrite
`controller.height/center` every frame — Unity recreates the controller
on property change, dropping trigger contacts [^unity-cc]; only write
when the value actually changes by >0.001.

### 10. Y21 performance
Input math is negligible. Costs to watch: Animator parameter lookups by
string every frame ×6 characters (cache `Animator.StringToHash`),
`SetFloat` for non-existent parameters, foot-IK raycasts, and
`CharacterController.Move` at variable dt — at 30 fps a 9 m/s sprint
moves 0.30 m/frame, near stepOffset, causing stair/slope jitter.
Substep movement when dt > 1/30 s instead of raising physics rate.

## Apply-now fixes (ranked, concrete numbers)

### A. Fix the sprint bug + lock it with tests
`input.z` in both places (sprint cone + backpedal). Add play-test
assertions: full-forward stick ⇒ `PlayerController.IsRunning == true`
and measured speed ≥ 0.9 × sprint cap within 1 s; full-back stick ⇒
speed ≤ backpedal cap; sideways full stick ⇒ no sprint.

### B. Stick processing pipeline (MobileControls)
```
raw        = clampMagnitude(delta / radiusPx, 1)
mag        = raw.magnitude
if mag < 0.12 → output 0                         // dead zone
t          = (mag - 0.12) / 0.88                 // rescale
curved     = pow(t, 1.35)                        // fine low end
output     = raw.normalized * curved
```
Dead zone 0.10–0.18 and a quadratic-ish curve are the standard mobile
recipe [^stick]. Floating origin: on touch-down inside the left zone,
place the base centre at the thumb (clamped so the base stays on
screen); if the thumb drags >1.15× radius, let the centre follow
(follow-mode) so reversals respond without dead travel [^feel].
Keep Lyly's drawn bottom-left base as the resting/home position; it
returns there on release. Direction smoothing: rotate the output
direction toward raw at max ~900°/s (kills jitter, imperceptible lag);
magnitude is never smoothed.

### C. Smooth run ramp + hysteresis (replaces binary cap)
```
forwardness = stick.y / max(mag, 0.001)          // 1 = straight up
sprintT     = smoothstep(0.78, 0.97, mag)
            * smoothstep(0.35, 0.65, forwardness) // forward cone ~±50°
cap         = lerp(jogCap, sprintCap, sprintT)
RUN visual  = on at sprintT > 0.55, off at sprintT < 0.35  // hysteresis
```
No speed step anywhere; full-forward full-stick = sprint, diagonal
forward = fast jog, strafe/backpedal caps: strafe 0.80 × jog,
backpedal 0.65 × jog (apply as cap multipliers by direction sector,
blended, not the current dead `×0.72` step).

### D. Speeds (playtest A/B, pick one set, scale bots/zone/anticheat)
| Mode | Recommended | Arcade-fast alternative |
|---|---|---|
| Tactical walk (small stick) | 2.2 m/s | 2.6 |
| Jog (full stick, no sprint) | 4.8 m/s | 5.4 |
| Sprint | 7.2 m/s | 8.0 |
| Strafe cap | 3.8 | 4.3 |
| Backpedal cap | 3.1 | 3.5 |
| Crouch / prone | 1.8 / 0.75 (keep) | same |
| ADS move | 2.6 (keep ≈0.45× of 6 → set absolute) | 2.9 |
AntiCheat `maxLegitSpeed` = sprint + 25% margin (9.0 for 7.2 sprint).

### E. Acceleration / turning
- Ground accel 24 m/s² to jog (0→4.8 in 0.20 s), sprint transition
  13 m/s² (jog→sprint ≈0.18 s), decel 28 m/s² (stop from jog 0.17 s,
  from sprint 0.26 s + plant pose if available).
- Reversal: if `dot(velocity, desired) < 0`, accel ×1.6 until aligned
  — snappy 180° flips without the dead halt.
- Air control accel 4 m/s², capped at takeoff speed (keep jump feel).
- Lean: existing driver lean is good; add forward pitch ∝ acceleration
  (max ~6° at sprint start, settle to ~3° at cruise).

### F. Facing modes (the "correctness" players see)
Decouple model yaw from camera yaw (rotate the model child; capsule +
camera keep aim yaw). Two modes:
- **Travel** (hip, not firing, no ADS, stick mag > 0.25): model turns
  toward movement direction at 540°/s (jog) / 420°/s (sprint).
- **Combat** (ADS, firing, or fired within 0.8 s): model faces camera
  yaw; strafe/backpedal animation from MoveX/MoveZ.
Blend mode weights over ~0.15 s. This is what makes running look right
in third person; without it every strafe reads broken.

### G. Animation matching
Add `MoveX/MoveZ/TurnRate` parameters to the controller (or a 2D
Freeform Directional tree per animation research §2.3) so the driver's
existing values land. Measure each clip's authored ground speed
(stride length ÷ cycle time, root motion before stripping); set blend
thresholds to authored speeds; playback rate =
`clamp(groundSpeed / authoredSpeed, 0.80, 1.25)` per gait, phase-sync
walk/run cycle offsets. Acceptance: planted-foot world speed
< 0.15 m/s for ≥80% of stance in a side-view capture.

### H. Camera feel
Sprint: FOV 63°→67° and pull back +0.35 m over 0.35 s, ease out on
stop. Hip yaw: light spring lag (k≈12/s, max ~4° behind) — none in
ADS. Bob: stride-phase-locked, amplitude 0.02 m jog / 0.035 m sprint,
zero in ADS/prone. Camera collision: sphere-cast (r=0.25) from head
anchor, pull in on hit — cheap, prevents wall clipping.

### I. Slopes / stairs / sliding
Project desired velocity onto ground plane when grounded
(`Vector3.ProjectOnPlane` with ground normal from a short raycast or
`controller` collision flags); slope speed factor: uphill
`1 − 0.35·sin(slope)`, downhill `1 + 0.10·sin(slope)` capped at
sprint; ground snap: when grounded and slope < slopeLimit, add
downward velocity ∝ speed·tan(slope) (min −2) so downhill stays
planted. Set slopeLimit 50°, skinWidth 0.045, stepOffset 0.35.
On wall hit, remove the into-wall component from `planarVelocity`
(slide, don't stick). Only write capsule height/center when changed.

### J. Latency + Y21
Sample touches in `Update` with execution order before
`PlayerController` (e.g. MobileControls −50, PlayerController 0):
removes the one-frame delay. Normalise look sensitivity to
degrees per screen-height travelled (target ~180–220° per full-width
swipe hip, ~90° ADS) with a settings slider later. Cache Animator
hashes; substep `controller.Move` ×2 when dt > 1/30 s; keep
targetFrameRate 60 with the performance governor scaling resolution
before frame rate.

## Builder test checklist
1. Stick table: magnitudes 0 / 0.10 / 0.30 / 0.60 / 0.82 / 1.00
   forward → speeds ≈ 0 / 0 / 1.2 / 3.1 / 5.6 / 7.2 m/s (±10%),
   monotonic, no step >15% between adjacent rows.
2. `PlayerController.IsRunning` true only in forward cone at high
   magnitude; RUN label hysteresis: oscillate stick 0.80↔0.88 for 3 s
   → label toggles ≤1 time, speed varies smoothly.
3. 8-direction run: model facing within 15° of travel direction in
   Travel mode; in ADS/fire, facing = camera yaw, strafe anim plays.
4. Start/stop/reversal timings: 0→jog ≤0.25 s, jog→stop ≤0.22 s and
   ≤0.55 m, 180° flip at jog reaches opposite jog ≤0.45 s.
5. Foot-skate: side-view capture at jog and sprint; planted foot
   <0.15 m/s for ≥80% of stance; no visible skating.
6. Thumb landing anywhere in left zone starts from rest (floating
   origin); resting thumb 5 s → zero drift; release → full stop.
7. Slope up/down 30° at sprint: no bounce, `isGrounded` stable,
   uphill slower, downhill planted; stairs up/down without snag;
   wall slide at 45° keeps ≥70% tangential speed, no sticky corner.
8. Frame-rate independence: same stick script at forced 30 vs 60 fps
   → distance travelled within 5%, stop distance within 10%.
9. Latency: touch-down to first movement ≤2 frames at 60 fps.
10. On-device (Y21): 2-minute run loop village→hill→beach, no
    threshold flicker, no drift, sprint FOV cue visible, fps ≥45
    sustained with governor active.

[^stick]: Virtual joystick tuning — floating origin, 10–18% dead zone
with hysteresis, magnitude clamping, quadratic response curve:
https://simplified.media/guides/mobile-touch-controls
[^feel]: Touch controls that feel good — floating stick, dynamic
recentering, dead zone, response curve, read input early in the frame:
https://paxl.co/blog/mobile-touch-controls-design
[^unity-cc]: Unity Manual, Character Controller — slope limit, step
offset 0.1–0.4 for a 2 m human, skin width ≈10% of radius, property
changes recreate the controller and drop trigger contacts:
https://docs.unity3d.com/2018.1/Documentation/Manual/class-CharacterController.html
