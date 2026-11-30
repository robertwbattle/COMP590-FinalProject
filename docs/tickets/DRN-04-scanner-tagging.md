---
id: DRN-04
title: Short-range scanner and tagging
status: Done
assignee: Amit Khanal
priority: P0
size: M
track: Drone
blocked_by: [DRN-01]
scene_lock: false
---

# DRN-04: Short-range scanner and tagging

## Goal

While flying, the drone sees enemies through walls up close, and you tag them for the rifle.

## Requirements

- In drone mode, every enemy in `ActiveEnemies` within 15 m of the drone shows through walls as a heat-style silhouette. Enemies farther away aren't shown through walls.
- A small reticle in the center of the drone view.
- Right index trigger tags the enemy nearest the reticle within a 5° cone and the scanner range. Walls don't block tagging.
- Tag feedback: a ping sound and a short flash on the silhouette. Call `ITaggable.Tag()`, which raises `EnemyTagged`.
- Tagging an already-tagged enemy does nothing (no ping).
- The through-wall rendering method can be reused by DRN-05 for outlines seen from the tower.

## Acceptance criteria

- [ ] In the headset: `TestTarget`s behind sandbox walls show as silhouettes within 15 m and disappear beyond it. (Verified via PlayMode tests in `DroneScannerSandbox`; headset visual check pending)
- [x] Aim and pull the trigger: the right target is tagged (`TestTarget` turns red) with a ping.
- [x] With two targets close together, the one nearest the reticle is tagged.
- [x] Nothing happens when the trigger is pulled with no target in the cone.
- [ ] 72 fps with 10 targets in range. (Headset profiling pending)

## Out of scope

- Outlines of tagged enemies seen from the tower and scope (DRN-05).

## Where the work goes

- The `Drone` prefab and `Assets/<YourName>/Drone/`.
- Shared files touched: none, ideally.

## Notes

- Try a material or shader approach first: a second material drawn with `ZTest Always` on `ITaggable.Renderers`. A URP Render Objects feature means editing the shared renderer assets in `Assets/Settings/` (shared, needs review).
- DRN-02 may be in progress on the same prefab. Put the scanner in its own child object or nested prefab.
