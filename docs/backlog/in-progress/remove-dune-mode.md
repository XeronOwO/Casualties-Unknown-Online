# Remove the dune mode command

- Status: In progress
- Priority: Medium
- Playtest: 2026-12-26 / Issue 11

## Design

[Console](../../design/mechanics/console.md) in `docs/design/mechanics/console.md`.

## Expected outcome

The special mode has no clear ordinary play purpose and cannot be turned off through the command. Remove `dunemode` from multiplayer command access. Preserve ordinary Dune character gameplay.

## Observations on `97b841330`

The two peers reported 17 Unity errors involving the missing main texture property and 11 stencil warnings for the Dune material. Native DuneMode.Update assigns this material to randomly selected renderers and UI objects. Check entry through native command fallback as well as the online catalog.

## Run sheet

- [ ] Check dispatch, fallback, help, suggestions and all aliases for host and guest.
- [ ] Verify the retired action is unreachable and independent character features still work.
