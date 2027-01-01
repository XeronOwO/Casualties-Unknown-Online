# Playtest log review

- Status: In progress
- Priority: High
- Playtest 2027-01-01 · Cross-check both participants

## Design

Account for every warning and error in the playtest, including symptoms that went unnoticed.

See [`docs/design/cross-cutting/observability.md`](../../design/cross-cutting/observability.md).

## Run sheet

- [ ] Inventory the host and guest logs by contents, session and build. Identify duplicate streams, rotations and gaps. Include Unity, loader, transport, mod and profiler diagnostics. Protect the original files and keep personal data out of the repository.
- [ ] Group all warnings, errors, exceptions and fatal events by causal path and role. Reconcile occurrence totals with each source, including repeated records and multiline failures. Check surrounding events and relevant captures for actual impact.
- [ ] Record a disposition for every group. Explain expected behavior, link confirmed or suspected defects to active or queued work and reopen earlier fixes where the evidence warrants it. Keep uncertain findings visible with a specific next check. Verify that nothing is left unassigned.
