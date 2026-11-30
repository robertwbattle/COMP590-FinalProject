---
id: SCN-04
title: Add the drone to the main scene
status: Done
assignee: Amit
priority: P0
size: S
track: Integration
blocked_by: [SCN-01, DRN-01]
scene_lock: true
---

# SCN-04: Add the drone to the main scene

## Goal

The drone is in the real town, so you can switch to it from the nest.

## Requirements

- Add a `Drone` instance at `TowerAnchors.DroneLaunch`, under `Systems`.
- Check that the audio listener stays at the nest in drone mode, in the main scene.
- Check whichever drone features are already merged (flight, scanner, outlines) against the real town: doorway sizes, scanner range, outline readability at distance.

## Acceptance criteria

- [x] Build And Run: switch to the drone from the nest and back.
- [ ] With DRN-02 merged: fly through at least one covered route's doorway and window. (DRN-02 not merged yet; checked at M1 milestone check.)
- [ ] With DRN-04 and DRN-05 merged: tag an enemy inside a building, switch back, and see its outline from the nest and through the scope. (DRN-04/DRN-05 not merged yet; checked at M1 milestone check.)
- [x] `git diff --stat` shows only `Main.unity`.
- [x] Merged the same day it was claimed.

## Out of scope

- Danger meter and flanker (they arrive through the `Drone` and `EnemyDirector` prefabs).

## Where the work goes

- `Assets/Scenes/Main.unity`.
- Shared files touched: `Assets/Scenes/` (needs teammate review).

## Notes

- If a drone feature isn't merged yet, note it in the PR. The full drone loop is checked again at the M1 milestone check.
