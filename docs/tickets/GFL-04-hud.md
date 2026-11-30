---
id: GFL-04
title: In-game HUD and wave cue
status: In Progress
assignee: Amit
priority: P0
size: S
track: Game flow
blocked_by: [FND-01, GFL-02]
scene_lock: false
---

# GFL-04: In-game HUD and wave cue

## Goal

Show the score and wave during a run without getting in the way of the scope.

## Requirements

- A small world-space panel near the rifle (not stuck to the head), part of the `GameFlow` prefab, showing the score and wave number.
- Updates on `ScoreChanged` and `WaveStarted`.
- A "WAVE N" cue on `WaveStarted`: large text for about 2 s, plus a sound. The sound plays in drone mode too.
- Visible only in tower mode while Playing. Hidden in drone mode and in other states.
- Never shows the danger meter.

## Acceptance criteria

- [ ] In the headset, score and wave are readable from the rifle position without blocking the scope or the main approach.
- [ ] Score updates within a frame of a kill (`SignalsDebugger` → `EnemyKilled`).
- [ ] The wave cue appears and fades on each new wave.
- [ ] The HUD is hidden in drone mode and outside of runs.

## Out of scope

- Start and game-over panels (GFL-03).
- Ammo display (it's on the rifle, WPN-03).

## Where the work goes

- The `GameFlow` prefab and `Assets/<YourName>/GameFlow/UI/`.
- Shared files touched: none.

## Notes

- GFL-03 may be in progress on the same prefab. Put the HUD in its own nested prefab.
