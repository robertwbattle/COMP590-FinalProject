# Enemy model and animations

`Prefabs/TownHumanoid.prefab` is the enemy model: a faceted humanoid in an olive jacket, dark trousers, and boots, with a face and short hair. It has 750 triangles, 17 bones, two bone influences per vertex, and one vertex-colour material. It uses no external models, textures, or animation downloads.

`Assets/Enemies/Prefabs/Enemy.prefab` holds the model under its `Visuals` object, alongside the NavMeshAgent, navigation, health, and scoring. Seven hit zones cover the head, neck, torso, thighs, and shins. They follow the animated bones on the Enemy layer.

## Animation and outlines

- Idle breathes. Walk alternates the arms and legs and is reused on the stairs. Navigation controls the enemy's position, with root motion off.
- `EnemyController` feeds movement speed into the Animator and starts Death on a lethal hit.
- `ITaggable.Renderers` returns the skinned renderer. The tag outline draws a skinned proxy that shares the model's mesh and skeleton.
- The vertex-colour shader uses URP lighting, fog, and single-pass stereo.

## Rebuilding

`Scenes/EnemyArtSandbox.unity` shows a standing preview model and spawns enemies on three routes in Play Mode. **BlindSpot > Enemies > Build Enemy Model and Animations** regenerates the mesh, avatar, clips, Animator, and nested model, then updates the Enemy prefab. It keeps the GUIDs of existing generated assets.

EditMode tests cover the mesh and rig budgets, hit zones, poses, and outline compatibility. PlayMode tests cover movement, stair headshots, death cleanup, and animated outlines.
