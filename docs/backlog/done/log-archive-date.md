# Log archive dates

- Status: Done
- Priority: Medium
- Playtest: 2026-12-26 / Follow-up

## Design

[Observability](../../design/cross-cutting/observability.md) in `docs/design/cross-cutting/observability.md`.

## Expected outcome

Searching archives by play date fails when the next launch happens days later. Name each archive using the source file’s local last write date.

## Observations on `97b841330`

An archive named for the next launch contained only entries from six days earlier. RotatePreviousLog reads the startup clock while ArchiveLegacyLog uses the source file’s last write time.

## Run sheet

- [x] Reproduce delayed rotation with a synthetic log and verify date, contents and same-day suffix allocation.
- [x] Keep previous archives intact and preserve empty-file and failure handling. Do not rename existing logs.

## Verification on 2026-12-26 UTC

Two new tests failed before the fix. The provider now reads the local
last write date before compression, formats the date in the Gregorian
calendar and creates each destination exclusively. Existing archives
keep their names and contents.

Run `dotnet test tests/CasualtiesUnknownOnline.Tests --filter FullyQualifiedName~LoggingOptionsTests`
to repeat the rotation checks. The
fixtures use temporary files and the production logger. A source last
written just after midnight produced suffix 2 for that day, preserved
suffix 1, and decompressed to both lines. A separate legacy file took
the previous day's date. An empty file produced no archive. A blocked
destination left the old tail ahead of the new entry in `latest.log`.

The solution built cleanly. All 10 focused tests and 186 selected
gates passed. The changed C# files passed format verification. The
check used isolated logs and required no game session.
