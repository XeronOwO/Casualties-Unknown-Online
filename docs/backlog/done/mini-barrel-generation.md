# Mini barrels

- Status: Done
- Priority: High
- Playtest 2027-01-01 · Cases 15, 32

## Design

A player exploring a Paradise layer should see the same barrels as the
host, including any deliberate pairs. Natural loot must not dispense a
liquid that belongs to a specific crafting or medical action. Players
can still put a liquid in a container intentionally. A barrel that looks
within reach should follow the same pickup rules as any other item.

See [loot pools](../../design/game/world-objects.md#loot-pools) and [world interactions](../../design/mechanics/world-interaction.md).

## Run sheet

- [x] **15** — Compare native Paradise generation with the same seeds and locations in a room. Determine whether pairs of mini barrels are native or duplicated by replication. Preserve intentional generation.

- [x] **32** — Exclude Casualties Craft nutrient solution from random barrel contents. Audit every registered liquid and relevant generation path against its intended availability. Verify valid liquids still spawn and explicit uses still work.

### Log findings

- [x] Check collider and object placement when picking up loose and
  frozen barrels. Four refusals reported distances from 23.1 to 32.6
  units. Three were also obstructed. Compare what was under the cursor
  with the collider centre used by the native test and the transform used
  by the diagnostic. Keep valid distance and obstruction checks.

## Result and evidence

**15. Preserve nearby barrels.** The native distribution raycasts against
the ground without spacing barrels apart. At Paradise loot density 1.5,
two independent native placements landed 0.0983 units apart on the first
test layer. On both the original and corrected direct-IP runs, the 49
actual mini barrels on each client matched the host by item id, position
and contents. There were 49 distinct ids on each client. After the fix
the guest applied 333 host entries, materialized all 333 and discarded 14
unmatched local objects. Merging by distance would remove legitimate loot.

**32. Limit random draws to their intended source.** Two native sites
sample the global liquid registry. Mini barrels use all 75 original
liquids. Unlabelled cans also reject 12 native danger-list entries.
Casualties Craft fuel, blue blood and concentrated nutrient solution have
their own sources such as a filled dispenser or a recipe. The Acceptance
edition also registers an example tonic. Before the fix, 1,227 staged
barrels contained 27 fuel, 28 blue blood, 34 nutrient and 35 tonic entries.
The two draws now use an ordered view excluding only actual CUO injections.
Other consumers keep the complete registry. A native collision or a later
replacement remains eligible. World fluid tiles use separate numeric types.

- On a disposable Paradise layer, hold the player origin at (0, 490),
  save the Unity random state and replay the native distribution with
  seeds 1 through 24, once with the native registry and once with all
  registrations. Read the fresh vessels before physics, discard the
  test objects and restore the registry, player and random state. Each
  peer produced 1,232 barrels. On each peer both passes matched exactly,
  including the liquid amounts. Across independent simulations three
  hit points varied by up to 0.121 units. The replicated room snapshot
  above is the check for actual shared objects. These are distribution
  seeds on a fixed map, not whole-world seeds.
- For 512 seeded can starts per peer, all 1,271 selections matched the
  native comparison including weights. All 63 eligible types appeared.
  No excluded liquids appeared in either draw. Both peers could add
  10 units of each of the four registered liquids to a barrel. A can
  with all four already assigned kept its contents.
- Both peers tested loose and kinematic barrels. A screen-to-world
  point hit the intended collider in each case. Its center agreed with
  the transform within 0.000001 units. The native pickup check allowed
  a clear target 3 units away and refused an obstructed target at 8,
  a blocked target at 23.1 and an unobstructed target at 32.6. Native
  reach is strictly less than 10. The historic logs do not record the
  pointer or identify the precise cause of the attempted long reaches.

The sandboxed Release build based on `53dc1757c` plus this change matched
all 61 deployed files on each peer and verified 390 patch targets.
SHA-256 prefixes were `0D2CFC22B8DB` for the plugin, `FF28BD0D6E13` for
the adapter and `6117D528651F` for the runtime. The solution build,
1,281 focused tests, 1,010 normative checks and changed-file formatting
passed.
