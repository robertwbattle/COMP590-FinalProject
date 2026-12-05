---
id: WLD-03
title: Dusk lighting for the main scene
status: Done
assignee: Jay Bhatta
priority: P1
size: M
track: World
blocked_by: [SCN-01]
scene_lock: true
---

# WLD-03: Dusk lighting for the main scene

## Goal

A dusk-lit abandoned town that feels tense and still runs at full frame rate on Quest. Lighting is stored with the scene, so this is a scene-lock ticket.

## Requirements

- Low, warm sun and a dusk sky; light fog for depth.
- Baked lighting for the static town, plus light probes so moving enemies are lit correctly.
- Quest-friendly: no realtime shadows (or one cheap shadow if it fits the frame budget), no expensive post-processing.
- Enemies in the open are still easy to spot through the scope at 150 m.
- Tagged-enemy outlines (DRN-05) and the drone feed still read clearly.

## Acceptance criteria

- [ ] On a Quest, the town reads as dusk. *(Headset check pending (Amit): Editor renders on `main` confirm warm low-sun dusk lighting at the nest and drone height with `DuskSkybox` and 100–420 m linear fog; final Quest display check pending.)*
- [ ] 72 fps at the nest and while flying the drone. *(Headset check pending (Amit): physical Quest 72 fps profiling pending; directional sun is baked-only with no realtime shadows and no post-processing.)*
- [x] A `TestTarget` or enemy at 150 m in the open is easy to see through the scope. *(Verified on `main` via `ScopeCamera` 5.655° FOV renders for an open-street `TestTarget` at 44.4 m and an open-ground enemy at 150.9 m; tagged outlines and the DRN-06 drone feed also remain readable.)*
- [x] Lightmaps are tracked by Git LFS where `.gitattributes` says they should be (`git lfs ls-files`). *(Verified `Lightmap-0_comp_light.exr`, `Lightmap-1_comp_light.exr`, and `ReflectionProbe-0.exr` under `Assets/Scenes/Main/` in `git lfs ls-files`.)*
- [x] `git diff --stat` shows only the scene, its lighting data, and files in your folder. *(WLD-03 changes only, plus this ticket update; pre-existing local changes were preserved.)*
- [ ] Merged the same day it was claimed (scene lock). *(Historical: claimed 2026-12-01; merged in PR #37 and rebaked in PR #42 on 2026-12-04; close-out ticket update completed separately.)*

## Out of scope

- Replacing greybox art (WLD-04).
- Changing the shared URP assets in `Assets/Settings/`. If you really need to, that's a shared-file change with a review.

## Where the work goes

- `Assets/Scenes/Main.unity` and its lighting data, plus a skybox/material in `Assets/<YourName>/World/`.
- Shared files touched: `Assets/Scenes/` (needs teammate review).

## Notes

- Bake again after WLD-04 replaces the art. Write a follow-up ticket for that if needed.


### Local implementation — 2026-12-01 (Jay)

- Working branch: `jb/WLD-03-dusk-lighting`. Local edits only: no staging, commits, fetches, pushes, or PRs. The user handles GitHub. Ticket remains **In progress** until the pending checks and team review are complete; this shared scene must stay locked while work is in progress.
- `Main.unity`: baked warm directional sun at 9 degrees elevation, cool ambient fill, linear fog from 100 to 420 m. Fog blends approximately 15.6% at 150 m. Sun shadows are baked; the sun adds no realtime lighting/shadow pass. No post-processing, shared URP settings, build scene list, or teammate source prefabs were changed.
- `Assets/Jay/World/`: stereo-compatible gradient sky shader and sky material, compressed non-directional bake settings (4 texels/m, maximum atlas size 1024), and an Editor setup tool. Use **Blind Spot > Jay > World > Configure Main Dusk Lighting** with Main active in Edit Mode. This saves Main, reapplies scene overrides, and rebuilds probe placement; it does not start a bake. Then use **Window > Rendering > Lighting > Generate Lighting** to bake. Coordinate the scene lock before rerunning.
- Enabled Contribute GI and lightmap receiving on all 163 town renderers as scene overrides; all 163 now have baked lightmap assignments. Added 878 light probes over town surfaces, covered interiors, nest, landings, and each stair flight.
- Final bake with downloaded models succeeded in 30.710 s: four lightmaps (one 1024x1024, three 256x256), reflection data, and 878 baked probes under `Assets/Scenes/Main/`.
- Editor tool compilation passed with zero warnings/errors. Sky shader is supported and has no compiler messages. Final Editor Console check had zero current errors and no compilation failure.
- Reviewed editor camera renders at the nest and drone height. Also rendered a temporary enemy exactly 150 m away with the existing scope's 5.654966-degree field of view, plus its existing tagged silhouette. The 150 m target was outside the current town bounds; this is a limited visual check, not scope interaction or headset acceptance. Temporary cameras/enemies were removed. Main is saved and open; Scene Lighting is enabled for review.
- Unity automatically saved unrelated materials and URP asset upgrades; those changes were backed up outside the repository and restored. Existing local deletions/settings changes present before WLD-03 were left alone.

### Resolved checkout issue

- The user installed Git LFS 3.8.1 and downloaded the repository's LFS content. A local scan of the FBX, PNG, and EXR files found zero remaining pointer files; Unity reports zero missing town meshes. The original 32 missing model renderers are recovered.
- The recovered palette-mapped models had no secondary lightmap UVs. The setup tool now generates 11 unwrapped mesh copies under `Assets/Jay/World/Lighting/Meshes/` and assigns them to the 32 corresponding scene renderers. Existing model files, their import settings, and teammate source prefabs are unchanged. These are derived from the Kenney Fantasy Town Kit already credited in `CREDITS.md`; no new external asset source was added.
- After the final bake, all 163 town renderers have valid meshes, secondary UVs, and lightmap assignments. The final sky shader is supported with no compiler messages. Main is saved and open.

### Pending / blockers

- **LFS tracking:** Git LFS now works, and `git check-attr filter` reports `lfs` for generated lightmaps/reflection EXRs. The generated files remain untracked because the user handles staging/committing. Check `git lfs ls-files` after staging them before checking the LFS acceptance box.
- **Simulator / headset verification:** Meta XR Simulator was not found by the SDK's default-location/Spotlight detection routes on this Mac, so no simulator Play Mode verification was claimed. No Quest device or 72 fps measurement was verified. Keep dusk appearance, 72 fps at nest/in drone, 150 m scope readability, and live tagged-outline/drone readability checks pending until tested in the appropriate environment.
- The same-day merge checkbox remains unticked. The user handles the draft claim, teammate review for `Main.unity` and lighting data, and merge.

### Close-out — 2026-12-05 (Amit's builder)

- Amit's builder closed out this ticket on `main` (`1cbeb34`) after PR #37 and the PR #42 lightmap rebake were merged, releasing the `Main.unity` scene lock.
- Verified on `main` without modifying `Main.unity` or lighting data:
  - Dusk lighting at the nest (`nest_dusk` mean luma `44.3`, baked 9° sun, `DuskSkybox`, linear fog `100–420 m`) and from the drone (`mean luma 53.0`).
  - Tagged enemy silhouette (`DroneHeatSilhouetteMat`) and DRN-06 drone feed readability (`drone_dusk_off` `53.0` → `drone_dusk_feed` `51.8`, tagged silhouette peak `174.3` over `30.9` street).
  - Scope visibility (`ScopeCamera` `5.655°` FOV) at the far open street (`44.4 m`, center `103.7` vs ring `65.2`) and at `150.9 m` in the open (`center 24.0` vs `ring 50.9` horizon contrast).
  - `git lfs ls-files` tracks `Assets/Scenes/Main/Lightmap-0_comp_light.exr`, `Assets/Scenes/Main/Lightmap-1_comp_light.exr`, and `Assets/Scenes/Main/ReflectionProbe-0.exr`.
- Headset check pending (Amit): on-Quest dusk visual appearance and 72 fps measurement at the nest and while flying the drone.
