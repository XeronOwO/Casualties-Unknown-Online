# Spectator visibility rules

- Status: In progress
- Priority: High
- Playtest: 2026-12-26 / Suggestion 2

## Design

[Spectator](../../design/mechanics/spectator.md) in `docs/design/mechanics/spectator.md`.

## Expected outcome

Dead, unconscious and sleeping players, and others in equivalent incapacitated states, should be able to enter spectator view as a normal multiplayer feature. Give the host control over visibility to limit scouting. Move the followed player’s screen effects and critical sounds to multiplayer rules.

## Run sheet

- [ ] Cover entry, switching targets, loss of a target, waking, revival and exit. Test visibility limits and effect and sound policy for each state.
- [ ] Provide a separate host permission for free camera. Suppress target effects and sounds throughout free view. Verify `gamemode` keeps working and takes precedence, including transitions back.
