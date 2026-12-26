# Experiment subject selectors

- Status: In progress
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

## Run sheet

- [ ] Exercise typing, Tab, mouse choice, filtering and bare submission for every base selector in representative commands. Check editing in the middle of a line and returning from a completed filter.
- [ ] Derive values from the actual character model. Align syntax, completion, documentation and invalid or unknown values.
- [ ] Check mixed groups, combined filters and authority on both host and member command paths.
