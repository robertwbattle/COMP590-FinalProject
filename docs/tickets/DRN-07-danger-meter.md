---
id: DRN-07
title: Drone-time danger meter
status: In progress
assignee: Amit Khanal
priority: P1
size: S
track: Drone
blocked_by: [DRN-01]
scene_lock: false
---

# DRN-07: Drone-time danger meter

## Goal

Track how long the player has been away from the tower. It's hidden from the player, but the flanker, heartbeat, and footsteps react to it.

## Requirements

See [GAME_DESIGN.md "Drone-time danger"](../GAME_DESIGN.md#drone-time-danger).

- `DroneDangerSeconds` fills by 1 per second in drone mode and drains by 2 per second in tower mode. Clamp it between 0 and 30.
- `DangerStage`:
  - Safe below 10 s.
  - Footsteps from 10 to 20 s.
  - Stairs at 20 s and above.
  - The thresholds live in config.
- Write `DroneDangerSeconds` and `DangerStage` to `GameSignals`. Raise `DangerStageChanged` when the stage changes.
- Only counts while `RunState` is Playing. Resets to 0 on `RunStarted` and `RunEnded`.
- Never shown to the player. An Editor-only debug readout is fine.

## Acceptance criteria

- [ ] EditMode tests cover filling, draining, clamping, and stage changes, including drone → tower → drone sequences.
- [ ] In Play Mode, `SignalsDebugger` shows the values changing as you switch modes.
- [ ] `DangerStageChanged` fires once per stage change, never every frame.
- [ ] Nothing about the meter is visible in the headset.

## Out of scope

- The flanker (ENM-04) and heartbeat (AUD-03), which read this meter.

## Where the work goes

- The `Drone` prefab and `Assets/<YourName>/Drone/`.
- Shared files touched: none.

## Notes

- Once this is done, the `SignalsDebugger` auto ramp is no longer needed for the danger meter in the main scene. Make sure the two don't both write the values at the same time.
