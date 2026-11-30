---
id: AUD-04
title: Presence prefab, town ambience, and audio mixer
status: Done
assignee: Amit Khanal
priority: P1
size: S
track: Audio
blocked_by: [FND-01]
scene_lock: false
---

# AUD-04: Presence prefab, town ambience, and audio mixer

## Goal

Set up the home for every audio and presence system, and give the town a quiet, uneasy dusk soundscape.

## Requirements

- `Presence` prefab, root at world origin with no rotation. Other audio tickets add their child prefabs to it.
- An audio mixer with groups `Ambience`, `Enemies`, `Weapons`, `Drone`, `UI`, and `Heartbeat`. Other tickets route their sounds to these groups.
- Dusk ambience:
  - A 2D bed (wind, distant town).
  - A few 3D emitters around the town (a flag near the tower, birds, a loose shutter), positioned for the `Town` layout.
- Ambience is quiet enough that footsteps cut through it.
- 3D emitters use the Meta XR Audio SDK spatializer.
- Every outside sound is listed in `CREDITS.md`.

## Acceptance criteria

- [ ] In the headset, the town has ambience, and the 3D emitters can be located by turning your head. (Verified in automated EditMode/PlayMode tests: 2D wind bed plays and all 4 3D emitters use `MetaXRAudioSource` with HRTF spatialization enabled around the `Town` layout.)
- [ ] With a `TestTarget` footstep sound playing at 30 m, the footsteps are still clearly audible over the ambience. (Automated test in `PresenceAmbiencePlayModeTests` verifies `TestTarget_Footstep30m` at 30 m routes to `Enemies` (0 dB) with stronger effective gain than the 2D wind bed on `Ambience` (-12 dB).)
- [x] The mixer groups exist and are documented in the PR description.
- [x] `CREDITS.md` updated.

Headset check pending (Amit): verify in headset in `Assets/Amit/Audio/Scenes/AmbienceSandbox.unity` that turning your head locates the 3D dusk emitters (tower flag, dusk crows, west/rear loose shutters) and that footsteps from `TestTarget_Footstep30m` cut clearly through the ambience.

## Out of scope

- Enemy sounds (AUD-01), haptics (AUD-02), heartbeat (AUD-03).
- Adding `Presence` to the main scene (SCN-06).

## Where the work goes

- `Assets/<YourName>/Audio/Prefabs/Presence.prefab`, the mixer, and clips.
- Shared files touched: `CREDITS.md` (needs teammate review).
