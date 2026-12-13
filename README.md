# N Zone — Unity Project (គម្រោង Unity)

**N Zone ដដែល, សាងសង់ឡើងវិញក្នុង Unity** — the same N Zone as the web v1,
rebuilt in Unity. Solo battle royale, 1 player vs 11 bots, on the original
Phnom map. Target: Android APK, landscape, phone-first, up to 250 MB.

## What is in this project / មានអ្វីខ្លះ

- **Engine:** Unity **2022.3 LTS** (2022.3.62f1), C#, Built-in Render Pipeline
- **Package id:** `com.lyly.nzone` — **App name:** N Zone
- **Orientation:** Landscape only, fullscreen (Android)
- **Map — Phnom (original, Cambodian):** central Phnom hill with stone stairs
  (NO temple — Lyly removed it: "ដក ប្រាសាទ"), Khmer stilt-house village
  around a pond, Psar market in the south, rice fields in the east, beach
  and fishing huts in the west, palm trees. **Own layout, own names.**
  It is NOT a Free Fire map — no Bermuda/Purgatory/Kalahari layout,
  locations, names or assets. Only battle-royale gameplay in general
  inspired it. Do not add Free Fire maps, characters, weapons, sounds
  or branding.
- **Characters:** male AND female, each with a different face, hair,
  skin and clothes — selectable in Character Select (Sokha, Vannak,
  Dara, Rith, Maly, Piseth). Built procedurally by `CharacterBuilder.cs`
  so the project opens with no external models; swap in rigged
  Mixamo/Quaternius models later for higher realism.
- **Weapons (5):** Pistol, AR, SMG, Shotgun, Sniper — lootable, ammo,
  reload, recoil (`WeaponSystem.cs`)
- **Systems:** shrinking safe zone (`ZoneManager.cs`), healing, armour,
  deployable cover wall, minimap, HUD (HP/ammo/alive/kills/zone timer),
  3 difficulties, pause, victory/defeat (`GameManager.cs`)
- **Bots:** human-like AI, 4 personalities — Rusher, Sniper, Looter,
  Flanker — loot, flank, retreat when low HP, heal (`BotAI.cs`).
  Secret research tech integrated (Lyly's standing rule: put everything
  applicable in together, and keep integrating new findings continuously):
  45 s last-seen bot memory with camping/rush adaptation (sightings only,
  no wall-hack), AI Director difficulty governor (`AIDirector.cs`),
  seeded per-match loot tiers/placement, bot spawns, zone centre and
  airdrop (`SeededVariation.cs`), spatial 3D procedural audio
  (`NZoneAudio.cs`), Android haptics (`NZoneHaptics.cs`), adaptive
  render-scale performance governor (`PerformanceGovernor.cs`), and
  modest aim assist. Items that cannot run on the target phone
  (ray tracing, live LLM NPCs, WebXR-required, voice/gesture primary
  input) stay out until hardware allows.
- **UI language:** English + Khmer, switchable (`Localization.cs`)
- **Controls:** mobile joystick + fire button + drag-to-aim
  (`MobileControls.cs`); desktop WASD + mouse for testing
- **Anti-cheat / ប្រព័ន្ធការពារ hacker:** `AntiCheat.cs` on the
  GameManager object — speed-hack / teleport, aimbot snap-aim,
  impossible accuracy, fire-rate + ammo checks, HP tampering,
  time-scale tampering, tampered-APK check, rooted-device warning,
  player report + warn / kick / 24-hour temp-ban. See the
  "Anti-cheat" section below. No anti-cheat is 100% — real protection
  needs a server (see the design notes in the code).

## How to open / របៀបបើក

1. Install **Unity Hub**, then install **Unity 2022.3 LTS** with the
   **Android Build Support** module (SDK + NDK + OpenJDK).
2. In Unity Hub: **Add** → select this folder (`n-zone-unity`).
3. Open the project. Unity will import it (first import takes a few minutes).
4. Open the scene: **Assets → Scenes → Phnom.unity**
5. Press **Play** to test on PC (WASD + mouse, Q = cover wall, R = reload).

## How to build the APK / របៀប Build APK

1. **File → Build Settings** → select **Android** → **Switch Platform**.
2. **Player Settings:** package `com.lyly.nzone`, app name `N Zone`,
   orientation Landscape Left/Right, Minimum API 24, Target API 34,
   Scripting Backend IL2CPP, Target Architectures ARM64.
3. **Build** → save as `NZone.apk`. Install on an Android phone
   (landscape) and play.
4. First APK will be roughly 40–80 MB (Unity engine + this project),
   well under Lyly's 250 MB limit. Adding high-resolution realistic
   models/textures later will grow it — keep it under 250 MB.

## How to build for iOS / App Store / របៀប Build សម្រាប់ iOS

1. On a **Mac with Xcode**: **File → Build Settings** → select **iOS**
   → **Switch Platform**. Bundle id is already `com.lyly.nzone`,
   version 1.0.0, landscape only.
2. **Build** → opens an Xcode project → set your Apple Developer
   team/signing in Xcode → **Archive** → upload to App Store Connect.
3. iOS builds **cannot** be made on Windows/Linux — a Mac is required.

## Publishing to stores to earn money / ដាក់លក់លើ Store ដើម្បីរកលុយ

Nothing is published from here — **no accounts were created and nothing
was uploaded.** Lyly must do these steps:

### Google Play Store
1. Create a **Google Play developer account** — **$25 one-time** fee,
   at play.google.com/console. Needs a Google account + payment card.
2. In Unity: **File → Build Settings → Android → Build App Bundle
   (.aab)** — Play Store wants AAB, not APK, for new apps.
3. Sign the AAB with your own **keystore** (keep the keystore file and
   passwords safe — losing it means you can never update the app).
4. In Play Console: create app **N Zone**, package `com.lyly.nzone`,
   upload the AAB, fill the listing from `Assets/Store/STORE_LISTING.md`,
   upload screenshots + feature graphic (in `Assets/Icons/`), set the
   content rating questionnaire (expect 12+), link the privacy policy
   URL (finalise `Assets/Store/PRIVACY_POLICY.md` and host it publicly),
   set price **Free** with in-app purchases.
5. Submit for review. First review usually takes a few days.

### Apple App Store
1. Enrol in the **Apple Developer Program** — **$99/year**, at
   developer.apple.com. Needs an Apple ID + D-U-N-S number for an
   organisation, or personal enrolment.
2. In App Store Connect: create app **N Zone**, bundle id
   `com.lyly.nzone`, fill the listing from `Assets/Store/STORE_LISTING.md`,
   upload screenshots, set age rating (expect 12+), link the privacy
   policy URL, set price **Free** with in-app purchases.
3. Archive from Xcode and upload. Apple review usually takes 1–3 days
   and is stricter than Google's — no copied assets, no misleading
   screenshots, privacy policy must be live.

### Store review rules to respect
- **Original only:** no Free Fire maps, characters, names, sounds,
  logos or branding anywhere — that is also why the Phnom map is an
  original Cambodian layout and the temple was removed.
- **No misleading claims:** screenshots must be from the real game.
- **Privacy:** privacy policy link must work; declare data use honestly.
- **Monetization:** rewarded ads are optional only (never forced);
  IAP is original skins/characters and fixed coin packs only —
  **no loot boxes / gambling**. See `Assets/Scripts/Monetization.cs`.
- **Age rating:** answer the rating questionnaires truthfully.

### Earning money / រកលុយយ៉ាងម៉េច
- **Free base game** → players install for free.
- **Optional rewarded ads** → player chooses to watch, gets coins.
  Needs Unity Ads / AdMob SDK wired into `Monetization.cs` later.
- **In-app purchases** → original skins/characters, coin packs,
  remove-ads. Needs Unity IAP + store product setup later.
- Stores take a cut (Google/Apple ~15–30% depending on program).
  Money goes to the bank account Lyly links in each store console.

## Anti-cheat — hacker protection / ប្រព័ន្ធការពារ Hacker

Lyly's rule: "Game ត្រូវមានប្រព័ន្ធការពារ hacker" — the game must have a
hacker protection system. That is `Assets/Scripts/AntiCheat.cs`, attached
to the GameManager object in `Phnom.unity` (and re-added by
`GameManager.Awake()` if the scene ever loses it).

### What it checks / វាពិនិត្យអ្វីខ្លះ

| Check | How it works |
|---|---|
| Speed hack | Movement faster than 12 m/s (sprint is 9) for 10 frames in a row |
| Teleport | Position jump over 50 m in a single frame |
| Aimbot snap | Instant turn over 100° in one frame, then a hit within 0.15 s — 3 times in 30 s |
| Impossible accuracy | 95%+ hit rate over 30+ shots (no human sustains that) |
| Fire rate | Shots faster than the weapon's fire rate, or too many shots in 1 second |
| Ammo tamper | Ammo below 0 or above the magazine size |
| HP tamper | Health above max, or health rising with no heal event |
| Time scale | `Time.timeScale` changed from 1.0 during play (a common speed hack) |
| Tampered APK | `Application.genuine` check — a re-signed/modified install is flagged |
| Rooted device | Warning only — root alone is **not** treated as cheating |

### What happens when cheating is detected / មានអ្នក hack ត្រូវធ្វើម៉េច

Suspicion is **scored**, never decided by a single event — one bad reading
(a lag spike, a physics push) must never punish an honest player:

- **Score 10+ → Warn:** a warning is logged and sent to `onCheatDetected`
  (HUD can show it). No punishment yet.
- **Score 25+ → Kick:** the player is kicked from the match (in v1 the
  match ends in defeat; in multiplayer the server disconnects them).
- **Score 50+ → Temp ban 24h:** the device id is stored (hashed, never
  raw) in a local ban list; the player cannot start a match for 24 hours.

`ReportPlayer(name, reason)` lets players report a suspicious player.
In v1 the report is stored locally; in multiplayer it must go to the
server with match id, replay data and timestamps.

### Server-authoritative design (for multiplayer later) / សម្រាប់ Multiplayer

**This is the most important part.** These checks run on the player's own
phone, so a skilled hacker can bypass or disable them. They are a
tripwire, not a wall. When real multiplayer is added:

- The **server must be the only authority**: it validates every shot
  (position, aim, fire rate, ammo, damage), every movement step (speed,
  teleport), every HP change and every loot pickup. **Never trust the
  client.**
- The same rules in `AntiCheat.cs` are written to move server-side:
  `ValidateMovement()`, `ValidateShot()`, `ValidateDamage()` and
  `ValidateHeal()` take the same inputs a server would check.
- Report / ban lists must live on the server, not on the player's device.
- Keep updating the checks — hackers adapt, so anti-cheat is ongoing
  work, not a one-time feature.

### Obfuscation + build hardening / ការពារកូដ

- **IL2CPP is already set** (Player Settings → Scripting Backend IL2CPP,
  ARM64): the game ships as compiled native code, much harder to
  decompile and edit than Mono DLLs.
- **Code stripping:** keep Managed Stripping Level at Medium or High so
  unused code (and cheat-tool targets) are removed from the build.
- **No plain-text secrets:** never put API keys, server passwords or
  cheat-bypass values in code or PlayerPrefs. Coins, HP and ammo are
  gameplay values — in multiplayer they must live on the server, never
  as editable client-side numbers.
- **Do not ship debug symbols** with store builds, and do not leave
  `Debug.Log` spam with internal values in release builds.
- For stronger protection later, add a commercial anti-cheat SDK
  (e.g. Easy Anti-Cheat / BattlEye are PC-focused; for mobile, Unity's
  own protections + server validation + Play Integrity API on Android /
  App Attest on iOS are the realistic path).

## Honest limits / ដែនកំណត់ (និយាយត្រង់)

- This machine had **no Unity Editor installed**, so no APK was built
  here. This is a **complete, openable Unity project** — the APK must
  be built in Unity on a PC with Android Build Support.
- Characters are built from primitives (not photorealistic humans).
  "99% like real life" is **not** achievable in a 250 MB phone game;
  this project aims for as realistic as possible on Android, and
  realistic rigged models + textures are the next step.
- No multiplayer yet: solo vs 11 bots only, as Lyly decided.
- **No anti-cheat is 100%.** The checks in `AntiCheat.cs` run on the
  player's own phone, so a skilled hacker can bypass them. They catch
  common cheats and raise the cost of cheating, but real protection
  needs a server that validates everything, plus ongoing updates.
  Rooted phones are warned about, never banned for root alone.

## Project layout

```
Assets/
  Scenes/Phnom.unity        — main scene (map, player, 11 bot spawns, HUD)
  Scripts/                  — all C# gameplay code (see list above)
  Scripts/AntiCheat.cs      — hacker protection: speed/aim/HP/ammo checks,
                              report + warn / kick / 24h temp-ban (see README)
  Scripts/Monetization.cs   — store hooks: optional rewarded ads + IAP skins
  Prefabs/                  — MaleCharacter, FemaleCharacter, weapons, loot
  Icons/                    — app icon (1024/512), splash, feature graphic
  Store/                    — STORE_LISTING.md, PRIVACY_POLICY.md (draft)
ProjectSettings/            — Android + iOS, landscape, com.lyly.nzone, v1.0.0
Packages/manifest.json      — Unity 2022.3 LTS packages
```

Original work only. No Free Fire assets, characters, maps, names,
sounds, logos or branding are used anywhere in this project.
