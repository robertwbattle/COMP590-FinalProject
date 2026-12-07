# Systems and shared contracts

How Blind Spot is split into systems, how those systems talk to each other, and where everything lives in the project.

- [GAME_DESIGN.md](GAME_DESIGN.md) describes what the game does.
- This file describes how the pieces fit.

## Systems

Each system has one root prefab in the main scene, `Assets/Scenes/Main.unity`, and its own folder under `Assets/`.

| System | Folder | Root prefab | What it owns |
|---|---|---|---|
| Player rig | `Foundation/` | `PlayerRig` | Meta camera rig, hands, controllers, `PlayerRigRefs`, haptics arbitration |
| Town | `World/` | `Town` | Level geometry, tower, NavMesh, `TowerAnchors`, `MapBounds`, thin surfaces, town art, dusk lighting |
| Enemies | `Enemies/` | `EnemyDirector` (spawns `Enemy`) | Enemy prefab and model, navigation, spawns, waves, flanker |
| Rifle | `Weapons/` | `Rifle` | Rifle, scope, bolt, magazines, wall bangs, recoil, shell casings, laser sight |
| Sidearm | `Weapons/` | `Sidearm` | Holster, pistol, laser sight |
| Drone | `Drone/` | `Drone` | Mode switch, flight, comfort, scanner, tags, outlines, feed effects, danger meter |
| Game flow | `GameFlow/` | `GameFlow` | Run state, scoring, start and game-over screens, HUD, caught sequence |
| Presence | `Audio/` | `Presence` | Ambience, enemy audio, haptic warning, heartbeat, breathing and breath fog, audio mixer, Quest audio output |
| Practice range | `Tutorial/` | `PracticeRange` | Ready-state practice targets and hints |
| Twilight | `Twilight/` | `TwilightDriver` | Dusk-to-twilight lighting across waves 1 to 5 |
| Kill tally | `TallyBoard/` | `KillTallyBoard` | Chalk tally of kills in the current run |
| Town map | `TownMap/` | `TownMapTable` | Grabbable paper map of the town on a table in the nest |
| Nest clutter | `NestClutter/` | `NestClutter` | Sandbags, crates, lantern, and grabbable props in the nest |

`Enemy` is never placed in the scene. `EnemyDirector` spawns it.

`Town`, `EnemyDirector`, and `Presence` sit at world origin with no rotation, which keeps routes, spawn points, and sound emitters lined up with the town.

## How systems talk

Systems never reference another system's classes. They talk only through `Assets/Shared/`:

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

Implemented in `Assets/Shared/Scripts/` (assembly `BlindSpot.Shared`, auto-referenced by default scripts and referenced explicitly by every custom `.asmdef` and test assembly). Namespace: `BlindSpot.Shared`.

```csharp
// Enums
public enum RunState    { Ready, Playing, GameOver }
public enum PlayerMode  { Tower, Drone }
public enum DangerStage { Safe, Footsteps, Stairs }
public enum WeaponType  { Rifle, Sidearm }
public enum HitZoneType { Body, Head }

// Data ([Serializable])
public struct HitInfo   { public WeaponType Weapon; public float Damage; public Vector3 Point; public Vector3 Direction; public bool ThroughWall; }
public struct KillInfo  { public WeaponType Weapon; public bool Headshot; public bool ThroughWall; public bool WasTagged; public bool IsFlanker; public Vector3 Position; }
public struct RunResult { public int Score; public int WaveReached; }

// Interfaces (implemented by the enemy, and by TestTarget for testing)
public interface IDamageable { bool IsAlive { get; } void TakeHit(HitInfo hit, HitZoneType zone); }
public interface ITaggable   { bool IsTagged { get; } void Tag(); IReadOnlyList<Renderer> Renderers { get; } }
public interface IEnemyInfo  { Transform Transform { get; } Vector3 Velocity { get; } bool IsAlive { get; }
                               bool IsOnStairs { get; } bool IsFlanker { get; } }

// Marker and reference components
public class HitZone              : MonoBehaviour { public HitZoneType Zone { get; set; } public IDamageable Owner { get; set; } }
public class PenetrableSurface    : MonoBehaviour { }
public class TowerAnchors         : MonoBehaviour { public Transform Nest, RifleMount, StairBottom, StairTop, BackApproach, DroneLaunch; }
public class MapBounds            : MonoBehaviour { public Bounds Bounds { get; set; } public bool Contains(Vector3 worldPoint); public Vector3 ClampPoint(Vector3 worldPoint); }
public class PlayerRigRefs        : MonoBehaviour { public Transform Root, Head, LeftHand, RightHand; }
public class PlayerStartingHeight : MonoBehaviour { } // raises the rig until the eye is at least 1.45 m above the nest floor

// Signals
public static class GameSignals
{
    // Events
    public static event Action               RunStarted;
    public static event Action<RunResult>    RunEnded;
    public static event Action<IEnemyInfo>   PlayerCaught;
    public static event Action<int>          WaveStarted, WaveCleared;
    public static event Action<IEnemyInfo>   EnemySpawned;
    public static event Action<KillInfo>     EnemyKilled;
    public static event Action<ITaggable>    EnemyTagged;
    public static event Action<PlayerMode>   ModeChanged;
    public static event Action<DangerStage>  DangerStageChanged;
    public static event Action<int>          ScoreChanged;

    // State
    public static RunState    RunState { get; set; }
    public static PlayerMode  CurrentMode { get; set; }
    public static float       DroneDangerSeconds { get; set; }
    public static DangerStage DangerStage { get; set; }
    public static int         CurrentWave { get; set; }
    public static int         Score { get; set; }
    public static IReadOnlyList<IEnemyInfo> ActiveEnemies { get; }

    // Registration and lifecycle reset (runs on SubsystemRegistration even with domain reload off)
    public static void Reset();
    public static void Register(IEnemyInfo enemy);
    public static void Unregister(IEnemyInfo enemy);

    // Raise helpers (RaiseWaveStarted, RaiseModeChanged, RaiseDangerStageChanged, and RaiseScoreChanged also update their matching state property)
    public static void RaiseRunStarted();
    public static void RaiseRunEnded(RunResult result);
    public static void RaisePlayerCaught(IEnemyInfo enemy);
    public static void RaiseWaveStarted(int wave);
    public static void RaiseWaveCleared(int wave);
    public static void RaiseEnemySpawned(IEnemyInfo enemy);
    public static void RaiseEnemyKilled(KillInfo kill);
    public static void RaiseEnemyTagged(ITaggable target);
    public static void RaiseModeChanged(PlayerMode mode);
    public static void RaiseDangerStageChanged(DangerStage stage);
    public static void RaiseScoreChanged(int score);
}
```

### Who writes each signal

One writer per signal. Any system can read.

| Signal | Writer | Main readers |
|---|---|---|
| `RunState`, `RunStarted`, `RunEnded` | Game flow | Every system: reset on `RunStarted`, stop on `RunEnded` |
| `PlayerCaught` | Enemy | Game flow, caught sequence |
| `EnemySpawned`, `ActiveEnemies` | Enemy | Scanner, enemy audio, haptic warning, breathing |
| `EnemyKilled` | Enemy | Scoring, outlines, kill tally board |
| `EnemyTagged` | Enemy, inside `ITaggable.Tag()` | Outlines |
| `WaveStarted`, `WaveCleared`, `CurrentWave` | Enemy director | HUD, game flow, twilight lighting |
| `CurrentMode`, `ModeChanged` | Drone | HUD, danger meter, presence, grabbable props |
| `DroneDangerSeconds`, `DangerStage`, `DangerStageChanged` | Drone | Flanker, heartbeat |
| `Score`, `ScoreChanged` | Scoring | HUD, screens, game flow |

`TestTarget` acts as an enemy for testing, which means it also writes the enemy signals.

## Physics layers

| Layer | Slot | Used for |
|---|---|---|
| `Player` | 6 | Rig, hands, held weapons. Weapon raycasts ignore it. |
| `Enemy` | 7 | Enemy colliders and hit zones. |
| `Drone` | 8 | The drone body. Weapon raycasts ignore it. |

## Testing helpers

- **`TestTarget` prefab:** a capsule with body and head hit zones. It implements `IDamageable`, `ITaggable`, and `IEnemyInfo`, registers in `ActiveEnemies`, can walk back and forth, and respawns after it dies.
- **`SignalsDebugger` component:** fires any event and sets any state value from the Inspector, with an auto-ramp for the danger meter that works in a headset build.
- **Sandbox scenes:** each system has scenes in its own `Scenes/` folder that exercise it without the rest of the game, for example `Assets/Drone/Scenes/DroneFlightSandbox.unity` or `Assets/Weapons/Scenes/WallBangSandbox.unity`.
- **Automated tests:** each system has EditMode and PlayMode tests under its `Tests/` folder, runnable from **Window > General > Test Runner**.
- **Build menus:** the **BlindSpot** menu in the Editor rebuilds each system's prefabs and sandbox scenes from code.

## Project layout

| Path | Contents |
|---|---|
| `Assets/Scenes/Main.unity` | The game scene, and the only scene in the build. |
| `Assets/<System>/` | One folder per system (table above), with `Scripts/`, `Prefabs/`, `Materials/`, `Audio/`, `Scenes/`, `Editor/`, and `Tests/` as needed. Each has its own assembly definition, for example `BlindSpot.Drone`. |
| `Assets/<System>/ThirdParty/` | Third-party files, each listed in [CREDITS.md](../CREDITS.md). |
| `Assets/Enemies/Art/` | Enemy model, skeleton, animation clips, and vertex-colour shader. See its [README](../Assets/Enemies/Art/README.md). |
| `Assets/World/Art/` | Abandoned-town art meshes and prefab. See its [README](../Assets/World/Art/README.md). |
| `Assets/Shared/` | Shared contracts and test helpers. |
| `Assets/Settings/` | URP assets. |
