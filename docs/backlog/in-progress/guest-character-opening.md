# Joining character selection

- Status: In progress
- Priority: Medium
- Playtest: 2026-12-26 / Suggestion 6

## Design

[Session lifecycle](../../design/model/session-lifecycle.md) in `docs/design/model/session-lifecycle.md`.

## Expected outcome

A joining player should see native character selection as the first interactive menu. Avoid a flash of the settings menu and avoid accepting input meant for another screen.

## Run sheet

- [ ] Check the first rendered frames and input from entry to selection and confirmation.
- [ ] Check cancel, retry and rejoin, including a returning character that needs no new selection. Preserve the host flow.
