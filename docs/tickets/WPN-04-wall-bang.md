---
id: WPN-04
title: Wall-bang penetration
status: In progress
assignee: Jay Bhatta
priority: P2
size: S
track: Weapons
blocked_by: [WPN-03]
scene_lock: false
---

# WPN-04: Wall-bang penetration

## Goal

Rifle shots go through thin walls, so tagged enemies hiding behind wood can still be shot, for a bonus.

## Requirements

- The rifle's hitscan passes through up to 2 colliders that have `PenetrableSurface`, and stops at any other collider.
- If the shot passed through at least one thin surface before hitting an enemy, set `HitInfo.ThroughWall = true`.
- Impact markers where the shot enters and leaves each thin wall.
- Tagging doesn't matter for penetration (it only affects what you can see).
- The sidearm doesn't penetrate.
- A sandbox with a wood wall, a double wood wall, a triple wood wall, and a stone wall, with `TestTarget`s behind each.

## Acceptance criteria

- [x] A target behind 1 or 2 wood walls is hit, and its kill reports `ThroughWall = true`. *(Verified through the real rifle Fire method and shared TestTarget kill event in Editor tests.)*
- [x] A target behind 3 wood walls is not hit. *(The third collider stops the shot; target remains alive.)*
- [x] A target behind stone is not hit. *(Verified with stone alone and wood followed by stone.)*
- [x] An untagged target behind wood can still be hit. *(Both one- and two-wall cases verified untagged; a tagged control also passes.)*
- [x] Normal shots in the open report `ThroughWall = false`. *(Verified from the actual kill payload.)*

## Out of scope

- Marking walls in the town (WLD-02).
- The wall-bang score bonus (GFL-02 already handles it).

## Where the work goes

- The `Rifle` prefab and `Assets/<YourName>/Weapons/`.
- Shared files touched: none.

## Notes

- P2: wall bangs are the first thing to cut if the team falls behind.


### Local implementation — 2026-12-01 (Jay)

- Working branch: `jb/WPN-04-wall-bang`, based on locally cached `origin/main` (`2ff6f25`). The user authorized this work after rifle ownership coordination was discussed. New code/assets/tests are in `Assets/Jay/Weapons/`; the existing rifle Fire method has a small integration change in `Assets/Amit/Weapons/Scripts/MountedRifle.cs`.
- `Scripts/RiflePenetration.cs`: collects and sorts hits by distance, passes through at most two directly marked `PenetrableSurface` colliders, and stops on any unmarked collider or a third marked collider. The hit buffer grows if full so dense scenes cannot silently lose their nearest blocker. Trigger behavior and the existing Player/Drone hit-mask exclusions are retained.
- `MountedRifle.Fire()` uses that trace and sets `HitInfo.ThroughWall` when at least one marked collider was traversed. Damage, head-zone handling, ammo/bolt logic, recoil, audio, haptics, and the Fired event continue through the existing rifle code. The Rifle prefab requires no serialized change. Sidearm code, the ImpactMarkers component, shared contracts, and scoring are unchanged.
- Entry and exit impacts use the rifle's existing marker pool. Exit points are found by casting backward against that specific collider from beyond its bounds, which also works for rotated/scaled panels. Zero-thickness, single-sided meshes use opposite normals at the entry point. Exits beyond the weapon range are not drawn. A third wooden wall receives only a stopping entry impact.
- `Scripts/BlindSpot.Weapons.asmref` compiles the new runtime helper into the existing Weapons assembly, using its established GUID. The existing assembly definition is unchanged; there is no new cross-system dependency.
- `Editor/WallBangSandboxAuthoring.cs`: **Blind Spot > Jay > Weapons > Create Wall Bang Sandbox (WPN-04)** creates `Assets/Jay/Weapons/Scenes/WallBangSandbox.unity`. It contains the existing Rifle and PlayerRig prefabs, five labeled target lanes, and reusable marked-wood/unmarked-stone panel prefabs under Jay's folder. All materials and effects reuse existing credited project assets; no new third-party content was added.
- Sandbox lane checks from the actual muzzle, using the saved scene's colliders: `01_OneWood_PASS` reaches its target after one marked collider; `02_TwoWood_PASS` after two; `03_ThreeWood_BLOCK` stops at `Wood_3`; `04_Stone_BLOCK` stops at `Stone_1`; `05_Open_PASS` reaches its target without penetration.
- `Tests/Editor/RiflePenetrationTests.cs`: **13/13 Editor tests passed**. They invoke the real rifle Fire method, initialize the real shared TestTarget in isolated preview scenes, and check actual kill payloads and impact positions/counts. Cases cover one/two wood walls, tagged/untagged targets, third-wall blocking, stone with/without earlier wood, open shots, rotated-wall entry/exit faces, tightly spaced walls, ignored layers/triggers, a saturated initial hit buffer, range limits, and the actual unchanged sidearm stopping at marked wood.
- Latest compilation passed with no new-code warnings/errors; current Editor Console check had zero errors. The initial test-setup lifecycle issue was corrected without suppressing assertions or changing shared target code. No tests rely on mocked rifle damage.
- Main, Town, other sandbox scenes, shared source/assets, package files, existing weapon prefabs, and teammate source materials are excluded from this change. Pre-existing local settings/deletions are preserved. No staging, commits, remote checks, pushes, or PRs were performed by the assistant.

### Remaining verification / integration

- The implementation and Editor regression checks are complete. Ticket remains **In progress** because simulator/headset interaction and visual acceptance are deferred at the user's request. Check real grabbing/firing, scope alignment through marked walls, impact visibility on both faces, and normal gun handling in that pass.
- WLD-02 and WLD-03 are on separate branches. Merge the coordinated WLD-02 marker changes before testing full-town wall bangs, and include WLD-03's lighting when validating the combined game. This independent sandbox supplies its own marked panels.
- Before the user pushes, synchronize with the team's current main and check the ticket claim against active PRs. The user handles commits, pushes, PRs, and owner review of the rifle integration.
