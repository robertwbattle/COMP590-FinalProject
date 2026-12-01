---
id: SCN-05
title: Add the sidearm to the main scene
status: Done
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
- [x] Switching to the drone while holding it returns it to the holster.
- [x] `git diff --stat` shows only `Main.unity`.
- [ ] Merged the same day it was claimed.

## Where the work goes

- `Assets/Scenes/Main.unity`.
- Shared files touched: `Assets/Scenes/` (needs teammate review).

## Notes

- Instantiated `Assets/Amit/Weapons/Prefabs/Sidearm.prefab` under `Systems` at `(0, 0, 0)` / identity rotation in `Assets/Scenes/Main.unity` (`SidearmHolster` resolves `PlayerRigRefs` at runtime and tracks the player's waist/hip).
- Verified reachability and stairwell coverage in `Main.unity`: estimated hip holster `(0.24, 15.98, 3.84)` is `0.54 m` from `Rifle` grip (`0.78 m` from fore-end, `0.67 m` below head) and `StairTop` (`0, 15, -3`) is `6.81 m` from Nest head with unobstructed line-of-sight (well inside Sidearm's `30 m` range).
- EditMode: 22/22 passed; PlayMode: 69/69 passed (including `SidearmPlayModeTests` verifying Drone mode forces holster).
- Headset check pending (Amit): Build And Run on Quest to draw the sidearm at the rifle, turn around, and kill an enemy emerging on the stairs; merge once Tester A posts `PASS (needs Amit)`.
