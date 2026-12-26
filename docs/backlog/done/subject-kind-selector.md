# Experiment subject selectors

- Status: Done
- Priority: Medium
- Playtest: 2026-12-26 / Suggestion 10

## Design

[Console](../../design/mechanics/console.md) in `docs/design/mechanics/console.md`.

## Expected outcome

Allow commands to distinguish Exp, Milky and Dune subjects. Consider `kind` as the selector key. Keep subject identity distinct from content type, display name and connection role.

## Discovering filters

After typing a full selector or choosing it from completion, a player should
see that `[` opens filters. A bare selector must still work as typed. Offer
the bracket without inserting it automatically or requiring a filter.
Committing it should reveal the available keys without duplicating the
selector or damaging adjacent arguments. Preserve navigation between base
selectors, including keyboard cycling and mouse selection.

A direct call to the built completion provider returned only the matching
selector for each of `@a`, `@p`, `@s`, `@e` and `@r`. Only after a literal
`[` did `@a` offer the six existing keys. The editor also retains its
previous candidate list after a base selector is committed with Tab.
Check both the candidate source and the displayed list.

## Player flow

A player can address everyone immediately, or open the suggested
bracket to narrow a command to one experiment group. Each step
should reveal the next choice. The same filter must work on any
selector argument and from either side of the session. A player
who has not chosen a character cannot be counted as Exp by default.
Reject a misspelling before applying the command to anyone.

## Run sheet

- [x] Exercise typing, Tab, mouse choice, filtering and bare submission for every base selector in representative commands. Check editing in the middle of a line and returning from a completed filter.
- [x] Derive values from the actual character model. Align syntax, completion, documentation and invalid or unknown values.
- [x] Check mixed groups, combined filters and authority on both host and member command paths.

## Delivery, 2026-12-26 UTC

All selector arguments use the same `kind` filter before nearest,
random, sorting and limits. The local body supplies its native index.
The remote character snapshot supplies the same index even if a
temporary display body uses another prefab. Missing choices match
no kind. Character changes require no extra pose traffic. The
[command guide](../../en/how-to/write-console-commands.md) and its
Chinese counterpart explain how to select a group.

The bracket has its own description. Typing a complete selector
offers it alongside the meaning of that selector. During a Tab cycle,
the extra row follows the highlighted base. Arrow selection with Tab
or a click can open it while repeated Tab still cycles the bases.
Enter submits the line unchanged. Each key, value and delimiter
updates the list for the next choice.

### Checks

- Seven new completion tests failed before the change.
  `SubjectSelectorTests` checks all five bases, forward and reverse
  cycling, pointer acceptance, Enter, adjacent arguments, existing
  brackets, mixed groups, missing and invalid kinds, repeated keys,
  combined filters, requester identity and both teardown paths.
  The final run passed 1,021 focused checks and 948 gates.
- Repeat `subject-selectors` in an isolated direct session. The first
  trial read the member list before the remote body was ready. The
  case now waits for the other character on both clients. It passed
  in 42.1 seconds after 2.9 seconds of shared setup. Both clients
  loaded `0.1.0+ffd4fd8326c3a9b60ab5bc7189911d3ba7e4f615-dirty` and
  verified 375 patch targets. Plugin, adapter and runtime SHA-256
  prefixes were `7EA2241D7273`, `16B42584FFFF` and `22CBB3B8D28F`.
  The later extraction of the two identical body resets was covered
  by both teardown tests.
- Host and guest displayed the bracket after typing and cycling,
  seven keys and all three subject values with localized hints.
  The guest first failed the permission check. After authorization,
  the Dune host selected Milky with `kind` and `type` together.
  Only the guest lost the chip and all seven indicators. The guest
  then selected the nearest Dune, removing the host's chip, and
  restored only their own with `@s[kind=milky]`. Selecting Exp changed
  neither player. Enter on bare `@a` restored both meters and all
  fourteen indicators. Live views were Chinese. The English catalogue
  and pointer acceptance were checked in code.
- No errors. Each side logged one example item warning. The guest
  also logged a corrected layer draw, an item count that converged
  to 357 and 99 early geyser position warnings before applying 103
  host liquid types.
