---
id: WLD-04
title: Abandoned-town art and set dressing
status: Open
assignee:
priority: P2
size: M
track: World
blocked_by: [WLD-01]
scene_lock: false
---

# WLD-04: Abandoned-town art and set dressing

## Goal

Replace the greybox with an abandoned-town look without changing how the level plays.

## Requirements

- Swap greybox meshes for low-poly abandoned-town assets: buildings, the clock tower, debris, broken vehicles, boarded windows.
- Keep everything gameplay depends on: colliders, routes, sight lines from the nest, the NavMesh, `TowerAnchors`, `MapBounds`, and which surfaces are wood vs stone.
- Wood surfaces still look thin; stone still looks solid.
- Every outside asset is free to use in a class project, and is listed in `CREDITS.md` (name, source, license) in the same commit that adds it.
- Large binaries go through Git LFS.

## Acceptance criteria

- [ ] Sight lines from the nest match the greybox: open routes are visible, covered routes are hidden.
- [ ] Re-baked NavMesh: a test agent from every spawn area still reaches `StairTop`.
- [ ] 72 fps on Quest at the nest and while flying the drone.
- [ ] `CREDITS.md` lists every new asset.

## Out of scope

- Lighting (WLD-03; re-bake after this ticket).

## Where the work goes

- `Town` prefab and `Assets/<YourName>/World/Art/`.
- Shared files touched: `CREDITS.md` (needs teammate review).

## Notes

- Watch the triangle count and number of materials. Quest is a phone GPU.
