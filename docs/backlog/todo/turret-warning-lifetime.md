# Turret self-destruct warning

- Status: Todo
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
