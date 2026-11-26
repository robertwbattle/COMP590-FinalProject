---
id: WLD-02
title: Mark thin surfaces for wall bangs
status: Open
assignee:
priority: P2
size: S
track: World
blocked_by: [WLD-01]
scene_lock: false
---

# WLD-02: Mark thin surfaces for wall bangs

## Goal

Rifle shots can go through wood walls, doors, and fences (WPN-04). This ticket marks those surfaces in the town and makes sure there are good wall-bang spots.

## Requirements

- Add `PenetrableSurface` to every wood wall, door, and fence collider in `Town`. Stone and concrete stay unmarked.
- Each covered route has at least one stretch where a wood wall sits between the enemy and the nest, so a tagged enemy can be shot through it.
- The wood material reads as thin and breakable from the nest (planks, gaps), not just as a different color.

## Acceptance criteria

- [ ] Every wood surface on the routes has `PenetrableSurface`; no stone surface has it.
- [ ] Standing at the nest, a teammate can point out at least one wall-bang spot on each covered route.
- [ ] Checked together with WPN-04 (or with a test raycast) in the town sandbox: a shot through a marked wall reaches a `TestTarget` behind it.

## Out of scope

- How bullets go through walls (WPN-04).

## Where the work goes

- The `Town` prefab from WLD-01. Check with its creator if that's someone else.
- Shared files touched: none.

## Notes

- P2: wall bangs are the first thing to cut if the team falls behind.
