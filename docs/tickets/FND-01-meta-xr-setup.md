---
id: FND-01
title: Meta XR SDK setup, Quest build, and player rig
status: In progress
assignee: Amit Khanal
priority: P0
size: L
track: Foundation
blocked_by: []
scene_lock: false
---

# FND-01: Meta XR SDK setup, Quest build, and player rig

## Goal

The project builds and runs on a Meta Quest with the Meta XR SDK, and there is a `PlayerRig` prefab everyone can drop into their sandbox scenes. Almost every VR ticket waits on this one, so do it first.

## Requirements

- Install the Meta XR SDK packages that work with Unity 6000.5.9f1, all in one go:
  - Meta XR Core SDK
  - Meta XR Interaction SDK (grab, two-hand grab, ray, poke)
  - Meta XR Audio SDK (spatializer for 3D sound)
  Use Meta's recommended install method and pin the versions. The All-in-One package is fine if it's simpler.
- Run Meta's Project Setup Tool and apply the fixes it recommends for Android and Quest.
- Android build settings for Quest: ARM64, IL2CPP, the minimum API level Meta requires, ASTC textures. The Android quality level uses the existing `Mobile_RPAsset`.
- Set the project's audio spatializer to the Meta XR Audio SDK spatializer.
- `PlayerRig` prefab:
  - Meta camera rig with head tracking and both controllers (controller models visible).
  - Interaction SDK interactors on both hands: grab, ray (with trigger to select), and poke.
  - Floor-level tracking origin, so the player's real height is used.
- Sandbox scene `XR_Smoke` in your folder: the rig, a floor, a grabbable cube, and a world-space UI button that logs when pressed.
- Write `docs/XR_SETUP.md`:
  - How to put a Quest in developer mode and Build And Run from macOS and from Windows.
  - Using Quest Link with Play Mode on Windows (Link doesn't work on macOS).
  - Optional: how to connect the Meta XR Simulator for quick Editor checks.

## Acceptance criteria

- [ ] On a fresh clone (after `git lfs install`), the project opens in Unity 6000.5.9f1 with no package or compile errors.
- [ ] Build And Run of `XR_Smoke` installs and launches on a Quest.
- [ ] Head tracking works, and both controllers are visible and tracked.
- [ ] The cube can be grabbed with either hand.
- [ ] The UI button works with the ray (point + trigger) and with poke, from either hand.
- [ ] `XR_Smoke` holds the headset's refresh rate (72 fps) according to the Meta performance overlay or OVR Metrics Tool.
- [ ] A second teammate pulled the branch and opened the project without errors.
- [ ] `docs/XR_SETUP.md` exists.
- [ ] Package and ProjectSettings changes are in their own commit. The PR lists every shared file changed and has a teammate's approval.

## Out of scope

- Shared contracts and `PlayerRigRefs` (FND-02, FND-03).
- The main scene (FND-03).
- Any game interaction: rifle, sidearm, drone.

## Where the work goes

- `Assets/<YourName>/Foundation/Prefabs/PlayerRig.prefab`
- `Assets/<YourName>/Foundation/Scenes/XR_Smoke.unity`
- `docs/XR_SETUP.md`
- Shared files touched: `Packages/manifest.json`, `Packages/packages-lock.json`, `ProjectSettings/*` (needs teammate review).

## Notes

- Before you start, check `git status` for package changes Unity made on its own (for example `com.unity.ai.assistant`) and don't commit them as part of this ticket.
- Meta's SDK may create assets under `Assets/Oculus/` or `Assets/Resources/`. Commit them with their `.meta` files, and mention them in the PR, since they're outside anyone's folder.
- Use the Unity Input System or `OVRInput`, whichever the Interaction SDK setup expects. Don't edit `Assets/InputSystem_Actions.inputactions` unless you need to; it's a shared file.
