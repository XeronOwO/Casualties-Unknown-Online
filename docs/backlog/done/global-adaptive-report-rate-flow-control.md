# Global adaptive report-rate / sync-frequency flow control — roadmap

- Status: Done
  **Accepted 2026-10-12 in batch `20261012-c`**: every row passes — the four direction rows are grounded on the landed stages.
- Priority: Medium (promoted by user from future on 2026-09-06)
- Category: Network / adaptive sync / flow control
- Scope: Adapt reporting rates across the project according to which updates can tolerate loss. Keep each delivery stage usable on its own and retire the superseded plan.

## Direction

Build one global mechanism for frequent, loss-tolerant report/sync streams, not a
medical-only solution. It must distinguish:

- **Reliable control** messages: never rate-limited/dropped/coalesced.
- **Unreliable overwrite (`LatestWins`)** streams: skipped intermediate frames
  are harmless because the next frame overwrites.
- **Unreliable cumulative** streams: intermediate deltas may be coalesced only
  when the domain has a terminal/full-state reconciliation.

No wire-protocol version change: only message rate changes.

## Stage index

| Stage | Ticket | Scope |
|---|---|---|
| 1 | [Global stream taxonomy + health-driven overwrite governor](global-adaptive-report-rate-stage-1-global-governor.md) | `AdaptiveStreamId`/delivery-mode catalog, pure pressure classifier + rate policy, `AdaptiveStreamRateService`, and integration of Player/Enemy/Tutorial overwrite streams |
| 2 | [Per-stream/per-peer traffic/bandwidth estimates](global-adaptive-report-rate-stage-2-traffic-bandwidth.md) | Per-peer × per-stream traffic/bandwidth estimates, richer pressure inputs and policy tuning |
| 3 | [Cumulative stream coalescing](global-adaptive-report-rate-stage-3-cumulative-streams.md) | Cumulative stream support: reliable injection delta coalescing, per-piece shrapnel ordinary position coalescing, medical traffic classification, shared operation ids |
| 4 | [Remaining high-frequency domain streams](global-adaptive-report-rate-stage-4-high-frequency-domains.md) | Remaining frequent domains: item move/snapshot, fluid, trader state, other future streams |

## Candidate streams

Not exhaustive; later streams opt in through the same mechanism:

- Remote medical operation session frame reports and host state broadcasts.
- 20 Hz player/entity state stream (overwrite/last-wins semantics).
- Fluid region diff/full-viewport stream.
- Enemy snapshot stream.
- World item movement/periodic snapshot stream.
- Tutorial claw presentation stream.
- Any future minigame shared-session that reports incremental progress.

## Acceptance direction

- Under simulated bandwidth/latency pressure, message volume drops while final
  committed state remains identical.
- No regression in frame-level/optimal mode when no pressure is detected.
- A new stream can opt in with small, declarative configuration rather than a
  domain-specific duplicate implementation.
- Metrics observable in logs/telemetry.

## Non-goals

- No anti-cheat/malicious-rate policing (separate `strict-validation-anti-cheat` future item).
- No prediction/interpolation as part of this ticket.

## Verification by build

- **2026-10-12, offline check on `3bacc6fc`**. Checks included `AdaptiveStreamRateIntegrationTests`, `MedicalOperationSessionServiceTests`, `AdaptiveRatePolicyTests`, `AdaptiveStreamRateServiceTests`, `AdaptiveStreamCatalogTests`. Cases — 4 passed.
