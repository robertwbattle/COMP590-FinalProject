---
id: GFL-02
title: Scoring and best score
status: Done
assignee: Amit
priority: P0
size: S
track: Game flow
blocked_by: [GFL-01]
scene_lock: false
---

# GFL-02: Scoring and best score

## Goal

Turn kills into points, using the scoring table, and remember the best score.

## Requirements

- A `ScoreTable` ScriptableObject with the values from [GAME_DESIGN.md "Scoring"](../GAME_DESIGN.md#scoring):
  - Rifle kill 100, headshot bonus 50, wall-bang bonus 150 (bonuses apply only to rifle kills and stack).
  - Sidearm kill 75.
- A score-keeper component, added to `GameFlow` as a child or nested prefab:
  - Listens to `EnemyKilled` while Playing.
  - Writes `GameSignals.Score` and raises `ScoreChanged`.
- Resets to 0 on `RunStarted`.
- Best score: on `RunEnded`, save the score if it beats the stored best (`PlayerPrefs`). Expose the best score and whether this run set a new best, for GFL-03.

## Acceptance criteria

- [x] EditMode tests: rifle body kill = 100, rifle headshot = 150, rifle through a wall = 250, rifle headshot through a wall = 300, sidearm kill = 75, sidearm headshot = 75.
- [x] Kills outside Playing don't score.
- [x] Score resets on a new run. The best score survives quitting and relaunching on the headset.

## Out of scope

- Showing the score (GFL-03, GFL-04).

## Where the work goes

- The `GameFlow` prefab and `Assets/<YourName>/GameFlow/`.
- Shared files touched: none.

## Notes

- Implemented `ScoreTable` (`Assets/Amit/GameFlow/Config/ScoreTable.asset`) and `ScoreKeeper` child on `GameFlow.prefab`, with 4 new EditMode tests (9/9 passing in `BlindSpot.GameFlow.EditModeTests`).
