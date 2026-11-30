---
id: FND-02
title: Shared contracts, physics layers, and test helpers
status: Done
assignee: Amit Khanal
priority: P0
size: M
track: Foundation
blocked_by: []
scene_lock: false
---

# FND-02: Shared contracts, physics layers, and test helpers

## Goal

Create `Assets/Shared/`: the small set of interfaces, components, and signals that every system codes against, plus test helpers. With these in place, each track can build and test its tickets without waiting for the others.

## Requirements

- Create `Assets/Shared/Scripts/` and `Assets/Shared/Testing/`. Namespace `BlindSpot.Shared`.
- Implement the contracts in [SYSTEMS.md](../SYSTEMS.md#contracts): enums, `HitInfo`, `KillInfo`, `RunResult`, `IDamageable`, `ITaggable`, `IEnemyInfo`, `HitZone`, `PenetrableSurface`, `TowerAnchors`, `MapBounds`, `PlayerRigRefs`, and `GameSignals`.
  - Change them if something doesn't work, then update SYSTEMS.md in the same PR so the doc matches the code.
  - Give each type a one-line doc comment saying who writes it and who reads it.
- `GameSignals`:
  - Raise methods for each event (for example `RaiseEnemyKilled(KillInfo)`), so only one line of code per writer is needed.
  - `ActiveEnemies` with `Register` and `Unregister`.
  - All static state and event subscribers reset when Play Mode starts, even with domain reload turned off. Use `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]`.
- Physics layers `Player`, `Enemy`, `Drone`, added in their own commit.
- `TestTarget` prefab in `Assets/Shared/Testing/`:
  - Capsule body and sphere head, each with a `HitZone`. On the `Enemy` layer.
  - Implements `IDamageable` (100 health, head ×2), `ITaggable`, and `IEnemyInfo`.
  - Registers in `ActiveEnemies`; raises `EnemySpawned`, `EnemyTagged`, and `EnemyKilled` the same way a real enemy will.
  - Turns red when tagged, so the change is visible without any outline system.
  - Optional back-and-forth walking (distance and speed in the Inspector), and respawns 3 s after dying.
  - Logs every hit to the console with the zone and damage.
- `SignalsDebugger` component in `Assets/Shared/Testing/`:
  - Shows live values for every state field in the Inspector.
  - Buttons or context-menu items to raise every event and set `RunState`, `CurrentMode`, and the danger meter.
  - An "auto ramp danger" option that runs the danger meter 0 → 25 s → 0 on a loop, so headset builds can test the danger reactions without a controller binding.
- Update AGENTS.md: add `Assets/Shared/` to the shared files list.

## Acceptance criteria

- [x] The project compiles with no errors or warnings from `Assets/Shared/`.
- [x] Every type listed in SYSTEMS.md exists, and SYSTEMS.md matches the code.
- [x] In a test scene, raycasting `TestTarget`'s head for 50 damage kills it, and the body for 50 doesn't. `EnemyKilled` fires once per death with the right values.
- [x] Calling `Tag()` on `TestTarget` turns it red and fires `EnemyTagged` once. A second call does nothing.
- [x] `SignalsDebugger` can raise every event and set every state value in Play Mode.
- [x] Entering Play Mode twice in a row doesn't leave stale subscribers or values (check with domain reload off).
- [x] The layers are in their own commit.
- [ ] AGENTS.md lists `Assets/Shared/`. The PR has a teammate's approval.

## Out of scope

- Any real game behavior. This is only contracts and test doubles.
- `PlayerRigRefs` being placed on the rig (FND-03).

## Where the work goes

- `Assets/Shared/Scripts/`, `Assets/Shared/Testing/`
- Shared files touched: `Assets/Shared/` (new), `ProjectSettings/TagManager.asset`, `AGENTS.md`, `docs/SYSTEMS.md` (needs teammate review).

## Notes

- Keep it small. It's easier to add a signal later than to remove one that three people use.
- This ticket doesn't need the Meta SDK, so it can start right away, alongside FND-01.
- `AGENTS.md` has been updated to list `Assets/Shared/`; leaving the last checkbox unticked pending teammate PR approval.
- Verified with 4/4 Unity PlayMode tests in `Assets/Shared/Testing/Tests/SharedContractsPlayModeTests.cs` (zero compiler errors or warnings).
