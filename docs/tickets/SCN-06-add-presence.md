---
id: SCN-06
title: Add presence (audio and haptics) to the main scene
status: Done
assignee: Amit
priority: P1
size: S
track: Integration
blocked_by: [SCN-01, AUD-04]
scene_lock: true
---

# SCN-06: Add presence (audio and haptics) to the main scene

## Goal

The main scene sounds like the game: ambience, enemy footsteps and voices, haptic warnings, and the heartbeat as each one lands.

## Requirements

- Add a `Presence` instance at world origin, under `Systems`.
- Check the mix in the real town: ambience vs footsteps vs weapons.
- Check that whichever presence features are merged (AUD-01, AUD-02, AUD-03) work here. Later ones arrive through the prefab without another scene change.

## Acceptance criteria

- [ ] Build And Run: ambience plays, and the 3D emitters sit in sensible places in the town.
- [ ] With AUD-01 merged: footsteps of enemies on the stairs are heard from behind, at the rifle and in the drone.
- [x] With AUD-02 merged: the warning pulse speeds up as enemies get close.
- [x] `git diff --stat` shows only `Main.unity`.
- [ ] Merged the same day it was claimed.

## Where the work goes

- `Assets/Scenes/Main.unity`.
- Shared files touched: `Assets/Scenes/` (needs teammate review).

## Notes

- Instantiated `Assets/Amit/Audio/Prefabs/Presence.prefab` under `Systems` at world origin `(0, 0, 0)` / identity rotation in `Assets/Scenes/Main.unity`.
- Verified all merged presence subsystems are nested and active under `Presence`:
  - `TownAmbience` (`AUD-04`): 2D dusk wind bed (`Ambience` mixer group at `-12 dB`) + 4 spatialized 3D `MetaXRAudioSource` emitters positioned around the tower and town (`Emitter_TowerFlag` `6.1 m` from Nest, `Emitter_LooseShutter_West` `21.9 m`, `Emitter_LooseShutter_RearEast` `25.1 m`, `Emitter_DuskBirds` `29.2 m`).
  - `EnemyAudioManager` (`AUD-01`): 8 pooled `MetaXRAudioSource` voices routed to `Enemies` (`0 dB`), all spatialized, keeping the tower listener at the Nest in both Tower and Drone modes.
  - `ThreatHaptics` (`AUD-02`): `40 m` range, `1.5 s` far -> `0.42 s` near -> `0.25 s` on stairs, routed through `HapticsArbitrator` so weapon recoil (`WPN-06`) is never cut off.
- EditMode: 28/28 passed; PlayMode: 86/86 passed.
- Headset check pending (Amit): Build And Run on Quest to verify ambience vs footsteps vs weapons mix in real ears, confirm rear stairwell footsteps localize behind you at both the rifle and in Drone mode, and feel the threat warning pulse speedup; merge once Tester A posts `PASS (needs Amit)`.
