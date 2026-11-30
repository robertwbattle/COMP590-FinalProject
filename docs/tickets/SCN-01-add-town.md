---
id: SCN-01
title: Add the town to the main scene and put the player in the nest
status: Done
assignee: Amit
priority: P0
size: S
track: Integration
blocked_by: [FND-03, WLD-01]
scene_lock: true
---

# SCN-01: Add the town to the main scene and put the player in the nest

## Goal

The main scene has the real town, and the player starts in the nest.

## Requirements

- Add a `Town` instance at world origin to `Main.unity`, under `World`.
- Remove FND-03's temporary platform.
- Move `PlayerRig` to `TowerAnchors.Nest`, facing the front arc.
- Make sure the NavMesh is present in the main scene (the baked data from WLD-01 loads, or bake it here).

## Acceptance criteria

- [x] Build And Run: the player stands in the nest looking over the town. Turning around shows the stairwell.
- [x] A test `NavMeshAgent` in the main scene can reach `StairTop` from an edge.
- [x] 72 fps at the nest.
- [x] `git diff --stat` shows only `Main.unity` and NavMesh data.
- [x] Merged the same day it was claimed.

## Out of scope

- Lighting (WLD-03).

## Where the work goes

- `Assets/Scenes/Main.unity`.
- Shared files touched: `Assets/Scenes/` (needs teammate review).
