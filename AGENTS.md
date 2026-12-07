# Repository rules

Rules for AI agents and contributors working in this repository.

## Project facts

- Engine: Unity 6000.5.9f1 (URP).
- Target: Meta Quest (Android).
- Remote: `https://github.com/robertwbattle/COMP590-FinalProject.git`, default branch `main`.
- Game scene: `Assets/Scenes/Main.unity`.
- Design and architecture: `docs/GAME_DESIGN.md` and `docs/SYSTEMS.md`.

Do not make design or implementation decisions about how the game works unless the user asks. Follow the user's direction.

## Layout

- Each system has its own folder under `Assets/` (for example `Assets/Drone/`, `Assets/Weapons/`), with its own assembly definition. `docs/SYSTEMS.md` lists them.
- Systems talk only through the contracts in `Assets/Shared/`. Changes there affect every system.
- Third-party files go in `Assets/<System>/ThirdParty/<pack name>/` and get a row in `CREDITS.md` in the same commit.

## Branches and pull requests

- Never commit directly to `main`. Work on a short-lived topic branch created from an up-to-date `main`.
- Rebase on `origin/main` before pushing. After a rebase of a pushed branch, push with `git push --force-with-lease`, never plain `--force`. Never rewrite `main`.
- Small, focused commits with imperative messages. Stage explicit paths.
- A pull request lists what changed and how it was tested (Editor, simulator, or headset).

## Unity rules that affect version control

1. `Main.unity` and shared prefabs are the main conflict source. Do not open and re-save a scene or prefab that is not meant to change.
2. Commit every new asset together with its `.meta` file. Never delete, regenerate, or hand-edit `.meta` GUIDs. Move or rename assets inside the Unity Editor, or move the `.meta` file with the asset.
3. Do not commit generated or machine-local files: `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `obj/`, `Build/`, `Builds/`, IDE folders, `.apk` files.
4. Unity often modifies `ProjectSettings/*`, `Assets/Settings/*`, and `Packages/manifest.json` when the project is opened. Run `git diff --stat` before committing and revert unintended changes with `git restore <file>`.
5. Do not upgrade the editor or packages without the user's agreement.
6. Scenes, prefabs, and ScriptableObjects (YAML) are not hand-merged unless the conflict is trivial. Take one side, then redo the smaller change in the Editor.

## One-time setup per clone

- Asset Serialization stays on Force Text and Version Control Mode stays on Visible Meta Files.
- Register the merge driver that `.gitattributes` references (the path depends on the Unity install):

  ```
  git config merge.unityyamlmerge.name "Unity SmartMerge"
  git config merge.unityyamlmerge.driver '"<UnityInstall>/Editor/Data/Tools/UnityYAMLMerge" merge -p %O %B %A %A'
  ```

- `.gitattributes` defines Git LFS patterns for binary assets. Run `git lfs install` once before adding large binaries.

## Do not

- Commit builds (`.apk`) or large recordings.
- Reformat whole files (line-ending or whitespace sweeps).
- Delete template leftovers (`Assets/TutorialInfo`, `Assets/Scenes/SampleScene.unity`, `Assets/Readme.asset`) without the user's agreement.
