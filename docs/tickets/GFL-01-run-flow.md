---
id: GFL-01
title: "Run flow: ready, playing, game over, restart"
status: Done
assignee: Amit
priority: P0
size: S
track: Game flow
blocked_by: [FND-02]
scene_lock: false
---

# GFL-01: Run flow: ready, playing, game over, restart

## Goal

The state machine for a run: wait for the player, run the game, end it when someone reaches the nest, and start again.

## Requirements

- `GameFlow` prefab (the root of the Game flow track) with a run-flow component.
- States: Ready → Playing → GameOver → Playing (restart). Write `GameSignals.RunState`.
- `StartRun()`:
  - Allowed from Ready or GameOver.
  - Sets Playing and raises `RunStarted`. Every system resets itself on this event.
- `PlayerCaught` while Playing:
  - Sets GameOver and raises `RunEnded` with `RunResult { Score, WaveReached }`.
  - Score is read from `GameSignals.Score` (GFL-02 writes it), and the wave from `GameSignals.CurrentWave`.
- `PlayerCaught` outside of Playing is ignored.
- The game starts in Ready.

## Acceptance criteria

- [x] EditMode tests cover every transition, including ignored `PlayerCaught` events and double `StartRun()` calls.
- [x] In a sandbox with `SignalsDebugger`: start → raise `PlayerCaught` → game over → restart works, and each event fires once.
- [x] `RunEnded` carries the right score and wave.

## Out of scope

- Scoring (GFL-02) and UI (GFL-03, GFL-04).

## Where the work goes

- `Assets/<YourName>/GameFlow/Prefabs/GameFlow.prefab` and scripts.
- Shared files touched: none.

## Notes

- Implemented in `Assets/Amit/GameFlow/` (`GameFlow.prefab`, `RunFlowController`, `RunFlowControllerEditor`, `BuildGameFlowPrefab`, `GameFlowSandbox.unity`, and 5 passing EditMode tests in `RunFlowEditModeTests.cs`).
