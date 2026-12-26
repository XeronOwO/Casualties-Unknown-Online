# Continuous tool sounds

- Status: Todo
- Priority: High
- Playtest: 2026-12-26 / Issue 13

## Design

[Remote body presentation](../../design/surfaces/remote-body-presentation.md) in `docs/design/surfaces/remote-body-presentation.md`.

## Expected outcome

A listener should hear an active drill, silence while it is merely held and the natural ending of an attack sound on release. Audit all similar sustained attack tools, including their native stop behavior.

## Observations on `97b841330`

The host sent 1,324 heavy drill item-use updates in the resumed run and the guest also reported drill use. State updates alone cannot establish whether a sound began or ended. Check which events drive the remote source.

## Run sheet

- [ ] Compare press, hold, release, interrupted use, swapping and dropping for the drill and the other tools identified.
- [ ] Check the operator and nearby listener independently for idle loops, clipped tails, duplicated playback and recovery.
