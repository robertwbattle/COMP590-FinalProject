---
id: WPN-02
title: Rifle scope
status: Done
assignee: Amit Khanal
priority: P0
size: M
track: Weapons
blocked_by: [WPN-01]
scene_lock: false
---

# WPN-02: Rifle scope

## Goal

A real magnified scope you look through to find and hit enemies across town, without dropping the Quest's frame rate.

## Requirements

- The scope lens shows a 4x magnified view from a camera lined up with the barrel, plus a crosshair reticle.
- The reticle center is exactly where the shot lands at 25, 75, and 150 m.
- The scope camera only renders while the rifle is held, to save frame time.
- Render texture resolution and update rate are configurable. Start at 1024 and every frame, and lower them if needed.
- The scope camera renders tagged-enemy outlines (DRN-05) the same way the main camera does. Don't cull the layers or features they use.
- Fallback if it costs too much: lower resolution or update rate.

## Acceptance criteria

- [ ] In the headset, a `TestTarget` at 150 m is clearly visible through the scope. *(Not verified on real headset/XR simulator; PlayMode test verified 4x optical FOV and >3.5% viewport height at 150 m.)*
- [x] The reticle center matches the hit point at 25, 75, and 150 m.
- [ ] 72 fps while aiming through the scope. *(Not profiled on Quest hardware; resolution and frame update interval are configurable with 1024 / every-frame defaults and MSAA/post-processing disabled on the scope camera.)*
- [x] The scope camera is off when the rifle isn't held (check in the Frame Debugger or profiler).

## Out of scope

- Outline rendering itself (DRN-05).
- Scope recoil (WPN-06).

## Where the work goes

- The `Rifle` prefab from WPN-01, and `Assets/<YourName>/Weapons/`.
- Shared files touched: none.

## Notes

- Avoid changing the shared URP assets in `Assets/Settings/`. If a render texture camera needs its own renderer settings, ask first.
- WPN-03 may be in progress on the same prefab. Put the scope in a nested prefab to keep the diffs apart.
- Implemented as nested prefab `Assets/Amit/Weapons/Prefabs/RifleScope.prefab` mounted under `Rifle/Pivot`. `ScopeCamera` is aligned directly on the `Muzzle` ray for zero parallax at all distances, uses `StereoTargetEyeMask.None`, and renders all layers except `Player` so DRN-05 outlines appear identically in the scope and main camera.
