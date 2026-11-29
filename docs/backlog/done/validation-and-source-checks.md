# Source, permission and data checks on what a member reports

- Status: Done — all seven acceptance rows are read and PASS on the machine (S1a/S1b landed 2026-10-14, S2a 2026-10-16,
  S2b 2026-10-16, S3a/S3b 2026-10-17, row 7 on batch `20261017-o`).
- Priority: Medium-High
- Category: Security / report validation
- Source: the user promoted this on 2026-10-14 (it was `future/strict-validation-anti-cheat.md`, deferred); the old ticket
  stays as the inventory behind it.

## What it is

Every report a member sends is checked against a fact the receiver already holds, or the gap is named — never against a
model of what a player is able to do:

- **S1 — the sender.** A report naming another member's identity compares against the transport sender.
- **S2 — the known population.** A block or building drop must name something the host's own table holds; a forged drop is
  refused by name, nothing is registered or relayed, and the breaker's own roll still answers.
- **S3 — the item's own data.** An item use must name an item the host records (S3a) and land in a state that permits it
  (S3b: the native use travels under its own wire kind and the host bounds it with `ItemInfo.usable`).

A receiver that cannot check a report names the gap in the census (`docs/architecture/member-report-validation.md`) rather
than inventing a bound.

## Where it lives

`docs/architecture/member-report-validation.md` (the census), `done/member-report-bounds.md` (the surfaces this ticket did
not get to), and `docs/evidence/sync-coverage-matrix.md` (each surface's event and fallback policy). Evidence:
`docs/evidence/acceptance/validation-and-source-checks-20261014-a.md`,
`docs/evidence/acceptance/validation-and-source-checks-s2a-20261016.md`,
`docs/evidence/acceptance/validation-and-source-checks-s2b-20261016.md`,
`docs/evidence/acceptance/validation-and-source-checks-s3a-20261017-c.md`,
`docs/evidence/acceptance/validation-and-source-checks-s3b-20261017-o.md`,
`docs/evidence/acceptance/validation-and-source-checks-20261017-p.md`. The stage-by-stage detail this ticket used to carry is
in its git history (`git log --follow -p`).
