---
id: AUD-03
title: Drone-time heartbeat
status: Done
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

- [x] In the headset with the `SignalsDebugger` auto ramp, the heartbeat builds and speeds up with the meter. *(Verified via PlayMode tests and `HeartbeatSandbox.unity` with `SignalsDebugger` auto-ramp; physical Quest ear-level mix check still pending on headset.)*
- [x] It fades within about 2 s of returning to the tower.
- [x] It doesn't drown out footsteps. *(Low-frequency generated lub-dub clip at 0.55 max volume on the `-1 dB` `Heartbeat` mixer group vs `0 dB` `Enemies`; final ear-level balance check pending on headset.)*

## Out of scope

- The danger meter itself (DRN-07).

## Where the work goes

- The `Presence` prefab and `Assets/<YourName>/Audio/`.
- Shared files touched: `CREDITS.md` if you add outside sounds (needs teammate review).

## Notes

- P2: the heartbeat is the second thing to cut if the team falls behind.
- Generated `Assets/Amit/Audio/Generated/HeartbeatLubDub.wav` in-project via `BuildDroneHeartbeat` (no third-party audio added, so `CREDITS.md` did not need edits).
- `Heartbeat.prefab` is nested inside `Presence.prefab`, so `Main.unity` inherits it automatically without touching `Main.unity`.
- EditMode 67/67 and PlayMode 95/95 pass. Not verified on physical Quest headset (real-ear mix balance against footsteps).
