# Motion and fluid cadence

- Status: Done
- Priority: Medium
- Source: 2026-12-20 two-player IP-direct playtest, reported by the guest. Numbers match the report.

## Design

`docs/design/mechanics/world-interaction.md` assigns grid simulation to the host.
Each guest renders absolute regions for its own viewport. Changing the delivery
clock leaves that ownership and the game's simulation step intact.

## Reproduction and acceptance

Use an isolated pair and the same build for compatible rows. These are expected results, not observations.

| Report | Evidence | Check |
| --- | --- | --- |
| 8 | machine + feel | Record movement and liquid intervals, frame spacing, queue delay where observable and bytes per family under idle and busy conditions. Compare small and large bursts without assuming causation. No prediction, smoothing or guest simulation. |

## Original observations and requirements (2026-12-22)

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
The historical 20 Hz checks and the current 16-window comparison appear together
there. The newer run includes the larger burst and full encoded sizes.

## Implemented policy, 2026-12-25

Each sender reads its own live state ceiling. Keep one clock per peer and
stream, carry fractional periods across frames and skip missed sends. A
new or returning recipient starts immediately. Player messages still name
the whole roster except the recipient. Enemy deltas, settled-item edges
and fluid baselines remain private to each receiver. Share one capture of
the native state when several peers are due together.

Use outbound bytes and failed sends as directional evidence. RTT, jitter
and missing probes still describe the round trip. Keep those as safety
signals and avoid inferring the capacity of either direction. Absolute
world-item, fluid and trader recovery messages stay on interval policies.
A moving fluid viewport replaces its diff with one full rectangle. Medical
progress coalesces at the sender's ceiling, with the final reliable flush
before completion. Native physics is unchanged.

The local matrix passed at 10, 20, 30 and 60 Hz on both clients. All 1,069
grid packets and 657,699 encoded bytes were accounted for. The large patch
at 20 Hz used 144,439 received bytes vs 12,456 for the small one. Unit and
simulation cases cover persistence, independent sender changes, clock wrap,
stalls, directional pressure, per-recipient state and recovery.

## Outcome for report 8

The revised schedule met the local timing and traffic checks. At the
default 20 Hz limit, the host and guest received 19.4 and 19.7 player
updates per second as the guest's viewport moved. In the two fluid tests,
the larger patch generated over eleven times as many grid bytes. The guest's
95th-percentile player update gap rose from 68 to 70 ms and its sampled frame
gap from 12 to 14 ms. These short samples cannot explain an individual hitch
on the original connection. Perceived smoothness there remains unknown.

## If hitching recurs

For a comparison, use matching builds and start at the default ceiling.
Compare standing still, walking across the same view and moving near
small and large fluid changes. Record who saw the hitch, the action and
whether the camera, remote movement or liquid paused. Record smooth
stretches as well. Exclude connection and world loading from play samples.

Each side can [export its local measurements](../../en/reference/logs.md#share-network-measurements).
Align the two views by task and retain several complete reporting windows
per condition. Compare outgoing and incoming totals separately. Keep
player state, liquid regions and limb events separate. Look for failed
sends and changes in round-trip measurements. Missing ranks, one-way delay
and individual frame intervals remain unknown in a summary. A matched
video or frame-time trace can distinguish display stalls from a change
in arrival timing. Keep the original logs private.
