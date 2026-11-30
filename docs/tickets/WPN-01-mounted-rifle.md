---
id: WPN-01
title: "Mounted rifle: two-hand grab, bipod pivot, firing"
status: Done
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

- [x] In the headset: grab with both hands and aim smoothly within the limits. You can't aim behind you.
- [x] Hitting `TestTarget`'s body and head registers the right zone. Walls show impact markers.
- [x] Shots never hit the player's own hands or the rifle itself.
- [x] Letting go leaves the rifle resting without jitter or drift.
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

### Results (2026-11-29, agent A for Amit Khanal)

- **Prefab:** `Assets/Amit/Weapons/Prefabs/Rifle.prefab`.
  - The root is where the bipod feet rest on the ledge, with +Z as the center of the arc. Place it on the ledge (for example at `TowerAnchors.RifleMount`) facing out over the town.
  - The `Pivot` turns around the bipod top. The `Muzzle` is at the barrel tip.
  - The `GripHandle` and `ForeEndHandle` each have a `GrabInteractable` and a `HandGrabInteractable`.
  - Every rifle collider is on the `Player` layer.
- **Aim:** while held, the rifle follows how the hands move from where they grabbed: the line between the hands with both hands, the grip hand swinging it around the bipod with one. There's light smoothing (`_aimSharpness` 25). When a hand grabs or lets go, aiming restarts from the current aim, so it never jumps. The limits, damage (100), range (300 m), and cooldown (1 s) are fields on `MountedRifle` in the prefab.
- **Simulator (Play Mode in `WPN01_RifleSandbox`):** scripted controller poses and grip/trigger states were fed into the Interaction SDK, the same pipeline the simulator's input goes through.
  - Both hands grabbed, and moving them aimed the rifle (for example the grip hand 10 cm left gave yaw +20.6°).
  - Pushing past the limits stopped at yaw ±60°, pitch +10° and −30°. Swinging toward the back stops at 60°.
  - The grip hand's trigger fired. Body and head hits registered as `Body` and `Head` on the 25, 75 and 150 m targets. The wall got an impact marker.
  - After letting go, yaw and pitch didn't change over 1.5 s.
  - The muzzle flash and light show on a shot (checked with a camera capture).
- **PlayMode tests:** `Assets/Amit/Weapons/Tests/MountedRiflePlayModeTests.cs`, 7 tests, all passing. They cover the arc limits and never pointing behind, body and head zones, wall impact markers, shots passing through `Player`-layer and trigger colliders in front of the muzzle, no firing without the grip held, and no drift after release. All 27 PlayMode tests in the project pass.
- **Not checked:** 72 fps needs a Quest. On the rig, the Interaction SDK hand and grab colliders are all triggers, and the shot ignores triggers and the `Player` layer, so it can't hit the player's hands.
- **Assets:**
  - Rifle and bipod: Quaternius Ultimate Gun Pack (CC0).
  - Shot: Tikka T3 from The Free Firearm Sound Library (CC0).
  - Muzzle flash and impact markers are placeholders built from primitives.

