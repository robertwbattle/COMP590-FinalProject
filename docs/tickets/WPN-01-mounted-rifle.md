---
id: WPN-01
title: "Mounted rifle: two-hand grab, bipod pivot, firing"
status: In progress
assignee: Amit Khanal
priority: P0
size: M
track: Weapons
blocked_by: [FND-01, FND-02]
scene_lock: false
---

# WPN-01: Mounted rifle: two-hand grab, bipod pivot, firing

## Goal

A rifle on a bipod that you hold with both hands, aim across the town, and fire at enemies.

## Requirements

- `Rifle` prefab with a bipod base. It pivots around the bipod point:
  - 60° left and right of its forward direction.
  - From 30° down to 10° up.
  - It can never point behind the player.
- Grab with both hands using the Interaction SDK: one hand on the grip, one on the fore-end. Aiming feels steady, not floaty.
- When released, it stays where it was left.
- Firing:
  - Pull the index trigger of the hand on the grip.
  - Only fires while the grip hand is holding it.
  - Hitscan from the muzzle along the barrel, 300 m range, ignoring the `Player` and `Drone` layers.
  - If the ray hits a `HitZone`, call `IDamageable.TakeHit` with `HitInfo { Weapon = Rifle, Damage = 100, ... }` and the zone. Anything else gets an impact marker.
- A 1 s cooldown between shots for now (WPN-03 replaces it with the bolt).
- Placeholder muzzle flash and shot sound.
- A sandbox with a mock ledge and `TestTarget`s at 25, 75, and 150 m.

## Acceptance criteria

- [ ] In the headset: grab with both hands and aim smoothly within the limits. You can't aim behind you.
- [ ] Hitting `TestTarget`'s body and head registers the right zone. Walls show impact markers.
- [ ] Shots never hit the player's own hands or the rifle itself.
- [ ] Letting go leaves the rifle resting without jitter or drift.
- [ ] 72 fps in the sandbox.

## Out of scope

- Scope (WPN-02), magazine and bolt (WPN-03), wall bangs (WPN-04), recoil and haptics (WPN-06).
- Placing it in the main scene (SCN-02).

## Where the work goes

- `Assets/<YourName>/Weapons/Prefabs/Rifle.prefab`, scripts, and a sandbox scene.
- Shared files touched: none.

## Notes

- Fire from the muzzle along the barrel, not from the head. The scope (WPN-02) lines up with the barrel.
- Put the rifle's own colliders on the `Player` layer so its shots ignore them.
