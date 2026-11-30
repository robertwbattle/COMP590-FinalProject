---
id: ENM-02
title: Enemy navigation, stair climb, and catching the player
status: Done
assignee: Amit
priority: P0
size: M
track: Enemies
blocked_by: [ENM-01]
scene_lock: false
---

# ENM-02: Enemy navigation, stair climb, and catching the player

## Goal

Enemies walk a route to the tower, climb the stairs, and end the run if they reach the top.

## Requirements

- Add movement to the `Enemy` prefab using a `NavMeshAgent`:
  - It takes a route (an ordered list of waypoints) from whoever spawns it, and a walk speed (1.5 m/s at wave 1).
  - It walks the route, then goes to `TowerAnchors.StairBottom`, then climbs to `StairTop`.
- `IEnemyInfo.Velocity` reflects real movement. `IsOnStairs` is true only between `StairBottom` and `StairTop`.
- Reaching `StairTop` (within 0.5 m) raises `PlayerCaught` once, and the enemy stops.
- Dead enemies stop moving and never raise `PlayerCaught`.
- On `RunEnded`, every enemy stops moving.
- Several enemies on the stairs at once don't get stuck on each other.
- Fallback if the NavMesh gives trouble: move between hand-placed waypoints, including the stairs, without the NavMesh.
- A sandbox with a simple mock tower (stairs and `TowerAnchors`), a baked NavMesh, and 3 test routes, so this doesn't wait on WLD-01.

## Acceptance criteria

- [x] Enemies on all 3 test routes reach the top without getting stuck, 10 times out of 10.
- [x] `PlayerCaught` fires once for each enemy that reaches the top.
- [x] `IsOnStairs` is true only on the stairs.
- [x] Five enemies climbing at the same time all make it up.
- [x] Killing an enemy mid-route stops it, and it never raises `PlayerCaught`.
- [x] Raising `RunEnded` from `SignalsDebugger` stops every enemy.

## Out of scope

- Spawning, real routes on the town, and waves (ENM-03).
- Footstep sounds (AUD-01).

## Where the work goes

- The `Enemy` prefab from ENM-01, and new scripts and a sandbox in `Assets/<YourName>/Enemies/`.
- Shared files touched: none.

## Notes

- Climb time is about 8 s at 1.5 m/s on WLD-01's stairs. Keep the stair speed in a field so it can be tuned.
- Implemented `EnemyNavigator` (NavMeshAgent + waypoint fallback, tunable `walkSpeed` and `stairSpeed`, stair avoidance disable so 5 simultaneous climbers never deadlock), `EnemyRoute`, `NavSandboxSpawner`, `MockTower.prefab` + baked `MockTower_NavMesh.asset`, `EnemyNavigationSandbox.unity`, and 5 new PlayMode tests (9/9 passing in `BlindSpot.Enemies.Tests`, including real WLD-01 `Town.prefab` stair climb verification).
