---
id: ENM-05
title: Enemy model and animations
status: Open
assignee:
priority: P2
size: M
track: Enemies
blocked_by: [ENM-02]
scene_lock: false
---

# ENM-05: Enemy model and animations

## Goal

Replace the capsule with a person, so enemies read as human at a distance and on the stairs.

## Requirements

- A low-poly humanoid model, free to use for a class project, listed in `CREDITS.md`.
- Animations: walk, stair climb (or walk on stairs), and death. A ragdoll is optional.
- The head `HitZone` follows the head bone; body zones cover the torso and legs.
- `ITaggable.Renderers` lists the new renderers, so outlines still work.
- Quest budget: 15 enemies on screen at 72 fps.

## Acceptance criteria

- [ ] Enemies walk, climb, and die with animations in the headset.
- [ ] Headshots register on the head of the animated model, also while it's climbing.
- [ ] Tagged outlines still show on the new model.
- [ ] 72 fps with 15 enemies visible.
- [ ] `CREDITS.md` updated.

## Out of scope

- New enemy types.

## Where the work goes

- The `Enemy` prefab and `Assets/<YourName>/Enemies/Art/`.
- Shared files touched: `CREDITS.md` (needs teammate review).
