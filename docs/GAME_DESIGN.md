# Blind Spot: Game Design

This is the source of truth for how the game works. If the pitch deck and this file disagree, this file wins. Change it through a PR and add a line to the [decisions log](#decisions-log).

Related docs:

- [SYSTEMS.md](SYSTEMS.md): how the game is split into systems and how they talk to each other.
- [tickets/](tickets/README.md): the work, split into tickets.

## In one sentence

A VR sniper game for Meta Quest: you hold a clock tower above an abandoned town, and the drone that finds hidden enemies is also what leaves your back exposed.

## Platform

- Meta Quest (Android), standalone.
- Unity 6000.5.9f1, URP.
- Meta XR SDK (Core, Interaction SDK, Audio SDK). The game is Meta-only.
- Features are accepted on a real Quest headset. The Meta XR Simulator is fine for quick checks in the Editor, but it does not count as tested.
- Quest Link (Play Mode on the headset) only works on Windows. On macOS, test with Build And Run over USB.

## The feeling

Focused, then paranoid. Through the scope you're in control. The moment you look away, you start wondering what's behind you.

The game has three verbs, and you can only do one at a time:

| Verb | What you do |
|---|---|
| Snipe | Shoot enemies in the streets with a rifle mounted on the tower ledge. |
| Scout | Fly a recon drone to find enemies hidden in buildings and tag them. |
| Survive | Listen for footsteps on the stairs behind you, then draw your sidearm. |

## Setting

A clock tower in the middle of an abandoned town at dusk. The player stands in the nest at the top. The rifle faces out over the main approach. Behind the player is the stairwell, the only way up. That direction is the blind spot.

## Rules

- Goal: score as many points as you can in one run.
- Enemies come in waves that never stop. Each wave has more enemies, and they move faster.
- Enemies walk from the edges of town to the tower and climb the stairs. If one reaches the nest, the run is over. One touch, no health bar.
- Enemies never shoot. Their only threat is reaching you.
- At the end of a run you see your score, the wave you reached, and your best score.

## Core loop

1. **Scan.** Sweep the streets through the scope. Shoot anyone you can see.
2. **Scout.** When you can't see anyone, switch to the drone, fly into town, and tag enemies hiding in buildings.
3. **Strike.** Switch back to the rifle. Tagged enemies are outlined through walls. Shoot them, through thin walls if you have to.
4. **Defend.** When you hear footsteps on the stairs, let go of the rifle, draw the sidearm, and shoot down the stairwell.

The catch is drone time. Your body stays in the tower while you fly, and nobody is watching it. See [Drone-time danger](#drone-time-danger).

## Player and controls

- The player's body never moves. No joystick walking, no teleporting, no stick turning in the tower. The player turns their real head and body to look around 360°.
- All movement happens in the drone.

Proposed control map. Change it here first, then in code, so two systems never bind the same button.

| Action | Mode | Input |
|---|---|---|
| Grab the rifle | Tower | Grip with both hands on the rifle |
| Fire | Tower | Index trigger on the hand at the rifle's grip, or the hand holding the sidearm |
| Work the bolt | Tower | Grab the bolt handle with the other hand, pull back, push forward |
| Reload (rifle or sidearm) | Tower | A (right) or X (left) on a hand holding the weapon |
| Draw the sidearm | Tower | Grip on the hip holster |
| Holster the sidearm | Tower | Let go of it |
| Switch tower ⇄ drone | Both | Y (left controller) |
| Fly: move | Drone | Left thumbstick, relative to where you look |
| Fly: up and down | Drone | Right thumbstick up and down |
| Fly: turn | Drone | Right thumbstick left and right (snap turn) |
| Tag an enemy | Drone | Right index trigger |
| Press menu buttons | Tower | Point and pull the trigger, or poke |

B is unused. The Meta button is reserved by the system.

## Mechanics

### Rifle

- Mounted on a bipod on the ledge, facing the main approach. Grab it with both hands. It pivots inside a front arc (about 60° to each side), so it can never point behind you.
- Hitscan. One body hit kills a regular enemy.
- 5-round magazine. After every shot you work the bolt by hand to chamber the next round.
- Reloading: at first, press the reload button (about 2 s). Later (P2), you grab a magazine from a pouch on the ledge and insert it by hand.
- Unlimited spare magazines.

### Scope

- A real magnified scope (about 4x) with a reticle. The lens shows a magnified view of the town.
- Fallback if it costs too much frame time on Quest: a cheaper zoom (lower resolution or update rate).

### Wall bangs

- Some surfaces are thin: wood walls, doors, fences. Rifle shots pass through up to 2 thin surfaces. Stone and concrete stop them.
- A kill through at least one thin surface is a wall bang and earns a bonus.
- Tagging only decides whether you can see the enemy. It does not change what bullets go through.
- Wall bangs are the first feature to cut. Fallback: no wall bangs, and shots need line of sight.

### Sidearm

- A pistol in a hip holster. Grab it to draw, let go to holster it.
- Short range. Two body hits or one headshot kills.
- 8-round magazine, button reload (about 1.5 s), unlimited spare magazines.
- It's for enemies on the stairs. A sidearm kill is a "sidearm save".

### Drone

- One button switches between the tower and the drone at any time.
- **Full takeover:** the headset view becomes the drone's camera. You still look around with your head. Your hands are not shown.
- Free flight with the thumbsticks, with a speed cap, a comfort vignette, and snap turn.
- The drone stays inside the town's bounds. It has no battery and can't be destroyed.
- When you switch back, the drone hovers where you left it, and the next switch resumes from there. It resets to the tower at the start of each run.
- Anything you're holding when you switch gets let go. The sidearm returns to its holster.
- The feed looks like a camera feed: grain, static, scanlines, and a muffled radio-style sound (P2).
- Fallback if flying makes people sick: fixed drone camera spots you switch between.

### Scanner and tags

- Enemies within about 15 m of the drone show through walls as heat-style outlines. Enemies farther away are not shown through walls.
- Aim the center reticle at a scanned enemy and pull the trigger to tag it.
- A tagged enemy stays tagged until it dies.
- From the tower, tagged enemies are outlined through walls, both with the naked eye and through the scope. Untagged enemies behind walls can't be seen.

### Drone-time danger

There are two kinds of pressure, and both are always on:

1. **Town enemies keep walking** whether you're watching or not. Time in the drone is time you're not shooting.
2. **A hidden danger meter** counts time in the drone and sends a flanker after you:

| Danger meter | Stage | What happens |
|---|---|---|
| 0 to 10 s | Safe | Nothing extra. |
| 10 to 20 s | Footsteps | A flanker spawns behind the tower, in the blind spot, and walks in. You can hear it. |
| 20 s and up | Stairs | The flanker reaches the stairs and climbs. |

- The meter fills by 1 s per second in the drone and drains by 2 s per second at the tower.
- One flanker spawns each time the meter crosses 10 s. The meter has to drop back below 10 s before another one can spawn.
- A flanker keeps coming even after you return to the tower. The rifle can't turn around, so the sidearm is the answer.
- The meter is never shown on screen. You feel it through the heartbeat, footsteps, and controller pulses.

### Enemies

- They spawn at the edges of town in waves.
- Each one follows a route to the tower:
  - **Open routes** the rifle can see.
  - **Covered routes** through buildings and alleys, which you need the drone to find.
  - **Back routes** that go the long way around into the blind spot.
- At the tower they go in through a door at the back, climb the stairs, and catch you at the top.
- Regular enemies have 100 health. Headshots do double damage.
- They make noise: footsteps that get louder as they get closer (different on the stairs), voices, and door sounds if there's time.

### Waves

- Wave N spawns a set number of enemies, spread out over time. Each wave has more enemies than the last, and they move faster.
- A wave is cleared when all of its enemies are dead (flankers don't count). Then there's a short breather (about 10 s), a "WAVE N+1" cue, and the next wave starts.

### Scoring

| Event | Points |
|---|---|
| Rifle kill | +100 |
| Headshot bonus (rifle) | +50 |
| Wall bang bonus (rifle) | +150 |
| Sidearm kill ("sidearm save") | +75 |

Bonuses stack. A rifle headshot through a wall is worth 300. The numbers are placeholders from the pitch.

### Run flow and UI

- **Ready:** you stand in the nest with a start panel in front of you. Press Start.
- **Playing:** waves run and score counts up.
- **Game over:** an enemy reached the nest. A panel shows the final score, the wave reached, and the best score (saved on the headset). Restart starts a new run right away.
- **HUD:** a small panel near the rifle shows the score and the current wave, plus a "WAVE N" cue when a wave starts. It shows only in tower mode. Nothing shows the danger meter.

## Presence

| Channel | Design |
|---|---|
| Visuals | A dusk-lit abandoned town, a real magnified scope, a grainy drone feed with static. |
| 3D spatial audio | Footsteps, doors, and voices placed in 3D so you can turn toward them, louder as they close in. The audio listener stays at the tower even in drone mode, so footsteps on the stairs come from behind you while you fly. "Sound is your rear-view mirror." |
| Haptics | A recoil kick on every shot. A warning pulse in both controllers that speeds up as enemies get closer to the tower. It works in both modes. |
| Heartbeat | Builds the longer you stay in the drone and fades once you're back at the tower. |

## The town

What the level needs, whatever it ends up looking like:

- A clock tower at the center. The nest is about 15 to 20 m up, with an open ledge on the front side and a solid wall behind, with the stairwell opening in it.
- A stairwell from a ground-floor door at the back of the tower up to the nest. Climbing it takes about 8 s.
- Big enough that walking from an edge to the tower takes about 60 s at wave-1 speed.
- A mix of stone (solid) and wood (thin) buildings. Several buildings have interiors that enemies walk through.
- At least 3 open routes inside the rifle's arc, 2 covered routes, and 2 back routes, and at least 4 spawn areas at the edges, out of the rifle's sight.
- Doorways and windows on covered routes wide enough for the drone (at least 1.2 m).

## Starting tuning values

Every number here is a starting point to tune in playtests. The owning ticket puts it in a config the team can edit.

| Value | Start | Ticket |
|---|---|---|
| Rifle arc | 60° left and right, 30° down to 10° up | WPN-01 |
| Rifle damage | 100 | WPN-01 |
| Scope magnification | 4x | WPN-02 |
| Rifle magazine / reload time | 5 rounds / 2 s | WPN-03 |
| Thin surfaces a shot can pass | 2 | WPN-04 |
| Sidearm damage / range | 50 / 30 m | WPN-05 |
| Sidearm magazine / reload time | 8 rounds / 1.5 s | WPN-05 |
| Enemy health / headshot multiplier | 100 / ×2 | ENM-01 |
| Enemy walk speed, wave 1 | 1.5 m/s | ENM-02 |
| Stair climb time | about 8 s | ENM-02, WLD-01 |
| Wave 1 size / extra enemies per wave | 5 / +2 | ENM-03 |
| Speed increase per wave | +8% | ENM-03 |
| Breather between waves | 10 s | ENM-03 |
| Drone top speed (horizontal / vertical) | 8 m/s / 4 m/s | DRN-02 |
| Drone snap turn | 30° | DRN-02 |
| Scanner range / tag aim cone | 15 m / 5° | DRN-04 |
| Danger meter fill / drain | +1 per s / −2 per s | DRN-07 |
| Danger thresholds | 10 s, 20 s | DRN-07 |
| Haptic warning start distance | 40 m | AUD-02 |
| Heartbeat audible from | 5 s of drone time | AUD-03 |
| Scores | see [Scoring](#scoring) | GFL-02 |

## Scope tiers

- **P0, bare minimum** (from the pitch): the town and tower nest; the mounted rifle with a working scope, magazine, bolt, and button reload; enemies that walk in, where one touch ends the run; a drone that can spot and tag enemies; score and game-over screens.
- **P1, core feel:** the danger meter and flanker, the sidearm, drone comfort options, spatial enemy audio, haptics, ambience, dusk lighting, a performance pass, and playtests.
- **P2, stretch:** wall bangs, heartbeat, drone feed effects, physical magazine reload, enemy models and animations, and set dressing.
- **Cut order if behind** (from the pitch): wall bangs first, then the heartbeat.

| If this breaks | Fall back to |
|---|---|
| The scope tanks the Quest frame rate | A cheaper zoom |
| The drone causes motion sickness | Fixed drone camera spots |
| Wall bangs are too complex | Tags only; shots need line of sight |
| Enemy pathing is buggy | Hand-placed waypoint routes |

## Schedule

Suggested targets. Today is 2026-11-26 and the demo is around Dec 5.

| Target | Milestone |
|---|---|
| Nov 28 | **M0 Foundation:** XR running on Quest, shared contracts, main scene |
| Dec 1 | **M1 First playable:** all P0 tickets done |
| Dec 3 | **M2 Core feel:** all P1 tickets done |
| Dec 4 | **M3 Stretch:** P2 as time allows; feature freeze at end of day |
| Dec 5 | Demo |

## Assumptions to confirm

The design Q&A didn't cover these. They're written down so nobody guesses differently. Change them here if the team disagrees.

1. Both weapons have unlimited spare magazines.
2. The headshot and wall-bang bonuses apply only to rifle kills.
3. The player's hands are hidden in drone mode.
4. The drone can be flown in the Ready state (as practice) as well as during a run.
5. Restart on the game-over panel starts a new run right away.
6. The control map above.
7. Door sounds are optional (P2).

## Decisions log

| Date | Decision |
|---|---|
| 2026-11-26 | The engine is Unity (the pitch's slide 1 speaker notes say Unreal; that's out of date). |
| 2026-11-26 | Meta XR SDK. Meta-only. Features are accepted on a real headset. |
| 2026-11-26 | Drone risk is hybrid: town enemies always walk in, plus a hidden drone-time meter that sends a flanker up the stairs. |
| 2026-11-26 | The drone view is a full takeover of the headset view. |
| 2026-11-26 | The drone finds hidden enemies with a short-range scanner that sees through walls. |
| 2026-11-26 | Tags last until the enemy dies. |
| 2026-11-26 | The drone is limited only by the map bounds: no battery, can't be destroyed. |
| 2026-11-26 | The drone hovers where you left it when you go back to the tower. |
| 2026-11-26 | Wall bangs go through thin materials only. Tagging is for visibility only. |
| 2026-11-26 | Waves with breaks between them. |
| 2026-11-26 | Rifle: 5-round magazine, bolt after each shot, button reload first, physical reload later. |
| 2026-11-26 | Sidearm: magazine and reload. |
| 2026-11-26 | The audio listener stays at the tower in drone mode. |
| 2026-11-26 | The danger meter is hidden from the player. |
| 2026-11-26 | Work is split into tickets in an open pool. Shared code lives in `Assets/Shared/`. The main scene is edited only through scene-lock tickets. Every pitch feature has a ticket, tiered P0, P1, or P2. |
