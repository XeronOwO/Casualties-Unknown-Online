# Replay world generation from a shared seed

- Status: Todo
- Priority: Medium

## Player experience

A solo player or host can start normally with a fresh seed or reuse a seed to
explore the same world in a new run. Everyone in the room can read and share
the seed. Joining requires no seed entry. Consider a read-only `/seed` command
for all players. Make the settings needed to reproduce the world clear and
let the creator correct an invalid seed before starting.

With the same generation rules and inputs, players should find the same caves,
resources, structures, hazards and starting loot even if they take different
amounts of time to reach a layer. A fresh replay starts with those contents
intact. Continue and late join preserve what the party has already changed.

## Design

One public seed belongs to the world. Peers may share generation random state.
Any bandwidth savings are incidental. Combat, injuries and other random events
during play are outside scope. Their random draws must never shift a later layer.

At `6b21cf71e`, [WorldParamsService](../../../src/CasualtiesUnknownOnline.GameAdapter/World/WorldParamsService.cs)
captures live `Random.state` at entry and again on descent. Earlier
[rejoin checks](../done/layer-generation-and-arrival.md) counted 337 and 332
items before host reconciliation despite matching terrain and liquids.
[Placement checks](../done/1.0-stock-buildings-diverge-after-descent.md)
also found different layouts with matching final random state.

Build on the [layer generation rules in `docs/design/game/worldgen-and-layers.md`](../../design/game/worldgen-and-layers.md).
Consider deriving separate random streams by cycle, layer, generation stage and
stable object identity. Keep native placement constraints and correlated rolls.
Resolve placement against reproducible inputs so live physics, iteration order
and local clocks cannot silently change the map.

## Run sheet

- [ ] Persist and share the seed and generation rules. Identify which settings,
  route choices, seasonal rules and mod content affect generation. Cover normal
  descent, skipped layers and repeated depths in endless play.
- [ ] Replay fixed seeds in fresh processes and on both peers. Vary frame timing,
  unrelated random draws and join order. Compare terrain, liquids, ores, structures,
  traps, initial enemies, items, container contents and modifier effects by type,
  position and relevant properties **before** host corrections. Include delayed
  loot creation. Check that different seeds produce varied worlds.
- [ ] Check late join, reconnect and Continue after mining, looting and triggering
  traps. Preserve host authority and per-player grants. Verify the next layer
  still matches an uninterrupted run with the same generation inputs.
- [ ] Keep a fixed seed set across versions. Require identical results under
  unchanged rules. For small generator changes, measure which regions and content
  changed and verify that unrelated layers and features remain stable. Document
  incompatible changes and prevent applying saved changes to the wrong layout.
- [ ] Compare many seeds with unmodified game samples by biome, depth, difficulty
  and modifier. Set tolerances from native variation before judging results.
  Check proportions, density, clustering, distances from spawn, cave connectivity
  and rare outcomes. Separate deliberate multiplayer adjustments and investigate
  systematic differences even when average counts agree.
