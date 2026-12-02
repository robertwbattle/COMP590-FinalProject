---
id: WLD-02
title: Mark thin surfaces for wall bangs
status: In progress
assignee: Jay Bhatta
priority: P2
size: S
track: World
blocked_by: [WLD-01]
scene_lock: false
---

# WLD-02: Mark thin surfaces for wall bangs

## Goal

Rifle shots can go through wood walls, doors, and fences (WPN-04). This ticket marks those surfaces in the town and makes sure there are good wall-bang spots.

## Requirements

- Add `PenetrableSurface` to every wood wall, door, and fence collider in `Town`. Stone and concrete stay unmarked.
- Each covered route has at least one stretch where a wood wall sits between the enemy and the nest, so a tagged enemy can be shot through it.
- The wood material reads as thin and breakable from the nest (planks, gaps), not just as a different color.

## Acceptance criteria

- [x] Every wood surface on the routes has `PenetrableSurface`; no stone surface has it. *(66 thin wooden wall/fence/post colliders marked; all 37 stone colliders and the six structural stair pieces remain unmarked.)*
- [ ] Standing at the nest, a teammate can point out at least one wall-bang spot on each covered route.
- [x] Checked together with WPN-04 (or with a test raycast) in the town sandbox: a shot through a marked wall reaches a `TestTarget` behind it. *(Seven Editor raycast regression cases passed using the actual Town prefab and shared TestTarget in isolated physics preview scenes.)*

## Out of scope

- How bullets go through walls (WPN-04).

## Where the work goes

- The `Town` prefab from WLD-01. Check with its creator if that's someone else.
- Shared files touched: none.

## Notes

- P2: wall bangs are the first thing to cut if the team falls behind.


### Local implementation — 2026-12-01 (Jay)

- The user confirmed coordination with Amit for the Town prefab edits. Working branch: `jb/WLD-02-thin-surfaces`, created from the locally cached `origin/main` (`2ff6f25`). GitHub synchronization, claims, commits, pushes, and PRs remain the user's responsibility. This branch contains no WLD-03 lighting changes.
- Added `PenetrableSurface` directly to 66 existing collider GameObjects: 58 wood wall sections, four fences, and four arcade posts. Marker lookup works directly on the raycast collider; no parent-wide markers allow stone to inherit penetration. The current town has open doorways, not additional wooden door colliders.
- Replaced the visual meshes/material on 62 wall/fence panels with closed horizontal planks separated by 2.5 cm visual gaps. Existing colliders still cover the original surfaces, so the gaps do not create new gameplay openings. The four arcade posts retain their beam visuals. Generated meshes and the material are under `Assets/Jay/World/`; the material reuses the already-credited wood textures and introduces no new external asset source.
- The entire Town still has 136 colliders. Before/after comparison confirmed identical collider types, transforms, centers, sizes, layers, enabled/trigger flags, and physics-material references. All routes, anchors, hierarchy transforms, and existing NavMesh data remain in place. No NavMesh rebake is required for these visual-only mesh changes.
- Added lightmap UVs to every generated panel mesh. The 62 panels total 7,920 triangles, and the Town uses six distinct materials. After this prefab change and WLD-03 are combined, rebake Main's lighting to include the changed visual geometry. WLD-02 does not modify `Assets/Scenes/Main.unity` or its lighting data.
- `Assets/Jay/World/Editor/ThinSurfaceAuthoring.cs`: **Blind Spot > Jay > World > Configure Thin Surfaces (WLD-02)** reapplies markers/visuals to the coordinated Town prefab; **Create Thin Surfaces Sandbox (WLD-02)** creates the sandbox under Jay's folder. Run in Edit Mode with current scene edits saved.
- Sandbox: `Assets/Jay/World/Scenes/ThinSurfacesSandbox.unity`. Its camera starts at the nest eye. Under `WallBangCases`, `West_OneWoodWall` is at `(-39, 0, 44)` and `East_OneWoodWall` at `(39, 0, 44)`. Each shot from `TowerAnchors.Nest + (0, 1.6, 0)` toward the target's body at Y=1.2 crosses exactly one marked wall. `StoneControl_ParapetBlocksShot` at `(-39, 0, 20)` is correctly blocked by `Parapet_Front`.
- Tests: `Assets/Jay/World/Tests/Editor/ThinSurfaceRaycastTests.cs`. All seven Editor tests passed: one wall-bang target on each covered route, all four fences, and a stone-blocking control. The test helper traverses markers only for verification; it does not implement rifle penetration or weapon damage. WPN-04 remains separate.
- Reviewed camera renders from the nest and a closer wall view. Compilation passed with zero warnings/errors. Original teammate source material changes automatically saved by Unity are excluded from this ticket.

### Remaining acceptance

- The teammate visual check from the nest is still unticked. Use the two named sandbox targets to identify the west/east wall-bang spots; confirm the planks read as thin wood in the intended gameplay view.
- Simulator/headset visual verification is deferred at the user's request. Ticket remains **In progress** rather than claiming those checks were performed.
- Before the user pushes, synchronize this branch with the team's current main and check nobody else claimed WLD-02; no remote checks were performed by the assistant.
