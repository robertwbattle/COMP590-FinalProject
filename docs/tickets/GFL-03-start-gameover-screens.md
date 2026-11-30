---
id: GFL-03
title: Start and game-over screens
status: In Progress
assignee: Amit
priority: P0
size: M
track: Game flow
blocked_by: [FND-01, GFL-02]
scene_lock: false
---

# GFL-03: Start and game-over screens

## Goal

The panels players see before a run and after they're caught.

## Requirements

- World-space panels, part of the `GameFlow` prefab. They're readable at arm's length when standing at the rifle, and positioned relative to the `GameFlow` root (SCN-03 places the root at the nest).
- **Start panel** (shown in Ready):
  - Title "BLIND SPOT".
  - Three short how-to lines (snipe, scout, survive).
  - A Start button that calls `StartRun()`.
- **Game-over panel** (shown in GameOver):
  - "CAUGHT".
  - Final score, the wave reached, and the best score, with a "new best" highlight.
  - A Restart button that calls `StartRun()`.
- Buttons work with the Interaction SDK ray (point + trigger) and with poke, from either hand.
- Both panels are hidden during Playing.
- Text uses TextMeshPro.

## Acceptance criteria

- [ ] In the headset: start a run from the start panel, get caught (use `SignalsDebugger`), see the right numbers, and restart.
- [ ] All text is easy to read at the default panel distance.
- [ ] Buttons work with ray and poke, from both hands.
- [ ] Panels never show during a run.

## Out of scope

- In-game HUD (GFL-04).
- A settings or pause menu.

## Where the work goes

- The `GameFlow` prefab and `Assets/<YourName>/GameFlow/UI/`.
- Shared files touched: none.
