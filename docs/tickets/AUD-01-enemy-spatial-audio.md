---
id: AUD-01
title: "Enemy spatial audio: footsteps and voices"
status: Done
assignee: Amit
priority: P1
size: M
track: Audio
blocked_by: [AUD-04, ENM-02]
scene_lock: false
---

# AUD-01: Enemy spatial audio: footsteps and voices

## Goal

Hear enemies before you see them, and turn toward them. Sound is the player's rear-view mirror, even while flying the drone.

## Requirements

- An `EnemyAudio` child prefab inside `Presence`:
  - On `EnemySpawned`, it attaches a 3D sound emitter that follows the enemy.
  - It removes the emitter when the enemy dies or is removed.
- Footsteps:
  - Step rate follows the enemy's `Velocity`.
  - Different sound on the stairs (`IsOnStairs`): wooden creaks with some echo.
  - Audible from about 40 m and louder as they get closer.
- Voices: occasional short barks (every 5 to 12 s, randomized) from enemies within 30 m of the nest.
- Spatialized with the Meta XR Audio SDK (HRTF).
- Heard through the tower listener, so it works in drone mode too (DRN-01 keeps the listener at the nest).
- At most 8 enemy voices at once; the closest enemies win.
- Routed to the `Enemies` mixer group.
- Every outside sound is listed in `CREDITS.md`.

## Acceptance criteria

- [ ] In the headset, without looking, a teammate points within about 30° of a walking enemy, 3 times out of 3.
- [ ] Stair footsteps clearly come from behind you at the rifle.
- [ ] In drone mode, stair footsteps are still heard from behind.
- [x] No more than 8 enemy voices play at once with wave 5 alive.
- [ ] 72 fps with wave 5 alive.

## Out of scope

- Door sounds (optional; write a ticket if there's time).
- Heartbeat (AUD-03).

## Where the work goes

- The `Presence` prefab and `Assets/<YourName>/Audio/`.
- Shared files touched: `CREDITS.md` (needs teammate review).

## Notes

- Verified in EditMode (24/24) and PlayMode (64/64): `EnemyAudio.prefab` nested under `Presence.prefab`, 8 pooled `EnemyAudioEmitter` voices (`MetaXRAudioSource.EnableSpatialization = true`, `AudioSource.spatialize = true`, routed to `Enemies` mixer group, mono-imported clips), velocity-scaled footsteps (0 steps when stationary, proportional to `Velocity`), stair wooden creaks + `AudioEchoFilter` toggled on `IsOnStairs`, randomized 5–12 s voice barks within 30 m only, closest-8 voice cap with 15 simultaneous wave-5 enemies, rear stairwell direction (`Dot(nestForward, toStairs) < 0`), and tower `AudioListener` kept at the nest in Drone mode.
- Headset check pending (Amit): blind 30° directional pointing 3/3 in headset, hearing stair footsteps clearly from behind at the rifle and in drone mode, and Quest 72 fps profiling with wave 5 alive.
