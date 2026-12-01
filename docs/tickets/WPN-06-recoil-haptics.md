---
id: WPN-06
title: Recoil and weapon haptics
status: In Progress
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
- [ ] The rifle returns to where you were aiming after the kick.
- [ ] Bolt and reload ticks are noticeable but clearly weaker than a shot.
- [ ] Recoil isn't cut off by the threat warning pulse (check with AUD-02, or after SCN-06).

## Out of scope

- The threat warning pulse (AUD-02).

## Where the work goes

- The `Rifle` and `Sidearm` prefabs and `Assets/<YourName>/Weapons/`.
- Shared files touched: none, unless the haptics priority is shared through `Assets/Shared/` (then it needs a review).
