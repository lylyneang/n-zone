# N Zone — Unity Ads setup (banner + rewarded only)

State at v1.12.0: SDK integrated, **no Game ID yet**, so the game
shows the clearly-labelled simulated test ad and no banner.
No interstitial anywhere, by design.

## To go live (dashboard, ~10 minutes)

1. Unity Cloud → create project **N Zone** (or open it if created).
2. Monetization → Ad Units / Placements: create exactly
   - `Rewarded_Android` (Rewarded)
   - `Banner_Android` (Banner)
   If the dashboard auto-adds a `BP_` prefix, update
   `RewardedPlacement` / `BannerPlacement` in
   `Assets/Scripts/AdManager.cs` to the exact IDs shown.
3. Copy the **Android Game ID** into `GAME_ID_ANDROID` in
   `Assets/Scripts/AdManager.cs` (clearly marked TODO).
   Never reuse the Tien Len Game IDs.
4. Also set the project's cloudProjectId/organizationId in
   Project Settings → Services if the dashboard provides them.
5. Build. `TestMode` is ON in AdManager (test ads, no earnings).
   Set `TestMode = false` only before publishing.

## Behaviour

- Watch Ads (currency / invite / shop panels): real rewarded ad
  when a Game ID is set and an ad is loaded; reward (+50 coins /
  +10 gems) only on completed view; daily limits 20 / 10 enforced.
  Without a Game ID (or ad not loaded): simulated 3-second test
  ad, labelled as a test ad.
- Banner: bottom-centre in the lobby only; hidden when any panel
  or the language picker is open, on the loading screen, and in
  a match.
- Native SDK: `com.unity.ads` 4.17.0 UPM package plus the Maven
  dependency `com.unity3d.ads:unity-ads:4.17.0` in
  `Assets/Plugins/Android/mainTemplate.gradle` (the UPM package
  alone ships no Android AAR since 4.11 — init would hang), with
  AndroidX + jetifier in `gradleTemplate.properties`.
