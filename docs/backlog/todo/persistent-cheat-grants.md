# Remembered cheat permissions

- Status: Todo
- Priority: High
- Playtest: 2026-12-26 / Issue 2 and 12b

## Design

[Permissions and commands](../../design/cross-cutting/permissions-and-commands.md) in `docs/design/cross-cutting/permissions-and-commands.md`.

## Expected outcome

A host should be able to tell which action grants cheats for this session and which remembers the grant across sessions. The member list, action labels and results must make the distinction clear in both languages. Joining in progress and reconnecting are separate decisions.

## Run sheet

- [ ] Save, exit the game, reopen the world and reconnect the same eligible member with member cheats allowed. Verify actual command use as well as the displayed grant.
- [ ] Check temporary access, removal, disabled cheats, identity changes and late joining independently. Keep the two reported failures distinct.
