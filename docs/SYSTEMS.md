# Systems and shared contracts

How Blind Spot is split into systems, how those systems talk to each other, and the rules that keep three people out of each other's files.

- [GAME_DESIGN.md](GAME_DESIGN.md) says what the game does.
- This file says how the pieces fit.
- [tickets/](tickets/README.md) says who builds what.

## Systems

Each system is a track of tickets and has one or more root prefabs in the main scene (`Assets/Scenes/Main.unity`).

| System | Track | Root prefab | What it owns |
|---|---|---|---|
| Player rig | Foundation (FND) | `PlayerRig` | Meta camera rig, hands, controllers, `PlayerRigRefs` |
| Town | World (WLD) | `Town` | Level geometry, tower, NavMesh, `TowerAnchors`, `MapBounds`, thin surfaces |
| Enemies | Enemies (ENM) | `EnemyDirector` (spawns `Enemy`) | Enemy prefab, navigation, spawns, waves, flanker |
| Rifle | Weapons (WPN) | `Rifle` | Rifle, scope, bolt, magazine, wall bangs, recoil |
| Sidearm | Weapons (WPN) | `Sidearm` | Holster and pistol |
| Drone | Drone (DRN) | `Drone` | Mode switch, flight, comfort, scanner, tags, outlines, feed effects, danger meter |
| Game flow | Game flow (GFL) | `GameFlow` | Run state, scoring, start and game-over screens, HUD |
| Presence | Audio (AUD) | `Presence` | Ambience, enemy audio, haptic warning, heartbeat, audio mixer |

Scene-wide work (lighting, build settings) and adding root prefabs to the scene are done by Integration (SCN) tickets and WLD-03.

## Prefabs first, scene last

`Main.unity` is the file most likely to cause merge conflicts, so it changes as little as possible.

1. Every ticket builds prefabs and tests them in a sandbox scene in the claimer's own folder.
2. A root prefab goes into `Main.unity` once, through a scene-lock ticket.
3. After that, later tickets change the prefab, not the scene. Prefab changes show up in the scene automatically.

| Root prefab | Created in | Added to Main in | Changed later by |
|---|---|---|---|
| `PlayerRig` | FND-01 | FND-03 | FND-03 |
| `Town` | WLD-01 | SCN-01 | WLD-02, WLD-04 |
| `Rifle` | WPN-01 | SCN-02 | WPN-02, WPN-03, WPN-04, WPN-06, WPN-07 |
| `EnemyDirector` | ENM-03 | SCN-03 | ENM-04 |
| `GameFlow` | GFL-01 | SCN-03 | GFL-02, GFL-03, GFL-04 |
| `Drone` | DRN-01 | SCN-04 | DRN-02 to DRN-07 |
| `Sidearm` | WPN-05 | SCN-05 | WPN-06 |
| `Presence` | AUD-04 | SCN-06 | AUD-01, AUD-02, AUD-03 |

`Enemy` is never placed in the scene. `EnemyDirector` spawns it. ENM-02 and ENM-05 change it.

`Town`, `EnemyDirector`, and `Presence` sit at world origin with no rotation, so routes, spawn points, and sound emitters line up with the town. Don't move them.

When a ticket adds to a prefab that someone else created, put your part in a nested prefab or a child object where you can. That keeps the diff small. If two open tickets change the same prefab, whoever starts second talks to whoever started first.

## How systems talk

Systems never reference another track's classes. They talk only through `Assets/Shared/`:

- **Interfaces** for things one system does to another: shooting an enemy, tagging an enemy, reading where enemies are.
- **Marker components** that one system places and another finds: hit zones, thin walls, tower anchor points, map bounds, rig references.
- **`GameSignals`**, a static class of events and state values. Each value has exactly one writer.

```mermaid
flowchart LR
  Weapons -- "TakeHit (IDamageable)" --> Enemies
  Drone -- "Tag (ITaggable)" --> Enemies
  Enemies -- "EnemyKilled, PlayerCaught, waves" --> GameFlow
  Drone -- "DangerStageChanged" --> Enemies
  Drone -- "ModeChanged, danger meter" --> Presence
  Enemies -- "ActiveEnemies, EnemySpawned" --> Presence
  Enemies -- "ActiveEnemies, EnemyTagged" --> Drone
  GameFlow -- "RunStarted, RunEnded" --> All["Every system"]
```

## Contracts

This is a starting proposal. FND-02 writes the real code and updates this section to match it. Namespace: `BlindSpot.Shared`.

```csharp
// Enums
enum RunState    { Ready, Playing, GameOver }
enum PlayerMode  { Tower, Drone }
enum DangerStage { Safe, Footsteps, Stairs }
enum WeaponType  { Rifle, Sidearm }
enum HitZoneType { Body, Head }

// Data
struct HitInfo   { WeaponType Weapon; float Damage; Vector3 Point; Vector3 Direction; bool ThroughWall; }
struct KillInfo  { WeaponType Weapon; bool Headshot; bool ThroughWall; bool WasTagged; bool IsFlanker; Vector3 Position; }
struct RunResult { int Score; int WaveReached; }

// Interfaces (implemented by the enemy, and by TestTarget for testing)
interface IDamageable { bool IsAlive { get; } void TakeHit(HitInfo hit, HitZoneType zone); }
interface ITaggable   { bool IsTagged { get; } void Tag(); IReadOnlyList<Renderer> Renderers { get; } }
interface IEnemyInfo  { Transform Transform { get; } Vector3 Velocity { get; } bool IsAlive { get; }
                        bool IsOnStairs { get; } bool IsFlanker { get; } }

// Marker and reference components
class HitZone           : MonoBehaviour { HitZoneType Zone; IDamageable Owner; }   // every enemy collider
class PenetrableSurface : MonoBehaviour { }                                         // thin walls, doors, fences
class TowerAnchors      : MonoBehaviour { Transform Nest, RifleMount, StairBottom, StairTop,
                                                    BackApproach, DroneLaunch; }   // on the tower
class MapBounds         : MonoBehaviour { Bounds Bounds; }                          // box around the town
class PlayerRigRefs     : MonoBehaviour { Transform Root, Head, LeftHand, RightHand; }

// Signals
static class GameSignals
{
    // Events
    event Action               RunStarted;
    event Action<RunResult>    RunEnded;
    event Action<IEnemyInfo>   PlayerCaught;
    event Action<int>          WaveStarted, WaveCleared;
    event Action<IEnemyInfo>   EnemySpawned;
    event Action<KillInfo>     EnemyKilled;
    event Action<ITaggable>    EnemyTagged;
    event Action<PlayerMode>   ModeChanged;
    event Action<DangerStage>  DangerStageChanged;
    event Action<int>          ScoreChanged;

    // State
    RunState    RunState;
    PlayerMode  CurrentMode;
    float       DroneDangerSeconds;
    DangerStage DangerStage;
    int         CurrentWave;
    int         Score;
    IReadOnlyList<IEnemyInfo> ActiveEnemies;   // Register / Unregister
}
```

### Who writes each signal

One writer per signal. Anyone can read.

| Signal | Writer | Main readers |
|---|---|---|
| `RunState`, `RunStarted`, `RunEnded` | Game flow (GFL-01) | Every system: reset on `RunStarted`, stop on `RunEnded` |
| `PlayerCaught` | Enemy (ENM-02) | Game flow (GFL-01) |
| `EnemySpawned`, `ActiveEnemies` | Enemy (ENM-01) | Scanner (DRN-04), enemy audio (AUD-01), haptic warning (AUD-02) |
| `EnemyKilled` | Enemy (ENM-01) | Scoring (GFL-02), outlines (DRN-05) |
| `EnemyTagged` | Enemy, inside `ITaggable.Tag()` (ENM-01) | Outlines (DRN-05) |
| `WaveStarted`, `WaveCleared`, `CurrentWave` | Enemy director (ENM-03) | HUD (GFL-04), game flow (GFL-01) |
| `CurrentMode`, `ModeChanged` | Drone (DRN-01) | HUD, danger meter, presence |
| `DroneDangerSeconds`, `DangerStage`, `DangerStageChanged` | Drone (DRN-07) | Flanker (ENM-04), heartbeat (AUD-03) |
| `Score`, `ScoreChanged` | Scoring (GFL-02) | HUD, screens, game flow |

`TestTarget` (below) acts as an enemy for testing, so it also writes the enemy signals.

### Changing a contract

- Adding or changing anything in `Assets/Shared/` is its own small PR with a teammate review.
- Don't change what an existing signal means without telling its readers.
- If you need something from another system that isn't here, add a contract. Don't reach into their classes.

## Physics layers

FND-02 adds these once, in its own commit (`ProjectSettings/TagManager.asset` is a shared file).

| Layer | Used for |
|---|---|
| `Player` | Rig, hands, held weapons. Weapon raycasts ignore it. |
| `Enemy` | Enemy colliders and hit zones. |
| `Drone` | The drone body. Weapon raycasts ignore it. |

## Testing without the other systems

Every track should be able to build and test its tickets before the other tracks are done. FND-02 provides:

- **`TestTarget` prefab:** a capsule with body and head hit zones. It implements `IDamageable`, `ITaggable`, and `IEnemyInfo`, registers in `ActiveEnemies`, can walk back and forth, and respawns after it dies. Use it for weapons, scanner, outline, audio, and haptics work.
- **`SignalsDebugger` component:** drop it in a sandbox scene to fire any event and set any state value from the Inspector, plus an auto-ramp for the danger meter that works in a headset build.

Each ticket's sandbox scene lives in the claimer's own folder.

## Folders

- Your work: `Assets/<YourName>/<Track>/` with `Scripts/`, `Prefabs/`, `Materials/`, `Audio/`, and `Scenes/` inside as needed. Example: `Assets/Amit/Drone/Prefabs/Drone.prefab`.
- Shared contracts and test helpers: `Assets/Shared/`. This is a shared folder, so changes need a teammate review.
- Main scene: `Assets/Scenes/Main.unity`. Only scene-lock tickets edit it.
- Avoid changing `Assets/Settings/` (URP assets). If a ticket really needs a renderer feature, that's a shared-file change with a review.
