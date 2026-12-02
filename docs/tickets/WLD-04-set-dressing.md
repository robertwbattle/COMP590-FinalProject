---
id: WLD-04
title: Abandoned-town art and set dressing
status: In progress
assignee: Jay Bhatta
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

- [x] Sight lines from the nest match the greybox: open routes are visible, covered routes are hidden.
- [x] Re-baked NavMesh: a test agent from every spawn area still reaches `StairTop`.
- [ ] 72 fps on Quest at the nest and while flying the drone.
- [x] `CREDITS.md` lists every new asset.

## Out of scope

- Lighting (WLD-03; re-bake after this ticket).

## Where the work goes

- `Town` prefab and `Assets/<YourName>/World/Art/`.
- Shared files touched: `CREDITS.md` (needs teammate review).

## Notes

- Watch the triangle count and number of materials. Quest is a phone GPU.

## Implementation — Jay, 2026-12-02

- Added render-only abandoned-town art under `Assets/Jay/World/Art/`, referenced by the Town prefab: boarded-window facades, weathered masonry with exposed brick, shallow pitched roofs, three clock faces, damaged wagons, and facade debris.
- Preserved all 136 original collider components and their shapes/transforms/settings, all 66 WLD-02 wood penetration markers, anchors, spawn markers, and map bounds. Source prefab audit found no collider changes.
- Rebuilt the collider-based NavMesh into Jay's `Art/Navigation/TownArt_NavMesh.asset`; Amit's original data asset is unchanged.
- All 8 art Editor tests and all 7 WLD-02 thin-surface regression tests passed: five complete spawn-to-StairTop paths, original physics sightlines, actual rendered-mesh sightlines, and art budgets/bounds/UVs.
- Live Editor Play Mode: five temporary NavMeshAgents, one per spawn, all reached StairTop with complete paths. Agents used 1.5 m/s with accelerated simulation time; XR initialization was temporarily bypassed for this desktop-only check, then restored with the settings file unchanged.
- Added art has 39,516 triangles in 24 regional meshes; the town uses 8 shared materials. These are authoring budgets, not a Quest frame-rate measurement.
- Credits cover the original procedural art and reused CC0 sources. No new third-party downloads, packages, or shared scene changes.
- Inspect `Assets/Jay/World/Art/Scenes/AbandonedTownSandbox.unity`; lighting there is for preview only.

Still open: visual review by the team, teammate review of shared `CREDITS.md`, Quest 72 fps checks at the nest and in the drone, and the WLD-03 lighting rebake after integration. Quest work remains deferred. This branch is stacked on WLD-02 so its thin-wall work is retained.
