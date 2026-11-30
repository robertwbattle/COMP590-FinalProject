---
id: SCN-03
title: "First playable: enemies, waves, game flow, and UI in the main scene"
status: In Progress
assignee: Amit
priority: P0
size: M
track: Integration
blocked_by: [SCN-02, ENM-03, GFL-03, GFL-04]
scene_lock: true
---

# SCN-03: First playable: enemies, waves, game flow, and UI in the main scene

## Goal

The first time the whole sniping game runs end to end: start, waves come in, shoot them, score, get caught, restart.

## Requirements

- Add `EnemyDirector` at world origin, under `Systems`.
- Add `GameFlow` (with scoring, screens, and HUD) at `TowerAnchors.Nest`, under `Systems`. Adjust panel positions so they're readable and don't block the rifle.
- Play the full loop in the headset and fix any wiring problems in the scene. Bugs inside a system's own prefab go to that system's owner, or into a new ticket.

## Acceptance criteria

- [ ] Build And Run, three runs in a row: start → wave 1 arrives → kill enemies with the rifle → score goes up → an enemy reaches the nest → game over with the right numbers → restart.
- [ ] After a restart, no enemies from the previous run are left, and the score starts at 0.
- [ ] HUD and panels are readable and don't block aiming.
- [ ] No errors in the console (connect the Quest and check with `adb logcat -s Unity`).
- [ ] `git diff --stat` shows only `Main.unity`.
- [ ] Merged the same day it was claimed.

## Out of scope

- Drone (SCN-04), sidearm (SCN-05), presence (SCN-06).

## Where the work goes

- `Assets/Scenes/Main.unity`.
- Shared files touched: `Assets/Scenes/` (needs teammate review).

## Notes

- This is the sniping half of milestone M1. Tell the team when it's merged, so everyone tests against it.
