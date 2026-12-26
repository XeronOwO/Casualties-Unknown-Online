# Chip command targets

- Status: In progress
- Priority: Medium
- Playtest: 2026-12-26 / Issue 9

## Design

[Console](../../design/mechanics/console.md) in `docs/design/mechanics/console.md`.

## Expected outcome

Use `unchipped <true|false> [target]`. True removes the chip and false restores it. With no target, affect only the invoking player. Keep the value and selector in separate positions.

## Run sheet

- [ ] Align parsing, help, completion and success or refusal messages. Reject ambiguous forms without applying changes.
- [ ] Test host and member defaults, explicit other and group selectors, effects and state on both sides.
