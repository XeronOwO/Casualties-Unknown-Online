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
- 5b paired game/visual verification is still pending. It must check the disabled and unlisted controls, operator
  visibility, reconnect persistence and Steam behavior in a live pair. 5c, 5d and 5e still require their remaining
  machine or visual rows to be inventoried against current evidence before this ticket can close.
- The 5c source audit found transport-specific branches in admission, identity linking, save/Continue binding and
  authorization persistence. The new permission path uses the authenticated direct identity for IP-direct grants and
  whitelist entries, while character claims still carry no permission. Moderation, invitations, joining, commands
  and settings remain to be checked against their existing evidence.
- 5e's selector path already resolves explicit Steam IDs and exact names, refuses ambiguous same-name input before an
  action, and exposes candidate IDs in completion. `CommandSelectorResolverTests`, `CommandSelectorSuggestionsTests`
  and the command suites cover that behavior. The remaining 5e live check is visual confirmation that the displayed
  candidates are distinguishable in the operator surface.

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
  not evidence that those checks passed. The IP-direct live UI check must use the corrected build. Remaining 5c, 5d
  and 5e cases are still open. Do not close this ticket on code and unit evidence alone.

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
  page and Quick Panel remain outside the host-admin surface. A live visual/interaction check of the corrected direct
  UI and Steam cross-account/reconnect checks remain open. The latter cannot be claimed until the Steam API initializes
  in both authorized sandbox clients.
