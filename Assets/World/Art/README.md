# WLD-04 — Abandoned town art

The Town prefab now references `Prefabs/AbandonedTownArt.prefab`: weathered masonry facades, exposed brick, boarded windows, clocks on three tower faces, facade debris, and two damaged wagons. Stone buildings use chamfered meshes and shallow pitched roofs. The original silhouettes, thin wooden panels, and gameplay collider objects remain in place.

Open `Scenes/AbandonedTownSandbox.unity` to inspect it. The sandbox has a nest camera and neutral preview lighting, with no XR rig. The menu **Blind Spot > Jay > World > Open Abandoned Town Sandbox (WLD-04)** recreates the sandbox; save any scene edits first. Its lighting is for inspection, independent of WLD-03.

## Rebuilding

**Blind Spot > Jay > World > Build Abandoned Town Art (WLD-04)** regenerates the art, updates the Town prefab, and rebakes its collider-based NavMesh into `Navigation/TownArt_NavMesh.asset`. It updates existing generated assets in place, preserving GUIDs. The authoring tool refuses to save Town if colliders, wood penetration tags, anchors, spawn markers, or bounds change.

Art is render-only, combined into regional meshes by material, with secondary lightmap UVs. Window boards on masonry are decorative: the underlying solid stone still blocks bullets. The WLD-02 covered routes retain their thin planks and penetration tags. There are no added runtime scripts, physics obstacles, lights, or third-party downloads.

## Integration and validation

- This local branch is based on `jb/WLD-02-thin-surfaces` so the thin-wall work is preserved. Integrate WLD-02 first; coordinate the Town prefab with Amit.
- `CREDITS.md` records original procedural art and the already-credited CC0 textures/props reused here. It needs teammate review.
- Editor tests check paths from all five spawns, collision and rendered-mesh sightlines, wood tags, map bounds, lightmap UVs, and mesh/material budgets.
- Lighting is outside WLD-04. After integrating the Town prefab with WLD-03, rebake the shared scene's lighting. Do not run the old greybox builder over the finished prefab.
- Quest performance at the nest and in the drone still needs device verification. An Editor screenshot or triangle count cannot verify 72 fps.
