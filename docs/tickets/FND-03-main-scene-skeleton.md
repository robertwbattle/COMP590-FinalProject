---
id: FND-03
title: Main scene skeleton with the player rig
status: In Progress
assignee: Amit
priority: P0
size: S
track: Foundation
blocked_by: [FND-01, FND-02]
scene_lock: true
---

# FND-03: Main scene skeleton with the player rig

## Goal

Create the one shared game scene, `Assets/Scenes/Main.unity`, with the player rig in it, so integration tickets have somewhere to put things.

## Requirements

- Create `Assets/Scenes/Main.unity` and make it scene 0 in the build list. Leave `SampleScene.unity` in the project but take it out of the build list.
- Add `PlayerRigRefs` (from FND-02) to the `PlayerRig` prefab and fill in `Root`, `Head`, `LeftHand`, `RightHand`. The prefab is FND-01's, so check with whoever did FND-01.
- Put `PlayerRig` on the `Player` layer, including hands and controllers.
- Place a `PlayerRig` instance in the scene on a temporary platform about 15 m up (SCN-01 replaces it with the real nest).
- Empty organizer objects at the root: `World`, `Systems`, `UI`.

## Acceptance criteria

- [ ] `Main.unity` is scene 0. Build And Run launches straight into it on a Quest.
- [ ] Standing on the platform in the headset feels like standing about 15 m up, at real height.
- [ ] `PlayerRigRefs` has every field filled in on the prefab.
- [ ] `git diff --stat` shows only `Main.unity`, its `.meta`, `ProjectSettings/EditorBuildSettings.asset`, and the `PlayerRig` prefab.
- [ ] Merged the same day it was claimed (scene lock).

## Out of scope

- The town (WLD-01 builds it, SCN-01 adds it).
- Lighting (WLD-03).

## Where the work goes

- `Assets/Scenes/Main.unity`
- `PlayerRig` prefab in FND-01's folder.
- Shared files touched: `Assets/Scenes/`, `ProjectSettings/EditorBuildSettings.asset` (needs teammate review).

## Notes

- Scene lock: no other scene-lock ticket can be in progress. Do it in one sitting.
