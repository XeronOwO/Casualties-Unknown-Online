# Spectator view

- Status: Todo
- Priority: High
- Playtest 2027-01-01 · Cases 13, 26

## Design

Respect camera bounds and clear stale radiation overlays.

See [`docs/design/mechanics/spectator.md`](../../design/mechanics/spectator.md).

## Run sheet

- [ ] **13** — Compare a host following a guest with the reverse direction. Trace the fixed radiation line at the upper edge that can persist in one direction and fade in the other. Verify target changes and leaving spectator mode.

- [ ] **26** — Match the normal camera limits at the bottom of the world and other boundaries. Check different zooms and aspect ratios for unintended black areas beyond the map.
