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

Give player-directed commands a selector slot, completion and help even
when the original only addressed the single local player. An omitted
target normally means the **requester**, never the relaying host. Keep
an explicit target where omission creates an ambiguous grammar, for
example `/give @s bandage`. Check omitted, explicit self, another player,
duplicate names, no match, groups where supported, and denied calls on
both peers. Verify the actual affected subject, not only the reply text.

## Verification

Pending investigation and paired verification.
