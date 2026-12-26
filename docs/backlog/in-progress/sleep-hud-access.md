# Sleep controls during play

- Status: In progress
- Priority: High
- Playtest: 2026-12-26 / Issue 1

## Design

[Sleep HUD](../../design/surfaces/sleep-hud.md) in `docs/design/surfaces/sleep-hud.md`.

## Expected outcome

When someone sleeps, an awake teammate may check who is resting several times. A sleeper may decide to wake later. Closing the current panel loses both paths until the roster changes. Keep the compact count and remove the separate close action. This keeps a single reversible way to show and hide details.

## Run sheet

- [ ] Expand, collapse and reopen with an unchanged roster on both sides. Preserve wake eligibility and reasons.
- [ ] Yield to menus and text entry, return in compact form and disappear when sleep ends.
