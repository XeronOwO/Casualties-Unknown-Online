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
