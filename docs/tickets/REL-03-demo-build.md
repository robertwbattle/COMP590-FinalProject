---
id: REL-03
title: Demo build and gameplay recording
status: Open
assignee:
priority: P0
size: S
track: Release
blocked_by: [SCN-03, SCN-04]
scene_lock: false
---

# REL-03: Demo build and gameplay recording

## Goal

A tested build on the headset for the final demo, plus a recording to show if anything goes wrong live.

## Requirements

- After feature freeze, build the APK from the latest `main` and install it on the demo headset.
- Run through the demo checklist on the headset:
  - start a run
  - shoot through the scope
  - work the bolt and reload
  - switch to the drone, fly, tag, switch back, and see the outline
  - wall bang (if merged)
  - sidearm on the stairs (if merged)
  - flanker (if merged)
  - game over and restart
- Record a few minutes of gameplay with the Quest's recording or casting.
- Upload the video outside the repo and add the link to README.md.
- Never commit the APK or the video.

## Acceptance criteria

- [ ] Every checklist item that's merged works on the demo headset.
- [ ] The video link is in README.md (teammate reviewed).
- [ ] No APK or video file is committed (`git status` is clean of them).

## Where the work goes

- README.md.
- Shared files touched: `README.md` (needs teammate review).
