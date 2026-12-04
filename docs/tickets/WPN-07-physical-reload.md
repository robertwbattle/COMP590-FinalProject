---
id: WPN-07
title: Physical magazine reload
status: In progress
assignee: Amit Khanal
priority: P2
size: M
track: Weapons
blocked_by: [WPN-03]
scene_lock: false
---

# WPN-07: Physical magazine reload

## Goal

Reload the rifle by hand: drop the old magazine, grab a new one from a pouch, and push it in.

## Requirements

- A magazine pouch or ammo box on the ledge within reach of the rifle, part of the `Rifle` prefab. Unlimited magazines.
- Press A or X (or grab the magazine in the rifle) to drop the current magazine. It falls and disappears after 5 s.
- Grab a fresh magazine from the pouch and bring it to the magazine well. It snaps in and the rifle has 5 rounds.
- Then work the bolt as usual.
- Keep the button reload from WPN-03 behind a setting, so the team can switch back if physical reload doesn't test well.

## Acceptance criteria

- [ ] In the headset: drop the magazine, grab a new one, insert it, work the bolt, and fire.
- [ ] Inserting takes no more than a couple of tries for a new player (test with a teammate).
- [ ] The setting switches between button and physical reload.
- [ ] The ammo display stays correct.

## Out of scope

- A physical reload for the sidearm.

## Where the work goes

- The `Rifle` prefab and `Assets/<YourName>/Weapons/`.
- Shared files touched: none.
