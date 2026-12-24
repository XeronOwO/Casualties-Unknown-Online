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
- 5b code batch is implemented. Host-side Steam authorization now has two independent layers. The local whitelist is
  stored atomically in `CasualtiesUnknownOnline.cheat-whitelist.bin`, session grants are stored in
  `cheat-permissions.json`, Continue restores grants, a new Steam run clears the previous session grants, and an
  IP-direct restore drops archived Steam grants with a named log reason. The admin member card projects granted,
  whitelisted and neither states and exposes grant, revoke, whitelist and unwhitelist actions. IP-direct rows do not
  expose Steam authorization controls.
- Focused evidence passed on this batch. `CheatPermissionsTests`, `CheatPermissionFileStoreTests`,
  `WorldSnapshotCheatPermissionsTests` and `OnlineUiMemberProjectionTests` passed 64 tests. The full solution build
  passed with zero warnings and zero errors.
- The reused 5a/5d identity and transport contracts were run again on the current branch. The selected identity,
  character-claim, Continue, roster-projection, IP-direct transport and Steam refusal suites passed 94 tests.
- 5b paired game/visual verification is still pending. It must check the disabled and unlisted controls, operator
  visibility, reconnect persistence and Steam behavior in a live pair. 5c, 5d and 5e still require their remaining
  machine or visual rows to be inventoried against current evidence before this ticket can close.
- The 5c source audit found the current transport-specific branches concentrated in admission, identity linking,
  save/Continue binding, and Steam-only authorization persistence. The new permission path adds no IP-direct
  whitelist fallback. The remaining rows are a verification pass over moderation, invitations, joining, commands and
  settings rather than an unbounded implementation search.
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
  Hide Steam permission controls for IP-direct sessions and for members who have not completed the handshake.
- **The global member-cheat switch remains a separate gate.** Keep per-member entries editable while it is off so the
  host can prepare a roster. The Admin status must say the switch is off, and a member's cheat command must still be
  refused until the switch and that member's session grant are both on.
- **Interruption and recovery:** closing the window or changing pages leaves no pending edit. Returning to Admin reads
  the current host state. A failed edit gives a localized, actionable message. The successful state is visible on the
  next frame. No color-only state is used.
- **Visual and acceptance conditions:** keep member identity readable, put the permission status beneath it, and
  reserve administrative controls for the Admin card. Verify the short and long member names in both UI languages.
  In a Steam pair, check host/member roster convergence after grant and revoke, persisted whitelist behavior after
  reconnect, removal of whitelist behavior, refusal for ungranted members, and absence of controls in IP-direct,
  unhandshaken, Players and Quick Panel contexts. The claimed reduction in in-world clutter is a design expectation,
  not a measured usability result.
- **Implementation and focused evidence:** the UI grant/revoke delegates now announce successful changes through the
  existing roster broadcaster. The host Admin page displays all four independent grant/whitelist combinations and
  offers each applicable action. A closed host switch is stated alongside member grant status. Failed edits show a
  localized recovery line. Steam controls are hidden until the
  member is handshaken, and are absent on IP-direct. The Players page no longer reads host-local whitelist state, and
  the Quick Panel no longer includes host administration. The new UI flow pins and related projection/permission/
  localization tests passed 126 checks; the full solution build passed with zero warnings and errors. Focused format
  verification passed for the changed source and test files.
- **Gate status:** the complete NormativeGates suite reported 897 passed and 13 existing repository failures in
  documentation-pair hashes, stale ticket links/indexing, native citation annotations, source-shape/code-sweep counts
  and fully-qualified-name checks. None names the changed UI page or current ticket. These repository-wide failures
  remain outside this ticket's active scope.
- **Remaining:** a live two-account Steam interaction and visual capture has not yet run on this batch. 5c, 5d and 5e
  remain open as stated above. Do not close this ticket on the code and unit evidence alone.
