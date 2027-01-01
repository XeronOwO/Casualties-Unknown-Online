# Review status

Every open review ticket is listed in the [backlog](../backlog/README.md). Its own record carries the deciding evidence and the condition for closing it.

The [Steam and IP handover](../backlog/done/1.0-transport-handover-identity.md)
passed both directions on the two-account candidate.

The [release adaptation audit](release-baseline-audit.md) also tracks native routes that were omitted from the current registered suite. The earlier review roster remains in this page's Git history.

## Workflow
- Use one ticket per file. Repeat the folder status in the ticket. Keep decisions, dates, expected results, evidence and remaining work together. Active work needs a `## Run sheet` with checkboxes. Finish it before closure.
- Each index row links the file, repeats the first priority token when present and names the work in one clause. `BacklogIntegrityGateTests` checks placement, priority, coverage and length.
- **Mandatory before commit or push.** Write all tickets and index entries in idiomatic English, including examples, updates and closed records. Preserve the full intent, scope, constraints, optional choices and corrections. Describe localized output by meaning or resource key. Check the diff, linked evidence and commit message. Block delivery of conversations, literal translations of private remarks, personal context or identifying data. Use roles in place of names. In log excerpts and capture names, labels such as `guest-item-5` retain the issuing role and counter without the account number. Check these details by hand even when the language tests pass. Rewriting shared history requires explicit approval for the specific change.
- Examples illustrate a request. Preserve the requested entry point and user action through design, implementation and acceptance. Enumerate applicable cases from their owning source. Before closing a ticket or batch, compare every requested outcome with actual behavior across roles, states and entry points. Record the comparison and keep omissions open unless the owner changes scope. Refusals, inventories and passing examples alone cannot establish full implementation.
- Choose checks by impact under the [working agreement](../../AGENTS.md) and [live acceptance](../acceptance/AGENTS.md). Compatible cases can share a session. Move accepted work to `done/`, rejected work to `todo/` with `- Status: Todo — Rejected (…)`, and missing dependencies to `review/` with the blocker. Keep pending checks open. Keep implementation gaps distinct from missing evidence.
- Record each result once under [the evidence rules](../acceptance/workflow.md#7-recording-results). Keep repeat steps and limits with the verdict.
## Status folders
| Folder | Meaning |
|---|---|
| `todo/` | Open work, not started |
| `in-progress/` | Active development in progress |
| `review/` | Awaiting verification or its prerequisites |
| `done/` | Landed / closed |
| `future/` | Deferred, low priority, or future architecture work |
| `resolved/` | Decisions resolved without further code action |
| `watchlist/` | Maintainability / architecture watch items |
