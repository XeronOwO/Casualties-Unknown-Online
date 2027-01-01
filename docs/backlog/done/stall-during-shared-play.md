# Host stall

- Status: Done
- Priority: Critical
- Playtest 2027-01-01 · Recovered stall and automatic capture

## Design

Correlate the recovered freeze with host errors and profiler captures.

See [`docs/design/cross-cutting/observability.md`](../../design/cross-cutting/observability.md).

## Run sheet

A two-player run stalled, produced a burst of host errors and recovered. Automatic profiling triggered. Determine the start, duration, recovery and effects on each peer before attributing a cause.

- [x] Align both logs and available captures by build, timestamps and session events. Distinguish the first failure from secondary errors and recording overhead. Preserve unresolved evidence locally.

- [x] Identify the blocking activity and correct the underlying fault where supported. Reproduce the affected activity under load and verify recovery and continued play on both peers. Record gaps if the capture missed the onset.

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

## Verification

On 2027-01-01 build `06d83e0dd` passed 8,902 functional tests, 1,014
normative tests and the format check. The traversal now tracks visited cells
directly, reuses its scratch storage and commits only complete pools.
Regression checks compare 6,000 seeded fills to the original traversal,
reject oversize pools without writes and cover a 50,000-cell shaft.

Two isolated Paradise clients verified the deployed build and all 383
patch targets. For a repeatable comparison, enclose a 25 by 24 empty region
on the sides and below, start in the top row and run 400 fills on temporary
grids. Compare native downward traversal against the patched entry point,
including writes and clearing. The host took 363.34 ms and 5.32 ms in
total, the guest 370.43 ms and 5.59 ms. Both filled 600 cells with a limit
of 600 and wrote none at 599. These totals measure traversal work, not FPS.

Issue `/applylayermodifier 5` on the host in a fresh shared world. The
host call took 66.74 ms. Both peers showed the active modifier and kept
advancing without a new stall or error. Their water totals differed.
Follow placement parity under World modifiers, the inventory exceptions
under Trader state and the remaining profiler signals under Session
responsiveness. This closes the paired liquid traversal stall only.
