# Cargo and layer changes

- Status: Todo
- Priority: High
- Playtest 2027-01-01 · Cases 42, 43, 51

## Design

Keep pressure, cargo, commands and patient visuals consistent across layers.

See [`docs/design/mechanics/layer-advance.md`](../../design/mechanics/layer-advance.md).

## Run sheet

- [ ] **42** — Travel from layer 10 to 8, return to 10 and use the advanced drill ship to reach 11. Check pressure, cargo objects and glow, and availability of explode at each step. Separate intended persistence on 10 from stale state on 8 and 11.

- [ ] **43** — With both players embedded, verify that each sees the other's cargo in the world and in the medical view. Check restoration and removal.

- [ ] **51** — Provide one local anaesthetic per participant at cargo removal surgery. Keep overlapping supplies stable and individually collectible. Check multiplayer counts, collisions and repeat entry.

### Log findings

- [ ] At internal depths 1 and 9, compare chunk backdrops with the
  unmodified game. Both logs contain three 256-warning bursts during
  tiled background creation, including the return to depth 9. Check
  seams and missing graphics separately from pressure and cargo.
- [ ] Three host and five guest speech events were discarded while
  the remote speaker had no visible body at entry or layer changes.
  Check which lines still matter when the speaker appears. Avoid
  replaying old dialogue or exposing names during a cutscene.

### Additional reproduction for case 42

On the two-client Release acceptance build with runtime 8F2F9BEDE8DC,
skip directly from depth 0 to depth 2. After the member rejoins, the
host can still teleport both players. The native world and command view
both report depth 2 and the view is readable. The shared generation
reports layer index 1 on both machines. The host rejects an in-bounds
`/explode` with `travel.unavailable`. Check how the layer index is
defined, then audit every comparison with native depth, including skips,
returns, ordinary travel and restore. Keep stale-layer rejection intact.
