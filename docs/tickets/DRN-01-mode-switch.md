---
id: DRN-01
title: Tower and drone mode switch
status: In Progress
assignee: Amit
priority: P0
size: M
track: Drone
blocked_by: [FND-03]
scene_lock: false
---

# DRN-01: Tower and drone mode switch

## Goal

One button takes the player's view out of the tower and into the drone, and back again. While you're in the drone, your ears stay in the tower.

## Requirements

- `Drone` prefab:
  - A placeholder drone body (visible from the tower, with a blinking light) and a camera point.
  - Starts at `TowerAnchors.DroneLaunch`.
  - On the `Drone` layer.
- Y (left controller) toggles between tower and drone, in both the Ready and Playing states.
- **Tower to drone:**
  1. Quick fade to black (about 0.15 s).
  2. Let go of anything held.
  3. Move the player's view to the drone, so head tracking now looks around from the drone.
  4. Hide the tower hands and controllers.
  5. Fade back in.
- **Drone to tower:**
  - Same fade.
  - The view returns to exactly where it was in the nest.
  - The drone stays hovering where it was.
- Set `CurrentMode` and raise `ModeChanged` on every switch.
- **Audio listener:** it stays at the nest in both modes and follows the head's rotation. Footsteps behind the tower sound like they're behind you even while you fly.
- On `RunStarted`, the drone resets to `DroneLaunch` and the player is in tower mode. On `RunEnded`, the player is put back in tower mode.
- No flying yet (DRN-02). For testing, a debug option places the drone at a fixed spot out in the town.

## Acceptance criteria

- [ ] In the headset: switch 20 times in a row. The tower view comes back to the same place every time, with no drift.
- [ ] Switching while holding the rifle lets go of it cleanly.
- [ ] A test sound placed at the bottom of the stairs is heard from behind while in drone mode.
- [ ] `ModeChanged` fires once per switch with the right mode.
- [ ] The switch has no visible jump or flash. A teammate confirms it's comfortable.
- [ ] Hands are hidden in drone mode and back in tower mode.

## Out of scope

- Flight (DRN-02), comfort vignette (DRN-03), scanner (DRN-04), feed effects (DRN-06), danger meter (DRN-07).
- Returning the sidearm to its holster when released (WPN-05 handles that).

## Where the work goes

- `Assets/<YourName>/Drone/Prefabs/Drone.prefab`, scripts, and a sandbox scene.
- Shared files touched: none.

## Notes

- A simple way to do the takeover: move the camera rig's root (from `PlayerRigRefs.Root`) to the drone, and move it back to the stored nest position on return.
- The listener can live on a separate object that copies the head's rotation and stays at the nest. Disable the camera's own `AudioListener`.
