---
id: WPN-03
title: Rifle magazine, bolt action, and button reload
status: Done
assignee: Amit Khanal
priority: P0
size: M
track: Weapons
blocked_by: [WPN-01]
scene_lock: false
---

# WPN-03: Rifle magazine, bolt action, and button reload

## Goal

Every shot costs something: work the bolt by hand between shots, and reload the 5-round magazine when it's empty.

## Requirements

- A 5-round magazine and a chamber that is either empty, loaded, or spent.
- The rifle fires only with a loaded round in the chamber. After a shot, the chamber holds a spent case.
- The bolt handle can be grabbed with the free hand:
  - Pull it back to eject the spent case (with a visible casing).
  - Push it forward to load the next round, if the magazine has one.
- Reload:
  - Press A or X on a hand holding the rifle.
  - It takes 2 s and fills the magazine to 5.
  - If the chamber is empty after a reload, work the bolt.
  - Unlimited spare magazines.
- Pulling the trigger with nothing loaded gives a dry click.
- The rifle shows its ammo (a small counter by the scope, or visible rounds), readable while aiming.
- Placeholder sounds for bolt back, bolt forward, reload, and dry click.
- Remove WPN-01's temporary cooldown.

## Acceptance criteria

- [ ] In the headset: fire, work the bolt, fire again, five times, then dry click. *(Not verified on real headset/XR simulator; logic verified in PlayMode test `FiveShots_WorkBoltBetweenEach_ThenDryClick` with casing ejection and dry-click on 6th pull.)*
- [x] Reload with the button, work the bolt, and fire.
- [x] The rifle can't fire twice without working the bolt.
- [x] The ammo display is always right, including in the middle of a reload.
- [x] The bolt can be worked while the other hand stays on the grip.

## Out of scope

- Grabbing and inserting magazines by hand (WPN-07).
- Haptics on the bolt (WPN-06).

## Where the work goes

- The `Rifle` prefab from WPN-01, and `Assets/<YourName>/Weapons/`.
- Shared files touched: none.

## Notes

- The reload button is A or X per the control map in GAME_DESIGN.md. Change the map there if it doesn't work.
- Audio clips (`BoltBack.wav`, `BoltForward.wav`, `DryClick.wav`, `RifleReload.wav`) were checked for duration, level, and trim (48 kHz mono 16-bit, 0.8–1.0 peak, tight silence trim); subjective listen pass in headset/simulator remains for tester.
- `AmmoDisplay` placement and orientation relative to the aiming eye position were verified geometrically in PlayMode; in-headset visual legibility remains for tester.
