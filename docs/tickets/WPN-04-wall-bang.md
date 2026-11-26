---
id: WPN-04
title: Wall-bang penetration
status: Open
assignee:
priority: P2
size: S
track: Weapons
blocked_by: [WPN-03]
scene_lock: false
---

# WPN-04: Wall-bang penetration

## Goal

Rifle shots go through thin walls, so tagged enemies hiding behind wood can still be shot, for a bonus.

## Requirements

- The rifle's hitscan passes through up to 2 colliders that have `PenetrableSurface`, and stops at any other collider.
- If the shot passed through at least one thin surface before hitting an enemy, set `HitInfo.ThroughWall = true`.
- Impact markers where the shot enters and leaves each thin wall.
- Tagging doesn't matter for penetration (it only affects what you can see).
- The sidearm doesn't penetrate.
- A sandbox with a wood wall, a double wood wall, a triple wood wall, and a stone wall, with `TestTarget`s behind each.

## Acceptance criteria

- [ ] A target behind 1 or 2 wood walls is hit, and its kill reports `ThroughWall = true`.
- [ ] A target behind 3 wood walls is not hit.
- [ ] A target behind stone is not hit.
- [ ] An untagged target behind wood can still be hit.
- [ ] Normal shots in the open report `ThroughWall = false`.

## Out of scope

- Marking walls in the town (WLD-02).
- The wall-bang score bonus (GFL-02 already handles it).

## Where the work goes

- The `Rifle` prefab and `Assets/<YourName>/Weapons/`.
- Shared files touched: none.

## Notes

- P2: wall bangs are the first thing to cut if the team falls behind.
