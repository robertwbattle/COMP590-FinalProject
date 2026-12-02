---
id: ENM-05
title: Enemy model and animations
status: In progress
assignee: Jay Bhatta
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
- [x] Headshots register on the head of the animated model, also while it's climbing.
- [x] Tagged outlines still show on the new model.
- [ ] 72 fps with 15 enemies visible.
- [x] `CREDITS.md` updated.

## Out of scope

- New enemy types.

## Where the work goes

- The `Enemy` prefab and `Assets/<YourName>/Enemies/Art/`.
- Shared files touched: `CREDITS.md` (needs teammate review).

## Implementation — Jay, 2026-12-02

- Original Town Humanoid under `Assets/Jay/Enemies/Art/`: 750 triangles, 17 bones, two bone influences per vertex, one vertex-colour material, no texture files or external asset downloads.
- Native Idle, Walk and Death clips and a Generic Animator. Walk also plays on stairs; root motion is off, so EnemyNavigator remains in control of movement.
- Enemy prefab now nests the model under Visuals. Seven bone-attached hit zones cover the head, neck, torso and both thighs/shins. ITaggable.Renderers contains the actual SkinnedMeshRenderer.
- EnemyController optionally drives the Animator. Health, headshot multiplier, kill signals and one-second cleanup are unchanged; animated actors use skeletal death instead of the old placeholder root fall.
- ThroughWallHighlighter now supports skinned proxies sharing the source skeleton, preserving existing static target support. No per-frame CPU mesh bake is needed in production. Amit coordination was confirmed before work.
- Source prefab audit confirms NavMeshAgent and EnemyNavigator settings are unchanged. Main and shared settings were not edited.
- All 8 art Editor tests passed: rig/material budget, walking/stair-elevation head rays, changing and looping poses, death posture, animated outline pose matching, and static target compatibility.
- All 21 enemy Play Mode tests passed, including the existing enemy/navigation/waves/flanker suite and 3 new animation tests. Animated stair-climbing headshots, death cleanup and live outline deformation were verified.
- One additional Play Mode integration test passed: the existing TaggedEnemyOutliner shows the new model in tower mode, hides it in drone mode, restores it on return, and clears the outline on death. Total: 30 passing tests.
- Desktop testing temporarily bypassed XR initialization; its original value was restored and the settings asset remained byte-for-byte unchanged. Quest/simulator checks remain deferred as requested.
- `CREDITS.md` documents the original project art. No packages were installed or upgraded.

Still pending: teammate visual/changes review, headset animation/readability checks, and 72 fps with 15 enemies on Quest. These are not established by the Editor tests or the low triangle count, so the ticket remains In progress. The private review/navigation scene is `Assets/Jay/Enemies/Art/Scenes/EnemyArtSandbox.unity`.
