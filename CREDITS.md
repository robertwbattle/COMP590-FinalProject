# Credits

Every third-party asset in this project: what it is, who made it, where it came from, and its license. Add a row in the same commit that adds the asset, in the section for the folder it lives in. Adding rows only to your own section keeps two branches from conflicting here.

Prefer CC0. CC-BY is fine with a row here. Don't use NonCommercial (NC), NoDerivatives (ND), or "editorial only" assets.

## Foundation, Weapons, Drone

Assets under `Assets/Amit/Foundation/`, `Assets/Amit/Weapons/`, `Assets/Amit/Drone/`.

| Asset | Author | Source | License | Location in repo |
|---|---|---|---|---|
| Ultimate Gun Pack: `SniperRifle_6`, `Bipod` (FBX) | Quaternius | https://opengameart.org/content/low-poly-guns-pack | CC0 | `Assets/Amit/Weapons/ThirdParty/QuaterniusUltimateGunPack/` |
| The Free Firearm Sound Library: Tikka T3 gunshot `W_29P.wav` (trimmed to 3.5 s, mono 48 kHz) | Ben Jaszczak et al. | https://opengameart.org/content/the-free-firearm-sound-library | CC0 | `Assets/Amit/Weapons/ThirdParty/FreeFirearmSoundLibrary/RifleShot_TikkaT3.wav` |
| Equipment Clicks III `equipment_clicks3.wav` (cut into `BoltBack`, `BoltForward`, `DryClick`; mono 48 kHz) | LFA | https://opengameart.org/content/equipment-clicks-iii | CC0 | `Assets/Amit/Weapons/ThirdParty/LFA_EquipmentClicks3/` |
| Gun Reload Sounds `assaultriflereload1_0.wav` (renamed `RifleReload.wav`, mono 48 kHz) | SpringySpringo | https://opengameart.org/content/gun-reload-sounds | CC0 | `Assets/Amit/Weapons/ThirdParty/SpringySpringo_GunReloadSounds/RifleReload.wav` |

## World, Enemies, GameFlow, Shared

Assets under `Assets/Amit/World/`, `Assets/Amit/Enemies/`, `Assets/Amit/GameFlow/`, `Assets/Shared/`.

| Asset | Author | Source | License | Location in repo |
|---|---|---|---|---|
| Fantasy Town Kit (selected FBX props & colormap) | Kenney | https://kenney.nl/assets/fantasy-town-kit | CC0 1.0 | `Assets/Amit/World/ThirdParty/Kenney_FantasyTownKit/` |
| Bricks 097 (1K color & normal) | ambientCG | https://ambientcg.com/view?id=Bricks097 | CC0 1.0 | `Assets/Amit/World/ThirdParty/AmbientCG_Textures/` |
| Wood Floor 040 (1K color & normal) | ambientCG | https://ambientcg.com/view?id=WoodFloor040 | CC0 1.0 | `Assets/Amit/World/ThirdParty/AmbientCG_Textures/` |
| Paving Stones 141 (1K color & normal) | ambientCG | https://ambientcg.com/view?id=PavingStones141 | CC0 1.0 | `Assets/Amit/World/ThirdParty/AmbientCG_Textures/` |
| Chakra Petch (Regular & Bold TTF) | Cadson Demak | https://github.com/google/fonts/tree/main/ofl/chakrapetch | SIL OFL 1.1 | `Assets/Amit/GameFlow/UI/Fonts/` |
| Interface Sounds: `bong_001.ogg` (renamed `wave_cue.ogg`) | Kenney | https://kenney.nl/assets/interface-sounds | CC0 1.0 | `Assets/Amit/GameFlow/UI/Audio/wave_cue.ogg` |

## Jay — World Art (WLD-04)

Assets under `Assets/Jay/World/Art/`. No new third-party downloads are introduced.

| Asset | Author | Source | License | Location in repo |
|---|---|---|---|---|
| Chamfered masonry, low pitched roofs, boarded-window facades, clock dials/hands, exposed brick patches, facade rubble, and damaged wagons (procedural Unity meshes) | Project team, authored with Codex | `AbandonedTownAuthoring.cs` in this repository | Original project art; no external asset license | `Assets/Jay/World/Art/Meshes/`, `Prefabs/` |
| Weathered timber dressing (reuses Wood Floor 040 texture) | ambientCG; mesh/material adaptation by project team | https://ambientcg.com/view?id=WoodFloor040 | CC0 1.0 | `Assets/Jay/World/Materials/ThinWoodPlanks.mat`; texture remains in `Assets/Amit/World/ThirdParty/AmbientCG_Textures/` |
| Masonry trim and rubble (reuses Bricks 097 texture) | ambientCG; procedural meshes by project team | https://ambientcg.com/view?id=Bricks097 | CC0 1.0 | `Assets/Jay/World/Art/Meshes/`; existing `Assets/Amit/World/Materials/Mat_Stone.mat` |

The existing Kenney Fantasy Town Kit fountain, lanterns, stalls, trees, and tower spire remain in use and are credited in the World section above. WLD-04 adds no duplicate source models or textures.

## Jay — Enemy Art (ENM-05)

| Asset | Author | Source | License | Location in repo |
|---|---|---|---|---|
| Town Humanoid: faceted mesh, skeleton, vertex colours, Idle/Walk/Death animation clips, and vertex-colour shader | Project team, authored with Codex | Procedurally authored in this repository by `EnemyArtAuthoring.cs` | Original project art; no external asset license | `Assets/Jay/Enemies/Art/` |

Created for this project. No third-party model, animation, texture, or package downloads are used by ENM-05. The walk clip is also used while climbing stairs.

## Audio

Assets under `Assets/Amit/Audio/`.

| Asset | Author | Source | License | Location in repo |
|---|---|---|---|---|
| Wind Whoosh Loop (`wind_whoosh_loop.ogg`) | SketchMan3 | https://opengameart.org/content/wind-whoosh-loop | CC0 1.0 | `Assets/Amit/Audio/ThirdParty/SketchMan3_WindWhoosh/wind_whoosh_loop.ogg` |
| Crow Caw (`crow_caw.wav`) | zeroisnotnull | https://opengameart.org/content/crow-caw | CC0 1.0 | `Assets/Amit/Audio/ThirdParty/ZeroIsNotNull_CrowCaw/crow_caw.wav` |
| 50 RPG Sound Effects (`cloth1..4.ogg`, `creak1..3.ogg`, `footstep00..03.ogg`) | Kenney | https://opengameart.org/content/50-rpg-sound-effects | CC0 1.0 | `Assets/Amit/Audio/ThirdParty/Kenney_RPGSoundEffects/` |
| Different steps on wood, stone, leaves, gravel and mud (`stone01.ogg`, `gravel.ogg`, `wood01..03.ogg`) | TinyWorlds | https://opengameart.org/content/different-steps-on-wood-stone-leaves-gravel-and-mud | CC0 1.0 | `Assets/Amit/Audio/ThirdParty/TinyWorlds_DifferentSteps/` |
| Male Grunt/Yelling sounds (`3grunt1..5.wav`, `1yell1.wav`, `2yell1.wav`) | HaelDB | https://opengameart.org/content/male-gruntyelling-sounds | CC0 1.0 | `Assets/Amit/Audio/ThirdParty/HaelDB_MaleVocals/` |

## Other

Anything else (for example packages or fonts used project-wide).

| Asset | Author | Source | License | Location in repo |
|---|---|---|---|---|
