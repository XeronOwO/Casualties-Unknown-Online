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
| 9 | machine + visual | Open by slash and backquote. Both must use one permission check and execution path. Include direct native input, unprivileged and granted members, host and offline controls. |

## Verification

Pending investigation and paired verification.
