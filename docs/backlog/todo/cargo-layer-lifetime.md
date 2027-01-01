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
