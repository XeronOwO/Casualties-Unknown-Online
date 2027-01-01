# Turret self-destruct warning

- Status: In progress
- Priority: High
- Playtest 2027-01-01 · Case 54

## Design

A damaged turret warns nearby players while it can still explode. Removing
the turret during the countdown should silence that turret immediately.
Other active warnings and the sound of a real explosion must remain audible.

See [`docs/design/mechanics/enemy-combat.md`](../../design/mechanics/enemy-combat.md).

## Run sheet

- [ ] Identify how the native countdown owns its warning sound and compare
  it with replicated playback on the host and a guest.
- [ ] Dismantle a warning turret with a plasma cutter. Check destruction,
  other removal paths and leaving the layer. Verify that no warning survives
  removal or restarts from a delayed update on either peer.
- [ ] Keep a second turret counting down. Verify that only the removed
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
