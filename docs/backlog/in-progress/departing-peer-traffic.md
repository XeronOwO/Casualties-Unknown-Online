# Delivery during departure

- Status: In progress
- Priority: Medium
- Playtest: 2026-12-26 / Log review

## Design

[`docs/design/model/session-lifecycle.md`](../../design/model/session-lifecycle.md)

## Observations on `97b841330`

One ten-second host interval recorded 584 failed sends totaling 386,415 bytes, including 395 committed batches, all for a departing peer. Two lobby reads marked the peer absent before removal. The other guest received consecutive revisions. No outage for that guest was established.

## Run sheet

- [ ] Check which work continues after the transport closes and before lobby removal. Preserve the grace period for transient lobby omissions.
- [ ] Compare attempts and processing for the departing and remaining members and verify rejoining still receives a complete state.
