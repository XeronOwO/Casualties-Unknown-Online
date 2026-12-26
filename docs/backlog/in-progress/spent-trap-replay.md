# Spent hazards in checkpoints

- Status: In progress
- Priority: High
- Playtest: 2026-12-26 / Log review

## Design

[`docs/design/mechanics/world-interaction.md`](../../design/mechanics/world-interaction.md)

## Observations on `97b841330`

A guest applied the cave tick event and later reported a clamp that reached the host. Subsequent checkpoints could no longer match the nest five times and the bear trap three times. Native removal, destruction and missing placements have different consequences. The warnings do not prove a live trap was missing.

## Run sheet

- [ ] Trace consumption, layout snapshots, destruction and restoration for the affected families. Distinguish satisfied absence from real divergence.
- [ ] Verify repeated checkpoints and late join cannot rearm, replay damage or sounds, affect a nearby trap or hide an actually missing active placement.
