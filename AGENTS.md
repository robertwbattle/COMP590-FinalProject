# Agent and contributor rules

Rules for AI agents and people working in this repository. Three people (Amit Khanal, Robert Battle, Jay Bhatta) share one Unity project. These rules keep version control clean and avoid merge conflicts.

## Project facts

- Engine: Unity 6000.5.9f1 (URP).
- Target: Meta Quest (Android).
- Remote: `https://github.com/robertwbattle/COMP590-FinalProject.git`, default branch `main`.
- Project pitch: `docs/BlindSpotPitch.pptx`.

Do not make design or implementation decisions about how the game works unless the user asks. Follow the user's direction.

## Ownership

Each person works inside their own folder:

| Person | Folder | Branch prefix |
|---|---|---|
| Amit Khanal | `Assets/Amit/` | `ak/` |
| Robert Battle | `Assets/Robert/` | `rb/` |
| Jay Bhatta | `Assets/Jay/` | `jb/` |

- Scripts, prefabs, materials, audio, and sandbox scenes go in the owner's folder (for example `Assets/Robert/Scripts/`, `Assets/Robert/Scenes/`).
- When the user names the person being worked for, keep edits inside that person's folder.
- Before editing anything outside that folder, or anything another person created, check with the user. The user checks with the team.

Shared files (coordinate before changing; a PR that touches them needs a teammate review):

- `Assets/Shared/`
- `ProjectSettings/`
- `Packages/manifest.json`, `Packages/packages-lock.json`
- `Assets/Settings/`
- `Assets/Scenes/` (the shared game scenes)
- `Assets/InputSystem_Actions.inputactions`
- `.gitignore`, `.gitattributes`
- `README.md`, `CREDITS.md`, `AGENTS.md`, `CLAUDE.md`

## Branches

- Never commit directly to `main`.
- Branch names use `<initials>/<short-topic>`, for example `rb/rifle-scope`, `ak/drone-controls`, `jb/enemy-spawns`.
- One topic per branch. Keep branches short-lived and merge often.
- Create a branch from an up-to-date `main`:

  ```
  git switch main
  git pull --ff-only origin main
  git switch -c <initials>/<short-topic>
  ```

## Syncing with main

Sync before starting work and before every push:

```
git fetch origin
git log HEAD..origin/main --oneline   # any output means main has moved
git rebase origin/main
```

- Rebase only your own branch. Never rebase or rewrite `main` or a branch someone else is using.
- After a rebase of an already-pushed branch, push with `git push --force-with-lease`. Never use plain `--force`, and never force-push `main`.

## Commits

- Small, focused commits with imperative messages (`Add bolt reload to rifle`, not `added stuff`).
- Stage explicit paths. Avoid `git add -A` or `git add .` when shared files show up in `git status`.
- Commit every new asset together with its `.meta` file.
- Changes to shared settings go in their own commit, and the PR description names them.
- Every third-party asset (name, source, license) is recorded in `CREDITS.md` in the same commit that adds it. Create `CREDITS.md` if it does not exist yet.

## Pushing and pull requests

```
git fetch origin
git rebase origin/main
git push -u origin <branch>
gh pr create --base main --title "<short summary>" --body "<what changed and how it was tested>"
```

- The PR description lists what changed, how it was tested (Editor, simulator, or headset), and any shared files touched.
- If the PR touches no shared files, the author may merge it once it is rebased on `main` and the project opens and compiles without errors.
- If the PR touches any shared file, a teammate reviews and approves it before merge.
- Merge with the GitHub merge button. Delete the branch after merging.
- After a merge, everyone updates their local `main` (`git switch main && git pull --ff-only`) and rebases open branches onto it.

## Unity rules that affect version control

1. Scenes and prefabs are the main conflict source.
   - Only one person edits a given shared scene at a time. Confirm with the user before modifying one.
   - Put work in prefabs or in sandbox scenes inside your own folder. Add finished prefabs to the shared scene in a separate, small change.
   - Do not open and re-save a scene or prefab that is not meant to change. Unity writes noisy diffs.
2. Never delete, regenerate, or hand-edit `.meta` GUIDs. Move or rename assets inside the Unity Editor, or move the `.meta` file with the asset.
3. Do not commit generated or machine-local files: `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `obj/`, `Build/`, `Builds/`, IDE folders, `.apk` files. Do not force-add ignored files.
4. Unity often modifies `ProjectSettings/*`, `Assets/Settings/*`, and `Packages/manifest.json` when the project is opened. Run `git diff --stat` before committing and revert unintended changes with `git restore <file>`.
5. Everyone uses Unity 6000.5.9f1. Do not upgrade the editor or packages without team agreement.

## One-time setup per clone

- Asset Serialization stays on Force Text and Version Control Mode stays on Visible Meta Files.
- Register the merge driver that `.gitattributes` references (the path depends on the Unity install):

  ```
  git config merge.unityyamlmerge.name "Unity SmartMerge"
  git config merge.unityyamlmerge.driver '"<UnityInstall>/Editor/Data/Tools/UnityYAMLMerge" merge -p %O %B %A %A'
  ```

- `.gitattributes` defines Git LFS patterns for binary assets. Run `git lfs install` once before adding large binaries, and check with `git lfs ls-files`. Large videos stay out of the repository and are linked from the README.
- `gh auth login` once, for opening PRs from the command line.

## Agent checklist

Before editing:

1. `git status` and `git branch --show-current`. If on `main`, create a branch.
2. `git fetch origin`. If `git log HEAD..origin/main --oneline` shows commits, rebase.
3. Confirm the files to be touched are in the right person's folder and are not shared.

Before committing:

1. `git diff --stat`. Revert unexpected changes to `.asset`, `ProjectSettings`, `.unity`, and `.prefab` files.
2. Every new asset has its `.meta` staged. No ignored or generated files are staged. Outside assets are in `CREDITS.md`.
3. Stage explicit paths.

Before pushing:

1. Rebase on `origin/main` and resolve conflicts.
2. `git push -u origin <branch>` and open a PR. If it touches shared files, request a teammate review.

## Resolving conflicts

- C# scripts: resolve normally, keeping both sides' intent, then confirm the project compiles in the Editor.
- Scenes, prefabs, and ScriptableObjects (YAML): do not hand-merge unless the conflict is trivial. Take one side (`git checkout --ours <file>` or `git checkout --theirs <file>`), then redo the smaller change in the Editor.
- `.meta` conflicts: two assets claiming one GUID. Keep the GUID existing references use and let the Editor regenerate the other.
- `Packages/manifest.json` and `packages-lock.json`: keep both sides' dependencies and let Unity regenerate the lock file.
- When unsure, stop and ask the user.

## Do not

- Commit builds (`.apk`), large recordings, or course PDFs.
- Rename or move folders or files that others are working on.
- Reformat whole files (line-ending or whitespace sweeps).
- Delete template leftovers (`Assets/TutorialInfo`, `Assets/Scenes/SampleScene.unity`, `Assets/Readme.asset`) without team agreement.
- Merge a PR that touches shared files without a teammate's approval.
