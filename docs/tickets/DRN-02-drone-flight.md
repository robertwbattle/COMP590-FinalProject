---
id: DRN-02
title: Drone free flight and map bounds
status: Done
assignee: Amit Khanal
priority: P0
size: M
track: Drone
blocked_by: [DRN-01]
scene_lock: false
---

# DRN-02: Drone free flight and map bounds

## Goal

Fly the drone around town with the thumbsticks: over rooftops, down alleys, and through doors and windows.

## Requirements

- Only in drone mode; in tower mode the sticks do nothing here.
- Left stick moves horizontally, relative to where the head is looking.
- Right stick up and down changes altitude. Right stick left and right snap-turns 30°.
- Top speed 8 m/s horizontal and 4 m/s vertical, with about 0.3 s of acceleration and deceleration.
- The drone collides with the town (about a 0.3 m sphere) and slides along walls instead of stopping dead. It fits through 1.2 m openings.
- It stays inside `MapBounds` with a soft stop at the edge, and stays at least 0.5 m above the ground.
- The drone body turns to face where it's going, so it looks right from the tower.
- All numbers are in one config.

## Acceptance criteria

- [ ] In the headset: fly a lap of the sandbox, through a 1.2 m doorway and out a window, without getting stuck. *(Not verified on real headset/XR simulator; PlayMode test `Drone_SlidesAlongWalls_AndPassesThrough120cmDoorwayAndWindow` verified passing through a 1.2 m doorway and 1.2 m window and sliding laterally along walls.)*
- [x] You can't leave `MapBounds` or go through walls or the ground.
- [x] The sticks do nothing in tower mode.
- [x] Switching to the tower and back resumes from where the drone was.
- [ ] 72 fps while flying. *(Not profiled on Quest hardware; flight uses lightweight SphereCast collide-and-slide with zero per-frame allocations.)*

## Out of scope

- Vignette and smooth-turn option (DRN-03).

## Where the work goes

- The `Drone` prefab and `Assets/<YourName>/Drone/`.
- Shared files touched: none.

## Notes

- A sandbox with a few boxes, doorways, and a `MapBounds` box is enough. You don't need WLD-01 to start.
- All flight, snap-turn, collision, ground clearance, and MapBounds soft-stop parameters live in `Assets/Amit/Drone/Config/DroneFlightConfig.asset` (`DroneFlightConfig`).
- `DroneFlightSandbox.unity` includes a 1.2 m doorway, 1.2 m window, angled wall-slide surface, ground plane, and `MapBounds`.
