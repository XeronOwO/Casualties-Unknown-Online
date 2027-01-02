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

### Optional log cleanup

- [ ] Review the final line break in Unity exception records. All 75 host and 19 guest Unity errors had one extra blank line after the stack. The other 11 guest errors had none. Keep every record, frame and internal line break intact and avoid adding a second terminator when the payload already supplies one.

### Additional January 1 measurements

- [ ] A loader-only warning placed an 81.1 ms crafting refresh with one
  input character and 121 comparisons between search initialization and
  a 103.8 ms frame gap. Compare first and subsequent searches, with
  and without the optional search mod. Separate catalog initialization,
  matching and native recipe rendering before assigning the cost.
- [ ] Compare all five host slow-frame profiles with their local
  baselines. Besides the modal capture, include world entry, normal
  simulation and console activity. Check sample coverage before drawing
  conclusions from short recordings.

- [ ] Profile a two-player `/oploots @a` after surgical preparation in the
  `craft-commands` case. On the IP acceptance build with Casualties Craft
  SHA-256 prefix `279F5D3044DB`, the host stalled 2,046 ms while processing
  741 messages. CharacterData took 975 ms in total. The guest stalled
  1,128 ms with 1,033 messages, including 904 ms in KernelEnvelope.
  Only one stack sample fell inside the host capture. Measure traffic,
  dispatch work and GC separately. Check other bulk equipment grants.
- [ ] After repeated joins to internal depth 2 during the fan check,
  the guest logged six consecutive index errors in native
  `ECGVisualizer.Update` over 92 ms. This followed loss of consciousness,
  healing and another rejoin. The failure stopped on its own. Check
  restored body values and the graph's pixel bounds before attributing
  the fault. Reproduce with the host still in the world and verify that
  the trace continues without exceptions. Adapter A8C9B2859DA6.
