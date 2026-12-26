# Remembered cheat permissions

- Status: In progress
- Priority: High
- Playtest: 2026-12-26 / Issue 2 and 12b

## Design

[Permissions and commands](../../design/cross-cutting/permissions-and-commands.md) in `docs/design/cross-cutting/permissions-and-commands.md`.

## Expected outcome

A host should be able to tell which action grants cheats for this session and which remembers the grant across sessions. The member list, action labels and results must make the distinction clear in both languages. Joining in progress and reconnecting are separate decisions.

## Observations on `97b841330`

Both sessions used direct IP. On restart the host loaded two remembered identities and automatically granted both on admission. Restoring the world then cleared grants and misidentified the source as Steam. The host later granted the same guest access manually. WorldRestoreApplier passes the current transport to RestoreSessionGrants. Check restoration and grant reapplication independently of archived session rights.

## Run sheet

- [ ] Save, exit the game, reopen the world and reconnect the same eligible member with member cheats allowed. Verify actual command use as well as the displayed grant.
- [ ] Check temporary access, removal, disabled cheats, identity changes and late joining independently. Keep the two reported failures distinct.
