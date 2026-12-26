# Continuous tool sounds

- Status: In progress
- Priority: High
- Playtest: 2026-12-26 / Issue 13

## Design

[Remote body presentation](../../design/surfaces/remote-body-presentation.md) in `docs/design/surfaces/remote-body-presentation.md`.

## Expected outcome

A listener should hear an active drill, silence while it is merely held and the natural ending of an attack sound on release. Audit all similar sustained attack tools, including their native stop behavior.

## Observations on `97b841330`

The host sent 1,324 heavy drill item-use updates in the resumed run and the guest also reported drill use. State updates alone cannot establish whether a sound began or ended. Check which events drive the remote source.

## Listening to a teammate

A teammate can equip a tool and carry it silently. A nearby listener
hears the same use start, cadence and natural release as the operator.
A stop, empty battery, change of hands or lost connection must leave no
continuing motor behind. Starting again must work immediately. Joining
during use should pick up the current sound without replaying the past.
Neither player should hear a second copy of their own action.

## Run sheet

- [ ] Compare press, hold, release, interrupted use, swapping and dropping for the drill and the other tools identified.
- [ ] Check the operator and nearby listener independently for idle loops, clipped tails, duplicated playback and recovery.
