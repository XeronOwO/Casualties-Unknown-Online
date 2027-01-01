# Mini barrels

- Status: Todo
- Priority: High
- Playtest 2027-01-01 · Cases 15, 32

## Design

Check Paradise counts and exclude unintended liquid contents.

See [`docs/design/mechanics/world-interaction.md`](../../design/mechanics/world-interaction.md).

## Run sheet

- [ ] **15** — Compare native Paradise generation with the same seeds and locations in a room. Determine whether pairs of mini barrels are native or duplicated by replication. Preserve intentional generation.

- [ ] **32** — Exclude Casualties Craft nutrient solution from random barrel contents. Audit every registered liquid and relevant generation path against its intended availability. Verify valid liquids still spawn and explicit uses still work.

### Log findings

- [ ] Check collider and object placement when picking up loose and
  frozen barrels. Four refusals reported distances from 23.1 to 32.6
  units. Three were also obstructed. Compare what was under the cursor
  with the collider centre used by the native test and the transform used
  by the diagnostic. Keep valid distance and obstruction checks.
