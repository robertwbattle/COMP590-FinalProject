---
id: WLD-03
title: Dusk lighting for the main scene
status: Open
assignee:
priority: P1
size: M
track: World
blocked_by: [SCN-01]
scene_lock: true
---

# WLD-03: Dusk lighting for the main scene

## Goal

A dusk-lit abandoned town that feels tense and still runs at full frame rate on Quest. Lighting is stored with the scene, so this is a scene-lock ticket.

## Requirements

- Low, warm sun and a dusk sky; light fog for depth.
- Baked lighting for the static town, plus light probes so moving enemies are lit correctly.
- Quest-friendly: no realtime shadows (or one cheap shadow if it fits the frame budget), no expensive post-processing.
- Enemies in the open are still easy to spot through the scope at 150 m.
- Tagged-enemy outlines (DRN-05) and the drone feed still read clearly.

## Acceptance criteria

- [ ] On a Quest, the town reads as dusk.
- [ ] 72 fps at the nest and while flying the drone.
- [ ] A `TestTarget` or enemy at 150 m in the open is easy to see through the scope.
- [ ] Lightmaps are tracked by Git LFS where `.gitattributes` says they should be (`git lfs ls-files`).
- [ ] `git diff --stat` shows only the scene, its lighting data, and files in your folder.
- [ ] Merged the same day it was claimed (scene lock).

## Out of scope

- Replacing greybox art (WLD-04).
- Changing the shared URP assets in `Assets/Settings/`. If you really need to, that's a shared-file change with a review.

## Where the work goes

- `Assets/Scenes/Main.unity` and its lighting data, plus a skybox/material in `Assets/<YourName>/World/`.
- Shared files touched: `Assets/Scenes/` (needs teammate review).

## Notes

- Bake again after WLD-04 replaces the art. Write a follow-up ticket for that if needed.
