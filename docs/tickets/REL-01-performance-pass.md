---
id: REL-01
title: Quest performance pass
status: Open
assignee:
priority: P1
size: M
track: Release
blocked_by: [SCN-03, SCN-04]
scene_lock: false
---

# REL-01: Quest performance pass

## Goal

The game holds 72 fps on the Quest in the worst moments, not just when standing still.

## Requirements

- Measure the main scene on a Quest with OVR Metrics Tool (or Meta's performance overlay) in four situations:
  1. Standing at the nest.
  2. Aiming through the scope at wave 5.
  3. Flying the drone over town with the scanner on.
  4. Five tagged enemies on screen.
- For each, record fps and CPU and GPU frame times in the PR.
- Fix what you can. For problems inside someone else's system, coordinate with the owner or write a ticket.
- Check the project-wide settings: fixed foveated rendering, MSAA, render scale, ASTC textures. Changes to these are shared-file changes.

## Acceptance criteria

- [ ] All four situations hold 72 fps, or there's a ticket for each one that doesn't.
- [ ] Numbers before and after are in the PR description.
- [ ] Any shared-settings change is in its own commit, with a teammate's review.

## Where the work goes

- Wherever the fix belongs. Ask before editing another person's folder.
- Shared files touched: possibly `ProjectSettings/` and `Assets/Settings/` (needs teammate review).
