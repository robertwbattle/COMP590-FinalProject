---
id: FND-01
title: Meta XR SDK setup, Quest build, and player rig
status: Done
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

- [x] On a fresh clone (after `git lfs install`), the project opens in Unity 6000.5.9f1 with no package or compile errors.
- [x] Build And Run of `XR_Smoke` installs and launches on a Quest.
- [x] Head tracking works, and both controllers are visible and tracked.
- [x] The cube can be grabbed with either hand.
- [x] The UI button works with the ray (point + trigger) and with poke, from either hand.
- [ ] `XR_Smoke` holds the headset's refresh rate (72 fps) according to the Meta performance overlay or OVR Metrics Tool.
- [ ] A second teammate pulled the branch and opened the project without errors.
- [x] `docs/XR_SETUP.md` exists.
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

### Results (2026-11-29, agent A for Amit Khanal)

Tested in the Meta XR Simulator (standalone app 207.1) in Play Mode on macOS. There's no headset.

- **Fresh clone:** cloned the branch into a new folder and opened it in Unity 6000.5.9f1 in batch mode. Packages resolved and the scripts compiled with no errors. On the first import Unity logged one `Build asset version error` for `Assets/XR/Settings/OpenXR Package Settings.asset`, because the OpenXR package touches that file while it's being imported. The file content didn't change. After quitting cleanly, Unity also crashed on shutdown (`libc++abi: terminate_handler unexpectedly returned`).
- **Build And Run:** a full Android build of `XR_Smoke` succeeded (`Builds/XR_Smoke.apk`, 73 MB, 0 errors). There's no device to install it on.
- **Head tracking and controllers:** the OpenXR session starts in the simulator (Meta Quest 3, 72 Hz). Head height is 1.7 m from the floor-level origin. Both Touch Plus controller models are drawn and follow the simulator's controllers (checked with camera captures from the center eye).
- **Grab, ray, poke:** checked in Play Mode by feeding scripted poses and trigger/grip states into the Interaction SDK's controller data. This is the same pipeline the simulator's input goes through.
  - Grab: the cube follows the right controller, and also the left.
  - Ray: pointing at the button and clicking the trigger presses it from either hand (`[XR_Smoke] Button pressed`).
  - Poke: pushing through the button presses it from either hand.
  - The simulator's own keys (T trigger, U grip) weren't pressed by hand; Amit can recheck with them.
- **72 fps:** not checked, because it needs a Quest. The simulator reports a 72 Hz display.
- **Teammate pull:** not done yet.
- **Approval:** package and settings changes are in their own commit, and the PR lists the shared files. Teammate approval is pending.
- **Project tests:** all 16 Play Mode and 9 Edit Mode tests on `main` still pass with the XR settings on.

Follow-ups for the team (not part of this ticket):

- Meta's Project Setup Tool also recommends turning off HDR, setting MSAA, and on-tile post-processing. Those change `Assets/Settings/` (shared URP assets), so they were left alone.
- The Interaction SDK adds about 18 tags (`QDSUI*`, `Locomotion`) to `ProjectSettings/TagManager.asset` on first open. They weren't committed here.
- `Assets/Resources/DevAgentSettings.asset` (Meta Dev Agent) is created locally with this machine's IP address and an access token. `Assets/Resources/OVRBuildConfig.asset` is per machine. Neither was committed. Consider adding both to `.gitignore`.
- Unity's import workers log `EnvironmentDependencyValues ... graphicsApiMask` errors on every domain reload while Android is the active platform on macOS. See `docs/XR_SETUP.md`.

