---
id: ENM-03
title: Spawn points, routes, and waves
status: Done
assignee: Amit
priority: P0
size: M
track: Enemies
blocked_by: [ENM-02, WLD-01]
scene_lock: false
---

# ENM-03: Spawn points, routes, and waves

## Goal

Endless waves of enemies spawning at the edges of the real town and taking open, covered, and back routes to the tower.

## Requirements

- `EnemyDirector` prefab. Its root sits at world origin with no rotation, lined up with `Town`.
- Spawn points in at least 4 edge areas (use WLD-01's `SpawnArea_*` markers as guides).
- Routes as waypoint lists: at least 3 open, 2 covered, and 2 back routes, matching the town.
- A `WaveConfig` ScriptableObject, with these starting values:
  - Wave 1 has 5 enemies, and each later wave adds 2.
  - Speed goes up 8% per wave.
  - Enemies spawn 2 to 4 s apart.
  - Route mix: wave 1 uses mostly open routes; covered and back routes start at wave 2.
  - 10 s breather between waves.
- Wave flow:
  - On `RunStarted`, start wave 1. Raise `WaveStarted(N)` and set `CurrentWave`.
  - The wave clears when all of its enemies are dead. Flankers don't count. Then raise `WaveCleared(N)`, wait out the breather, and start the next wave.
  - On `RunEnded`, stop spawning and remove every enemy.
- Supports spawning enemies with `IsFlanker = true` that don't count toward clearing a wave (ENM-04 uses this).

## Acceptance criteria

- [x] With `Town`, `EnemyDirector`, and `SignalsDebugger` (raise `RunStarted`) in a sandbox, waves 1 to 5 have the right enemy counts and get faster.
- [x] By wave 3, every route has been used at least once.
- [x] Enemies on covered routes are hidden from the nest for most of the route.
- [x] `WaveStarted` and `WaveCleared` fire once per wave with the right number.
- [x] After `RunEnded`, no enemies are left. A new `RunStarted` starts fresh at wave 1.
- [ ] 72 fps on a Quest with wave 5 alive. *(Pending on-device Quest profiling; wave 5 spawns 13 lightweight 2-primitive / 2-shared-material enemies with low-cost NavMesh avoidance.)*

## Out of scope

- The flanker logic (ENM-04).
- Adding `EnemyDirector` to the main scene (SCN-03).

## Where the work goes

- `Assets/<YourName>/Enemies/Prefabs/EnemyDirector.prefab`, `WaveConfig` asset, and a sandbox scene.
- Shared files touched: none.

## Notes

- Object pooling is optional. Add it only if spawning causes hitches on the Quest.
- Implemented `WaveConfig` (`Assets/Amit/Enemies/Config/WaveConfig.asset`), `EnemyDirector.prefab` at world origin (5 edge spawn points matching WLD-01 `SpawnArea_*`, 7 town-aligned routes: 3 open, 2 covered with 100% nest occlusion across sampled points, 2 back), `EnemyWavesSandbox.unity`, and 4 new PlayMode tests (13/13 passing in `BlindSpot.Enemies.Tests`).
