# The member reports that still have no bound

- Status: Done — batch `20261019-b` (2026-10-19): rows 1, 2 and 4 PASS; row 3 was withdrawn by the ruling below (this
  build generates no fragile crystal, so the row has no subject). The batch-a root cause is fixed and deployed
  (`+dd1fd79e`).
- Priority: Medium-High
- Category: Security / report validation
- Source: the user's 2026-10-14 request (basic checks from the game's own mechanics, never an anti-cheat) and the
  2026-10-16 direction that the validation standard becomes a general development rule.

## What it is

The survey behind `docs/architecture/member-report-validation.md` marks every report surface that arrives with no bound
(`unbounded:`); this ticket bounds the rest of them, one surface per row, each with its own evidence:

- **Section A** (reports that name another member's identity) closed 2026-10-17: its five surfaces now compare against the
  transport sender, and the census rows say so.
- **Section B** closed row by row: the container-sync reading (batch `20261017-d`), the entity-event drops (batches
  `20261019-a`/`-b`), the trader give's four rows (batch `20261018-z`), and the damaged-magnitude reading; the reach family
  was withdrawn by decision 265.
- **Section C**: the `ItemSpawn` row stays `unbounded` on purpose — the wire carries no creating cause, as the census
  records.

The pattern in all three sections is the same: a report is checked against a fact the receiver already holds, or the gap is
named, and a receiver never models what a player is able to do.

## Where it lives

`docs/architecture/member-report-validation.md` (the census these rows come from), `done/validation-and-source-checks.md`
(S1/S2a/S2b: the seam, the block drops, the building drops), `docs/evidence/sync-coverage-matrix.md` (each surface's event
and fallback policy). Batch records: `docs/evidence/acceptance/member-report-bounds-a-20261017.md`,
`docs/evidence/acceptance/member-report-bounds-container-sync-20261017-d.md`,
`docs/evidence/acceptance/member-report-bounds-entity-event-drops-20261019-a.md`,
`docs/evidence/acceptance/member-report-bounds-entity-event-drops-20261019-b.md`,
`docs/evidence/acceptance/member-report-bounds-trader-give-20261018-z.md`,
`docs/evidence/acceptance/recipe-unlock-bound-20261017-b.md`. The row-by-row detail this ticket used to carry is in its git
history (`git log --follow -p`).
