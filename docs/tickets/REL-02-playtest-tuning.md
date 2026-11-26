---
id: REL-02
title: Playtest round and tuning
status: Open
assignee:
priority: P1
size: M
track: Release
blocked_by: [SCN-03, SCN-04]
scene_lock: false
---

# REL-02: Playtest round and tuning

## Goal

Watch people who didn't build the game play it, and tune the numbers so the drone gamble feels fair and tense.

## Requirements

- At least 3 players from outside the team, 2 runs each, on the latest `main`.
- Watch for and write down:
  - Do they understand that the drone is risky, without being told?
  - Can they find where sounds come from?
  - Comfort: any sickness in the drone?
  - Can they read the scope, the outlines, and the HUD?
  - Score and wave reached.
- Write the findings in `docs/playtests/<date>.md`.
- Write a ticket for each problem worth fixing.
- Propose tuning changes (danger thresholds, speeds, wave sizes, scores). Each value's owner makes the change in their config, or you make it with their OK.

## Acceptance criteria

- [ ] The playtest notes are merged.
- [ ] New tickets exist for the problems found.
- [ ] Tuning changes are made or ticketed, and the starting values table in GAME_DESIGN.md is updated to match.

## Where the work goes

- `docs/playtests/`, plus config assets in owners' folders (with their OK).
- Shared files touched: `docs/GAME_DESIGN.md`.

## Notes

- Copy this ticket for a second round if there's time (REL-04 and so on).
