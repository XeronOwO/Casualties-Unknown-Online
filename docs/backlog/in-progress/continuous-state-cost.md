# Continuous item updates

- Status: In progress
- Priority: Medium
- Playtest: 2026-12-26 / Log review

## Design

[`docs/design/cross-cutting/observability.md`](../../design/cross-cutting/observability.md)

## Observations on `97b841330`

In about four seconds the host broadcast 412 heavy drill changes. A single injection in about 1.7 seconds produced 159 delivery steps on the operator and 159 applications and immediate body reports on the recipient. The counts match. They suggest avoidable processing, not duplicate treatment.

## Run sheet

- [ ] Measure bytes, game-thread cost, clone work and log volume for continuous actions. Distinguish native simulation ticks from changes a recipient needs.
- [ ] Reduce redundant work where confirmed. Preserve dose totals, partial interruptions, final condition, feedback and owner judgments at different frame rates.
