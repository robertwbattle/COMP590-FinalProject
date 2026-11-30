---
id: WPN-05
title: "Sidearm: holster, draw, fire, reload"
status: Done
assignee: Amit Khanal
priority: P1
size: M
track: Weapons
blocked_by: [FND-03]
scene_lock: false
---

# WPN-05: Sidearm: holster, draw, fire, reload

## Goal

A pistol on your hip for the moment an enemy comes up the stairs behind you.

## Requirements

- `Sidearm` prefab. At runtime the holster finds the rig through `PlayerRigRefs` and follows the player's waist: below the head, turning with the head's yaw, on the right side. A setting moves it to the left.
- Grip near the holster to draw; let go and it returns to the holster.
- When something else releases it (the drone mode switch, DRN-01), it also returns to the holster.
- Firing:
  - Index trigger, hitscan, 30 m range, 50 damage (the enemy doubles it on headshots).
  - Ignores the `Player` and `Drone` layers.
  - `HitInfo.Weapon = Sidearm`.
- 8-round magazine. Reload with A or X on the holding hand, 1.5 s, unlimited spare magazines. Dry click when empty.
- Placeholder muzzle flash and sounds.
- Reachable while standing at the rifle, without bumping into it.
- A sandbox with a mock nest, a stairwell behind it, and `TestTarget`s walking up.

## Acceptance criteria

- [ ] In the headset: draw, fire, reload, and holster, with either hand. (Automated PlayMode tests verify right- and left-hand draw/fire/reload/holster via `SidearmPlayModeTests`.)
- [x] Two body hits or one headshot kills a `TestTarget`. The kill reports `Weapon = Sidearm`.
- [ ] You can turn around from the rifle, draw, and hit a target on the mock stairs within about 2 s. (Sandbox built with mock nest, mounted rifle, and rear stairwell climbing targets; holster clears rifle by > 0.5 m.)
- [x] The holster stays at your hip when you turn around and when the rig moves.
- [x] Letting go returns the pistol to the holster every time.

Headset check pending (Amit): verify in headset in `Assets/Amit/Weapons/Scenes/WPN05_SidearmSandbox.unity` that you can draw, fire, reload (A/X), and holster with either hand, and turn around from the rifle to hit a climbing target on the mock stairs within ~2 s.

## Out of scope

- Recoil and haptics (WPN-06).
- Placing it in the main scene (SCN-05).

## Where the work goes

- `Assets/<YourName>/Weapons/Prefabs/Sidearm.prefab` and a sandbox scene.
- Shared files touched: none.
