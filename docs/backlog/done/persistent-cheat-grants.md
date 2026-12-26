# Remembered cheat permissions

- Status: Done
- Priority: High
- Playtest: 2026-12-26 / Issue 2 and 12b

## Design

[Permissions and commands](../../design/cross-cutting/permissions-and-commands.md) in `docs/design/cross-cutting/permissions-and-commands.md`.

## Expected outcome

A host should be able to tell which action grants cheats for this session and which remembers the grant across sessions. The member list, action labels and results must make the distinction clear in both languages. Joining in progress and reconnecting are separate decisions.

## Observations on `97b841330`

Both sessions used direct IP. On restart the host loaded two remembered identities and automatically granted both on admission. Restoring the world then cleared grants and misidentified the source as Steam. The host later granted the same guest access manually. The old restore path interpreted the current transport as the source of archived permissions and replaced the entire grant list.

## Player flow

On the Members list the host can grant or revoke cheats now and separately turn on
or off automatic cheat grants for later joins and world loads. Each row shows both
states. A short explanation distinguishes automatic grants from admission. The guest
sees their current grant and whether member cheats are enabled. No player needs to
toggle late joining, request a second grant or change their profile after a restart.

On Continue, rebuild the roster from grants valid for this transport and the host's
own remembered choices for verified members. An absent member can still receive an
automatic grant on joining later. Preserve the independent host switch. A missing
or different identity must not gain access from a matching name or character.

## Implementation and checks

The roster now uses the active transport for both capture and restore. On a new game
or Continue it combines the applicable archive entries with remembered grants for
currently verified, handshaken members. Admission covers later arrivals. The Admin
page separates connection details from the two permission states. The labels and
the help text distinguish immediate access from automatic grants in both languages.

The new regression failed on direct IP and Steam before the change. The focused
tests now cover the two restore policies, names shared by different members,
incomplete handshakes, missing direct verification, late admission, revocation and
removal. The combined permission, restore, localization and member suite passed 251 checks.

## Repeat the paired check

Run the owned, fresh `host-crash-restart` case with frame capture. Use the Admin controls
to enable automatic grants, then grant and revoke current access before saving. After
the launcher restarts the host, join the restored world, return to the menu together
and continue again with the same guest already present. Have the guest change a host
rule, restore the value and try again with member cheats disabled. Disable automatic
grants and revoke current access separately. Inspect the status and controls on both
sides and check the authoritative value as well as the refusal.

## Run sheet

- [x] Save, exit the game, reopen the world and reconnect the same eligible member with member cheats allowed. Verify actual command use as well as the displayed grant.
- [x] Check temporary access, removal, disabled cheats, identity changes and late joining independently. Keep the two reported failures distinct.

## Result on 2026-12-26

Passed on game `27388784` with direct IP. The original host, restarted host and
guest each loaded `0.1.0+dbaf666a3febe82cb630d08722d9d5b4d0505446-dirty` and
verified 369 patch targets. All 58 deployed files matched the build. The solution
built without warnings or errors and the expanded set of 1,017 focused checks passed.

- The host enabled automatic grants, granted and revoked current access, then saved.
  After the controlled restart the same verified guest joined the restored game
  with access. On the second Continue the guest was already in the lobby. The host
  applied one automatic grant and zero archived grants. The guest changed the
  host's energy recovery rate from 1 to 2. The host restored 1.
- With member cheats disabled, the guest still saw the grant and the switch state,
  received `cheat.refused.switch_closed`, and left the host value at 1. Enabling
  cheats again restored access. Turning off automatic access preserved the current
  grant until the host revoked it separately. Joining in progress stayed enabled.
- English and Chinese host frames at 1280 by 770 showed separate, unclipped controls
  below the permission state. The English guest frame showed the host restriction
  without any host-only controls. This check did not exercise a live Steam lobby.
- Pair setup took 35.1 seconds, case setup 23.7 and execution 87.3. The report counted
  two host warnings, four guest warnings and no errors. No warning concerned grants.
  The guest's transient item-count differences cleared on the next sample each time.
  A first pass incorrectly treated console dispatch as successful execution. The
  corrected check reads the refusal key and the host's actual value.
