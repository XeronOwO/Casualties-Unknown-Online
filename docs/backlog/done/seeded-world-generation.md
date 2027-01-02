# Replay world generation from a shared seed

- Status: Done
- Priority: Medium

## Player experience

A solo player or host can start normally with a fresh seed or reuse a seed to
explore the same world in a new run. Everyone in the room can read and share
the seed. Joining requires no seed entry. Use a read-only `/seed` command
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
captured live `Random.state` at entry and again on descent. Earlier
[rejoin checks](../done/layer-generation-and-arrival.md) counted 337 and 332
items before host reconciliation despite matching terrain and liquids.
[Placement checks](../done/1.0-stock-buildings-diverge-after-descent.md)
also found different layouts with matching final random state.

Build on the [layer generation rules in `docs/design/game/worldgen-and-layers.md`](../../design/game/worldgen-and-layers.md).
Derive separate random streams by cycle, layer, generation stage and
stable object identity. Keep native placement constraints and correlated rolls.
Resolve placement against reproducible inputs so live physics, iteration order
and local clocks cannot silently change the map.

### Starting and sharing a world

The creator sees an optional seed alongside the native run settings. Leave
it empty for a fresh draw. Enter a decimal number for the current season or
paste the code from another run to use its season. Explain invalid input
in place before inviting anyone to select a character. A guest never has to
enter a code. Continue uses the saved generation record regardless of what
the creator has typed for the next new world.

Anyone in the world can read the code with `/seed`. The code carries a
generator revision, the seasonal event and an unsigned 32-bit number.
It does not change the selected difficulty. Use matching settings, content
and routes. A generation stream depends on the public number, endless
cycle, native depth and generation stage. Keep the same terrain when
only the season changes. The run identifier, number of elapsed frames and
time spent fighting are unrelated to these inputs.

## Run sheet

- [x] Persist and share the seed and generation rules. Identify which settings,
  route choices, seasonal rules and mod content affect generation. Cover normal
  descent, skipped layers and repeated depths in endless play.
- [x] Replay fixed seeds in fresh processes and on both peers. Vary frame timing,
  unrelated random draws and join order. Compare terrain, liquids, ores, structures,
  traps, initial enemies, items, container contents and modifier effects by type,
  position and relevant properties **before** host corrections. Include delayed
  loot creation. Check that different seeds produce varied worlds.
- [x] Check late join, reconnect and Continue after mining, looting and triggering
  traps. Preserve host authority and per-player grants. Verify the next layer
  still matches an uninterrupted run with the same generation inputs.
- [x] Keep a fixed seed set across versions. Require identical results under
  unchanged rules. For small generator changes, measure which regions and content
  changed and verify that unrelated layers and features remain stable. Document
  incompatible changes and prevent applying saved changes to the wrong layout.
- [x] Compare many seeds with unmodified game samples by biome, depth, difficulty
  and modifier. Set tolerances from native variation before judging results.
  Check proportions, density, clustering, distances from spawn, cave connectivity
  and rare outcomes. Separate deliberate multiplayer adjustments and investigate
  systematic differences even when average counts agree.

## Distribution check

Use the first seven complete cycles of four native starts, crossing Normal
and Paradise with native depths 0 and 4. Compare one fresh CUO solo world per
input against these 28 controls. Use the same seasonal event and character.
The native random state is set before the menu starts a run, so compare the
distributions rather than individual maps. Inspect air and liquid fractions,
connectivity, ore clustering, enemy, object and loot counts, spatial coverage
and distance to spawn. Flag a difference in stratum means above 3.5 native
standard deviations times the square root of 2/7, with a one-observation
floor for counts. Check repeated shifts across strata even inside that band.
Report modifiers and sparse outcomes separately. This sample can expose large
shifts but cannot establish equal rare-event rates.

## Delivery and verification on 2027-01-02

The creator can leave the new field blank, enter zero or another unsigned
number, or paste a complete code. The local `/seed` reply works without
cheat permission. A guest never edits the host's settings. A malformed
number over 4294967295 blocked Start, opened the collapsed settings and
focused the field with an error. Correcting the field to `CUO1-0-42`
started the run. Host and guest read the same code in English and Chinese.

### Replay and persistence

- Native assembly SHA-256 prefix `5F6C7BB747CD`. Two isolated IP clients
  ran Release acceptance builds based on `869116867` with pending changes.
  All 68 deployed files matched on each side. For the first pair the adapter,
  runtime and acceptance DLL prefixes were `1E5DEBEF69DB`, `E47361EC230B`
  and `1E82E1D2F489`. For the second they were `AB679FE25468`,
  `56C5F7E19FDB` and `F58C77F12851`. The latter verified 413 patch targets.
- On the first pair, `world-fingerprint` matched after mining.
  `save-continue` passed with changed inventories, a mine blast and member
  reconnect. Continue bound 369 items and materialized the remaining one
  of 370. All 105 geyser types survived. `late-join` passed. The initial
  world, restored generation and returning guest had matching terrain,
  liquid and placement readings before replay of changes. On the next
  descent after Continue, modifier 16 and its initialization state matched
  the uninterrupted replay. An initial comparison included four worn or
  carried items on only one side. The recorder now reports personal items
  separately from generated loot.
- Run `seed-replay` with isolated saves, both clients on the full edition
  and the Paradise preset. It arms the recorder before the native generator
  runs. It reads the sorted tables before host item corrections. Two starts
  at 42 and both descents to depth 1 matched, including after the guest
  consumed 4,111 extra gameplay draws. Code 43 produced different terrain
  and both sides matched after skipping to depth 2. The case took 99.1 s.
  Starting depth 0 at 42 on the second process pair reproduced the first
  pair's 128 terrain bands, 64 fluid bands, 44 animals and 1,884 buildings
  and traps. The entry item count was 370 plus four personal supplies.
- Host and member case windows had zero errors. Warnings by role were
  1/2 for mining, 4/2 for Continue, 2/1 for late join and 515/519 for
  replay. The latter included 512 native sprite tiling warnings per side
  and three example item notices each. Four guest custody snapshots
  differed during transitions. The final snapshot matched all 362 rows.
  Earlier cases also logged peer departures and a discarded stale epoch.

### Revision 1 comparison set

The following are the `seed-replay` fingerprints for the full edition
with cycle and override zero. Each entry covers the sorted rows, including
position and recorded state for objects. Items include container membership,
condition, liquid amounts, plush variants and can contents. Ores are included
in the terrain bands. Personal gear is excluded.

| Code and depth | Terrain | Fluid | Buildings | Animals | World items |
| --- | --- | --- | --- | --- | --- |
| CUO1-0-42 / 0 | 6EE3A5714A0F66F2 | 366D6679F23FFEE9 | ADD97939C76D6DD5 | AD789FEE7F2D7D8F | 490A88102820CEF9 |
| CUO1-0-42 / 1 | 2F02328AF260E260 | 98FFE66F9FAB609B | C6F7F9445A7C9768 | 1DA1AFBBEFDE7A8D | 5D3709C3BA115958 |
| CUO1-2-43 / 0 | C8149966E431D1EF | D945D0D40596FD51 | F8E76C048EB9F074 | 66070E69C58EADC4 | 67693E55CA25E251 |
| CUO1-2-43 / 2 | 80AE00B682C6C3E7 | 6B5B0EA1DFC891E1 | EA871312D94BCEB8 | 757DD6954B44079A | 70CB54E0AB5C97A2 |

Keep these readings under unchanged rules. For an intentional rule change,
use the `seed-replay` recipe in `dump` mode on both builds at each affected
depth. Compare the changed 16 KiB cell bands and the added or missing
placement rows. Check unaffected passes and depths separately. Bump the
generator revision for an incompatible layout. The kernel rejects mismatched
revisions and unknown seasons before applying a checkpoint.
`WorldSeedTests` pins pass values, repeat depths in another endless cycle,
stacked objects and reordered delayed draws. These are logic checks.
There was no live endless campaign or future native build in this run.

### Native distribution results

The native controls used the stock generator, an observer and a repeatable
random initialization before Start. The CUO comparison used the standard
acceptance edition, a silent headless observer and codes `CUO1-2-10000`
through `CUO1-2-10027`. Adapter, runtime and acceptance DLL prefixes were
`59D7F3F83AB5`, `E6052F76CA47` and `A37064AE8819`. Each four-start cycle
selected the presets and depths below in order. Use character 0 and the
holiday event. Record the 1024 by 1024 block and liquid arrays, active
modifiers and placements after generation. Ignore carried inventory.
For a repeat, run both observers headless and muted. The CUO log had two
offline Steam initialization errors and 174 warnings from paused audio and
example content. All 28 starts completed. No audio or rendering claim follows.

Each pair gives the native mean followed by the CUO mean. Item counts include
the four example objects placed on every CUO map. Connected air is the
largest orthogonally connected component as a percentage of empty cells.

| Preset, depth | Air % | Connected air % | Enemies | Objects | Items | Median item distance |
| --- | --- | --- | --- | --- | --- | --- |
| Normal, 0 | 69.40 / 69.50 | 96.22 / 96.68 | 77 / 81 | 1833 / 1805 | 264 / 264 | 583 / 583 |
| Normal, 4 | 59.87 / 59.78 | 34.52 / 26.15 | 146 / 147 | 4893 / 4837 | 729 / 723 | 574 / 586 |
| Paradise, 0 | 69.29 / 69.22 | 95.84 / 96.09 | 44 / 41 | 1880 / 1900 | 360 / 364 | 577 / 613 |
| Paradise, 4 | 59.44 / 59.82 | 33.28 / 24.53 | 67 / 64 | 4747 / 4728 | 782 / 781 | 594 / 567 |

Four of 80 comparisons exceeded the initial band. Rich occurred on four
CUO maps and no controls. Native `RichModifier` invokes two extra ore passes.
Excluding Rich, ore means were 228/265, 382/406, 262/252 and 364/375.
One CUO map drew Dry, which cleared the fluid array. Without Dry the Normal
depth 0 liquid means were 1.019% and 1.021%. Recomputing the same bands
with the remaining sample sizes cleared all four flags. The no-modifier
subset also had no flags. The draw still uses the native chance and pool
with the existing challenge exception. Seven CUO maps and three controls
had a modifier. These observations do not establish rare modifier frequencies.

The checks included same-ore adjacency, 64-cell grid coverage, distinct types
and median distances from spawn. The four extra example items accounted for
the consistent increase in distinct item types across presets. After their
removal the direction varied. Of 260 type and category pairs, 250 occurred
in both groups. Apart from those examples, each one-sided type appeared at
most four times. Connectivity varied most at depth 4 and remained within
the native spread. The comparison covers the two sampled depths and presets.

The solution built without warnings. All 9,131 functional and 1,011 normative
tests passed after the world capability catalog and console key inventory
were updated. Solution format passed. The final catalog and test changes
did not alter the sampled generator.
