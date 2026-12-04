---
id: AUD-03
title: Drone-time heartbeat
status: In progress
assignee: Amit Khanal
priority: P2
size: S
track: Audio
blocked_by: [AUD-04, FND-02]
scene_lock: false
---

# AUD-03: Drone-time heartbeat

## Goal

A heartbeat that builds the longer you stay in the drone, so you feel the risk even when you can't see it.

## Requirements

- A `Heartbeat` child prefab inside `Presence`. 2D (not spatial) heartbeat sound.
- In drone mode:
  - Silent below 5 s of `DroneDangerSeconds`.
  - Rises to full volume at 20 s.
  - Tempo rises from about 70 to about 140 bpm.
- Back in tower mode, it fades out over about 2 s, even though the meter drains more slowly.
- Stops on `RunEnded`.
- Routed to the `Heartbeat` mixer group.
- Listed in `CREDITS.md` if the sound comes from outside.

## Acceptance criteria

- [ ] In the headset with the `SignalsDebugger` auto ramp, the heartbeat builds and speeds up with the meter.
- [ ] It fades within about 2 s of returning to the tower.
- [ ] It doesn't drown out footsteps.

## Out of scope

- The danger meter itself (DRN-07).

## Where the work goes

- The `Presence` prefab and `Assets/<YourName>/Audio/`.
- Shared files touched: `CREDITS.md` if you add outside sounds (needs teammate review).

## Notes

- P2: the heartbeat is the second thing to cut if the team falls behind.
