# Remove ineffective switches

- Status: Done
- Priority: Medium
- Playtest: 2026-12-26 / Suggestion 8

## Design

[Online window](../../design/surfaces/online-window.md) in `docs/design/surfaces/online-window.md`.

## Expected outcome

A player should not be offered a switch that has no effect. Audit the configuration surfaces for unimplemented options. Distinguish these from working controls that depend on permissions or a temporary condition.

## Player journey

A host reviewing or saving the room rules should be able to rely on
each choice. Members should see only those rules that affect this
session. A rule with no gameplay effect should have no editable field,
reset, template difference or command suggestion. A rule that is
conditional should still be available for the situations where it works.
Check both roles and both supported languages.

## Run sheet

- [x] Remove nonfunctional switches and their misleading descriptions from all relevant views and template choices.
- [x] Verify functional conditional options remain accessible under the right conditions.

## Rule audit

The two inactive entries were PvP and automatic continuation after a
layer. Both reached the configuration editor and announcement, but no
gameplay code read them. The continuation helper had only a test caller.
No other unimplemented switch was found in the configuration or
preference catalogs. Removed those two entries, their message fields
1 and 2, the unused helper, UI labels, config bindings and command names.
The 21 active fields retain their original numbers 3 through 23. Templates
are written from this same list. A template containing the previous set
of rules no longer matches the current format. No local templates were
migrated or deleted.

Retained rules with real conditions. For example, the respawn coordinator
reads inventory retention through `RespawnKeepInventory`, transport and
world admission use the join policies, and access checks govern pack
operations, carrying, riding, pushing and spectator controls. The layer
completion threshold still governs the host's choices. It does not
advance the layer automatically.

Both negative checks in `HostRuleCensusTests` failed before removal.
They now check the config, service, announcement, rule snapshot and
name lookup. `CommandConsoleCommandTests` rejects writes to both old
names and checks that neither completes.

## Verification on 2026-12-26 UTC

The solution built. All 1,540 focused tests, 8,342 functional tests
and 948 gates passed. The solution formatter passed with a workspace
load warning.

Run `rule-templates` on a fresh direct IP pair. Both clients loaded
`0.1.0+09e438ea774f54ffd7ec715b3c82624bf9df83fc-dirty` and verified
375 patches. The plugin and runtime SHA-256 prefixes were `5EA9FA674CE5`
and `6D99D9EAAEAC`. Shared setup took 38.3 s and the case passed in
28.6 s. Neither client logged a warning or error during the case.

The English and Chinese Admin pages on both clients displayed all
21 current labels and no inactive entry. The host's player interaction
group showed seven rules. Only the host could edit or save. Saving and
replacing each recorded 21 rules. Comparing a template after changing
rider sleep, trader revival and the recovery multiplier showed three
differences. Applying restored the three values on both peers. Removing
the template left the session intact. The two original languages and
the tested values were restored. The existing template field placeholder
still reported overflow in ten readings. Captures showed its separate
label and instructions. No rule label was affected.
