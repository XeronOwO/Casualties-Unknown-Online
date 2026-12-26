# Continuous tool sounds

- Status: Done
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

## Source audit and decision

The native table has 31 automatic attacks. Four guns fire through
`GunScript`. Of the 27 others, 24 play swing clips, the mini laser drill
and plasma cutter play a laser clip each time an attack starts and the
heavy drill alone drives a sustained source. The torch and jetpack use
different continuous effects unrelated to attacks. Swing and laser sounds
already travel through the character sound relay and finish independently
of the held object.

`CustomItemBehaviour.Update` runs the heavy drill while the active
hand holds it and `attackCooldown` exceeds -0.1 seconds. A remote body
clears that pose input to zero every frame. Zero satisfies the motor test
indefinitely. The drill requests no swing animation, so a swing flag cannot
describe its use. A carried-item snapshot is equally ambiguous.

Report motor drive with the player's current state when an attack
starts, even if it misses. The native return value reports a hit and gates battery drain.
The listener's source stays on the remote body so replacing an inventory
model cannot cut the sound. Follow the native pitch and volume
ramps. Release the motor on interruption or expired reports, including
before relaying to other listeners. Keep the original single-player path.

## Run sheet

- [x] Compare press, hold, release, interrupted use, swapping and dropping for the drill and the other tools identified.
- [x] Check the operator and nearby listener independently for idle loops, clipped tails, duplicated playback and recovery.

## Verification on 2026-12-27

Both direct-IP clients loaded
`0.1.0+a2dfefa316d0a8ebf3199a13b0171c3775c8f4d6-dirty` with 375 verified
patch targets. Adapter, runtime and protocol SHA-256 prefixes were
`779B3D2D297D`, `885CCD7280E8` and `8AB382B81AF9`.

Run `tool-sounds` on an owned pair with empty hands. It equips a real
tool, waits for the visible counterpart, invokes `Body.UseItemInHand`
repeatedly and samples matching Unity sources each frame. An earlier
build mistook a hit for the start of use. It produced no drive during
60 drill cycles aimed into the air. The corrected build passed.

| Action | Host fade frames | Guest fade frames |
| --- | ---: | ---: |
| Host released | 65 | 62 |
| Host changed active hand | 57 | 78 |
| Host dropped the tool | 54 | 69 |
| Guest ran out of charge while still pressing | 46 | 50 |

Idle produced zero voices. Each operation started one source per client,
reached full volume, decayed over the frames above and stopped. Reuse
after release and after switching back both worked. Three uses apiece of
the host laser drill, guest plasma cutter and host pickaxe registered
three matching clips per role and tool. The native attack paths account
for the other definitions. The case measures playback and gain with
the test listener muted. It does not measure perceived loudness.
No in-case errors or host warnings occurred. The guest warned twice
about empty inventory registration after the fixture emptied the slots.

The solution built cleanly. All 8,314 functional and 948 normative
tests passed, including a three-node simulation of guest use, loss of
reports, silence at the relay and listener, recovery and release.
A new listener receives the same current flag on each stream update.
Joining mid-use was checked by inspection of the per-recipient stream.
Scoped formatting passed with the workspace loading warning.
