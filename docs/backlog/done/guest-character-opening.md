# Joining character selection

- Status: Done
- Priority: Medium
- Playtest: 2026-12-26 / Suggestion 6

## Design

[Character selection](../../design/game/character-selection.md) in `docs/design/game/character-selection.md`.

## Expected outcome

A joining player should see native character selection as the first interactive menu. Avoid a flash of the settings menu and avoid accepting input meant for another screen.

## Player journey

A joining player opens character selection and the first panel they
see is the character menu, ready to choose a subject. A brief view
of settings or an intermediate back action would suggest that the
wrong menu opened. Close, reopen, confirm or cancel without leaking
a click or reopening settings. Keep ordinary settings and the host's
own character selection working. Exercise the normal join and any
other guest entry points that share this flow.

## Run sheet

- [x] Check the first rendered frames and input from entry to selection and confirmation.
- [x] Check cancel, retry and rejoin, including a returning character that needs no new selection. Preserve the host flow.

## Outcome on 2026-12-26 UTC

Native Play activates the pre-run screen on mouse down. Previously a
later update revealed the portraits. The first live check saw portraits
in only two of the first three frames and Back left settings open.
Prepare the portraits before activation, hide the two settings panels
for guests and block the opening press on that page. Native Back closes
the entire screen. A guest can reopen it with Play. Repeated invitations
for the same run respect that dismissal. The next run can prompt again.
Leaving the guest role removes the listener and restores the panels.

Run `character-choice` on a fresh direct IP pair. Both clients reported
`0.1.0+51f247f1554c52b46c74142df018de3fb7adb3a5-dirty` and 375 verified
patches. The fixed Game Adapter SHA-256 starts with `2FEC5572C407`.
Setup took 2.7 s and the case passed in 47.0 s.

- Use the in-process pointer for Play and invoke the visible native Back
  button. Play, the host invitation and Play after dismissing that invitation
  each showed portraits in all three initial canvas frames. Both settings
  panels stayed inactive. The captured views showed the native portraits,
  details and confirmation. No opening press changed the selection or
  started a run. Both Back actions closed the screen immediately.
- The host picked subject 1 and started both runs. The guest confirmed
  0 then 1. Both peers saw the correct local and remote subjects on each
  run. Neither wrote solo unlocks. The fixture restored the original keys.
  No errors occurred. Both peers logged two example item warnings and the
  host rejected one stale update from the first run.
- Returning characters and tutorials still bypass the opening path before
  any invitation panel is activated. `GuestCharacterChoiceTests` covers
  that decision. Reused [rejoin](../done/connection-layout.md) and
  [restored character](../done/direct-custody.md) observations. This run exercised
  two fresh worlds. The solution built, 1,179 focused tests and 96 gates
  passed, and scoped formatting passed.
