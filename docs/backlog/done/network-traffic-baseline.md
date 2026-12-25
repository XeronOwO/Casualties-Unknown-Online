# Network traffic baseline and regression gate

- Status: Done
- Priority: Medium
- Category: Networking observability / performance
- Source: Loomi architecture review (2026-09-04)

Landed a traffic-baseline regression suite plus per-`WirePayloadType` frame-size
statistics in the existing whole-protocol monitor.

What landed:

- `PacketSender` classifies `KernelEnvelope` frames and records send traffic by
  `WirePayloadType`; `KernelEnvelopeHandler` records receive traffic by payload
  type from the already-decoded frame and its exact wire length.
- `NetworkTrafficTracker`/`NetworkTrafficWindow` now expose per-payload count,
  bytes, P50/P95, min/max; periodic logs print top payload families.
- `NetworkTrafficBaselineTests`:
  - locks P50/P95/frequency math in the pure tracker,
  - runs a live host/guest pair and verifies per-peer bytes and `PlayerStateStream`
    send/receive payload statistics,
  - measures a 600-item checkpoint's chunk count, total encoded bytes, and
    restore time.

Selfcheck: `docs/evidence/selfchecks/protocol/network-traffic-baseline-selfcheck.md`.

Verification: `dotnet build` clean, `dotnet format` clean, 2233 tests green,
architecture/event-replay/entity-event/delivery gates pass.

Non-goal: no bandwidth optimization yet. The measured baseline is the input for
`docs/backlog/done/state-stream-bandwidth-reduction.md` and
`docs/backlog/done/snapshot-size-reduction.md`.

## Verification by build

- **2026-09-27, offline check on `a23a43b1`**. Checks included `NetworkTrafficBaselineTests`, `SourceShapeGateTests`, `RepositoryGateTests`. Cases — 7 passed. `NetworkTrafficBaselineTests.PayloadTracker_ComputesP50P95FrequencyPerPayloadType` is `Passed` — three recorded frames yield count 3, 600 bytes, P50 200, P95 300 and min/max 100/300 on the send side, with the receive side asserted beside it.
