# Tickets

All work on Blind Spot is split into tickets. Each ticket is one markdown file in this folder. Anyone can take any ticket that's ready.

- [BOARD.md](BOARD.md): every ticket at a glance, by priority, plus the dependency graph.
- `<ID>-<slug>.md`: one ticket. The block at the top holds its status, assignee, priority, and what it's waiting on.
- [_TEMPLATE.md](_TEMPLATE.md): copy it to make a new ticket.
- `board.sh`: prints the live status of every ticket and which ones can be started now.

Read [../GAME_DESIGN.md](../GAME_DESIGN.md) and [../SYSTEMS.md](../SYSTEMS.md) before your first ticket. The branch and PR rules in [AGENTS.md](../../AGENTS.md) still apply.

## Ticket fields

| Field | Meaning |
|---|---|
| `status` | `Open`, `In progress`, or `Done` |
| `assignee` | Who has it. Empty when Open. |
| `priority` | `P0` bare minimum, `P1` core feel, `P2` stretch |
| `size` | `S` half a day or less, `M` about a day, `L` two days or more |
| `track` | Which system it belongs to (see [SYSTEMS.md](../SYSTEMS.md)) |
| `blocked_by` | Tickets that must be Done before this one can start |
| `scene_lock` | `true` if the ticket edits `Assets/Scenes/Main.unity` |

Status lives only in the ticket files, never in BOARD.md. That way two people claiming different tickets never edit the same file.

## See what's available

```
git switch main && git pull --ff-only
sh docs/tickets/board.sh            # every ticket
sh docs/tickets/board.sh --ready    # only tickets you can take right now
gh pr list                          # claims that haven't merged yet
```

`board.sh` reads the files in your current checkout, so run it on an up-to-date `main`.

A ticket is **ready** when its status is Open and every ticket in `blocked_by` is Done. A scene-lock ticket is also only ready when no other scene-lock ticket is in progress.

## Claim a ticket

1. Pick a ready ticket. Take P0 before P1 and P1 before P2.
2. Make sure nobody has claimed it in a PR that hasn't merged yet: `gh pr list --search "<ID>"`.
3. Branch from an up-to-date `main`, using the ticket ID in the branch name:
   ```
   git switch -c <initials>/<ID>-<short-topic>     # e.g. ak/DRN-02-drone-flight
   ```
4. In the ticket file, set `status: In progress` and `assignee: <Your Name>`. Commit only that change (`Claim DRN-02`).
5. Push and open a **draft** PR titled `<ID>: <ticket title>` right away. The draft PR is your claim; it shows up in `gh pr list` before anything merges.

If two people claim the same ticket, the older PR keeps it. The other person closes theirs and picks something else.

## Work on it

- Work goes in your own folder (`Assets/<YourName>/<Track>/`), the same as in AGENTS.md. Shared contracts go in `Assets/Shared/` with a teammate review.
- Stay inside the ticket. If you find extra work, write a new ticket instead of growing this one.
- If the ticket builds on a prefab in someone else's folder, check with that person before you edit it.
- Tick the acceptance criteria checkboxes in the ticket file as you go.

## Finish it

1. Every acceptance criterion is checked. Anything a player sees, hears, or feels is checked in Play Mode with the Meta XR Simulator. For P0 tickets a headset check is optional: where a criterion says "in the headset" or "Build And Run", the simulator plus a successful Android build counts. If a criterion can't be checked in the simulator at all (Quest frame rate, haptics, comfort), leave it unticked, say why in the ticket's Notes, and it doesn't block Done.
2. Set `status: Done` in the ticket file, in the same PR.
3. Rebase on `origin/main` and mark the PR ready for review. The description says which ticket it is, how you tested it, and which shared files it touches.
4. Merge it following AGENTS.md. A PR that touches shared files needs a teammate's approval first. The ticket is Done on `main` once the PR merges.

## Give a ticket back

Set `status: Open`, clear `assignee`, and close the draft PR. Add anything useful you learned to the ticket's Notes section in a small PR, or tell the team.

## Scene lock

Only tickets with `scene_lock: true` may edit `Assets/Scenes/Main.unity` and the build scene list. Only one of them can be in progress at a time.

- `board.sh` shows when a scene-lock ticket is in progress, and won't list another one as ready.
- Do the scene change in one sitting and merge it the same day.
- Never save `Main.unity` from any other ticket. If Unity changes it anyway, throw the change away: `git restore Assets/Scenes/Main.unity`.

## Add a new ticket

1. Copy `_TEMPLATE.md` to `<TRACK>-<next number>-<short-slug>.md`.
   Tracks: `FND` foundation, `WLD` world, `ENM` enemies, `WPN` weapons, `DRN` drone, `GFL` game flow, `AUD` audio and presence, `SCN` scene integration, `REL` release.
2. Fill in every section. Write acceptance criteria that someone else can check.
3. Add a row to BOARD.md (and to the graph if it's P0).
4. Commit it on a branch and open a PR, alone or together with related work.

## Suggested way to split the work

The pool is open, but sticking to one track keeps you in your own folder, because later tickets in a track build on the earlier ones. The roles from the pitch are a good default:

| Person | Tracks |
|---|---|
| Amit | Drone |
| Robert | Weapons, Game flow |
| Jay | World, Enemies, Audio |

Foundation, Integration, and Release tickets go to whoever is free.

Day one has three tickets ready, one for each person:

- **FND-01** is the bottleneck. Most VR work waits on it, so take it first.
- **FND-02** is small, and it unblocks Enemies and Game flow.
- **WLD-01** (the greybox town) needs nothing to start.

The drone chain (FND-01 → FND-03 → DRN-01 → DRN-04 → DRN-05) is the longest path to the first playable version.
