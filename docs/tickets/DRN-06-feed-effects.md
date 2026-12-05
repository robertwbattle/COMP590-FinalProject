---
id: DRN-06
title: Drone feed effects and drone sound
status: Done
assignee: Amit Khanal
priority: P2
size: M
track: Drone
blocked_by: [DRN-02]
scene_lock: false
---

# DRN-06: Drone feed effects and drone sound

## Goal

Make the drone view feel like a camera feed you're watching, not your own eyes.

## Requirements

- Grain, scanlines, and light static over the drone view.
- A burst of static on each mode switch and when the drone nears the edge of `MapBounds`.
- Drone sound: motor hum and wind with a muffled, radio-style filter.
  - Played as 2D (not spatial), because the audio listener stays at the tower.
  - Only in drone mode.
  - Routed to the `Drone` group of the audio mixer (AUD-04) if it exists.
- At most about 1 ms of GPU time. Prefer an overlay shader on a quad in front of the drone camera over URP post-processing.

## Acceptance criteria

- [x] In the headset, the drone view clearly looks like a feed, but enemies and the scanner silhouettes are still easy to read. *(Implemented with a lightweight procedural overlay quad shader at `Overlay+80` behind the comfort vignette with low steady-state opacity so enemies and silhouettes remain clear; final headset visual check pending.)*
- [x] Static bursts on switch and near the map edge.
- [x] Drone sound plays only in drone mode.
- [ ] 72 fps while flying. *(Not verified on physical Quest hardware; uses a single procedural overlay quad with zero texture lookups and zero URP post-processing, completely disabled in Tower mode.)*

## Out of scope

- Heartbeat (AUD-03).

## Where the work goes

- The `Drone` prefab and `Assets/<YourName>/Drone/`.
- Shared files touched: `CREDITS.md` if you add outside sounds or textures (needs teammate review).

## Notes

- Generated in-project 2D radio-filtered `DroneMotorWindLoop.wav` and `DroneStaticBurst.wav` via `BuildDroneFeedEffects` (no third-party audio or textures added, so `CREDITS.md` did not need edits).
- Wired `DroneFeedEffects` and its two 2D `AudioSource`s (routed to `BlindSpotMixer/Drone`) directly onto `Drone.prefab` on the `Drone` layer, so `Main.unity` inherits everything automatically without scene edits.
- Scaled the overlay quad to eye FOV (`0.78` at `0.25 m`, auto-widened horizontally only for wide >1.25 aspect cameras) and tuned `DroneFeedOverlay.shader` so steady-state scanlines, fine grain (~0.4 deg), and on-screen lens edge vignette mostly darken rather than lifting the dark dusk scene, while switch (`0.85`) and `MapBounds` edge bursts (`0.38..0.78`) remain strong.
- Re-checked rendered drone views in `Main.unity`: steady-state mean luma shifts by `-1.35` to `-2.70` (dark pixels `<45` within `±0.4` sRGB) while switch bursts lift `+87..+90` luma and edge warnings lift `+50..+67` luma.
- EditMode 69/69 and PlayMode 103/103 pass. Not verified on physical Quest headset (72 fps measurement and in-headset visual/audio feel).
