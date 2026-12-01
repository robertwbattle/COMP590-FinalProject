---
id: SCN-06
title: Add presence (audio and haptics) to the main scene
status: In Progress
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
- [ ] With AUD-02 merged: the warning pulse speeds up as enemies get close.
- [ ] `git diff --stat` shows only `Main.unity`.
- [ ] Merged the same day it was claimed.

## Where the work goes

- `Assets/Scenes/Main.unity`.
- Shared files touched: `Assets/Scenes/` (needs teammate review).
