# IP identity and grants

- Status: In progress
- Priority: Critical
- Source: 2026-12-20 two-player IP-direct playtest, reported by the guest. Numbers match the report.

## Reproduction and acceptance

Use an isolated pair and the same build for compatible rows. These are expected results, not observations.

| Report | Evidence | Check |
| --- | --- | --- |
| 5a | machine | Authenticate a returning direct player with a persistent key. Do not grant by name, address or a copied public identifier. Check fresh connections, same names, replay refusal and reconnect. |
| 5b | machine + visual | With the host switch on, grant, revoke and reconnect a verified member. Check disabled and unlisted controls, operator visibility, persistence and Steam behavior. |
| 5c | machine | Inventory transport-specific rules for saves, moderation, invitations, joining, commands and settings. Remove unjustified restrictions; keep real platform dependencies. |
| 5d | machine | Carry a character between direct and Steam sessions when the same key and Steam sender were proved together. Check changed names, another computer with the same Steam account, different accounts, unlinked keys and late entry. Never transfer operator rights with the character. |
| 5e | machine + visual | Remove name-based ownership, reconnect heuristics and older archives without migration. A unique nickname is a convenient input for selecting a player, never a credential. Reject ambiguous input before any action, suggest IDs and show distinguishable candidates matching either names or IDs. |

## Verification

### Current checkpoint — 2026-12-24

- 5a identity path remains covered by the existing direct/Steam handover, reconnect, duplicate-name, changed-name and
  replay-refusal evidence in `docs/backlog/done/1.0-transport-handover-identity.md` and `saves-and-recovery.md`.
- 5b code batch is implemented. Host-side member authorization has two independent layers. The local whitelist is
  stored atomically in `CasualtiesUnknownOnline.cheat-whitelist.bin`, session grants are stored in
  `cheat-permissions.json`, Continue restores grants, a new Steam run clears the previous session grants, and an
  IP-direct restore drops archived Steam grants with a named log reason. The admin member card projects granted,
  whitelisted and neither states. The initial UI batch mistakenly limited permission controls to Steam. The 5c review
  below records and corrects that mismatch for verified IP-direct members.
- The 5c correction passes 28 focused permission/UI tests and 84 related permission, persistence, snapshot,
  announcement, projection and command regression tests. The full solution build passed with zero warnings and zero
  errors. Focused format verification and `git diff --check` also passed.
- The reused 5a/5d identity and transport contracts were run again on the current branch. The selected identity,
  character-claim, Continue, roster-projection, IP-direct transport and Steam refusal suites passed 94 tests.
- 5b has a live IP-direct pair check on the corrected build. The host granted the verified guest and added it to the
  reconnect whitelist. After the guest left and rejoined with the same direct identity, the host roster still showed
  both states and offered revoke/remove actions. The guest view had no member-admin controls. Steam behavior, the
  disabled/unlisted-member states, and long-name or English UI variants remain unverified. See
  `../../evidence/acceptance/ip-direct-cheat-grant-20261224.md`.
- The 5c source audit found transport-specific branches in admission, identity linking, save/Continue binding and
  authorization persistence. The new permission path uses the authenticated direct identity for IP-direct grants and
  whitelist entries, while character claims still carry no permission. Moderation, invitations, joining, commands
  and settings remain to be checked against their existing evidence.
- The 2026-12-24 persistence review corrected the whitelist model's Steam-only wording. The stored key is the active
  transport peer ID: a Steam account ID on Steam or a stable ID derived from the verified direct signing key on IP
  direct. The protobuf field number remains 2, so the local file layout is unchanged. `CheatPermissionFileStoreTests`
  and `CheatPermissionsTests` passed 27 focused tests after the naming correction. The save/recovery design page now
  distinguishes Steam grants archived for Continue from direct grants scoped to their session.
- The shared command and host-rule paths were rechecked on the current branch. The focused host-admin, permission
  completion, dispatch, host-rule policy, handshake, announcement and replication suites passed 104 tests. This is
  machine evidence for the shared command/settings contract, not a live Steam transport run.
- 5e's selector path already resolves explicit Steam IDs and exact names, refuses ambiguous same-name input before an
  action, and exposes candidate IDs in completion. `CommandSelectorResolverTests`, `CommandSelectorSuggestionsTests`
  and the command suites cover that behavior. The current selector and completion recheck passed 41 tests. The
  remaining 5e live check is visual confirmation that the displayed candidates are distinguishable in the operator
  surface.

### 5b UI decision — 2026-12-24

- **User and task:** the host needs to identify a verified Steam member, grant or revoke current-session cheat access,
  and manage the separate host-local reconnect whitelist. Members should see the permission state the host announced,
  while the host must be able to see both independent layers before deciding what to change.
- **Entry and surface:** keep these administrative actions in Online window → Admin → Members. The Quick Panel stays
  an in-world cooperative-action surface and the Players page stays read-only. This adds a trip through the Online
  window for an uncommon policy change, while keeping policy controls out of the compact gameplay panel.
- **States and transitions:** show grant and whitelist state independently for the active host. A grant or revoke
  changes the current session and is announced to all current members; adding or removing a whitelist entry changes
  only the host-local persistence layer. A whitelisted member can therefore be ungranted now and regain a grant on
  reconnect. Offer each applicable change independently so the host can revoke, remove the whitelist, or do both.
  Session grants and host-local whitelist actions apply to either transport after its member identity is verified.
  Steam uses the account ID. IP direct uses the stable ID derived from the member's authenticated signing key.
  Both require a completed handshake. A character restored through another account or transport does not inherit
  these permissions.
- **The global member-cheat switch remains a separate gate.** Keep per-member entries editable while it is off so the
  host can prepare a roster. The Admin status must say the switch is off, and a member's cheat command must still be
  refused until the switch and that member's session grant are both on.
- **Interruption and recovery:** closing the window or changing pages leaves no pending edit. Returning to Admin reads
  the current host state. A failed edit gives a localized, actionable message. The successful state is visible on the
  next frame. No color-only state is used.
- **Visual and acceptance conditions:** keep member identity readable, put the permission status beneath it, and
  reserve administrative controls for the Admin card. Verify the short and long member names in both UI languages.
  In a Steam pair, check host/member roster convergence after grant and revoke, persisted whitelist behavior after
  reconnect, removal of whitelist behavior, refusal for ungranted members, and absence of controls for
  unhandshaken members and in Players and Quick Panel contexts. IP-direct should expose the same verified-member
  grant and whitelist actions, with persistence across direct reconnect. The claimed reduction in in-world clutter
  is a design expectation, not a measured usability result.
- **Implementation and focused evidence:** the UI grant/revoke delegates now announce successful changes through the
  existing roster broadcaster. The host Admin page displays all four independent grant/whitelist combinations and
  offers each applicable action. A closed host switch is stated alongside member grant status. Failed edits show a
  localized recovery line. Controls are available after handshake for either transport. The Players page no longer
  reads host-local whitelist state, and the Quick Panel no longer includes host administration. The new UI flow pins
  and related projection/permission/localization tests passed 126 checks. The 5c correction adds direct auto-grant and
  refusal coverage, and pins that permission controls are not excluded by transport. Its 84-test regression batch and
  zero-warning solution build passed. Focused format verification passed for the changed source and test files.
- **Gate status:** the complete NormativeGates suite reported 897 passed and 13 existing repository failures in
  documentation-pair hashes, stale ticket links/indexing, native citation annotations, source-shape/code-sweep counts
  and fully-qualified-name checks. None names the changed UI page or current ticket. These repository-wide failures
  remain outside this ticket's active scope.
- **Remaining:** a live two-account Steam interaction and visual capture has not yet run on this batch. Steam1/Steam2
  sandbox testing brought up an IP-direct pair, but the host's Steam API reported `SteamAPI.InitEx failed: Cannot
  create IPC pipe to Steam client process`. This is an environment integration blocker for Steam-specific acceptance,
  not evidence that those checks passed. The corrected IP-direct UI check has now run, while 5c, 5d and 5e still have
  remaining machine or visual rows. Do not close this ticket on code and unit evidence alone.

### 5c source review — 2026-12-24

- IP-direct peer IDs are stable for the member's stored signing key. The connection verifies the key before
  publishing its fingerprint, and the host exposes grant/edit operations only for a verified direct identity.
- The source and existing tests permit a verified direct peer to receive a grant and be added to the host-local
  whitelist. However, admission auto-grant explicitly skipped every IP-direct peer, and the Admin UI hid grant,
  revoke and whitelist controls together. That left a valid identity with no working reconnect policy and made the
  UI narrower than the existing service contract.
- **Decision:** apply the host-local whitelist to a verified IP-direct identity at admission as well as to a Steam
  account ID. Keep grants and whitelist edits in Admin for both transports after handshake. Continue to drop archived
  Steam session grants when restoring an IP-direct character. A character claim never supplies a permission grant.
- **Acceptance:** the tests now cover whitelist auto-grant for an admitted verified direct peer and refusal to auto-grant
  an unverified peer. UI source checks confirm the handshaken-member action gate is transport-neutral. The Players
  page and Quick Panel remain outside the host-admin surface. The corrected direct UI now has a bounded live check,
  recorded in the acceptance evidence. Steam cross-account/reconnect checks remain open and cannot be claimed until
  the Steam API initializes in both authorized sandbox clients.

### 5c transport parity source audit — 2026-12-24

| Area | Current contract and evidence | Remaining limit |
| --- | --- | --- |
| Saves and identity | `CuoNetworkRouter` supplies the active transport identity to the shared restore and ownership paths. A direct peer is identified from its verified signing-key fingerprint. A Steam character link is accepted only with proof bound to the lobby, host and admitted Steam sender. Existing handover evidence and `CharacterAccountLinksTests` cover the identity proof and restore paths. | The complete 5d cross-transport matrix still needs its exact same-account, second-computer, different-account and late-entry cases reconciled against current evidence. Permissions never move with a character. |
| Moderation | `HostKickService` and `HostBanService` operate on the admitted session member ID through `ISessionControl` and the common packet sender. No Steam-only predicate appears in the moderation services. `HostBanTests` cover rejection, removal, reconnect refusal, unban and host restart persistence. | The service tests use the session contract and do not constitute a live IP-direct or Steam moderation run. |
| Invitations and joining | Steam friend/lobby invitations remain in `SteamService` and the plugin's Steam callback. IP-direct has its own address-based create/join actions and transport adapter. Once admitted, the shared handshake/session path applies host late-join policy to both transports. These are platform-specific invitation mechanisms with shared session admission. | Cold-start Steam invitation delivery is still Steam-only and has not been tested on this batch. No direct equivalent to a Steam friends invite is claimed. |
| Commands and grants | Host commands address the session member ID. `CheatPermissions` accepts verified direct identities and refuses unverified peers. Tests cover direct grant, direct whitelist auto-grant, and refusal of an unverified peer; the 2026-12-24 live direct pair checked grant and whitelist state after reconnect. | Steam live grant/revoke and the command refusal path for an ungranted member remain unverified on this batch. |
| Host settings | Host-rule announcements and member commands use the shared session protocol and host authority. The source review found no transport-specific restriction in the host-rule services. | The current ticket still needs its remaining rules/command cases aligned with existing run evidence. |

The source review found intentional transport differences for platform invitations and account-link proof, with shared admission, moderation, command authorization and settings paths. This is a bounded source inventory, not a claim that every live transport scenario passed.

### 5c source recheck — 2026-12-24

- `HostKickService` and `HostBanService` accept an admitted session member ID and use the common `PacketSender` plus
  `ISessionControl` removal path. Neither service branches on Steam versus IP-direct transport. The ban file is still
  named around Steam IDs for compatibility with its existing host-ban contract, so this source finding does not claim
  that IP-direct bans have been persisted under a new identity model.
- `HostRulesAnnouncer` sends the host-authoritative rule set on member admission, world entry and the shared change
  edge. `IpDirectActions` and `LobbySwitchActions` only own transport-specific create/join/leave entry points, while
  late-join admission and the host-rule protocol remain shared. This closes the source-audit row for moderation and
  settings, while live transport runs remain the stated verification boundary.
- The related host-ban storage, host-rule policy, announcement, replication and lobby-lifecycle suites passed 66 tests
  together on the current branch. This is the focused source-contract regression batch, not a replacement for the
  still-unrun live Steam moderation and cold-start invitation rows.

### 5d evidence alignment — 2026-12-24

| Required case | Existing evidence | What it does not prove |
| --- | --- | --- |
| Continue a character across Steam → IP direct → Steam with the same Steam account | Live two-account transport round trips are recorded under `1.0-transport-handover-identity.md` for builds 27388784, including both players' items and body positions through both switches. | Those rows do not establish a new direct signing key on a second computer for the same Steam account. |
| Same Steam account on another computer, using the latest verified direct key | `CharacterAccountLinksTests.OnlyTheMostRecentlyVerifiedComputerCanRepresentTheAccount` links two distinct direct keys to one Steam account and checks that only the latest key represents it in direct play. | This is automated identity-link evidence, not a live two-computer Steam acceptance. |
| A different Steam account cannot claim the linked character | The same test keeps Steam account 6 separate after account 7's keys are linked. `TheStatementBindsToTheAdmittedSteamSenderHostAndLobby` rejects proofs with a different sender, host, lobby or signature. | Refusal is covered by tests, not a new live wrong-account attempt. |
| An unlinked direct key and late entry do not take another identity's character | `WorldSaveContinueTests.GuestJoiningAfterSoloContinue_ReceivesTheArchivedCharacterBeforeWorldJoin` covers the transport-switch claim and entry ordering with fake transport services. | This test does not exercise a live Steam-backed proof exchange. |
| Operator permissions do not travel with the character | `CheatPermissionsTests.RestoringFromIpDirect_DropsArchivedSessionGrants` and the current source path drop archived Steam grants on IP-direct restore. The live direct pair separately verified whitelist persistence for the same direct key. | The Steam-side live grant/revoke and wrong-account cases remain blocked by the current Steam API initialization failure. |

The existing identity and continue suites passed 94 selected checks earlier in this checkpoint. The table now separates live transport evidence from unit and integration coverage. It does not close the remaining Steam-backed live cases.

### Checkpoint — 2026-12-24 19:10 CST

- Commit `fa7e97c15` pushed to `origin/master`. It aligns the permission-file and host-service names with the active transport peer identity, preserves protobuf field 2, and records the Steam-versus-IP-direct persistence boundary in the save/recovery design.
- `dotnet build CasualtiesUnknownOnline.slnx --no-restore` passed with 0 warnings and 0 errors.
- The focused permission persistence filter passed 48 tests after the commit, and the selector/suggestion filter passed 43 tests. Source review confirms candidate rows display a distinguishable `name (decimal ID)` while insertion uses a resolvable name or ID. The remaining open work is still live Steam acceptance, the exact 5d cross-transport rows, and the 5e visual selector review. The Steam IPC initialization failure remains the only recorded environment blocker for Steam-specific live checks.
- Formatting correction (2026-12-24). The initial verification missed a rewrite of multiline methods and accessors to expression bodies. The repository now keeps explicit constructors, method and accessor bodies, switch blocks and array initializer braces. It enforces braces on control flow. Six branches in the carry and liquid cases gained braces. The real formatter passed both `tools/test-format.ps1` and whole-solution verification.
- After the formatting-policy correction, the focused identity, continue and permission suites passed 59 tests. The full solution build remains green with 0 warnings and 0 errors. This is source and regression evidence only; it does not replace the blocked Steam live matrix.

### 5e evidence boundary — 2026-12-24

- The existing command-input reports return player target rows with both the display name and decimal ID, for example
  `CUO Acceptance Guest (15525869024468738671)` and `CUO Acceptance Host (1)`. This confirms the machine-facing
  candidate projection and is consistent with `CommandSuggestions.Players` and the focused selector tests.
- The same reports explicitly leave the live frames unknown for the candidate query. The retained screenshots show
  item candidates or permission results, not a player-candidate row with the name and ID visible together. The 5e
  visual check therefore remains open. No visual pass is claimed from the returned labels alone.

### 5e operator task and layout decision, December 24

A player typing a target in the live console needs to identify the right peer before accepting or sending a
command. The game continues behind the prompt. The [console surface](../../design/surfaces/command-overlay.md)
keeps seven rows and a shared description column. The [selector rules](../../design/cross-cutting/permissions-and-commands.md)
require distinct IDs for duplicate names. Admin and Players already label duplicate members with their decimal IDs.

`CommandConsoleOverlay.DrawSuggestions` caps the split at 364 logical pixels and clips the label. The existing
full-label detail helps only the active row. Widening the menu would cover more of the world. Keep the menu,
hit targets, color markers and description column in place. Reserve the decimal ID on every player row, measuring
the actual font. Shorten only the visible name at a text-element boundary with an ellipsis. Reveal the full label
in the existing active detail. Do not change the preview, inserted token, or the command handler's target.

- Start with the name or ID prefix. Review two same-name peers, including a long name and a 20-digit direct ID.
  Both IDs should be readable before a hover or key press. Short names and non-player choices retain their labels.
- Moving the selection changes preview and detail. Tab or a row click accepts only the chosen target. A duplicate
  name entered without an ID must be refused before any action. Editing the prefix restores the list after no match.
  Escape closes it and releases input. Reopening starts from the current session.
- Test slot filtering, quoting, duplicate resolution and text fit independently. Inspect a live player list,
  selection and insertion through the in-process driver. Review English and Chinese where available.
  Screenshots establish what was visible. They do not establish which peer received the action.

### Integration checkpoint, December 24

- The selector and console filter passed 170 tests. Both duplicate rows retain distinct 20-digit IDs when
  shortened, and each insertion resolves to the displayed peer. The active detail keeps the original label.
  The two new fit tests failed before the renderer change. The live image and event path remain open.
- The persisted account-link test now passes the actual owner sets into the Continue binder. It withholds the
  Steam character from an older computer, an unrelated direct player and another account with the same name,
  then binds it to the renamed peer on the most recently verified computer. The reverse Steam claim also passes.
  The permission test keeps the direct grant out of the archive and drops Steam grants when opening over direct.
- Three malformed roster samples failed before the decoder fix. Empty or malformed first rows could admit a
  second roster, and duplicate nonempty rosters kept the first. The decoder now rejects all archived grants on
  duplication and reports damaged data while keeping the world. The 203-test identity and save filter passed.
- Preflight found two running Steam clients, one on the desktop and one in the configured guest sandbox.
  The earlier initialization failure was on a different host sandbox. Verify the desktop and guest Steam pair
  under acceptance and use an isolated direct pair for long-name UI checks. No live result claimed yet.
