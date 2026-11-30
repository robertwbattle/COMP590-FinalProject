---
id: ENM-01
title: "Enemy prefab: hit zones, health, death, tags"
status: Done
assignee: Amit
priority: P0
size: M
track: Enemies
blocked_by: [FND-02]
scene_lock: false
---

# ENM-01: Enemy prefab: hit zones, health, death, tags

## Goal

An enemy that can be shot, tagged, and killed, and that tells the rest of the game when that happens. Movement comes in ENM-02.

## Requirements

- `Enemy` prefab with a placeholder look: capsule body and a sphere head in a contrasting color, on the `Enemy` layer.
- `HitZone` on the body and head colliders.
- Implements `IDamageable`:
  - 100 health; head hits do ×2 damage (both values in the Inspector).
  - Hits after death are ignored.
- Implements `ITaggable`:
  - `Tag()` sets `IsTagged` and raises `EnemyTagged` once.
  - `Renderers` lists every renderer the outline system should draw.
- Implements `IEnemyInfo`. `Velocity` is zero and `IsOnStairs` false until ENM-02. `IsFlanker` is settable by whoever spawns it.
- On spawn: register in `ActiveEnemies` and raise `EnemySpawned`.
- On death:
  - Raise `EnemyKilled` once, with weapon, headshot, through-wall, was-tagged, flanker, and position.
  - Unregister from `ActiveEnemies`.
  - Play a placeholder death (fall over or sink) for about 1 s, then remove the enemy.
- A sandbox scene with a few enemies and a simple click-to-shoot debug shooter (mouse ray in the Game view), so this can be tested without the rifle.

## Acceptance criteria

- [x] A body hit for 100 kills. A head hit for 50 kills. A body hit for 50 doesn't.
- [x] `EnemyKilled` fires exactly once per death, with the right values for weapon, headshot, through-wall, was-tagged, and flanker.
- [x] `Tag()` fires `EnemyTagged` once; a second call does nothing.
- [x] The `ActiveEnemies` count goes up on spawn and down on death.
- [x] The damage cases are covered by a PlayMode test, or by written manual test steps in the PR.

## Out of scope

- Movement and stairs (ENM-02).
- Outlines and scanner visuals (DRN-04, DRN-05). The enemy only stores tag state.
- Sounds (AUD-01) and the real model (ENM-05).

## Where the work goes

- `Assets/<YourName>/Enemies/Prefabs/Enemy.prefab`, scripts, and a sandbox scene.
- Shared files touched: none.

## Notes

- Use `TestTarget` from FND-02 as a reference. The real enemy should behave the same way toward the other systems.
- Implemented in `Assets/Amit/Enemies/` (`Enemy.prefab`, `EnemyController`, `DebugMouseShooter`, `EnemySandbox.unity`, `BuildEnemyPrefab`, and 4 passing PlayMode tests in `EnemyPrefabPlayModeTests.cs`).
