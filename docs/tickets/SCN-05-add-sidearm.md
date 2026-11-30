---
id: SCN-05
title: Add the sidearm to the main scene
status: In Progress
assignee: Amit
priority: P1
size: S
track: Integration
blocked_by: [SCN-01, WPN-05]
scene_lock: true
---

# SCN-05: Add the sidearm to the main scene

## Goal

The player has a pistol on their hip in the real game.

## Requirements

- Add a `Sidearm` instance under `Systems`. It attaches itself to the rig at runtime.
- Check that it's reachable from the rifle position, and that the stairwell can be covered from the nest.

## Acceptance criteria

- [ ] Build And Run: draw the sidearm at the rifle, turn around, and kill an enemy on the stairs.
- [ ] Switching to the drone while holding it returns it to the holster.
- [ ] `git diff --stat` shows only `Main.unity`.
- [ ] Merged the same day it was claimed.

## Where the work goes

- `Assets/Scenes/Main.unity`.
- Shared files touched: `Assets/Scenes/` (needs teammate review).
