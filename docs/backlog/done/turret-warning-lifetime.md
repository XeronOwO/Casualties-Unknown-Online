# Turret self-destruct warning

- Status: Done
- Priority: High
- Playtest 2027-01-01 · Case 54

## Design

A damaged turret warns nearby players while it can still explode. Removing
the turret during the countdown should silence that turret immediately.
Other active warnings and the sound of a real explosion must remain audible.

See [`docs/design/mechanics/enemy-combat.md`](../../design/mechanics/enemy-combat.md).

## Run sheet

- [x] Identify how the native countdown owns its warning sound and compare
  it with replicated playback on the host and a guest.
- [x] Dismantle a warning turret with a plasma cutter. Check destruction,
  other removal paths and leaving the layer. Verify that no warning survives
  removal or restarts from a delayed update on either peer.
- [x] Keep a second turret counting down. Verify that only the removed
  turret falls silent, distance still affects playback and an uninterrupted
  countdown still warns and detonates normally.

## Reproduction and approach

With build `c31581e81`, use a plasma cutter on a normal turret in a
two-player Direct IP room. Both peers observed health changing from 500 to
350, 200 and 50 before removal. Each started a spatial warning below 350.
After the turret disappeared, both peers still had the same playing source
with no parent. The native clip lasts just over two seconds.

`TurretScript.Update` passes a null follow target to `Sound.Play`. The
game already parents the sound object when given a transform. Bind only
`turretcount` to its own turret on each client. This covers destruction,
a replicated removal and scene teardown without cancelling another
warning, the targeting cue, gunfire or a detonation. The ceiling turret
uses a separate tracking sound and has no such countdown.

## Verification

The Release build and 339 focused tests passed, including
`TurretCountdownTests.OnlyTheSelfDestructWarningFollowsTheTurretThatStartedIt`.
The test reads the game's update method and checks that the only change
is the follow argument of this specific sound call. The 45 related
repository checks and the format check passed.

Tested signed build `3d033374f` in two isolated Direct IP clients with
61 deployed files verified on each. Use `encounter-stage` to spawn the
normal turret on the host, `encounter-read` to inspect independent sound
sources and the native plasma cutter action to damage the turret. Observe
the same positions on both clients.

- Host cutting, then guest cutting in a separate trial, each started one
  attached spatial warning per peer at 200 health. It continued at 50.
  On the lethal hit, both the turret and its source were absent at the
  next observation on both clients. Neither removal triggered a blast.
- During the guest trial a second turret was already counting down.
  Both clients retained the second source with its original instance ID.
  At detonation both clients had an explosion sound and zero countdowns.
  The normal self-destruct event reached the guest.
- With two new countdowns running, directly destroying one turret stopped
  only its source. A layer descent removed the second source on both
  peers within half a second of arming. Both were still silent after
  loading the next layer. No stale warning was observed.
- Nearby and distant warnings retained their own positions and full
  spatial blend. The clients were muted. The checks cover source lifetime,
  playback and spatial settings, not perceived loudness.
