# World generation and layers

The world is a single column of square layers, generated one at a time; the player moves between them by walking to the
bottom edge (down) or, at the last layer, to the top edge (up). Every rule below is from
`reversing/release-1.0/Assembly-CSharp/WorldGeneration.cs:1138` unless named otherwise.

## The layers

- `amountOfLayers = temperatureCurves.Length` (`WorldGeneration.cs:128`) — the layer count is a designer array on the
  component, not a constant; 1.0 ships eleven layers (0-10) and the page treats the top index as data, not 10.
- `biomeDepth` is the current layer index, 0 at the surface (`:247`); `debugStartDepth` can start deeper (`:247`).
- Each layer's art is picked by index: `layerGenerationImages[biomeDepth]` / `layerGenerationCharColors[biomeDepth]`
  (`:1095`, `:1104`) — a layer without an entry there is an out-of-range, not a fallback.
- `biomeDepth == 6` forces rain (`:1042`); `biomeDepth == 5` starts the cold warning when body temperature is below
  32.5 °C (`:1119`).
- Depth in metres and units: `PlayerLayerDepthMeters()`, `PlayerTotalDepthMeters()` add `totalTraveled`
  (`:182-220`) — the same travelled distance is what the radiation line reads.

## Replay a world

In the custom run settings, leave **World seed** empty for a fresh world.
Enter a number from 0 to 4294967295 for the current seasonal event. To
replay a different season, paste the complete code from `/seed`. For example,
`CUO1-2-42` means generator 1, the holiday event and seed 42. Events 0 and 1
select an ordinary day and Halloween. The code never overrides the difficulty
preset. Use the same game build, generation rules, enabled content and mod
order, run settings and route. A guest follows the host automatically.
Continue always uses the stored run.

The native generator still chooses the caves, structures, loot and dangers.
Its independent inputs are the number, endless cycle, native depth and
generation pass. Keep pass numbers stable across maintenance releases.
Changes to an earlier pass can affect later placement through the terrain
it produced. Unused random draws in that pass cannot shift a later pass.
Each generation step restores the live random state before handing control
back to the game. A corpse, can, plush or note that starts later gets a
separate draw for its kind, initial coordinates and copy at that point.
The creator's season only replaces the calendar during generation.

The effective loot and trap multipliers, route and biome overrides still
matter. Achievements can affect route eligibility. Personal supplies and
party-size grants follow the participants. Replaying the code starts afresh.
Joining or loading an existing run also applies the host's saved changes.
The code cannot replay combat, injuries or events during play.

## Scenery through open cells

On build `27388784`, `WorldGeneration.Start` draws a gradient colour and a rain flag for the
wall-hole material before synchronized generation (`WorldGeneration.cs:241-244`). Keep those
native draws. Before generating terrain, `WorldParamsService` sets the colour field and
material from the [run's sample](../../architecture/protocol.md). Each half of the sample
maps to the unit interval. The low half selects the native gradient and the high half
selects rain below 0.3. This consumes no random numbers. The kernel retains the original
sample through descent, late entry and Continue.

The native layer sprite underneath editable background tiles still follows the local
darker-background setting (`:1870-1905`). Lighting and colour adjustments are local.
The ascent deliberately sets a personal sky from the scarf check and clears rain
(`:5154-5166`). See the [paired check](../../backlog/done/world-backdrop-colour.md).

## Placement and layer modifiers in 1.0.2

- Build `27388784` can tick `CustomItemBehaviour.Update` and `SpikeStabberScript.OnTriggerEnter2D`
  during the generation fade. A generated gravity bag or exposed core can expire only once its world
  item has an identity and the scene is ready. The host owns ground effects, including spike contact
  by a loose object. A player's own client handles contact by that body and expiry in its inventory.
  Regenerated copies discarded on Continue never get to change a building before its health is restored.
- `reversing/release-1.0.2/Assembly-CSharp/WorldGeneration.cs:1935-1937,2567` places the local body before
  distributing entities. Each client holds generated ground bodies in position through placement. A trap uses
  `this.body.transform.position.y - 5f` as the upper limit of the downward ray (`:1738-1754`). CUO uses the height
  recorded when `Body.PlaceBody` settled that body. At depths 2 and 3
  the cactus uses this trap check and rises `2.1f` with a `0.3f` deviation (`:2088-2093`). Loading a saved
  position never moves the spawn reference or relocates the returning character.
- On build `27388784`, `LayerArrival` runs after native entity placement at ordinary depths 1–9.
  A valid saved position takes precedence. A layer-end restore with no coordinates uses the same
  entrance as a descent. `LayerLanding` searches within twelve steps of the first top entrance for
  a flat surface supporting both sides of the largest standing footprint. Each client places its
  own body above that surface using its own height and edge radius. The box query and placement
  both leave 0.025 world units above the floor. At 0.020 the same tile could count as both floor
  and obstruction when its measured surface moved by one float step. The `layer-arrival-replay`
  case checks the original terrain with Dune and Milky.
- Direct placements also use that first height. Build `27388784` reads it seven times in
  `WorldGeneration.cs:2134,2150,2154,2250,2312,2330,2465` inside `WorldPlaceEntities`.
  The native margins remain five units at six sites and 100 at the other. The
  [placement checks](../../backlog/done/1.0-stock-buildings-diverge-after-descent.md) compare the random
  state at the end of this stage, before a shared modifier draw can hide a difference.
- The route changes chip placement (`WorldGeneration.cs:1944-1984`, `!this.isMercRun && Random.value > 0.25f`).
  The [run row](../../architecture/save-archive-format.md) records the generation route and the player who activated
  a scanner during this layer. The client checks native eligibility at depth zero. The host checks the layer, settings
  and scanner location. Only the winning player runs the native reward and UI. Other clients project the route
  and scarf recipe silently (`Item.cs:6108-6127`, `WorldGeneration.cs:331,1431`). Descent promotes the route.
- A scanner points to the first unclaimed chip at a shared site. Both local pickup
  (`WorldGeneration.cs:1133-1136`) and remote removal (`ItemApplication.cs:89-99`) move
  that target to the next chip. The last pickup clears it for everyone. A dropped, previously
  collected chip no longer belongs to the site. See [route supplies](../../backlog/done/mercenary-route-supplies.md).
- `WorldGeneration.cs:5185-5207` draws from the native pool. Depths 0, 1 and 10 exclude `hideOnFirstLayer`.
  On the other eligible layers the mercenary route excludes `UnchippedModifier`. The host records the index
  (-1 for a miss) and RNG continuation after mini-barrel placement and the fade. Guests wait at that fade,
  request missing history after 5 seconds and leave on a superseded layer or a 60-second timeout. Continue
  reads the same draw. A Dry roll retains liquid when the generating host is Dune.
  DryModifier.cs checks character 2 before clearing the grid. Guests and a returning
  host use the recorded outcome before fluid simulation starts. Native `Initialize`, `active`, the translated banner, liquid cleanup, depth-5 fog and
  `this.biomeDepth == 9 || this.specialLightEnable` run in their original order (`:4999-5114`).
  The six-second modifier description delay starts when the title can be seen. A new layer or session
  end cancels the pending description, even when the camera survives the descent.
  The [layer generation checks](../../backlog/done/layer-generation-and-arrival.md) cover entry and replay.
- `WorldParamsService` resets layer tables once, when it captures a new run or descent. Continue
  reuses the restored tables. Capturing the generated block baseline leaves all published items,
  traps and enemy rows intact, including rows registered earlier in the same frame.
- `WorldGenRandomIsolation.Drive` calls `OnWorldGenerated()` when `FinishWorldGeneration` completes.
  `GeneratedItemAuthority` counts ground items on the next update, after loot creation.
  A trap can hit a loose item before that count. `ItemUseSync.Report` leaves an unbound world
  item untagged: the census or `Item.Start` publishes its post-hit condition. A correction
  alone does not register an item. The `layer-arrival` check forces this ordering.
  Clearing the old layer and creating chunks also toggle the loading flag. Neither publishes
  a census. Guests hold the census and its base revision until the first live frame. If replay has
  advanced past that revision, current world rows determine membership and the projection supplies
  motion. Otherwise the published census stands. An empty set clears unclaimed local ground items.
  Both adopted and newly created containers take their children from contained rows. Carried starting
  supplies belong to each body. A restored layer uses its archived ground table.

## Console structure placement

`/place structure <id> [position]` reuses the fixed native resource maps consumed by world generation. The host
copies every authored foreground map cell at the requested cell and activates the resource's direct native item,
building, and scripted children only after the map update is ready. The host is the sole creator. Members receive the
foreground batch and then the ordinary item/entity reports from the activated children.

The command does not rerun the generator's preceding `GenerateBlockCircle` terrain shaping, biome selection, random
placement, or separately rolled loot. Its scope is the resource composition itself. Explicit air cells count as part
of the footprint and prevent placement over existing terrain. There is no background tilemap write in the native
site-placement path described here.

## Descent (the bottom edge)

- The trigger: a non-tutorial, non-regenerating world, no save panel open, alive, `biomeDepth != 9`,
  `biomeDepth != 10`, and `position.y < -halfHeight + 3.1f` (`:1138`).
- In 1.0 the floor opens `savePanel` and sets `body.forceWalk` (`:1158-1159`). The panel's Continue calls `RegenerateWorld(false)`.
- In 1.0.2 the native update sets `forceWalk` only when `allowlayerendmovement` is off. On ordinary layers below index 9 it
  also closes the panel when the local body moves above the floor threshold in a live, settled world
  (`reversing/release-1.0.2/Assembly-CSharp/WorldGeneration.cs:1157-1172`). The multiplayer panel still has to honour the living group rule.
- The first frame of a new layer is protected by the game's own generation gate; the mod's `WorldStartGate` exists because
  a member's scene starts before the host's generation finishes.
  During descent, the adapter holds the native generation flag while a member awaits the host baseline. The body may
  still occupy the previous layer's floor coordinates until the native generator places it in the new layer.
- In 1.0.2, `BlueHeart.Cutscene` implants cargo during the non-endless route (`BlueHeart.cs:70-75`). The cargo drill pod
  latches readiness from the local body, and `OnUse` starts a one-layer regeneration (`CargoDrillPod.cs:36-54`).

## The exit (the top edge)

- At `biomeDepth == 10` the trigger flips to `position.y > halfHeight - 5f` (`:1138`).
- With `mercscarf` in the body (`FindByIdThorough("mercscarf")`) the run ends in `MercEnding()` (`:1147`); otherwise the
  `SurfaceBreachCutscene()` plays and then `RegenerateWorld(false)` (`:1205`) — the lab, not the credits.
- Each eligible player can encounter a scanner capsule at depth zero (`WorldGeneration.cs:1127-1132`).
  A single activation is enough for the group. At depths 1, 2, 3, 4, 6 and 8 the native site
  (`WorldGeneration.cs:1946-1990`) supplies one chip per participant when the route is active.
  All copies share the native position and freeze in place with `ItemLock`. Only the
  first remaining item in ID order renders and receives collision or pickup queries.
  This keeps the physical footprint of one chip as the party grows. A successful pickup
  exposes the next copy. Joining and restoring use the remaining IDs and site locks.
  A loose chip dropped nearby stays loose. Ordinary loot and incidental sites keep the
  native rules.
- The scarf consumes one scarf, one circuit board with at least 90 percent condition and the
  six different chips (`Recipes.cs:4265-4308`, `RecipeItem.cs:161-184,204`).
  The Merc recipe is known at INT 18. Its native result check
  (`RecipeUnlockTable.cs:142-162`, `RecipeResult.cs:11-23`) still produces a scarf at INT 17, with reduced
  condition on the low roll. At INT 16 or lower, that 50% roll can consume all eight materials without a
  scarf; INT 15 also takes the native injury branch. A failed craft leaves the ordinary exit available.
  The scanner alone never grants a Merc ending.
- When the host reaches the exit, any living player in this world can supply the scarf. Held and worn items and
  their direct contents count (`Body.cs:589-633`). A dropped scarf or an absent player's inventory cannot qualify.
  A dead host can observe a living member cross the same threshold. At the first accepted exit trigger, the host
  commits the sorted Steam-ID set of qualifying players with the run ending. That set is the route decision for
  the rest of this run. The aggregate ending is Merc when the set is non-empty; playback selects the native Merc
  sequence only for those identities, while every other player reads the surface-breach sequence. A later drop or
  transfer does not rewrite the decision. Each route reports its own completion to the shared story barrier. The
  normal route's native descent stays held until the Merc receipt and every normal route have finished, then the
  host advances the whole party once to depth 11. Merc-route players enter that layer as hidden, non-simulated
  observers; their remote clones and direct interactions are excluded there. The route set travels in the run
  baseline and remains fixed when Continue restores the ending layer.
- `biomeDepth == 9` is excluded from the bottom trigger (`:1138`). The Heart and the cargo pod govern progression out of that layer. The surface breach from depth 10 generates the lab at depth 11.
- The `WRONGWAY` achievement fires on jumping at the top of any layer 0-9 (`:1165`).

## Endings and endless

- A laboratory guard door checks the local player's distance and its native timer in
  `GuardSpawner.Update`. Each spawn spends one door charge. If the surgery timer
  runs out, `EndLabScript.Update` adds a five-guard wave to the final door.
  In multiplayer the host spends the shared charge when either side reaches the
  native trigger. The host authorizes the final wave once.
- `EndLabScript` runs the lab's terminal sequences for the local player. The scientist route reaches `BiopodEnding` at the exit point, and the escape route follows the local player's cargo surgery to `EscapeEnding` (`reversing/release-1.0.2/Assembly-CSharp/EndLabScript.cs:134,212`). A critically ill local patient takes `BiopodEndingAlt` or `BiopodEndingAlt2` according to whether escape has started (`EndLabScript.cs:277-294`).
- `canStartMercRun` requires a previous ending recorded in `PlayerPrefs` (`didbiopod`/`didescape`), depth 0, not
  unchipped, not endless, no override (`WorldGeneration.cs:331`) — the merc run is a second-run mode, not a setting.
- Endless: `RunSettingBool("endless")` (`BlueHeart.cs:70`); the Blue Heart counts loops in `endlessLoops`
  (`:83-108`) and speaks a loop line per pass (`endlessloop0..3`, `endlessloopdefault`). The host owns the endless reset in a session. Its next world baseline carries the completed loop count for members and Continue. Endless disables the merc run
  (`:331`) but not the endings themselves.
- `biomeOverride` (tutorial, etc.) bypasses the depth triggers (`:1138`, `:986`, `:991`).

## Dangers that ride the layer clock

- The radiation line: the line activates when `layerTimeSpent > maxTimePerLayer` and `biomeDepth < 9` and not in a
  tutorial/override and not unchipped (`:986`) — the line is a per-layer timer, not a position.
- Earthquakes: `earthquakeDelay < 0f && biomeDepth < 10 && !body.sleeping` (`:991`) — the layer's own clock starts a
  quake every delay; 1.0 adds "small chance for instant earthquakes" (patchnotes), so both the delay and the roll matter.

## Dune mode

- `DuneMode` is a scene-level effect (`DuneMode.cs:12-30`): it swaps objects' materials to `Special/DuneMaterial` and
  refreshes its list of objects every 20 seconds. The effect persists across scenes until restart.
  Its [console command](../mechanics/console.md) is unavailable online. Selecting the Dune character
  does not start this effect.

## What this page does not cover

- The generator's tile rules (biomes, caves, ores) — they live in the same file's `Generate*` methods and the scene's
  tile assets; a later page can map them if the mod ever needs to reason about generation beyond "it is the host's".
- Enemy/trap placement: `traps-and-events.md`.
