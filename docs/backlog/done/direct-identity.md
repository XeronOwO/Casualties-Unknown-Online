# IP identity and grants

- Status: Done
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

### Scope and results, December 24

- **5a.** The [handover tests and live runs](../done/1.0-transport-handover-identity.md)
  and [save rules](../../design/cross-cutting/saves-and-recovery.md) cover authenticated reconnect,
  fresh connections, same and changed names, replay refusal and the boundary between accounts and characters.
  The selected transport, identity, Continue and roster tests passed 94 checks.
- **5b.** Continue restores session grants from `cheat-permissions.json`. A new run clears previous grants.
  The host-local reconnect whitelist is written atomically to `CasualtiesUnknownOnline.cheat-whitelist.bin`.
  IP direct drops archived Steam grants and records the reason. The first revision restricted edits to Steam.
  Both transports now use their own verified identity for grants and whitelist entries.
  [Direct reconnect](../../evidence/acceptance/ip-direct-cheat-grant-20261224.md) restored access for
  the same key. The host could remove both entries and the guest had no editing controls.
- **5c.** The inventory below covers the transport differences. The focused host ban, rules, announcement,
  replication and lobby tests passed 66 checks. The existing ban file retains its original name.
- **5d.** The earlier two-account live round trip on build 27388784 preserved both players' items and
  body positions through Steam → IP direct → Steam. Tests cover two keys for one account, another account,
  a renamed guest and an unlinked late arrival. The Steam proof binds the admitted sender, host and lobby.
  `WorldSaveContinueTests.GuestJoiningAfterSoloContinue_ReceivesTheArchivedCharacterBeforeWorldJoin`
  covers entry ordering. These tests model a second computer and a wrong account. Neither was a new live run.
- **5e.** The live console and selector checks below distinguish rendering, input and target resolution.
  Account links and grants use verified identity. A name can select a unique current member but cannot claim a save.

### 5b UI decision — 2026-12-24

- **User and task:** the host needs to identify a verified member, grant or revoke current-session cheat access,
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

### 5c transport inventory

| Area | Shared rule | Transport boundary |
| --- | --- | --- |
| Saves | The router supplies the identity for binding and Continue. Permissions stay with their transport. | Direct uses the verified key fingerprint. Steam links an account only after a bound proof. |
| Moderation | HostKickService and HostBanService use the admitted member ID and common removal path. HostBanTests cover refusal, reconnect, removal and restart. | No new live ban or kick was performed. |
| Invitations and joining | Both use the host admission and late-join policy after connection. | Steam owns friend invites and callbacks. Direct uses explicit addresses. The cold-start callback was outside this rerun. |
| Commands and grants | Both require a verified session member. The host edits session access and the local whitelist independently. | The host stores the verified ID for the active transport. Both ran live. |
| Host settings | HostRulesAnnouncer publishes on admission, world entry and changes. Member commands require both gates. | LobbySwitchActions and IpDirectActions own their respective entry points. |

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
  The two new fit tests failed before the renderer change.
- The persisted account-link test now passes the actual owner sets into the Continue binder. It withholds the
  Steam character from an older computer, an unrelated direct player and another account with the same name,
  then binds it to the renamed peer on the most recently verified computer. The reverse Steam claim also passes.
  The permission test keeps the direct grant out of the archive and drops Steam grants when opening over direct.
- Three malformed roster samples failed before the decoder fix. Empty or malformed first rows could admit a
  second roster, and duplicate nonempty rosters kept the first. The decoder now rejects all archived grants on
  duplication and reports damaged data while keeping the world. The 203-test identity and save filter passed.

### Live results and Admin correction, December 24

On build `6e42ee3f8` both clients loaded 54 matching files and verified 366 adapter targets.
`.acceptance/identity-steam-20261224-1307z` contains the state and frame readings. The two-account Steam
launch used the desktop and its configured guest. Both logged the two-person friends-only limit. The earlier
sandbox-host initialization failure is superseded.

| Task | Result |
| --- | --- |
| 5b, gate and grant | Steam refused the unlisted member. Granting via Admin made the query succeed. Disabling member commands refused the same granted user. The host restored the original setting. |
| 5b, reconnect | After revoking with the whitelist retained, the member was refused until reconnect. Removing the whitelist left the current grant effective. After revoke and a second reconnect the member stayed ungranted. |
| 5e, direct duplicate names | Both clients entered run 3. English and Chinese frames show the same 24-character name with distinct full IDs. The direct ID here has 19 digits. The 20-digit case passed in tests. Two Down presses reached the guest and Tab retained that exact ID. A bare duplicate was refused, with the console closed and input released. |
| 5e, controls | The guest's Players view showed full peer IDs without administrative controls. The host granted, whitelisted, removed and revoked in the direct run. The member then received the roster refusal. |

See `frames/host-live-candidates.png`, `host-guest-focused.png`, `guest-live-chinese.png`,
`host-ip-authorized.png` and `guest-members-read-only.png`. These are in-process event and background
window checks. Both processes exited and released their endpoints. The host had 6 warnings and the guest 10,
both with zero errors. Warnings covered a new save index, example content, handshake retries, stale epochs
and one guest item without a row. The custody observation stays with the existing custody evidence.

**Design update before implementation.** The host's local row incorrectly reports an absent member grant.
The guest sees no personal grant status, and the English permission buttons push the guest's long identity
onto three lines. Keep the full identity on its own line, connection and permission state below it, then
host-only actions together beneath the affected player. This costs one extra row for a short name but keeps
the name and ID readable when the buttons change width. Leave the cooperative panel and Players view unchanged.
The host's own row should never say that it needs a grant. On the guest's own row show only the announced
session access and host switch. Use a waiting message before either announcement and release it on disconnect.
Keep the reconnect whitelist local to the host. An unverified direct member must have no permission edit actions.
Recheck the affected rows after a grant, revoke, switch change and reopening, with long duplicate and short names.

### Admin verification and disposition, December 24

On `dc35931ec`, both isolated clients matched the 54-file deployment and loaded 366 adapter targets.
The build had zero warnings and errors. All 910 repository checks and 8,074 runtime tests passed.
Solution format verification passed with a workspace load warning.
The following checks used the in-process driver and background window capture.
See `.acceptance/identity-admin-20261224-1341z` and its `frames` directory.

| Action | Observed result |
| --- | --- |
| Open Admin as two direct players named Pine | The host row says host and you, with no grant claim. The guest has no edit actions, sees no grant and receives the roster refusal. See `host-short.png` and `guest-short.png`. |
| Grant access and change the host UI to English | The query succeeds. The guest sees the session grant. The host sees separate revoke and whitelist buttons. See `guest-granted.png` and `host-short-en.png`. |
| Disable member cheat commands | The same guest receives the switch refusal. Both views retain the grant and explain the disabled switch. See `host-disabled.png` and `guest-disabled.png`. |
| Restore the switch, revoke and return from Players | The query is refused by the roster. The guest's own row shows no grant in `guest-reopened.png`. |
| Rejoin under the same 24-character name on each side | The guest retained its 20-digit ID. After grant and whitelist, both names and IDs fit. The English host sees separate actions under the guest. The Chinese guest sees only session access. See `host-long.png` and `guest-long.png`. |

The host removed the whitelist entry and revoked the grant. Both verified clients exited and released
their endpoints. The host had two warnings and the guest one, all from the fresh index and example content.
Neither logged an error. The previous run's guest item mismatch cleared at the next sample, one second
later, in `guest-excerpts.log`. No persistent discrepancy was observed in that run.

Reports 5a–5e meet the evidence levels above. The tests and earlier live round trip cover cross-device
and transport binding as described. No live second computer or new cold-start invitation is claimed.
