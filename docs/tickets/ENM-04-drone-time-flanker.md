---
id: ENM-04
title: Drone-time flanker
status: Done
assignee: Amit Khanal
priority: P1
size: M
track: Enemies
blocked_by: [ENM-03]
scene_lock: false
---

# ENM-04: Drone-time flanker

## Goal

The punishment for staying in the drone too long: a flanker comes in from the blind spot and climbs the stairs. This is the game's main source of tension. Do it first among the P1 tickets.

## Requirements

See [GAME_DESIGN.md "Drone-time danger"](../GAME_DESIGN.md#drone-time-danger).

- Listen for `DangerStageChanged`. When the stage goes from Safe to Footsteps, spawn one flanker at `TowerAnchors.BackApproach`.
- Place the spawn so the flanker reaches `StairBottom` about 10 s later (around 20 s of drone time). Then it climbs like any enemy (ENM-02).
- Flankers have `IsFlanker = true` and don't count toward clearing a wave.
- One flanker each time the meter crosses into Footsteps. Another can only spawn after the stage has gone back to Safe.
- A flanker keeps coming even after the player returns to the tower.
- Only during a run (`RunState` is Playing).
- Add this to `EnemyDirector`, as a nested prefab or a separate component.

## Acceptance criteria

- [x] With `SignalsDebugger` ramping the danger meter 0 → 25 s, a flanker spawns at 10 s and reaches the stairs at 20 s, give or take 2 s.
- [x] Ramp to 15 s, drop to 5 s, ramp again: a second flanker spawns.
- [x] Holding above 10 s doesn't spawn extra flankers.
- [x] Killing a flanker reports `IsFlanker = true` in `EnemyKilled`.
- [x] A flanker reaching the top raises `PlayerCaught`.
- [ ] Checked in the headset in the town sandbox: you can't see the flanker from the rifle position until it's in the stairwell. (Automated linecast check from rifle position to flanker head confirms 100% occlusion from `BackApproach` to `StairBottom` in `FlankerPlayModeTests`.)

Headset check pending (Amit): confirm in headset in `Assets/Amit/Enemies/Scenes/FlankerSandbox.unity` that the flanker stays hidden from the rifle position until it enters the stairwell.

## Out of scope

- The danger meter itself (DRN-07). Use `SignalsDebugger` until DRN-07 is done.
- Flanker sounds (AUD-01 covers all enemies).

## Where the work goes

- `EnemyDirector` prefab and `Assets/<YourName>/Enemies/`.
- Shared files touched: none.
