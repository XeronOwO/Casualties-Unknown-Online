# Motion and fluid cadence

- Status: In progress
- Priority: Medium
- Source: 2026-12-20 two-player IP-direct playtest, reported by the guest. Numbers match the report.

## Reproduction and acceptance

Use an isolated pair and the same build for compatible rows. These are expected results, not observations.

| Report | Evidence | Check |
| --- | --- | --- |
| 8 | machine + feel | Record movement and liquid intervals, frame spacing, queue delay and bytes per family under idle and busy conditions. Compare small and large bursts without assuming causation. Improve measured bottlenecks only, without simulation, prediction or smoothing; retain the baseline otherwise. |

## Verification

The frame-quantized drift was traced to `EntitySyncService.Update` scheduling
the next deadline from the late frame (`now + interval`), so each late frame
discarded the remainder of the previous period. A phase-locked schedule now
advances from the prior deadline and skips missed periods without catch-up
sends. The adaptive interval is still queried only when a send becomes due.

Paired sandbox measurements and remaining limits are recorded in
[`docs/evidence/direct-cadence-2026-12-20.md`](../../evidence/direct-cadence-2026-12-20.md).
Routine and mixed movement/fluid captures repeatedly measured about 20 Hz.
One earlier 14-second capture was lower and has not been reproduced. Real
friend-network behavior and larger burst sizes remain unverified, so report 8
is still in progress.
