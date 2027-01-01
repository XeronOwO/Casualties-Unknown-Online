# Session responsiveness

- Status: Todo
- Priority: High
- Playtest 2027-01-01 · Additional profiler findings

## Design

Keep connection attempts responsive and investigate remaining frame stalls.

See [`docs/design/cross-cutting/observability.md`](../../design/cross-cutting/observability.md).

## Run sheet

Build `3791e917d` exposed three distinct signals outside the paired liquid fill stall.

- [ ] Reproduce four roughly five-second waits on direct joins to an unavailable host. Most samples were in the connection wait on the main thread. Check cancellation, timeout, retry and joining a reachable room without freezing menu input.
- [ ] Measure the repeated scene-wide button search in the online input guard while a modal is open. The host dropped from roughly 143 to 55 FPS. The search accounted for 56 of 438 samples. Compare against the same scene without the modal and separate other simulation costs. Preserve input isolation.
- [ ] Investigate three later guest gaps of 2.05 to 2.51 seconds without managed stacks. Check why profiling lost coverage and correlate world updates with frame times. Nearby item and terrain activity alone cannot establish a cause.
