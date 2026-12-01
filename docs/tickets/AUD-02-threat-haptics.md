---
id: AUD-02
title: Threat haptic warning
status: Done
assignee: Amit
priority: P1
size: S
track: Audio
blocked_by: [AUD-04, FND-01, FND-02]
scene_lock: false
---

# AUD-02: Threat haptic warning

## Goal

A pulse in both controllers that speeds up as enemies get closer to the tower, in both tower and drone mode.

## Requirements

- A `ThreatHaptics` child prefab inside `Presence`.
- Each frame, find the alive enemy in `ActiveEnemies` closest to `TowerAnchors.Nest`.
- Within 40 m, pulse both controllers:
  - About every 1.5 s at 40 m, getting faster as they get closer.
  - About every 0.25 s when any enemy is on the stairs (`IsOnStairs`).
  - A soft, short pulse, clearly different from recoil.
- No pulses when no enemies are within range, or outside of Playing.
- Works in both modes.
- Never cuts off a recoil pulse (WPN-06). Agree with the WPN-06 owner how.

## Acceptance criteria

- [ ] In the headset, with a walking `TestTarget` approaching a mock nest, the pulse speeds up as it gets closer.
- [x] The pulse is fastest when it's on the stairs.
- [x] Pulses happen in drone mode too.
- [x] No pulses outside of a run.
- [ ] Recoil is still felt during warning pulses (check after WPN-06, or in SCN-06).

## Out of scope

- Weapon haptics (WPN-06).

## Where the work goes

- The `Presence` prefab and `Assets/<YourName>/Audio/`.
- Shared files touched: none, unless the haptics priority is shared through `Assets/Shared/` (then it needs a review).

## Notes

- Shared haptics priority arbitration lives in `Assets/Amit/Foundation/Haptics/HapticsArbitrator.cs` (`BlindSpot.Haptics.asmdef`), keeping zero changes in `Assets/Shared/`. `ThreatHaptics` calls `HapticsArbitrator.TryPlayPulse(HapticHand.Both, HapticPriority.ThreatWarning, ...)` so active `HapticPriority.WeaponRecoil` pulses on either controller are never cut off or overwritten.
- Verified in EditMode (26/26) and PlayMode (68/68): silent in `Ready` / `GameOver` and beyond 40 m, pulses both controllers within 40 m (~1.5 s at 40 m accelerating smoothly with proximity, ~0.25 s when any alive enemy has `IsOnStairs`), continues in `PlayerMode.Drone`, and respects `WeaponRecoil` priority per-hand.
- Headset check pending (Amit): feel the approaching pulse speedup and stair pulse rate in real Quest controllers in `Assets/Amit/Audio/Scenes/ThreatHapticsSandbox.unity`, and confirm recoil feel over threat pulses once WPN-06 / SCN-06 land.
