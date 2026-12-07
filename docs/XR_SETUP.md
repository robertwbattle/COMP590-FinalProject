# XR setup

How to run Blind Spot in the Meta XR Simulator, on a Quest headset, and through Quest Link.

The project uses Unity 6000.5.9f1 (URP), the Meta XR SDK 209.0.0 (Core, Interaction SDK, Audio SDK) and the Unity OpenXR Plugin 1.17.1. The Meta packages come from Meta's scoped registry (`https://npm.developer.oculus.com`), which `Packages/manifest.json` already lists. A fresh clone needs no extra setup.

## Main way to test: Meta XR Simulator

The Meta XR Simulator runs the game in Play Mode without a headset. It works on Apple Silicon Macs and on Windows.

### One-time install

1. Install the standalone simulator from Meta: https://developers.meta.com/horizon/downloads/package/meta-xr-simulator/
   - On macOS it goes to `/Applications/MetaXRSimulator.app`.
   - If it isn't installed, the Editor offers to download it the first time you activate it.
2. No Unity package is needed. The Meta XR Core SDK finds the installed app.

### Turn it on (every Editor session)

1. Open the project and the game scene, `Assets/Scenes/Main.unity`, or any scene with the `PlayerRig` prefab, for example `Assets/Foundation/Scenes/XR_Smoke.unity`.
2. Activate the simulator, either way:
   - Click the **Meta XR Simulator** button in the Meta toolbar, at the top of the Editor.
   - Or use **Window > Meta > Meta XR Simulator > Activate**.
   The Console prints `Meta XR Simulator is activated`.
3. Press Play. The simulator window opens and shows the headset view.
4. To go back to normal Play Mode, use **Window > Meta > Meta XR Simulator > Deactivate**.

Activation is per Editor session, not saved in the project. Activate it again after restarting Unity.

Only one Editor should use the simulator at a time.

### Controls (keyboard and mouse)

These are the simulator's default bindings. **Input bindings** in the simulator window shows the full list, and you can change them there.

The simulator drives one input at a time, the left or the right controller. Most keys act on that one.

| Action | Key |
|---|---|
| Move the headset forward / left / back / right | W / A / S / D |
| Move the headset up / down | R / F |
| Turn the headset | Arrow keys, or hold the right mouse button and move the mouse |
| Tilt the headset left / right | Q / E |
| Switch the active input (left controller ⇄ right controller) | `]` (next) / `[` (previous) |
| Reset the controller poses | Space |
| Index trigger | T |
| Grip (hand trigger) | U |
| A on the right controller, X on the left | B |
| B on the right controller, Y on the left | N |
| Menu | M |
| Thumbstick up / left / down / right | Y / G / H / J |
| Thumbstick click | I |

Blind Spot's buttons, from [GAME_DESIGN.md](GAME_DESIGN.md#player-and-controls):

| Game action | In the simulator |
|---|---|
| Fire (index trigger) | Select the controller with `[` / `]`, then T |
| Grab the rifle, draw the sidearm (grip) | U |
| Reload (A on the right, X on the left) | B on the controller holding the weapon |
| Switch tower ⇄ drone (Y, left controller) | Select the left controller, then N |
| Drone: move (left thumbstick) | Select the left controller, then Y / G / H / J |
| Drone: up, down, snap turn (right thumbstick) | Select the right controller, then Y / G / H / J |

#### Pointing at UI

Turn on **Point & click**: **Inputs** panel > **Keyboard and mouse** > **Point & click**. The active controller's ray then follows the mouse cursor, and clicking acts on the controller chosen under **Action input**. Turn on **ISDK pointer offset** in the same panel, because the project uses the Interaction SDK's ray interactor.

### What the simulator can't check

Quest frame rate, haptics, and comfort can only be checked on a headset.

## Build And Run on a Quest

### Put the Quest in developer mode (once per headset)

1. Join or create an organization at https://developers.meta.com/horizon/ (any free account works).
2. In the Meta Horizon app on your phone, select the headset, then **Headset settings > Developer mode**, and turn it on.
3. Restart the headset.
4. Connect it to the computer with a USB-C cable, put it on, and accept **Allow USB debugging** (tick "Always allow from this computer").

### Build And Run (macOS and Windows)

1. **File > Build Profiles**. Select **Android**. If it isn't the active platform, click **Switch Platform**. The project is already set up for Quest:
   - IL2CPP, ARM64, Vulkan
   - minimum API level 32, target API level 34
   - ASTC textures
   - OpenXR with the Meta XR feature group
2. The scene list already contains `Assets/Scenes/Main.unity`. To test a sandbox scene instead, add it to the list (for example `XR_Smoke`).
3. Under **Run Device**, pick the Quest. If it isn't listed, click **Refresh** and check the USB debugging prompt in the headset.
4. Click **Build And Run** and save the APK under `Builds/`, which is git-ignored.
5. The app starts on the headset. Later, it's under **Library > Unknown Sources**.

On macOS this is the only way to run on the headset.

## Quest Link with Play Mode (Windows only)

Quest Link doesn't work on macOS.

1. Install the Meta Horizon Link app on the PC (https://www.meta.com/help/quest/articles/headsets-and-accessories/oculus-link/set-up-link/).
2. In the Link app, go to **Settings > General** and turn on **Unknown Sources**. Then go to **Settings > Beta** and turn on **Developer Runtime Features**.
3. Connect the headset with a USB-C cable (or Air Link) and start Link from the headset's quick settings.
4. In Unity, deactivate the Meta XR Simulator if it's on.
5. Press Play. The scene runs in the headset.

Link uses the PC's GPU, which means its frame rate says nothing about standalone Quest performance.

## Project settings made for Quest

These were applied with Meta's Project Setup Tool (**Edit > Project Settings > Meta XR**). Open that page to see anything that's still outstanding.

- XR Plug-in Management uses the OpenXR loader for Android and Standalone (Standalone is used by the simulator and Link).
- OpenXR features on:
  - Meta XR feature, foveation, subsampled layout (Android)
  - Oculus Touch Controller interaction profile, plus the proximity profile
- Android: IL2CPP, ARM64, Vulkan only, minimum API 32, target API 34, GameActivity entry point, ASTC textures, legacy graphics jobs, single-pass instanced stereo rendering.
- Quality: 1 pixel light, per-texture anisotropic filtering.
- Audio spatializer and ambisonic decoder: Meta XR Audio.
- Android audio output is reopened whenever the headset regains VR focus (`QuestAudioOutput` in `Assets/Audio/`), which keeps game audio from going silent.
- Scripting define `OVR_DISABLE_HAND_PINCH_BUTTON_MAPPING`, as the Setup Tool recommends.
- `Assets/Plugins/Android/AndroidManifest.xml` is generated by the Meta SDK.

Setup Tool suggestions not applied:

- **Disable HDR, set MSAA, on-tile post-processing.** These would change the URP assets in `Assets/Settings/`.
- **Hand tracking.** The game uses controllers only.
- **Application SpaceWarp, Android manifest sync.** These are optional.

## The `PlayerRig` prefab

`Assets/Foundation/Prefabs/PlayerRig.prefab` is the rig to drop into any sandbox scene. Put it at the spot where the player stands.

- `OVRCameraRig` with a floor-level tracking origin, which uses the player's real height.
- `OVRComprehensiveInteractionRig` from the Interaction SDK, for both controllers (and hands): grab, distance grab, ray (trigger to select) and poke. Controller models are shown.
- The Interaction SDK's locomotion (teleport, thumbstick turning and moving) is turned off: `Locomotor`, `LocomotionControllerInteractorGroup`, `MicroGesturesLocomotionHandInteractorGroup`, `ScrollLocomotionGate`, `LocomotionOutput`. The player never moves in Blind Spot, and the thumbsticks are for the drone.

To make an object grabbable, or a canvas work with ray and poke, right-click it in the Hierarchy and use **Interaction SDK > Add Grab Interaction**, **Add Ray Interaction**, or **Add Poke Interaction**. The `XR_Smoke` scene shows all three.

## Known issues

- **Console errors about `EnvironmentDependencyValues`.** On macOS with Android as the active platform, Unity's asset import workers log `EnvironmentDependencyValues requested are different than current active one ... graphicsApiMask` errors on every domain reload, including entering Play Mode. They come from Unity, not from project code, and don't affect the game. The import worker logs also show `missing Metal Toolchain`. Installing it may help: `xcodebuild -downloadComponent MetalToolchain`.
- **Unity edits `ProjectSettings/TagManager.asset` on open.** The Interaction SDK adds about 18 tags (`QDSUI*`, `Locomotion`) to it. The game does not use these tags, and `git restore ProjectSettings/TagManager.asset` reverts the change.
