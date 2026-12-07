# ENM-05 — Enemy model and animations

`Prefabs/TownHumanoid.prefab` is original project art: a faceted humanoid in an olive jacket, dark trousers and boots, with a face and short hair. It has 750 triangles, 17 bones, two bone influences per vertex, and one vertex-colour material. No external models, textures, animation downloads, packages, or runtime art-generation scripts are required.

The original `Assets/Amit/Enemies/Prefabs/Enemy.prefab` references the model under its existing `Visuals` object. Its NavMeshAgent, navigation settings, health, scoring signals and one-second death lifetime are retained. Seven hit zones cover the head, neck, torso, thighs and shins; they follow the animated bones on the Enemy layer.

## Animation and outlines

- Idle breathes; Walk alternates the arms and legs. Walking is reused on stairs. Navigation remains responsible for the actor's position: root motion is disabled.
- `EnemyController` feeds movement speed into the Animator and starts Death on a lethal hit. The skeletal fall replaces the old placeholder rotation for animated actors; actors without an Animator retain the old effect.
- `ITaggable.Renderers` contains the actual skinned renderer. The scanner/tag outline helper now also makes skinned proxies sharing its mesh and skeleton. It does not bake a replacement mesh every frame. Existing static mesh targets remain supported.
- The vertex-colour shader uses URP lighting, fog and stereo macros. Headset appearance and device performance still need verification.

## Review and rebuild

Open `Scenes/EnemyArtSandbox.unity`, or use **Blind Spot > Jay > Enemies > Open Enemy Art Sandbox (ENM-05)**. A standing ModelPreview is selected for close inspection. The scene also copies the existing navigation sandbox: Play spawns enemies on three routes; its existing controls can spawn five stair climbers or shoot enemies. It has no XR rig. For 15 actors, press Spawn 5 Climbers three times; this is a load inspection, not proof of 72 fps on Quest.

**Blind Spot > Jay > Enemies > Build Enemy Model and Animations (ENM-05)** regenerates the mesh, avatar, clips, Animator and nested model, then updates the original Enemy prefab. Existing generated asset GUIDs are preserved. Do not run the old placeholder enemy builder over the finished prefab.

The Editor tests cover mesh/rig budgets, bone-attached raycast hit zones, changing/looping poses, death posture, and skinned/static outline compatibility. Play Mode tests cover live movement/idle/re-enable, stair headshots, death cleanup, and animated outlines. Headset checks and 15-enemy Quest performance remain deferred.

`CREDITS.md` records the original art. The Enemy prefab and small companion changes to Amit's controller, outline helper and placeholder-specific test assertion need teammate review. Main and shared project settings are outside this ticket.
