# Crafting: turning carried materials into an item

Making something out of what the party carries.

## What the player does

Opens the game's craft surface, picks a recipe, and makes it. The player expects the materials to be consumed from what they
carry, the new item to appear, and every other player to see the same materials gone and the same item made.

## What the game itself does

The craft is the game's own: a recipe names the materials it consumes and the item it produces, and the game removes the
materials from the crafting body's items and hands the product over.

## Rules and states

- The game declares `clearerrecipes` in `Settings.DefaultSettings` under Game.
  It starts off. The game's `PlayerCamera.RefreshRecipeList` colors the frame
  and name based on ingredients. CUO leaves the menu, default, saved choice
  and initial palette intact. It keeps existing rows in sync while browsing.
  `RecipeAvailabilityFrame` follows the recipe captured at its button's index read, checking
  visible rows and the selected row at quarter-second intervals while open. It uses
  `Recipe.GetItemsForRecipe` as `TryMake` does, including nearby materials. A change in
  availability refreshes the selected ingredients without replacing the list. An incomplete
  recipe also updates when it gains or loses only some ingredients. The name and
  frame use green/red or white/gray. The intelligence indicator retains its own failure risk.

- For text searches, apply the native name predicate to the visible recipes before sorting by
  availability. Only matches need the inventory and nearby material scan. Keep the native item
  filter, empty search and final selection path intact. The optional pinyin extension prepares
  its embedded readings on a worker when enabled. Both search surfaces share the same complete
  table, including a query that arrives during preparation.
- On a native result refresh, CUO keeps prior result-row objects inactive under the list and reuses
  them at the native row-creation site. The game still chooses recipe visibility and order, then
  fills each row's position, text, image, color, tooltip and click binding. Reuse clears the prior
  runtime click listeners before the native binding is added. If the expected native factory and
  tooltip calls are absent, CUO leaves the native destroy-and-create path intact. Inactive retained
  rows are not part of the player's visible list.

- A first successful craft can grant Intelligence experience. The native `TryCraft` entry refreshes
  the list after `Recipe.TryMake`, so a level-up can reveal recipes in the panel already open. A
  level-up changes only that character's list. First-craft history stays with the verified owner.
- **Share blueprint unlocks** defaults to on. While enabled, a read teaches that recipe to all
  current and future members of this run. Otherwise only the reader learns it. The host records
  the scope of the read. Switching the rule preserves both sets. Another copy can be read under
  the new rule. Reading a blueprint can also increase the reader's Intelligence. Additional recipes
  made visible by that increase remain personal.
- Joining combines the world's blueprints with the recipient's private set, even after disabling
  sharing. The host retains offline owners across saves. A native table rebuild reapplies this
  player's unlocks and first-craft history. An open list updates in place and a closed one stays closed.

- An ingredient that destroys a solid object skips any candidate holding liquid, a battery or other
  items. `RecipeItem.GetMatchingItem` continues in native order through carried, nested and nearby
  items. The list, selected recipe and pin use the same matches. A filled vessel still supplies
  its liquid or serves as a retained tool. The item filter checks each ingredient separately.
- Recursive crafting and `/craftchain` consider the same carried, nested and reachable ground
  items in native order. Skip favourites. Each native solid slot needs one eligible object.
  A named liquid needs enough volume in one vessel. A liquid recipe can top up a compatible
  carried vessel or produce a new crafting bottle. Each branch has its own copy of stock,
  liquid and tool condition. Recipes with unspecified liquid qualities or prefilled solid
  products still use native crafting alone. Only visible, enabled variants can supply a step.
- A plus beside the recipe means it can be made in steps. The tooltip lists them in order.
  The selected recipe and the pin show a yellow wrench for a missing material the player
  can make, even when a different material is unavailable. The pin keeps the actual count.
  A grouped row needs its full outstanding quantity before it earns a wrench.
- One press runs the intermediates and the target through the usual craft action. Each step
  has its own skill roll, inventory changes, experience and network report. Wait for spent
  objects to retire before checking the next step. Stop on a changed selection, departure,
  lost supplies or a failed step. Keep the products already made. Never spend another set of
  ingredients retrying a failed step. Direct recipes keep their usual handling.
- A craft report RETIRES the materials it consumed. The accepted reading is that "every viewer applied the report's four
  `[CarriedSync] removed …` lines, the host apply line and the third peer's relay line sit in the same window, and **zero**
  `[CharSync] divergence` appears in any of the three 6 s windows" — a material the report consumed is gone from every
  client's view of that body, not only the crafter's.
- A viewer retires a carried material on the host's `CarriedRetire` stamp. For a floor material,
  `CraftSyncService` commits the removal or condition change once through the host's item service. `RecipeKnowledgeSyncService` carries the separate run-wide recipe facts.
  `KernelBatchItemProjection` updates each guest's scene from that commit. An early or repeated
  craft relay cannot remove the floor item or replay wear, even when the recipe produces nothing.
- **A heater conversion is the game's own predicate and its own arithmetic.**
  `src/CasualtiesUnknownOnline.GameAdapter/Items/HeaterCookRule.cs` mirrors `Heater.cs:41-49` and states both: the game's
  predicate is `cooker && Stats.HasTag("meat") && id != "steak"`, and the created steak's condition is
  `item.condition * 0.3f`. The rule file exists so the decision is testable without the game running; the patch is only the
  adapter around it.
- Try inventory before expanding a missing ingredient. Never reuse a recipe on its own path.
  A different branch may use it again. Follow at most eight levels and examine at most 256
  candidates across one query, including rejected alternatives and repeated production.
  When the search reaches the candidate limit, withhold the chain marker and report an inconclusive
  search through `/craftchain`. A failed trial must leave the next alternative its original stock.
- Count each intermediate product at its declared condition before native skill penalties.
  A conversion that returns metal at 90% cannot by itself satisfy a full-condition input.
  Browsing recipes and asking for a plan never roll a chance or change inventory.
- `CraftingSync.CaptureProductRoots` groups products by their actual destination after `Body.AutoPickUpItem`.
  Multiple new materials in the worn pouch share one tree. A separate product in a body slot has its own root.
  The host retires consumed ingredients first, then registers missing items and rebuilds each affected tree
  from the kernel. A late report cannot move a sibling back into a bag or restore a spent ingredient.
- `ItemArbitration.CommitCraftInventory` resolves retained materials through the current holder of
  the outer pack. Both crafters update the actual liquid and condition. The host refreshes each
  affected inventory root once after the operation. A state report with slot `-1` preserves a known
  slot. An unregistered material needs a native slot or wear position to establish a carried root.

## Refusals

| Condition | The player reads |
|---|---|
| a material is missing | the craft surface's own condition (no CUO line) |
| the recipe is unknown | the craft surface's own condition |

## Who judges

The crafter's own client performs the game's craft; the host arbitrates the report the crafter sends, and every other client
applies the same removals and the same product.

## What travels

`CraftReportMsg.Entries` identifies each changed or consumed material. `Products` carries each destination
inventory root with its slot and contents. The host also refreshes a pouch that lost its last ingredient
when the product landed elsewhere. Products on the floor use the world-item path.

`RecipeUnlockMsg` reports an actual read or first craft with its run and operation identity. The
host relays only public reads. `RecipeUnlockSnapshotMsg` carries a recipient's public, private
and made-before indexes on entry and repair. Guests retry only their pending actions.

## What the player sees and hears

The materials disappear, the item appears, and the other players' view of the crafter's inventory agrees — with the game's
own craft presentation.

## Records

[Blueprint sharing](../../backlog/done/blueprint-sharing.md) covers the rule and save checks.

Accepted: `../../backlog/done/craft-carried-fact-retirement.md` (the batch reading quoted above).

In `retail-inventory` on December 16, 2026 (`742882a57`, run `bl`), the host made two scrap tubes.
Both peers recorded one in the worn pouch and one in body slot 2. The same instances and native
slot survived Continue and reconnect. The cutter retained 0.8 condition. See the
[retained materials checks](../../backlog/done/retail-multiplayer-audit.md#retained-materials).

## Gaps

The live split-output case uses a host crafter. `CraftSyncSimulationTests` also covers guest reports.
