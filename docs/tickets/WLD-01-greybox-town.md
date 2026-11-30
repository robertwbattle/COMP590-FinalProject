---
id: WLD-01
title: Greybox town and clock tower
status: Done
assignee: Amit Khanal
priority: P0
size: L
track: World
blocked_by: []
scene_lock: false
---

# WLD-01: Greybox town and clock tower

## Goal

A playable greybox of the town with the clock tower in the middle: the space the rifle covers, the covered routes the drone has to scout, and the blind spot behind the player. Art comes later (WLD-04). This ticket gets the layout right.

## Requirements

Follow [GAME_DESIGN.md "The town"](../GAME_DESIGN.md#the-town):

- `Town` prefab, built from simple shapes. The root sits at world origin with no rotation.
- Clock tower at the center:
  - The nest is about 15 to 20 m up, with an open ledge on the front side and a solid wall behind it.
  - The stairwell runs from a ground-floor door at the back of the tower to an opening in the nest's back wall. The climb path is about 12 m (about 8 s at 1.5 m/s).
- `TowerAnchors` component on the tower, with every point placed:
  - `Nest`: where the player stands, facing the front arc.
  - `RifleMount`: the bipod point on the ledge.
  - `StairBottom`, `StairTop`.
  - `BackApproach`: an open area behind the tower where flankers spawn, out of the rifle's arc.
  - `DroneLaunch`: a spot on or next to the nest where the drone starts.
- Routes (enemies walk them later; here you build the space for them):
  - At least 3 open routes inside the rifle's arc (60° each side of forward).
  - At least 2 covered routes, through building interiors or roofed alleys, that can't be seen from the nest.
  - At least 2 back routes that go around into the blind spot.
- At least 4 spawn areas at the edges, out of sight from the nest. Mark them with empty objects named `SpawnArea_*` as guides for ENM-03.
- Two greybox materials, so it's obvious which is which: stone (solid) and wood (thin). Several walls along covered routes are wood.
- Doorways and windows on covered routes are at least 1.2 m wide, so the drone fits.
- A `MapBounds` box around the whole town, with some room above the tallest building.
- `NavMeshSurface` (AI Navigation package) baked over the streets, the route building interiors, and the stairwell up to the nest.
- Mark static geometry as static for batching.
- A sandbox scene in your folder with `Town` in it and a camera at the nest.

## Acceptance criteria

- [x] From `Nest`, the front arc shows at least 3 open routes. Turning around shows the stairwell opening.
- [x] The covered routes can't be seen from `Nest` for most of their length.
- [x] A test `NavMeshAgent` placed at each `SpawnArea_*` reaches `StairTop` on its own.
- [x] Walking from an edge to `StairBottom` at 1.5 m/s takes about 60 s.
- [x] Every `TowerAnchors` field is set, and `MapBounds` contains the whole town.
- [x] Wood and stone are easy to tell apart.
- [ ] On a Quest (once FND-01 is done), standing at the nest holds 72 fps. Before that, the Editor Stats window shows under 150 draw calls (batches) from the nest.

## Out of scope

- Marking thin surfaces with `PenetrableSurface` (WLD-02).
- Lighting (WLD-03) and real art (WLD-04).
- Spawn points and route waypoints that enemies use (ENM-03).

## Where the work goes

- `Assets/<YourName>/World/Prefabs/Town.prefab`, materials, and a sandbox scene.
- Shared files touched: none.

## Notes

- ProBuilder isn't installed. Adding it is a package change (shared, needs review). Unity's built-in shapes are fine for a greybox.
- Keep the town compact. The rifle needs to see 100 to 150 m, not a kilometer.
- This ticket can start on day one. `TowerAnchors` and `MapBounds` come from FND-02, which is small and starts at the same time. Lay out the town first and add those two components once FND-02 merges.
- Quest 72 fps criterion left unticked (no Quest headset available and FND-01 not yet merged); all static town meshes share 5 URP Lit materials (`Mat_Stone`, `Mat_Wood`, `Mat_Road`, `Mat_Roof`, `Mat_KenneyProps`) and are marked BatchingStatic/OccluderStatic/OccludeeStatic to stay well under 150 draw calls.
- Stairwell uses a wide 3-flight switchback ramp (3.2 m wide, ~36–38° slope) climbing 15 m from `StairBottom` to `StairTop` (~33 m path length on NavMesh so ENM-02 can tune stair speed cleanly to ~8 s, with room for 5+ agents climbing simultaneously).
- Verified with 3/3 Unity PlayMode tests in `Assets/Amit/World/Tests/TownValidationTests.cs`: walk times from the 5 `SpawnArea_*` markers to `StairBottom` at 1.5 m/s are 52.3 s – 72.6 s (avg 63.2 s), all 5 have complete NavMesh paths to `StairTop`, all 5 spawn areas are occluded from `Nest`, all 3 open routes are clear within ±60°, and both covered wood corridors are occluded for ≥80% of their length.
