# Host stall

- Status: In progress
- Priority: Critical
- Playtest 2027-01-01 · Recovered stall and automatic capture

## Design

Correlate the recovered freeze with host errors and profiler captures.

See [`docs/design/cross-cutting/observability.md`](../../design/cross-cutting/observability.md).

## Run sheet

A two-player run stalled, produced a burst of host errors and recovered. Automatic profiling triggered. Determine the start, duration, recovery and effects on each peer before attributing a cause.

- [x] Align both logs and available captures by build, timestamps and session events. Distinguish the first failure from secondary errors and recording overhead. Preserve unresolved evidence locally.

- [ ] Identify the blocking activity and correct the underlying fault where supported. Reproduce the affected activity under load and verify recovery and continued play on both peers. Record gaps if the capture missed the onset.

## Findings

Both participants ran `3791e917d`. The six host and eight guest traces were
read against the corresponding log streams. At 12:23:57 local time the host
watchdog triggered in a layer modifier command. All 15 sampled main-thread
stacks included native downward liquid fill. Twelve included a linear list
lookup. The longest observed gap was 2,716 ms. At 12:24:01 the guest saw
3,082 ms with the same traversal in 20 of 22 stacks and list membership in
19. The recordings began after two seconds and ended on recovery. A capture
took at most 4 and 7 ms respectively during these stalls.

The error stream is a separate issue. All 75 host and 30 guest error records
point to trader inventory refresh, with none during this pair of stalls.
Eleven of the guest errors escaped through transport polling. Track them
with the full trading flow. The traces also show four earlier waits while
joining, a later host frame-rate drop with repeated button scans and three
later guest gaps without managed stacks. Do not assign these to liquid fill.

## Design constraint

Preserve the native random seeds, cell bounds and the all-or-nothing size
limit. An open pool reaches left, right and down through empty cells. Solid
terrain and any existing liquid stop the search. Recheck the same outcomes
on both peers with the actual modifier and a controlled large pool.
