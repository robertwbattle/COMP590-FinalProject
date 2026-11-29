# Ticket board

Every ticket at a glance. This file doesn't track status, because status lives in each ticket file. For live status and what you can start now, run:

```
sh docs/tickets/board.sh --ready
```

How to claim and finish tickets: [README.md](README.md).

## Milestones

Suggested targets. The demo is around Dec 5.

| Milestone | Target | Done when |
|---|---|---|
| M0 Foundation | Nov 28 | FND-01, FND-02, FND-03 are Done |
| M1 First playable | Dec 1 | Every P0 is Done, and one person plays the full loop in `Main` on a Quest: snipe, scout and tag, strike, get caught, restart |
| M2 Core feel | Dec 3 | Every P1 is Done |
| M3 Stretch | Dec 4 | P2 as time allows; feature freeze at end of day |
| Demo | Dec 5 | REL-03 Done |

If the team falls behind, cut in the pitch's order: wall bangs (WPN-04, WLD-02) first, then the heartbeat (AUD-03).

## Tickets

### P0: bare minimum

| ID | Title | Track | Size | Blocked by | Scene lock |
|---|---|---|---|---|---|
| [FND-01](FND-01-meta-xr-setup.md) | Meta XR SDK setup, Quest build, and player rig | Foundation | L | — |  |
| [FND-02](FND-02-shared-contracts.md) | Shared contracts, physics layers, and test helpers | Foundation | M | — |  |
| [FND-03](FND-03-main-scene-skeleton.md) | Main scene skeleton with the player rig | Foundation | S | FND-01, FND-02 | yes |
| [WLD-01](WLD-01-greybox-town.md) | Greybox town and clock tower | World | L | — |  |
| [ENM-01](ENM-01-enemy-prefab.md) | Enemy prefab: hit zones, health, death, tags | Enemies | M | FND-02 |  |
| [ENM-02](ENM-02-enemy-navigation.md) | Enemy navigation, stair climb, and catching the player | Enemies | M | ENM-01 |  |
| [ENM-03](ENM-03-spawns-routes-waves.md) | Spawn points, routes, and waves | Enemies | M | ENM-02, WLD-01 |  |
| [WPN-01](WPN-01-mounted-rifle.md) | Mounted rifle: two-hand grab, bipod pivot, firing | Weapons | M | FND-01, FND-02 |  |
| [WPN-02](WPN-02-rifle-scope.md) | Rifle scope | Weapons | M | WPN-01 |  |
| [WPN-03](WPN-03-magazine-bolt-reload.md) | Rifle magazine, bolt action, and button reload | Weapons | M | WPN-01 |  |
| [DRN-01](DRN-01-mode-switch.md) | Tower and drone mode switch | Drone | M | FND-03 |  |
| [DRN-02](DRN-02-drone-flight.md) | Drone free flight and map bounds | Drone | M | DRN-01 |  |
| [DRN-04](DRN-04-scanner-tagging.md) | Short-range scanner and tagging | Drone | M | DRN-01 |  |
| [DRN-05](DRN-05-tag-outlines.md) | Tagged-enemy outlines from the tower and scope | Drone | M | DRN-04 |  |
| [GFL-01](GFL-01-run-flow.md) | Run flow: ready, playing, game over, restart | Game flow | S | FND-02 |  |
| [GFL-02](GFL-02-scoring.md) | Scoring and best score | Game flow | S | GFL-01 |  |
| [GFL-03](GFL-03-start-gameover-screens.md) | Start and game-over screens | Game flow | M | FND-01, GFL-02 |  |
| [GFL-04](GFL-04-hud.md) | In-game HUD and wave cue | Game flow | S | FND-01, GFL-02 |  |
| [SCN-01](SCN-01-add-town.md) | Add the town to the main scene and put the player in the nest | Integration | S | FND-03, WLD-01 | yes |
| [SCN-02](SCN-02-add-rifle.md) | Add the rifle to the main scene | Integration | S | SCN-01, WPN-01 | yes |
| [SCN-03](SCN-03-first-playable.md) | First playable: enemies, waves, game flow, and UI in the main scene | Integration | M | SCN-02, ENM-03, GFL-03, GFL-04 | yes |
| [SCN-04](SCN-04-add-drone.md) | Add the drone to the main scene | Integration | S | SCN-01, DRN-01 | yes |
| [REL-03](REL-03-demo-build.md) | Demo build and gameplay recording | Release | S | SCN-03, SCN-04 |  |

### P1: core feel

ENM-04 and DRN-07 together are the game's hook (the drone-time flanker). Do them first among the P1s.

| ID | Title | Track | Size | Blocked by | Scene lock |
|---|---|---|---|---|---|
| [WLD-03](WLD-03-dusk-lighting.md) | Dusk lighting for the main scene | World | M | SCN-01 | yes |
| [ENM-04](ENM-04-drone-time-flanker.md) | Drone-time flanker | Enemies | M | ENM-03 |  |
| [WPN-05](WPN-05-sidearm.md) | Sidearm: holster, draw, fire, reload | Weapons | M | FND-03 |  |
| [WPN-06](WPN-06-recoil-haptics.md) | Recoil and weapon haptics | Weapons | S | WPN-03, WPN-05 |  |
| [DRN-03](DRN-03-drone-comfort.md) | Drone comfort vignette and turn options | Drone | S | DRN-02 |  |
| [DRN-07](DRN-07-danger-meter.md) | Drone-time danger meter | Drone | S | DRN-01 |  |
| [AUD-01](AUD-01-enemy-spatial-audio.md) | Enemy spatial audio: footsteps and voices | Audio | M | AUD-04, ENM-02 |  |
| [AUD-02](AUD-02-threat-haptics.md) | Threat haptic warning | Audio | S | AUD-04, FND-01, FND-02 |  |
| [AUD-04](AUD-04-presence-ambience-mixer.md) | Presence prefab, town ambience, and audio mixer | Audio | S | FND-01 |  |
| [SCN-05](SCN-05-add-sidearm.md) | Add the sidearm to the main scene | Integration | S | SCN-01, WPN-05 | yes |
| [SCN-06](SCN-06-add-presence.md) | Add presence (audio and haptics) to the main scene | Integration | S | SCN-01, AUD-04 | yes |
| [REL-01](REL-01-performance-pass.md) | Quest performance pass | Release | M | SCN-03, SCN-04 |  |
| [REL-02](REL-02-playtest-tuning.md) | Playtest round and tuning | Release | M | SCN-03, SCN-04 |  |

### P2: stretch

| ID | Title | Track | Size | Blocked by | Scene lock |
|---|---|---|---|---|---|
| [WLD-02](WLD-02-thin-surfaces.md) | Mark thin surfaces for wall bangs | World | S | WLD-01 |  |
| [WLD-04](WLD-04-set-dressing.md) | Abandoned-town art and set dressing | World | M | WLD-01 |  |
| [ENM-05](ENM-05-enemy-model.md) | Enemy model and animations | Enemies | M | ENM-02 |  |
| [WPN-04](WPN-04-wall-bang.md) | Wall-bang penetration | Weapons | S | WPN-03 |  |
| [WPN-07](WPN-07-physical-reload.md) | Physical magazine reload | Weapons | M | WPN-03 |  |
| [DRN-06](DRN-06-feed-effects.md) | Drone feed effects and drone sound | Drone | M | DRN-02 |  |
| [AUD-03](AUD-03-heartbeat.md) | Drone-time heartbeat | Audio | S | AUD-04, FND-02 |  |

## P0 dependency graph

An arrow means "must be Done before". FND-01, FND-02, and WLD-01 can start on day one. The longest chain runs through the drone: FND-01 → FND-03 → DRN-01 → DRN-04 → DRN-05.

```mermaid
flowchart LR
  subgraph Foundation
    FND01["FND-01 Meta XR + rig"]
    FND02["FND-02 Shared contracts"]
    FND03["FND-03 Main scene"]
  end
  subgraph World
    WLD01["WLD-01 Greybox town"]
  end
  subgraph Enemies
    ENM01["ENM-01 Enemy prefab"]
    ENM02["ENM-02 Navigation"]
    ENM03["ENM-03 Spawns + waves"]
  end
  subgraph Weapons
    WPN01["WPN-01 Rifle"]
    WPN02["WPN-02 Scope"]
    WPN03["WPN-03 Bolt + reload"]
  end
  subgraph Drone
    DRN01["DRN-01 Mode switch"]
    DRN02["DRN-02 Flight"]
    DRN04["DRN-04 Scanner + tags"]
    DRN05["DRN-05 Tag outlines"]
  end
  subgraph GameFlow["Game flow"]
    GFL01["GFL-01 Run flow"]
    GFL02["GFL-02 Scoring"]
    GFL03["GFL-03 Screens"]
    GFL04["GFL-04 HUD"]
  end
  subgraph Integration["Integration (scene lock)"]
    SCN01["SCN-01 Town in scene"]
    SCN02["SCN-02 Rifle in scene"]
    SCN03["SCN-03 First playable"]
    SCN04["SCN-04 Drone in scene"]
  end
  REL03["REL-03 Demo build"]

  FND01 --> FND03
  FND02 --> FND03
  FND01 --> WPN01
  FND02 --> WPN01
  FND02 --> ENM01
  FND02 --> GFL01
  ENM01 --> ENM02 --> ENM03
  WLD01 --> ENM03
  WPN01 --> WPN02
  WPN01 --> WPN03
  FND03 --> DRN01
  DRN01 --> DRN02
  DRN01 --> DRN04 --> DRN05
  GFL01 --> GFL02
  GFL02 --> GFL03
  GFL02 --> GFL04
  FND01 --> GFL03
  FND01 --> GFL04
  FND03 --> SCN01
  WLD01 --> SCN01
  SCN01 --> SCN02
  WPN01 --> SCN02
  SCN02 --> SCN03
  ENM03 --> SCN03
  GFL03 --> SCN03
  GFL04 --> SCN03
  SCN01 --> SCN04
  DRN01 --> SCN04
  SCN03 --> REL03
  SCN04 --> REL03
```

WPN-02, WPN-03, DRN-02, and DRN-05 have no arrow into a scene ticket because they change prefabs that are already in the scene. They're still part of M1.
