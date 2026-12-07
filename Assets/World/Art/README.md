# Abandoned town art

The `Town` prefab holds `Prefabs/AbandonedTownArt.prefab`: weathered masonry facades, exposed brick, boarded windows, clocks on three tower faces, facade rubble, and two damaged wagons. Stone buildings use chamfered meshes and shallow pitched roofs. The thin wooden panels and gameplay colliders sit underneath the art.

The art is render-only. It is combined into regional meshes by material, with secondary lightmap UVs. Window boards on masonry are decorative: the solid stone behind them still blocks bullets. The covered routes keep their thin planks and penetration markers.

## Rebuilding

`Scenes/AbandonedTownSandbox.unity` shows the art from a nest camera under neutral preview lighting. **BlindSpot > World > Build Abandoned Town Art** regenerates the art, updates the `Town` prefab, and rebakes its NavMesh into `Navigation/TownArt_NavMesh.asset`. It keeps the GUIDs of existing generated assets and refuses to save `Town` if colliders, wood penetration markers, anchors, spawn markers, or bounds would change.

EditMode tests check paths from every spawn, collision and rendered-mesh sightlines, wood markers, map bounds, lightmap UVs, and mesh and material budgets.
