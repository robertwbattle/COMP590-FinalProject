---
id: DRN-06
title: Drone feed effects and drone sound
status: In progress
assignee: Amit Khanal
priority: P2
size: M
track: Drone
blocked_by: [DRN-02]
scene_lock: false
---

# DRN-06: Drone feed effects and drone sound

## Goal

Make the drone view feel like a camera feed you're watching, not your own eyes.

## Requirements

- Grain, scanlines, and light static over the drone view.
- A burst of static on each mode switch and when the drone nears the edge of `MapBounds`.
- Drone sound: motor hum and wind with a muffled, radio-style filter.
  - Played as 2D (not spatial), because the audio listener stays at the tower.
  - Only in drone mode.
  - Routed to the `Drone` group of the audio mixer (AUD-04) if it exists.
- At most about 1 ms of GPU time. Prefer an overlay shader on a quad in front of the drone camera over URP post-processing.

## Acceptance criteria

- [ ] In the headset, the drone view clearly looks like a feed, but enemies and the scanner silhouettes are still easy to read.
- [ ] Static bursts on switch and near the map edge.
- [ ] Drone sound plays only in drone mode.
- [ ] 72 fps while flying.

## Out of scope

- Heartbeat (AUD-03).

## Where the work goes

- The `Drone` prefab and `Assets/<YourName>/Drone/`.
- Shared files touched: `CREDITS.md` if you add outside sounds or textures (needs teammate review).
