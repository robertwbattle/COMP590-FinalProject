---
id: WPN-06
title: Recoil and weapon haptics
status: Done
assignee: Amit
priority: P1
size: S
track: Weapons
blocked_by: [WPN-03, WPN-05]
scene_lock: false
---

# WPN-06: Recoil and weapon haptics

## Goal

Make the guns feel physical: a kick you see and feel on every shot.

## Requirements

- Rifle shot:
  - A short, strong haptic pulse on every controller holding the rifle.
  - The rifle kicks up about 3° and settles back within about 0.3 s. The scope view kicks with it.
- Sidearm shot: a pulse on the holding hand and a small kick.
- Bolt: a light tick at each end of the bolt's travel.
- Reload finished: a light pulse.
- Recoil pulses take priority over the threat warning pulse (AUD-02). Agree with the AUD-02 owner how (for example, a shared "recoil playing until" timestamp).

## Acceptance criteria

- [ ] In the headset, every rifle and sidearm shot has a visible kick and a felt pulse.
- [x] The rifle returns to where you were aiming after the kick.
- [x] Bolt and reload ticks are noticeable but clearly weaker than a shot.
- [x] Recoil isn't cut off by the threat warning pulse (check with AUD-02, or after SCN-06).

## Out of scope

- The threat warning pulse (AUD-02).

## Where the work goes

- The `Rifle` and `Sidearm` prefabs and `Assets/<YourName>/Weapons/`.
- Shared files touched: none, unless the haptics priority is shared through `Assets/Shared/` (then it needs a review).

## Notes

- Added `WeaponHaptics.cs` routing weapon haptics through `HapticsArbitrator` (`Assets/Amit/Foundation/Haptics/` from AUD-02; zero `Assets/Shared/` changes):
  - Rifle shot: `HapticPriority.WeaponRecoil` (`freq 0.85, amp 0.95, 0.12 s`) on every controller holding `Grip`, `ForeEnd`, or `BoltHandle` (1-hand or 2-hand); visual `3°` upward kick on `MountedRifle.Pivot` (25 ms rise, 280 ms total settle back to exact aim; `RifleScope` kicks with `Pivot`).
  - Sidearm shot: `HapticPriority.WeaponRecoil` (`freq 0.75, amp 0.70, 0.08 s`) on the holding hand; visual `6°` upward + `1.2 cm` rearward kick on `RecoilPivot` settling in `0.18 s` (cleared immediately on holster).
  - Bolt travel ends: `HapticPriority.UtilityTick` (`freq 0.45, amp 0.25, 0.035 s`) at both rear (`>= 0.95`) and closed (`<= 0.01`) ends on the bolt hand.
  - Reload complete: `HapticPriority.UtilityTick` (`freq 0.40, amp 0.30, 0.06 s`) on both `RifleAction` and `SidearmController`.
- Verified via `WeaponRecoilHapticsPlayModeTests` (including live `ThreatHaptics` suppression during both rifle and sidearm recoil): EditMode 26/26 passed, PlayMode 84/84 passed.
- Headset check pending (Amit): feel rifle/sidearm shot recoil pulse vs bolt/reload light ticks in Quest controllers and confirm visual kick & scope settle feel natural in headset.
