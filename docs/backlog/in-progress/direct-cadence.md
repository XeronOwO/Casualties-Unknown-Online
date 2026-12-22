# Motion and fluid cadence

- Status: In progress
- Priority: Medium
- Source: 2026-12-20 two-player IP-direct playtest, reported by the guest. Numbers match the report.

## Reproduction and acceptance

Use an isolated pair and the same build for compatible rows. These are expected results, not observations.

| Report | Evidence | Check |
| --- | --- | --- |
| 8 | machine + feel | Record movement and liquid intervals, frame spacing, queue delay where observable and bytes per family under idle and busy conditions. Compare small and large bursts without assuming causation. No prediction, smoothing or guest simulation. |

## Directional cadence ceiling (2026-12-22)

The original fluid stream used a fixed 100 ms interval. Adding the shared
adaptive service retained that base: a positive `BaseHz` overrides the local
`Sync.StateStreamHz` setting. The same split exists for moving world items.
There is no measured 10 Hz hardware or transport limit.

- Do not treat the two directions as having equal capacity. Guest player-state
  reports travel guest-to-host; host player-state broadcasts travel host-to-
  guests. The fluid grid is host-authoritative and currently travels only
  host-to-guests (10 Hz diffs plus 1 Hz full viewport), not in both directions.
- Use one consistent configurable base send ceiling for real-time state
  streams, default 20 Hz, with higher choices through 60 Hz. Remove arbitrary
  differences such as 10 Hz fluid diffs versus 20/60 Hz state profiles unless
  measurements or stream semantics justify an exception. Keep periodic full
  reconciliation, reliable actions and native physics independent of the
  ceiling; document any other exception.
- Each directed edge keeps its own effective cadence and adaptive reductions.
  Each sender adjusts only its local outgoing ceiling: a guest's setting caps
  guest-to-host sends; the host's setting caps host-to-guest sends. Do not
  assume upload/download capacity is symmetric or take the minimum of endpoint
  settings. The shared base ceiling is a common policy, not a claim that every
  edge has equal capacity.
- The current adaptive pressure evidence is not direction-specific: RTT,
  jitter and probe loss are round-trip/link observations, while traffic
  pressure compares the greater of per-peer sent and received byte rates.
  Player broadcasts currently choose the slowest peer's effective cadence for
  the whole broadcast. Change host-to-guest scheduling so one slow recipient
  does not lower the cadence of every other edge. Do not claim asymmetric-link
  adaptation until it is implemented and verified.
- Check changes while connected, both roles, persistence, slow links, frame
  quantization, stalled frames and budget recovery. No catch-up bursts.
  Check asymmetric upload/download conditions and moving viewport cost as well
  as a stationary fluid patch.
- Compare 10/20/30/60 Hz under the same local workload. Report actual
  arrivals and encoded bytes by family, including full regions. Treat loopback
  as a local cost measurement only. Synthetic pressure verifies policy, not
  real-world latency, jitter, loss or playability on a friend's connection.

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
