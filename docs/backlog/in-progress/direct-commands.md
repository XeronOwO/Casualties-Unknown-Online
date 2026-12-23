# One command channel

- Status: In progress
- Priority: High
- Source: 2026-12-20 two-player IP-direct playtest, reported by the guest. Numbers match the report.

## Reproduction and acceptance

Use an isolated pair and the same build for compatible rows. These are expected results, not observations.

| Report | Evidence | Check |
| --- | --- | --- |
| 4 | machine | Check native verbs and reusable selector conventions. Cover tp (player and coordinates), collision and chip state as distinct operations, and a synchronized layer jump; include feedback, usage, completion and refusals. |
| 4a | machine + visual | Every player selector slot accepts a unique nickname in one completion as well as a full selector. Quote spaces and escape quotes and backslashes. Match names and IDs, distinguish duplicate names, refuse ambiguous input, and never expand a quoted name into a group. Require an explicit target for give: offer only players and selectors first, then items. Use `/give @s bandage` for self. |
| 6 | visual + machine | Submit once with Enter. Close the overlay, release control and preserve history and feedback, including a refused command. |
| 7 | visual + machine | Browse the full give catalogue beyond digits and A, navigate to the last match by keyboard and scroll, then execute. Limit the viewport, not the result set. |
| 9 | machine + visual | Slash opens CUO. Backquote opens the native console with a localized hint to use slash, not a replacement window. Preserve native editing, history, binds and repeat. Dispatch native commands through CUO with the same permission check and feedback as slash. Cover unprivileged and granted members, host and offline controls. |
| 10 | visual + multiplayer | A successful shared-rule change identifies who performed it, alongside the rule and value in force, so players can attribute the change. |
| 11 | command surface + docs | Review gamerule spelling against the game's camelCase convention. If camelCase becomes canonical, retain a deliberate compatibility path for existing snake_case commands and update help, completion and both language docs. |

## Follow-up from December 20

The current session patch intercepts opening as well as execution. Routing a
command is not a reason to suppress the native window. Check the native
entry, bindings and repeats separately, including quoted names and aliases.
Track coordinate completion and the wider command set in
[world commands](../todo/world-commands.md).

Inventory every native command and alias, not just the ones that already
have CUO names. For each record the permission (ordinary, cheat or host),
the affected player or shared state, the executing peer, validation and
replication. Preserve local-only effects where appropriate. No native
delegate may bypass the same policy via history, a bind or repetition.

The native console remains the native view. CUO command replies are mirrored
into it only while it is open; command dispatch, permission checks and the
CUO command buffer remain shared with slash commands. Keep native history and
input clearing on the native path.

## Follow-up from December 23

The sleep acceptance capture showed `/gamerule allow_voluntary_wake` success
messages that state the resulting value without naming the actor. Add actor
attribution to the player-facing confirmation for both host and authorized
member writes. The host log already records the actor, but that does not help
players reading the console output.

The public rule names are currently snake_case, including
`allow_voluntary_wake` and `energy_recovery_rate`. This differs from the
game's camelCase gamerule convention and the command census explicitly rejects
camelCase as a typo today. Review the full rule set and compatibility impact
before choosing canonical spellings. Keep this follow-up queued with the
remaining command work. The naming decision remains queued. The response path
now carries the actor identity for successful writes.

Give player-directed commands a selector slot, completion and help even
when the original only addressed the single local player. An omitted
target normally means the **requester**, never the relaying host. Keep
an explicit target where omission creates an ambiguous grammar, for
example `/give @s bandage`. Check omitted, explicit self, another player,
duplicate names, no match, groups where supported, and denied calls on
both peers. Verify the actual affected subject, not only the reply text.

## Verification

2026-12-21, build `0.1.0+314ca980de2a4dca73469a81b662f85cefbcd7de-dirty`:

- Root cause confirmed in the running build: native command history and input
  clearing worked, but CUO replies were only appended to the CUO command buffer
  and were invisible in the still-open native console.
- Full solution tests passed: 898 normative gates and 7,948 runtime tests.
- Debug/Pinyin/Acceptance deployment hashes matched in both isolated IP-direct
  clients. Both reported the Game Adapter patch self-check as installed.
- Host executed read-only `help tp` through the native console: history count
  increased, input cleared, and `/tp` help appeared in the CUO buffer and the
  native log. A complete 1280x770 Win32 `PrintWindow` capture showed the reply
  in the native console without bringing the game window forward.
- Guest executed `/noclip` while the host cheat switch was off: the command was
  refused, noclip stayed false, and the refusal appeared in both logs and in a
  complete guest-window capture.

Still open: complete native verb/alias inventory, granted-member and offline
cases, broader target/replication coverage, and the remaining rows in the
acceptance table. Report 10 now has a focused implementation and test result,
but its live visual acceptance is still pending. Report 11 and the other command
rows remain open. The ticket remains In progress.

2026-12-23, focused source/test batch:

- `HostRuleChangeService` now includes the actor Steam ID in successful
  `rules.answer.now` answers for both host-local and authorized-member writes.
- `ConsolePlayerName.Bind` resolves that identity at the reading client, so the
  host and member can render their own language and current duplicate-name
  disambiguation. The plain-text fallback also names the actor.
- English and Chinese catalogues now state the actor. `CommandConsoleMemberGameRuleTests`
  passed 28/28, covering host and member paths, both languages, and the wire
  answer arguments. Naming remains unchanged in this batch.
