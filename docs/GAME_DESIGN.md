# Blind Spot: game design

How the game works: rules, mechanics, controls, presence, and tuning.

Related docs:

- [SYSTEMS.md](SYSTEMS.md): how the game is split into systems and how they talk to each other.
- [XR_SETUP.md](XR_SETUP.md): running the game in the simulator and on a headset.

## In one sentence

A sniping and attention management game for the Meta Quest: the player holds a clock tower above an abandoned town, and the drone that finds hidden enemies is also what leaves their back exposed.

## Platform

- Meta Quest (Android), standalone.
- Unity 6000.5.9f1, URP.
- Meta XR SDK (Core, Interaction SDK, Audio SDK).

## Intended experience

The game blends the tactile experience of sniper games with 3D navigation and attention management. Through the scope the player is in control. The moment they look away, they start wondering what's behind them.

Salen and Zimmerman define a game as 'a system in which players engage in an artificial conflict, defined by rules, that results in a quantifiable outcome' (*Rules of Play*, 2003, as quoted in Juul, 'The Game, the Player, the World: Looking for a Heart of Gameness'). Blind Spot maps onto that definition as follows:

| Element | In Blind Spot |
|---|---|
| System | The scope, the drone, and the sidearm each cover a different threat. Using one leaves the other two unattended. |
| Conflict | One player in a clock tower against endless waves that grow larger and faster each round. |
| Rules | A single enemy reaching the nest ends the run, and shots can pass through thin wood only. |
| Outcome | Every run ends with a score and the wave reached, and the best score is saved on the headset. |

The game has three verbs, and the player can do only one at a time:

| Verb | What the player does |
|---|---|
| Snipe | Shoots enemies in the streets with a rifle mounted on the tower ledge. |
| Scout | Flies a recon drone to find enemies hidden in buildings and tag them. |
| Survive | Listens for footsteps on the stairs behind them, then draws the sidearm. |

## Setting

A clock tower in the middle of an abandoned town at dusk. The player stands in the nest at the top, among sandbags, ammo crates, a lantern, a chalk tally board, and a map table. The rifle faces out over the main approach. Behind the player is the stairwell, the only way up. That direction is the blind spot.

## Rules

- Goal: pick off waves of enemies for as long as possible.
- Enemies come in waves that never stop. Each wave has more enemies, and they move faster.
- Enemies walk from the edges of town to the tower and climb the stairs. If one reaches the nest, the run is over. One touch, no health bar.
- Enemies never shoot. Their only threat is reaching the player.
- At the end of a run the player sees their score, the wave reached, and their best score.

## Core loop

1. **Scan.** Sweep the streets through the scope and shoot anyone in sight.
2. **Scout.** When nobody is visible, switch to the drone, fly into town, and tag enemies hiding in buildings.
3. **Strike.** Switch back to the rifle. Tagged enemies are outlined through walls and can be shot through thin wooden walls.
4. **Defend.** At the sound of footsteps on the stairs, let go of the rifle, draw the sidearm, and shoot down the stairwell.

The catch is drone time. The player's body stays in the tower during flight, and nobody is watching it. See [Drone-time danger](#drone-time-danger).

## Two modes of play

**Tower: stationary 6DoF.** The player never walks or teleports in the tower. There is no joystick walking or stick turning. Looking behind means physically turning around in the room. The player's eye height is raised to at least 1.45 m above the nest floor, which gives a clear view over the parapet when playing seated or with a low floor calibration.

**Drone: comfort-tuned flight.** Speed tops out at 8 m/s, turns snap in 30° steps, and a tunnel vignette narrows as speed picks up.

## Controls

| Action | Mode | Input |
|---|---|---|
| Grab the rifle | Tower | Grip with both hands on the rifle |
| Fire | Tower | Index trigger on the hand at the rifle's grip, or the hand holding the sidearm |
| Work the bolt | Tower | Grab the bolt handle with the other hand, pull back, push forward |
| Reload the rifle | Tower | Take a magazine from the pouch on the ledge and insert it by hand; A or X as a fallback |
| Reload the sidearm | Tower | A (right) or X (left) on the hand holding it |
| Draw the sidearm | Tower | Grip on the hip holster |
| Holster the sidearm | Tower | Let go of it |
| Grab the town map and nest clutter | Tower | Grip |
| Switch tower ⇄ drone | Both | Y (left controller) |
| Fly: move | Drone | Left thumbstick, relative to the view direction |
| Fly: up and down | Drone | Right thumbstick up and down |
| Fly: turn | Drone | Right thumbstick left and right (snap turn) |
| Tag an enemy | Drone | Right index trigger |
| Press menu buttons | Tower | Point and pull the trigger, or poke |

B is unused. The Meta button is reserved by the system.

## Mechanics

### Rifle

- Mounted on a bipod on the ledge, facing the main approach. The player grabs it with both hands and it pivots on the bipod inside a front arc: 60° to each side, 30° down, and 10° up. It can never point behind the player.
- Hitscan. Bullets hit where the laser sight points. One body hit kills a regular enemy.
- 5-round magazine. After every shot the player works the bolt by hand to chamber the next round, and a spent casing ejects.
- Reloading: the player takes a magazine from a pouch on the ledge and inserts it by hand. A or X reloads as a fallback (about 2 s).
- Unlimited spare magazines.
- Recoil kicks the rifle and the controllers.

### Scope

- A real 4x magnified scope with a reticle. The lens shows a magnified view of the town.
- The scope camera is aligned to the barrel, and its field of view follows the lens's size from the player's eye, which removes parallax at every range. The scope renders only while the rifle is held.

### Wall bangs

- Some surfaces are thin: wooden walls, planks, and boarded panels. Rifle shots pass through up to 2 thin surfaces. Stone stops them.
- A kill through at least one thin surface is a wall bang and earns a bonus.
- Tagging only decides whether the player can see the enemy. It does not change what bullets go through.

### Sidearm

- A pistol in a hip holster. Grip to draw, let go to holster.
- Short range (30 m). Two body hits or one headshot kills.
- 8-round magazine, button reload (about 1.5 s), unlimited spare magazines.
- A laser sight marks where shots land.
- It's for enemies on the stairs. A sidearm kill is a 'sidearm save'.

### Drone

- Y switches between the tower and the drone at any time, with a fade between views.
- **Full takeover:** the headset view becomes the drone's camera. The player still looks around with their head. Their hands are not shown.
- Free flight with the thumbsticks, with a speed cap, a comfort vignette, and snap turn.
- The drone stays inside the town's bounds. It has no battery and can't be destroyed.
- On the switch back, the drone hovers where the player left it, and the next switch resumes from there. It resets to the tower at the start of each run.
- Anything the player is holding at the switch gets let go. The sidearm returns to its holster.
- The feed looks like a camera feed: grain, static, and scanlines, with a muffled radio-style sound.

### Scanner and tags

- Enemies within 15 m of the drone show through walls as heat outlines. Enemies farther away are not shown through walls.
- Aiming the centre reticle at a scanned enemy (within a 5° cone) and pulling the trigger tags it.
- A tagged enemy stays tagged until it dies.
- From the tower, tagged enemies are outlined through walls, both with the naked eye and through the scope. Untagged enemies behind walls can't be seen.

### Drone-time danger

Two kinds of pressure are always on:

1. **Town enemies keep walking** whether the player is watching or not. Time in the drone is time spent not shooting.
2. **A hidden danger meter** counts time in the drone and sends a flanker:

| Danger meter | Stage | What happens |
|---|---|---|
| 0 to 10 s | Safe | Nothing extra. |
| 10 to 20 s | Footsteps | A flanker spawns behind the tower, in the blind spot, and walks in. The player can hear it. |
| 20 s and over | Stairs | The flanker reaches the stairs and climbs. |

- The meter fills by 1 s per second in the drone and drains by 2 s per second at the tower, up to a cap of 30 s.
- One flanker spawns each time the meter crosses 10 s. The meter has to drop back below 10 s before another one can spawn.
- A flanker keeps coming even after the player returns to the tower. The rifle can't turn around, which leaves the sidearm as the answer.
- The meter is never shown on screen. The player feels it through the heartbeat, footsteps, and controller pulses.

### Enemies

- Animated townspeople with idle, walk, and death animations. The walk animation is also used on the stairs.
- Regular enemies have 100 health. Headshots do double damage. Hit zones cover the head, neck, torso, thighs, and shins.
- They spawn at the edges of town and follow one of seven routes to the tower:
  - **Three open routes** run down the main streets, inside the rifle's 60° arc on either side.
  - **Two covered routes** pass through building interiors. The rifle can't see enemies on them; the drone can.
  - **Two back routes** go the long way around the town and come in through the blind spot behind the tower.
- All seven routes end at the stair door at the back of the tower. Enemies climb the stairs and catch the player at the top.
- Enemies pause briefly every few seconds in the streets, which gives the player time to line up a shot, and they slow down near the tower.
- They make noise: footsteps that get louder as they get closer (different on the stairs), and voices.

### Waves

- Wave 1 sends five enemies down the open routes. Each later wave adds two enemies and 8% speed, and the covered and back routes open from wave 2.
- Enemies in a wave spawn 2 to 4 s apart.
- A wave is cleared when all of its enemies are dead (flankers don't count). Then there's a 10 s breather, a 'WAVE N' cue, and the next wave starts.

### Scoring

| Event | Points |
|---|---|
| Rifle kill | +100 |
| Headshot bonus (rifle) | +50 |
| Wall-bang bonus (rifle) | +150 |
| Sidearm kill ('sidearm save') | +75 |

Bonuses stack. A rifle headshot through a wall is worth 300.

### Run flow and UI

- **Ready:** the player stands in the nest with a start panel in front of them. A practice range with targets and short hints is active until the run starts. The drone can be flown here as practice.
- **Playing:** waves run and the score counts up.
- **Caught:** when an enemy reaches the nest, a short grab-from-behind sequence plays: breath and footsteps right behind the head, a hit, a strong rumble in both controllers, and a cut to black. The camera never moves.
- **Game over:** a panel shows the final score, the wave reached, and the best score (saved on the headset). Restart starts a new run right away.
- **HUD:** a small panel near the rifle shows the score and the current wave, plus a 'WAVE N' cue when a wave starts. It shows only in tower mode. Nothing shows the danger meter.
- **Kill tally board:** a chalk board in the nest marks every kill in the run, with accents for headshots and sidearm saves.

## Presence

| Channel | Design |
|---|---|
| Visuals | A dusk-lit abandoned town. The sky shifts from dusk to blue twilight across waves 1 to 5. The drone feed has grain and static, and the player's breath fogs in tower view. |
| Spatial audio | Footsteps and voices use Meta XR Audio's HRTF spatialization. The audio listener stays in the tower during drone flight, and footsteps on the stairs still come from behind the player. Wind and crows fill the town ambience. |
| Haptics | The controllers pulse for recoil, the bolt, and reloads. A warning pulse in both controllers starts when an enemy is within 40 m of the tower and speeds up as enemies get closer. It works in both modes. |
| Body | A heartbeat builds the longer the player stays in the drone, starting at 5 s of drone time, and fades over 2 s back at the tower. Breathing speeds up as enemies approach. |

## The town

- A clock tower at the centre. The nest has an open ledge on the front side and a solid wall behind, with the stairwell opening in it.
- A stairwell from a ground-floor door at the back of the tower up to the nest.
- A mix of stone (solid) and wood (thin) buildings. Several buildings have interiors that enemies walk through.
- Weathered masonry facades, exposed brick, boarded windows, clock faces on three sides of the tower, rubble, and damaged wagons.
- Doorways and windows on covered routes wide enough for the drone (at least 1.2 m).

## Tuning values

Every value lives in a config asset or on a prefab and can be changed in the Inspector.

| Value | Setting |
|---|---|
| Rifle arc | 60° left and right, 30° down to 10° up |
| Rifle damage | 100 |
| Scope magnification | 4x |
| Rifle magazine / button reload time | 5 rounds / 2 s |
| Thin surfaces a shot can pass | 2 |
| Sidearm damage / range | 50 / 30 m |
| Sidearm magazine / reload time | 8 rounds / 1.5 s |
| Enemy health / headshot multiplier | 100 / ×2 |
| Enemy walk speed / stair speed, wave 1 | 1 m/s / 0.7 m/s |
| Street pauses | 1.4 to 2.6 s, every 4 to 7.5 s of walking |
| Speed near the tower | 70% within 10 m |
| Wave 1 size / extra enemies per wave | 5 / +2 |
| Speed increase per wave | +8% |
| Spawn interval | 2 to 4 s |
| Covered and back routes open | Wave 2 |
| Breather between waves | 10 s |
| Drone top speed (horizontal / vertical) | 8 m/s / 4 m/s |
| Drone snap turn | 30° |
| Scanner range / tag aim cone | 15 m / 5° |
| Danger meter fill / drain / cap | +1 per s / −2 per s / 30 s |
| Danger thresholds | 10 s, 20 s |
| Haptic warning start distance | 40 m |
| Heartbeat audible from / full volume at | 5 s / 20 s of drone time |
| Minimum eye height in the nest | 1.45 m |
| Scores | See [Scoring](#scoring) |
