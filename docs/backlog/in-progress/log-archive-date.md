# Log archive dates

- Status: In progress
- Priority: Medium
- Playtest: 2026-12-26 / Follow-up

## Design

[Observability](../../design/cross-cutting/observability.md) in `docs/design/cross-cutting/observability.md`.

## Expected outcome

Searching archives by play date fails when the next launch happens days later. Normal rotation uses the new process clock while the older single-file path reads the source timestamp. Name each archive using the source file’s local last write date.

## Observations on `97b841330`

An archive named for the next launch contained only entries from six days earlier. RotatePreviousLog reads the startup clock while ArchiveLegacyLog uses the source file’s last write time.

## Run sheet

- [ ] Reproduce delayed rotation with a synthetic log and verify date, contents and same-day suffix allocation.
- [ ] Keep previous archives intact and preserve empty-file and failure handling. Do not rename existing logs.
