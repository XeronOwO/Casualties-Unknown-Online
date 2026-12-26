# First actions of new enemies

- Status: In progress
- Priority: High
- Playtest: 2026-12-26 / Log review

## Design

[`docs/design/mechanics/enemy-combat.md`](../../design/mechanics/enemy-combat.md)

## Observations on `97b841330`

The host announced four chases and seven bites from eleven newly spawned cave ticks. The guest discarded all eleven first actions before binding the corresponding enemies 0–57 ms later on its own clock. Whether any bite would have hit is unknown.

## Run sheet

- [ ] Cover every affected attack family. Preserve ownership of hit tests and order around creation without replaying stale, duplicate or previous-layer attacks.
- [ ] Exercise creation and attacks in both delivery orders. Check resulting actions on both peers, death before binding, timeout and reset.
