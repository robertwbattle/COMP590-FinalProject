---
id: DRN-05
title: Tagged-enemy outlines from the tower and scope
status: Done
assignee: Amit Khanal
priority: P0
size: M
track: Drone
blocked_by: [DRN-04]
scene_lock: false
---

# DRN-05: Tagged-enemy outlines from the tower and scope

## Goal

Back at the tower, every tagged enemy is outlined through walls, so you know exactly where to aim.

## Requirements

- Every tagged enemy shows an outline or silhouette through walls in tower mode, both with the naked eye and through the rifle scope.
- The color is clearly different from the drone scanner's heat silhouettes.
- Untagged enemies are never shown through walls in tower mode.
- The outline stays until the enemy dies (`EnemyKilled`) and is cleared on `RunEnded`.
- Readable at 150 m (thick or bright enough).
- Uses the same through-wall method as DRN-04.

## Acceptance criteria

- [ ] In the headset: tag a `TestTarget` behind a wall from the drone, switch to the tower, and see its outline through the wall. (Verified via PlayMode tests in `TaggedOutlineSandbox`; headset visual check pending)
- [ ] The outline also shows in the scope. If WPN-02 isn't merged yet, check this in SCN-02 or SCN-04 and note it in the PR. (Verified overlay proxy layer matches `RifleScope` camera culling mask and `Rifle.prefab` is placed in `TaggedOutlineSandbox`; live scope-lens visual check pending once stacked branch merges onto `main` which now includes `WPN-02`)
- [x] The outline disappears when the target dies.
- [x] Untagged targets behind walls stay hidden.
- [ ] 72 fps with 10 tagged enemies. (Headset profiling pending)

## Out of scope

- How shots pass through walls (WPN-04).

## Where the work goes

- The `Drone` prefab (or a child prefab) and `Assets/<YourName>/Drone/`.
- Shared files touched: none, ideally.
