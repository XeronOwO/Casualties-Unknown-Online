# Log archive dates

- Status: Todo
- Priority: Medium
- Playtest: 2026-12-26 / Follow-up

## Design

[Observability](../../design/cross-cutting/observability.md) in `docs/design/cross-cutting/observability.md`.

## Expected outcome

Searching archives by play date fails when the next launch happens days later. Normal rotation uses the new process clock while the older single-file path reads the source timestamp. Name each archive using the source file’s local last write date.

## Run sheet

- [ ] Reproduce delayed rotation with a synthetic log and verify date, contents and same-day suffix allocation.
- [ ] Keep previous archives intact and preserve empty-file and failure handling. Do not rename existing logs.
