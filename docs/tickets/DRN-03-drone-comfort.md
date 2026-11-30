---
id: DRN-03
title: Drone comfort vignette and turn options
status: In Progress
assignee: Amit
priority: P1
size: S
track: Drone
blocked_by: [DRN-02]
scene_lock: false
---

# DRN-03: Drone comfort vignette and turn options

## Goal

Flying the drone shouldn't make players sick.

## Requirements

- A vignette that narrows the view while the drone moves or turns, and opens up when it stops.
- Vignette strength setting: off, low, high. Default: low.
- Turn setting: snap (default) or smooth.
- Settings live in one config asset (no in-game menu needed).
- Cheap enough for Quest. Prefer a simple overlay to URP post-processing.

## Acceptance criteria

- [ ] In the headset, the vignette responds to speed and turning.
- [ ] Two people each fly for 3 minutes at the default settings and report no discomfort. Note it in the PR.
- [ ] Every setting option works.
- [ ] 72 fps while flying.

## Out of scope

- Feed effects like grain and static (DRN-06).

## Where the work goes

- The `Drone` prefab and `Assets/<YourName>/Drone/`.
- Shared files touched: none.

## Notes

- If flying still makes people sick, the pitch's fallback is fixed drone camera spots. Write a ticket for it if playtests point that way.
