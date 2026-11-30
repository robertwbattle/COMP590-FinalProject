---
id: SCN-02
title: Add the rifle to the main scene
status: In Progress
assignee: Amit
priority: P0
size: S
track: Integration
blocked_by: [SCN-01, WPN-01]
scene_lock: true
---

# SCN-02: Add the rifle to the main scene

## Goal

The rifle sits on the nest's ledge, ready to use.

## Requirements

- Add a `Rifle` instance at `TowerAnchors.RifleMount`, facing the front arc, under `World`.
- Check that it's comfortable to reach and hold from `Nest` at standing height. Adjust the mount point in `Town` if needed (coordinate with the town's owner).

## Acceptance criteria

- [ ] Build And Run: grab the rifle from the nest, aim across the town, and fire.
- [ ] The rifle's arc covers the open routes and can't point behind the player.
- [ ] If WPN-02 or WPN-03 are merged, the scope and reload work here too.
- [ ] `git diff --stat` shows only `Main.unity` (and `Town` if the mount moved).
- [ ] Merged the same day it was claimed.

## Out of scope

- Scope and reload work themselves. They arrive through the prefab.

## Where the work goes

- `Assets/Scenes/Main.unity`.
- Shared files touched: `Assets/Scenes/` (needs teammate review).
