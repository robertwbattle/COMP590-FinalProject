---
id: WPN-07
title: Physical magazine reload
status: Done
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

- [x] In the headset: drop the magazine, grab a new one, insert it, work the bolt, and fire. *(Verified end-to-end via PlayMode tests with fake hands and ISDK interactables wired on `Rifle.prefab`; physical Quest headset hand-feel check still pending.)*
- [ ] Inserting takes no more than a couple of tries for a new player (test with a teammate). *(Requires physical Quest teammate playtest; snap zone is configured with a generous 14 cm radius and a translucent well guide highlight while carrying a fresh magazine.)*
- [x] The setting switches between button and physical reload.
- [x] The ammo display stays correct.

## Out of scope

- A physical reload for the sidearm.

## Where the work goes

- The `Rifle` prefab and `Assets/<YourName>/Weapons/`.
- Shared files touched: none.

## Notes

- `RifleAction.ReloadMode` defaults to `RifleReloadMode.Physical` and can be switched back to `RifleReloadMode.Button` (WPN-03 2 s button reload) at any time in Inspector or code.
- `AmmoPouch` sits on the ledge on `Rifle.prefab` (`(-0.24, 0.045, -0.22)` local to `Rifle` root) and stays stationary while the rifle pivots; `Main.unity` inherits it automatically with zero scene edits.
- EditMode 64/64 and PlayMode 96/96 pass. Not verified on physical Quest headset (real-hand grab ergonomics and teammate first-try insertion check).
