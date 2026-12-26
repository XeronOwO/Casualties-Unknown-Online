# Remove the dune mode command

- Status: Todo
- Priority: Medium
- Playtest: 2026-12-26 / Issue 11

## Design

[Console](../../design/mechanics/console.md) in `docs/design/mechanics/console.md`.

## Expected outcome

The special mode has no clear ordinary play purpose and cannot be turned off through the command. Remove `dunemode` from multiplayer command access. Preserve ordinary Dune character gameplay.

## Run sheet

- [ ] Check dispatch, fallback, help, suggestions and all aliases for host and guest.
- [ ] Verify the retired action is unreachable and independent character features still work.
