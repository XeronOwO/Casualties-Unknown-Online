# Spawned characters

- Status: In progress
- Priority: High
- Playtest: 2026-12-26 / Issue 10

## Design

[Remote body presentation](../../design/surfaces/remote-body-presentation.md) in `docs/design/surfaces/remote-body-presentation.md`.

## Expected outcome

A `spawncharacter` result appears near death and the host hears a critical heartbeat. A later member cannot see it. Establish what the created character is for and how it should be controlled, interacted with and addressed through selectors.

## Run sheet

- [ ] Trace initial health, audio ownership, control, interactions, target selection and late join visibility. Compare the supported entity creation path.
- [ ] Resolve the command’s utility explicitly. Verify every retained behavior, synchronization and cleanup. Removing a symptom alone leaves the decision open.
