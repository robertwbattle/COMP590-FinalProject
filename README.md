# Blind Spot

A sniping and attention management game for the Meta Quest.

The player defends a clock tower with a mounted sniper rifle while enemies walk in from across an abandoned town. Some enemies move through buildings where the rifle can't see them. A drone can find them, but while the player flies it, nobody is watching the tower. The longer the drone stays out, the more likely an enemy reaches the stairs behind the player.

- Team: Amit Khanal, Robert Battle, and Jay Bhatta
- Course: COMP 590, Virtual Reality
- Repository: https://github.com/robertwbattle/COMP590-FinalProject
- Engine: Unity 6000.5.9f1 (URP)
- Platform: Meta Quest (Android), standalone
- Presentation: `docs/BlindSpot_FinalPresentation.pptx`
- Final Report (GDD): `docs/report/BlindSpot_GDD.pdf`
- Narrated Gameplay Video: https://youtu.be/l__vGan42SA

## Gameplay

The goal is to pick off waves of enemies for as long as possible. A single enemy reaching the nest ends the run. Every run ends with a score and the wave reached, and the best score is saved on the headset.

| Event | Points |
|---|---|
| Rifle kill | +100 |
| Headshot bonus | +50 |
| Wall-bang bonus | +150 |
| Sidearm save | +75 |

The scope, the drone, and the sidearm each cover a different threat. Using one leaves the other two unattended.

- Rifle: mounted on a bipod on the tower ledge, with a working 4x scope, a hand-worked bolt, and magazines inserted by hand. Shots pass through thin wood but not stone.
- Drone: Y fades the view from the rifle to the drone camera. Within 15 m of the drone, enemies show through walls as heat outlines, and the trigger tags them. Tagged enemies stay outlined from the tower.
- Sidearm: drawn from the hip for enemies climbing the stairs behind the player.
- Drone time: after 10 s in the drone, a flanker spawns behind the tower. After 20 s, it climbs the stairs.

Full rules, controls, and tuning values are in [docs/GAME_DESIGN.md](docs/GAME_DESIGN.md).

## Controls

| Input | Left controller | Right controller |
|---|---|---|
| Y | Switch between tower and drone | |
| A / X | Reload held weapon | Reload held weapon |
| Grip | Grab rifle, sidearm, props | Grab rifle, sidearm, props |
| Trigger | Fire (grip hand) | Fire; tag in the drone |
| Thumbstick | Drone flight | Drone altitude, snap turn |

## Opening the project

1. Unity 6000.5.9f1, installed through Unity Hub.
2. A clone of the repository, with Git LFS installed (`git lfs install`).
3. The cloned folder, added in Unity Hub and opened.

The game runs from `Assets/Scenes/Main.unity`. Running it in the Meta XR Simulator or on a headset is covered in [docs/XR_SETUP.md](docs/XR_SETUP.md).

## Documentation

- [docs/report/BlindSpot_GDD.pdf](docs/report/BlindSpot_GDD.pdf): final Game Design Document report (LaTeX source in [docs/report/BlindSpot_GDD.tex](docs/report/BlindSpot_GDD.tex)).
- [docs/GAME_DESIGN.md](docs/GAME_DESIGN.md): rules, mechanics, controls, presence, and tuning.
- [docs/SYSTEMS.md](docs/SYSTEMS.md): systems, shared contracts, and project layout.
- [docs/XR_SETUP.md](docs/XR_SETUP.md): Meta XR Simulator, Build And Run, and Quest Link.
- [CREDITS.md](CREDITS.md): third-party assets and licences.
