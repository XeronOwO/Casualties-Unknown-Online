# Host stall

- Status: Todo
- Priority: Critical
- Playtest 2027-01-01 · Recovered stall and automatic capture

## Design

Correlate the recovered freeze with host errors and profiler captures.

See [`docs/design/cross-cutting/observability.md`](../../design/cross-cutting/observability.md).

## Run sheet

A two-player run stalled, produced a burst of host errors and recovered. Automatic profiling triggered. Determine the start, duration, recovery and effects on each peer before attributing a cause.

- [ ] Align both logs and available captures by build, timestamps and session events. Distinguish the first failure from secondary errors and recording overhead. Preserve unresolved evidence locally.

- [ ] Identify the blocking activity and correct the underlying fault where supported. Reproduce the affected activity under load and verify recovery and continued play on both peers. Record gaps if the capture missed the onset.
