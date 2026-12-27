# World list repair

- Status: In progress
- Priority: Medium
- Playtest: 2026-12-26 / Log review

## Design

[`docs/design/cross-cutting/saves-and-recovery.md`](../../design/cross-cutting/saves-and-recovery.md)

## Observations on `97b841330`

One client issued 897 missing-folder warnings for distinct stale index entries at startup. These are cache references. No loss of saved worlds can be inferred from this observation.

## Run sheet

- [ ] Check the source of stale entries and the cost of a large repair using a synthetic root. Protect all live worlds, backups and read-only callers.
- [ ] Verify actionable diagnostics, correct listing and a quiet second read after repair. Do not modify a player’s files.
