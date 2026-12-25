# Cross-player solid food from the game's own data

- Status: Done — accepted by batch `20261011-i`: all fifteen rows pass, row 5's visual half on the machine
  read after that run measured that a frame cannot carry it at the parked spot (*Row 5's visual half,
  re-worded* below). Batch `20261008-a` had moved it back with that row `unproven` (its only frame was
  taken while the player was unconscious and under attack).
  (the first run: [recorded checks](#verification-by-build))
- Priority: High
- Category: Mod platform / cross-player item use / architecture
- Parent: `docs/backlog/review/mod-cross-player-native-semantics.md` (Part B)
- Related: `docs/backlog/done/mod-content-ceiling.md` (Part 2 stage 2, its pre-cut statement),
  `docs/evidence/selfchecks/players/cross-player-native-drink-semantics-selfcheck.md` (the sibling
  chain that landed), `docs/evidence/selfchecks/players/cross-player-native-topical-semantics-selfcheck.md`,
  `docs/decisions/active.md` (184: the affected side judges on its own picture)
- Source: the 2026-09-25 mod-ceiling inventory (Part 2); this branch was named in the parent's chain
  table and cut on 2026-10-08 because its native shape is a different one.

## Why this ticket exists

`RemoteConsumeCatalog.Food` is the last hand-transcribed content table of the cross-player consume
family: 25 item ids, each with hunger/thirst/weight/happiness/sickness/radiation deltas and a condition
cost, transcribed out of the items' decompiled `useAction` delegates. The drink half of the same file —
and the whole `RemoteDrinkMedicineCatalog` beside it — was deleted on 2026-10-08
(`mod-cross-player-native-semantics.md` Part B), so the ceiling this table imposes (no mod food, no
vanilla food the table never listed, a game update silently moving the arithmetic) is now the family's
only remaining one.

## What the game itself offers (measured 2026-10-08, `reversing/Assembly-CSharp/Assembly-CSharp/`)

| Native fact | Where | What it gives us |
|---|---|---|
| `ItemInfo.useAction` is `delegate void Use(Body body, Item item)` | `ItemInfo.cs:188`, field at `:109` | the per-item behaviour is a DELEGATE, not data; the body it feeds is the first parameter |
| The native use dispatch | `Body.cs:2475-2481` (`if (item.Stats.usable) item.Stats.useAction(this, item)`), called from `PlayerCamera.cs:1646` | one entry point, and its target is always the caller's own body |
| The eating body methods | `Body.cs:2259-2294` `Eat(float hungerAmount, float weightGain)`, `Body.cs:3680-3685` `Drink(float amt)` | the bulk of a food effect is two native calls with numeric arguments; `Eat` also clamps at 125, converts overflow into sickness and rolls vomit/burp |
| The rest of a food effect | e.g. `Item.cs:2380-2389` geofruit, `:2408-2414` bread, `:2430-2437` cake, `:3614-3693` browncap | direct body-field writes (happiness, temperature, sickness, radiation, adrenaline, septic shock), a per-item `item.condition -= X`, item transforms (a bitten sprite, a bucket becoming an empty bucket) and a `Sound.Play` at the eating body's position |
| No food data exists | `ItemInfo.cs:87-185` (no nutrition field), `LiquidItemInfo.cs:1-15` (capacity/autoFill/defaultContents only) | the amounts are literals in the delegate; the only exception is the `NonDescriptCan` component (`NonDescriptCan.cs:67-83`), which is not an `ItemInfo` |
| The table is incomplete | **41** vanilla items whose `useAction` calls `body.Eat` / `body.Drink` (plus the component-driven `nondescriptcan`), against the table's 25 ids | mod food and the unlisted vanilla food have no cross-player semantics today |

The fact that decides the design: **a food delegate writes the eating body AND the item it is handed** (`item.condition -= 0.34f`, `item.GetComponent<SpriteRenderer>()`, `body.DropItem(item)` in the two bucket cases), and the affected side's client has no item instance. The drink chain did not have this problem: `WaterContainerItem.Drink(Body body, float amount, string sound)` is a single divertible call whose effect is a liquid delegate that takes a `Body`, so the operator could measure it and the patient could run it.

## The design — settled 2026-10-08 by the user: objects follow data

**The principle.** If the synchronized data says an item exists, the item must also exist as a local
game OBJECT on every client that holds that data. Data and object are meant to correspond; today they do
not for items the local machine never had to draw or simulate (an item inside another player's
inventory has a data row on every client and no object anywhere except on its holder's). That gap is
what this ticket closes, and closing it is a platform change rather than a food-only change.

**Shape of the change (to be written up before code).**

1. **Materialize on the data signals.** Every place the item data learns about an item — the full table
   on world entry and reconnect, each committed batch's create/destroy/state-change, and container
   contents recursively — gets a corresponding object create / update / destroy on the client. The
   signals already exist; only world items are wired to them today (`ItemApplication`,
   `ItemReconcile`, `ItemSnapshotService`).
2. **Objects are kept aligned by an explicit apply path.** Data changes arrive; something writes them
   onto the objects. This path is mandatory rather than optional — without it the objects go stale while
   the data stays fresh. World items already have it (the position stream plus the item application);
   the rest need it.
3. **The objects are not the display proxies.** `RemoteCloneRender`-marked presentation copies of
   another player's items are a rendering concern with their own lifetime and are deliberately excluded
   from every authoritative report path; the new objects are the data's local incarnation and must be
   kept in a separate category from them, with that separation stated in the code, not implied.
4. **Then the food chain is ordinary.** With the item object present on the eater's client, the eat is
   the game's own `Body.UseItem` → `item.Stats.useAction(body, item)` run against the eater's own body
   and that object: the clamps, the random rolls, the talker reactions, the condition cost and the
   container swap all happen natively. The resulting change rides the existing report → host
   arbitration → broadcast path, so the feeder's own item (whose ownership never moved) receives the
   result. No new wire shape, no ownership transfer, no inventory-space precondition, and a meal that
   is interrupted or cut by a disconnect simply reports nothing and costs nothing.

**Side-effect investigation comes FIRST (next cycle, read-only).** Standing objects mean objects the
local machine never had before, and they enter the game's own item list (`Item.allItems`). Before any
code: enumerate every path that walks that list (physics and collision, rendering, sound, save/restore,
the game's own sweeps, and CUO's reconciliation/kill logic), and for each record what it does with an
object that is present but neither held nor in the world; confirm the reconciliation cannot mistake one
for a stale row and kill it; measure the scale (how many objects a session adds, what each batch has to
update, any per-frame cost); and hunt for counter-evidence — any path that would let a player click,
pick up, count or report one of these objects as their own. The result of that investigation, not an
assumption, decides whether the rule holds as stated or needs a scope limit.

**Rejected on the way here (recorded so they are not re-proposed).**

- *Give the item away first (a real transfer).* Rejected by the user: a bite of your own sandwich would
  become a handover, and a full inventory would block being fed.
- *Hand the delegate a scratch item.* Rejected by the user: it has no slot on the eating body, so the
  container-swap delegates (`stonefruit`, `bucketofchicken`, `popcorn`, `rosepod` — `Item.cs:2606-2618`,
  `:2790-2800`, `:2834-2844`, `:1437-1441`) would resolve no slot for it. (`Body.SlotOf` answers **0**,
  not -1, for an item the body does not hold — `Body.cs:1333-1343` — so the swap would not skip
  silently: `DropItem` is a no-op for such an item and the `PickUpItem` that follows would run its
  distance check against a body that is somewhere else. Step 3 read that through and refuses the two
  swap-shaped foods by name; see *What landed (step 3)*.)
- *Materialize only at the moment of the meal.* Rejected by the user as the wrong shape: the object
  should exist whenever the data does, not be conjured for one action.

## The side-effect investigation (read-only, 2026-10-08) — findings

The design's first requirement was to know what already happens to an item object that exists but is neither held nor in the world. What follows is that answer, path by path, with its evidence; it is what decides the rule's scope in §6.

### 1. The load-bearing finding: a standing object is a third category that today's classifiers do not know

CUO classifies every local item by its **transform chain**. `ItemWorldSync.IsWorldItem` walks up looking for `InventorySlot`, `Body` or `Limb`, and `ItemWorldSync.IsStandaloneWorldItem` adds "and no `Container` above it" — that is the whole test. Every existing family passes it because of where the game (or CUO) parents the object:

| Family | Parent | `IsWorldItem` |
|---|---|---|
| inventory item | the body's slot transform — `Body.PickUpItem`: `item.transform.SetParent(this.slots[slot].transform)` | false |
| worn item | the limb — `Wearable`: `gameObject.transform.SetParent(limb.transform)` (`Wearable.cs:26`), `Body.cs:1508` | false |
| container content | the container — `Container.LoadItem`: `item.transform.SetParent(base.transform)` | false (via the `Container` above it) |
| display proxy | the **clone body's** slot or limb, plus the `RemoteCloneRender` marker | false |
| world item | none | true |

A standing object cannot take any of the first four parents without becoming something else: under the local body's slot it becomes the local player's own item (it blocks the slot — `Body.HoldingItem(int slot)` is `slots[slot].transform.childCount > 0` — enters `GetAllItemsThorough`, every recipe sweep and the native save), and under a clone body it becomes the display-proxy category this design must not mix with. Under a neutral CUO-owned parent it is `IsWorldItem` = `IsStandaloneWorldItem` = **true**: every path in the tree reads it as a world item, while its data row is a carried row (`ItemMessageFlowService.IsWorldItemRegistered` answers from the world table alone). That reading is what §3's census is about — it applies to an object the game's list holds, i.e. one whose `Start` has run; an object that never ran `Start` is not in `Item.allItems` at all, which is the lever §6's recipe pulls.

So the rule as stated does not hold yet, and the gap is not in the object — it is in the classifier. The scope limit is: **the new category must be a named marker that every classifier consults, anchored on the data ("the authoritative table says this id is a world row"), not on a sixth parent-chain rule.** §3 is the census of the sites that need it, each with what it does today.

Why the data rather than a scene marker (the marker form is what the display proxies use, and it works there): a scene marker can be **absent on an object that is already in play**. That is not hypothetical — batch `20261006-h`'s adopt scan claimed a retired proxy and stamped a domain id onto it one frame before its destroy, precisely because the renderer deactivates a stale proxy before its deferred destroy and "an inactive object answers no default component lookup"; `ItemWorldSync.IsDisplayProxy` carries `includeInactive: true` for that reason, and `AdoptTargetRule` exists to re-ask the question the marker could not answer. The same ordering hazard applies to the new kind (an object whose id is attached in the frame it is created vs one frame later, §3's `OnItemInstantiated` row). A table lookup has no such state: it answers for an id no matter what the scene currently holds, and it is the same fact the reconcile, the stream and the kernel already consult — so the category cannot drift from the data it mirrors. The marker component can still ride along as the cheap per-object short-circuit; the **decision** is the table's.

**The game makes the same test, for the same reason, and reads the same answer.** "Has a parent that is not a `Container`" *is* the game's word for "carried by the local player": an inventory item's parent is an `InventorySlot`, which is not a `Container` (`InventorySlot : MonoBehaviour`), so `Item.ParentContainer()` is null for it exactly as it is for a CUO-anchored object. `Item.HandleDecay`'s `NoDecayWhenNotWorn` bit, `WaterContainerItem.Update`'s guard and `ItemLock.Update` ("a parent means picked up, destroy me") all read that same state. A CUO-anchored standing object therefore lands on the *carried-by-the-local-player* side of the game's own logic — which is why the decay, water and light rows in §2 bite.

### 2. What the game itself does with such an object

| Path | What it does to a standing object | Verdict |
|---|---|---|
| `Item.Update` (`Item.cs:145-180`) | Per frame. With **no** parent it drives `rb.simulated` (also gated on `Time.timeScale <= 5f`) and `affect.enabled` from `WorldGeneration.world.worldExists && GetClosestChunkRenderer(pos).enabled`; **with** a parent it touches neither. Then `if (!flag) return;` gates the destroy and the decay. `GetClosestChunkRenderer` **clamps** the position into the chunk grid (`WorldGeneration.cs:1177-1183`), so parking outside the map does not exempt an object — it inherits the edge chunk's state. | needs care |
| `Item.HandleDecay` (`Item.cs:183-208`, called from `Update`) | `condition -= rotSpeed * decayMultiplier * (isWet ? 6 : 1) * globalDecayRate * 0.01 * deltaTime` for any item whose chunk renderer is enabled. The `decayInfo` bits are the game's own `ItemInfo.DecayType` names (`ItemInfo.cs:195-206`): `NoDecayWithoutContainerItem = 1`, `NoDecayWhenNotWorn = 2`, `NoDecayWhenStill = 4`, `BatteryDecay = 16`, and only the first three zero the rate. A parent defeats the `!transform.parent` clause of bits 2 and 4 — but **not** the rest of them: bit 1 still zeroes the rate for a container-shaped item with an empty `Container` (`this.cont.itemCount == 0`), and bit 4 still zeroes it whenever the **local** player is standing still (`PlayerCamera.main.body.rb.velocity.magnitude < 0.5f`). So a standing object decays, per side, at a side-dependent rate — the drift the data must re-align, not a guarantee. The same shape already exists for world items (the alignment comment in `ItemReconcile` names it); for the new category the aligning data is the carried snapshot. `decayMultiplier` is `public` and the game itself uses it as a per-item decay switch (`GeigerCounterAudio`: `this.item.decayMultiplier = (this.active ? 1f : 0f)`), so freezing decay on these objects has a native precedent. | needs care |
| destroy-at-zero (`Item.cs:157-178`) | `condition <= 0f && Stats.destroyAtZeroCondition` → the break particle + `Object.Destroy` (or `Container.ContainerBroke()` when the object is a container). A standing object that reaches zero disappears locally while the data still says it exists. A **container-shaped** one spills its real children into the world — `Container.UnloadAllItems` does `SetParent(null)`, `item.rb.simulated = true`, `position += Vector3.up * 1.5f`, sprite on — i.e. duplication into the local world. `trashbag` (`Item.cs:1937-1946`), `duffelbag` (`:5908-5914`) and `bigpack` (`:5951-5957`) all set `destroyAtZeroCondition = true`. | blocker for a container-shaped object |
| `Item.Awake` / `Start` (`Item.cs:85-119`) | `rb.mass = Stats.weight`, `AddComponent<LiquidAffect>()`, `Item.allItems.Add(this)`. Registration is in `Start` — one frame after `Instantiate` — so the instance id must be attached in the same frame (see §3, `OnItemInstantiated`). | needs care |
| `LiquidAffect` (`LiquidAffect.cs:8-34`) | `Start` destroys the component when the body is not `Dynamic` (`if (!this.rb || this.rb.bodyType != null)` with the decompiler's `null` = `0` = `Dynamic`), and `Item.Update`'s `this.affect.enabled = …` — which sits inside its `if (!base.transform.parent)` branch, so it is the **unparented** object that NREs per frame on the dead reference — CUO already patches both (`LiquidAffectPatches`, keyed on `bodyType == Kinematic`). A `simulated = false` **Dynamic** body passes the guard and early-outs in `FixedUpdate` (`if (!this.rb.simulated && !this.limb) return;`). | safe under the existing patch |
| `OnWillRenderObject` (`Item.cs:229-235`), `OnCollisionEnter2D` (`:238-247`) | Wetness accrues only while rendered; a collision above `relativeVelocity.magnitude > 3f` plays `drop` + a step sound and spawns `DustMini`. `SawbladeScript.OnCollisionStay2D` (`:20-26`) and `Heater.OnCollisionEnter2D` (`:41-49`, a cooker destroying a `meat`-tagged item) are the same family. All need a live collider/body; CUO's proxy recipe removes both (`CloneInventoryRenderer`: `item.rb.simulated = false; // pure display`, `col.enabled = false; // never pickable/blocking`). | needs care without that recipe |
| `WaterContainerItem.Update` (`WaterContainerItem.cs:289-305`) | For a `WaterContainerItem` whose parent is **not** a `Container` (and with space left and `AutoFill`), every frame: read the local fluid at the object's block, `AddLiquid(...)` and `FluidManager.main.SetLiquid(x, y, 0)` — it drinks the local world fluid and deletes it. Two more conditions ride the read: `this.item.condition < 1f`, so a pristine bottle does not drink (decay or `Item.SetCondition` gets it there), and there is no chunk test and no live-world test at all. `LiquidItemInfo.autoFill` defaults to `true` (`LiquidItemInfo.cs:11`); of the 54 liquid definitions **26** set it `false` explicitly (the medical and utility family: `saline`, `bloodbag`, `morphine`, `syringe`, `materialpouch`, …) and **28** keep the default, the everyday bottles among them (`waterbottle`, `canteen`, `waterjug`, `sodabottle`, `milk`, `applejuice`). The guard the game uses elsewhere for "not in the world" is position-first and does **not** transfer: `LiquidAffect.FixedUpdate` returns when the position is outside `world.halfWidth`/`halfHeight` (`LiquidAffect.cs:31`), but `FluidManager.GetLiquid`/`SetLiquid` **clamp** their coordinates into the map (`FluidManager.cs:338-353`), so an out-of-map parked object would drink the *edge* block's fluid rather than nothing. | blocker — a real local world edit with neither collision nor simulation needed |
| `BatteryItem.Update` (`BatteryItem.cs:75-82`) | `if (!this.hasBattery) { this.myItem.condition = 0f; this.maxCharge = 0f; }` — no parent, chunk or live-world test. A standing object of a battery item without a battery is pinned to condition 0 locally, which then feeds `Item.Update`'s destroy-at-zero. | needs care |
| `CustomItemBehaviour.Update` (`CustomItemBehaviour.cs:20+`) | A per-item string-hash switch whose cases branch on the parent: the "in an `InventorySlot`" tests are the first branch, and the `else` is the ordinary fall-through — which a CUO parent takes. Concretely: `gravbag` (`:69-77`) at `condition <= 0.005f && battery.hasBattery` runs `WorldGeneration.CreateExplosion(...)` and destroys itself; `exposedcore` (`:251-257`) at `condition <= 0f` destroys itself and **spawns two crystal enemies**; `craftingbottle` (`:237-240`) destroys itself when empty; `torch`/`campfire` drain condition while wet. | needs care — per-item behaviours that mutate the world or spawn entities |
| `LightItem.Update` (`LightItem.cs:19-22`) | `this.light.enabled = this.shouldEnable && !this.inContainer;` — `shouldEnable` is set true in `Start`, `inContainer` is written only by `Container.UpdateItemLight`, and nothing here tests the chunk or `simulated`. A standing object that carries a `LightItem` (torch, lantern, flashlight…) is a **live `Light2D` at its parked position** every frame. | needs care — a visible light wherever the object is parked |
| `WatchScript.Update` (`WatchScript.cs:26-70`) | No parent or chunk test: with `batt.hasCharge` and within 30 units of the **local** body it makes the item's own `Talker` speak the *local* player's readouts — the bleed-out estimate from `:44-52` and the infection list from `:53-70`. A second presentation path of the same kind writes sprites per frame (`EPdaScript.Update`). | needs care — another player's watch talks about you |
| `ItemLock` (`ItemLock.cs`) | The game's own precedent for parking an item object inert in the world (the wall-rack AED): `Start` zeroes the velocities, sets `freezeRotation = true` and `constraints = 7`, and `Update` destroys the component the moment the object gets a parent. It freezes the body, it does not take it out of the simulation. | the native shape to copy for the physics side |
| `FreshItemDrop` (`FreshItemDrop.cs`) | `Awake` sets `gravityScale = 0f`, `Start` builds an outline sprite + particle, `FixedUpdate` writes velocity and gravity per frame. The game adds it on its own creation flows (`BuildingEntity.cs:84/107/118`, `CrystalMetamorphic.cs:30`, `TraderScript.cs:735`); CUO attaches it only on the materialize path (`if (w.FreshItemDrop)`). | safe by omission — do not add it |
| Query surface | `PlayerCamera`'s hover probe `Physics2D.OverlapPoint` over the mask `{ "Item", "Ground", "Descriptor", "Limb" }` (`:1997-2017`, `Item` first, with a `{ "Body" }` fallback) and its drag start (`:1423-1437`, `{ "Item" }` before `Body`/`Limb`), `AltHoverScript` labels (`:64-74`, a ±10-unit box), `Recipe.GetItemsForRecipe[Thorough]` (`Recipe.cs:111-120`, `:142-151`: `GetAllItemsThorough()` **plus every layer-`Item` collider within 10 units** passing `DoPickupCheck(item, true)` become recipe ingredients, consumed by `RecipeItem.UseItem` — `item.condition -= …`, `container.UnloadAllItems()`, `Object.Destroy(item.gameObject)`), `WorldGeneration.CreateExplosion` (`:3982-4004`: an **unmasked** `OverlapCircleAll` that runs `item.SetCondition(...)` and writes velocity). | blocker with a live collider: another player's item can be used as an ingredient and destroyed |
| `WorldGeneration.Clear` (`:1077-1104`) | Destroys every item with `transform.parent == null || parent.name == "DOSPAWN"` at each layer regeneration. A parented standing object **survives**, so its lifetime is CUO's to own; an unparented one dies at every layer switch. | needs care |
| `CraftingCourse.EraseScene` (`:444-455`) | `FindObjectsOfType<Item>()` then destroys everything inside a 42×25 rect centred at `Vector2.up * 9.5f` (which contains the origin) — tutorial scene only, but it reaches CUO objects too. | needs care, narrow |
| `SaveSystem.SaveGame` (`:35-187`) | An explicit walk of `SaveSystem.body`'s slots, wearables and their container children; `Item.allItems` is never used, `WorldSaveData` carries chunk dimensions only, CUO blocks the native load (`SaveSystemTryLoadGamePatch`) and its own save authority never writes from a guest (`RunSaveCoordinator`). The game's own `SaveGame` is **not** patched — the console `saveandquit` can still write the native file, a guest included — but it only ever walks the local body, so a standing object is outside it either way. | safe (and one more reason never to parent one into the local body) |

### 3. What CUO's own item domains do with one — the classification census

This table is the **census**, not a first pass: every call site in the adapters of `ItemWorldSync.IsWorldItem`, `ItemWorldSync.IsStandaloneWorldItem`, `ItemWorldSync.IsDisplayProxy`, the `RemoteCloneRender` / `RemoteInventoryItemId` marker tests and `ItemInstanceId.TryFindItem`, plus the Runtime and kernel sites that answer "is this id a world row" (`ItemMessageFlowService.IsWorldItemRegistered`, `ItemProjection`, `CraftSyncService`, `KernelCommandGateway`). Reproduce with a grep for those six symbols under `src/`. Paths: the item domains are `src/CasualtiesUnknownOnline.GameAdapter/Items/`, their patches `.../GameAdapter/Patches/`, the carried/character selectors `.../GameAdapter/Character/`, the world-generation pair `.../GameAdapter/WorldGen/`, the Runtime side `src/CasualtiesUnknownOnline.Runtime/Session/Items/`, the kernel `src/CasualtiesUnknownOnline.Application/Kernel/`.

**The census applies in full.** §6's recipe keeps the standing object a normal, running item (in `Item.allItems`, full lifecycle), so every row below is live and the category work is the prerequisite for materializing anything — the one shape that would have made most of these rows moot is the switched-off object, and that shape was rejected (see §6.2's note).

**The site on the design's own path is the use report.** `src/…/GameAdapter/Items/ItemUseSync.cs` classifies the use by `ItemWorldSync.IsWorldItem(item)`: on a session host (the host can be the affected side just as a guest can) a world item takes `_items.SendWorldItemCorrection(...)` and **returns** — the carried-fact broadcast (`SendItemCarriedSync`) is skipped — while the non-world branch broadcasts the carried fact. The world branch writes only a row the projection already has (`src/…/Runtime/Session/Items/ItemProjection.cs`: `if (!_worldTable.TryGetValue(itemId, out var w)) { return; }`), and a carried id is not a world row. `src/…/GameAdapter/Patches/UseItemPatches.cs` hooks `Body.UseItem` and suppresses only display proxies (`RemoteDragProxyQuery.IsProxy` = the `RemoteCloneRender` marker), so a standing object passes. The design's promise in §"The design" 4 — the eater's use "rides the existing report → host arbitration → broadcast path" back to the feeder's item — therefore does not hold for the host-as-eater branch as the code stands; the food-chain step must answer it (either the classification makes the carried branch fire, or the use report gets its own carried path).

| Site | What it decides | What a standing object gets | Verdict |
|---|---|---|---|
| `Items/ItemUseSync.cs` (`OnItemUsed`) + `Patches/UseItemPatches.cs` | Which report a use takes: on a session host an `IsWorldItem` object sends `SendWorldItemCorrection` and returns; anything else sends the carried-fact broadcast. The hook suppresses only display proxies. | The item-level half of a host-side meal takes the world path (see above). | must be answered by the food-chain step |
| `Items/ItemReconcile.cs`, the kill loop | `if (idComp == null \|\| !ItemWorldSync.IsStandaloneWorldItem(item)) continue;` — a standing object does **not** `continue`, its id is not in the world snapshot (built from the snapshot rows), and the guard does not protect it → `KillRemoteItem(item)`. Once per keyframe (5 s base, governor-stretchable to 10 s) and on every world entry. | **This is the direct answer to "can the full-table reconcile mistake one for a stale row": yes. The `continue` that protects inventory items *is* the parent-chain test.** |
| `ItemReconcile` late id-less sweep, and the state-alignment loop | The sweep skips anything with an `ItemInstanceId`; the alignment loop skips ids the snapshot does not carry. | safe |
| `GeneratedItemReconcile.Apply`, `GeneratedItemAuthority` | Both act on id-less standalone world items only. | safe |
| `ItemPositionAuthority.SendMovingItemMoves` (host, 10 Hz) and `RefreshWorldItemStates` (5 s) | `IsStandaloneWorldItem` includes a standing object, so the host streams its parked position/velocity/rotation as a world fact. The 5 s refresh is harmless: `ItemProjection.ApplyRefresh` returns early for an id that is not a world row, so the authoritative carried data cannot be overwritten. | needs care (pure waste on the wire plus a wrong fact for the guests) |
| `ItemPositionFollow` (guest, per frame) | `FindWorldItem(id)` finds the id-indexed object, `IsStandaloneWorldItem` passes, and `StartLocalPhysics` sets `bodyType = Dynamic`, moves it to the streamed point and writes velocity — the object stops being "not in the world", and the per-frame walk grows with the new objects. | needs care |
| `RemoteItemSceneOps.FindWorldItem` / `ItemInstanceId`'s index | An id-stamped standing object becomes that id's domain object — which is exactly what the apply path wants — but every caller that then assumes "world item" must be re-read (this row, the two above, and the routing rows below). | the seam |
| `Items/ItemApplication.cs` (`OnRemoteItemPickedUp`, `OnRemoteItemDestroyed`, `ApplyTrapDropPresentation`) | All three gate on `IsWorldItem` — the parent chain, not "is this a world row" — so a standing object is a valid target for a remote kill or a trap-drop enrichment. | needs care (the same predicate defect) |
| `Items/ItemDropState.cs` | Whether an owed departure report is still alive: `alive && ItemWorldSync.IsStandaloneWorldItem(place.Item!)`. Unreachable for a standing object (nothing drops one) but part of the census. | safe today, and another site the marker must reach |
| `Patches/BodyPatches.cs` (`WearWearable` prefix), `Items/PickupSync.cs`, `Items/ItemWorldSync.cs` (`OnItemDropped`/`OnItemThrown` landed status) | The "left the world" verdict of a wear, a pickup and a drop/throw — `IsWorldItem(item) ? Indeterminate : Committed` and `IsStandaloneWorldItem(item) ? Committed : Rejected`. Each is reachable only through a local gesture performed **on the object**. | needs care — a false "landed" verdict is one pickup away (§4) |
| `Items/ContainerItemSync.cs` + `Patches/ContainerItemPatches.cs` (+ `Patches/RemoteCloneContainerGuard.cs`) | The container load/unload classifier: `ContainerLoadClassifier.Classify(ItemWorldSync.IsWorldItem(item), departure, wasWorldItem)`, captured in prefixes either side of the load. A standing object in a container context would classify as "left the world" on an internal move. | needs care, blocked by §6 constraint 5 |
| `Patches/NonAuthoritativeItemImpactGuard.cs` (+ `Items/NonAuthoritativeItemImpactPolicy.cs`) | The collision-presentation authority decision for the item-prefab collision hooks: `ShouldSuppress/ShouldReport(…, ItemWorldSync.IsStandaloneWorldItem(item))`. | needs care (the collider is off, so the hooks cannot fire) |
| The drag-window family: `Patches/RemoteDragProxyQuery.cs`, `Patches/RemoteDragMutationPatches.cs`, `Patches/PlayerCameraDragUsePatch.cs`, `Patches/PlayerCameraHandleWhileDraggingPatch.cs` | The proxy-only intent window over the native mutations (`Container.LoadItem`/`UnloadItem`, `Body.PickUpItem`/`DropItem`/`WearWearable`, `TraderScript.GiveItem`, …): each prefix asks `window.IsOpen && IsProxy(item)`, and `IsProxy` is `GetComponent<RemoteCloneRender>() != null`. | an unmarked standing object inherits none of this guard — §4's reachability conclusion is the substitute |
| The carried/body-scoped marker selectors: `Character/CarriedInventoryReporter.cs`, `Character/CarriedItemLocator.cs`, `Character/CharacterDataCapture.cs`, `Patches/BodyItemPatches.cs`, `Items/ItemSlotSync.cs`, `PlayerInteractionApply.cs`, `RemoteMedicalOperationHandler.cs` | Each walks the **local body's** subtree (slots, limbs, carried containers) and skips `RemoteCloneRender`-marked objects, so a proxy is never reported as the local player's own item. | safe by scope for a CUO holder; the marker half is the category the new one must not be |
| `Runtime/…/ItemProjection.cs` (`ApplyRefresh`, `ApplyUpdateState`) + `Runtime/…/ItemActionSync.cs` | Every world-projection write is behind `_worldTable.TryGetValue(itemId, …)`, so a carried id can never leak into the world table from a standing object's local state. | safe — the cross-check that the data side is already correct |
| `ItemApplication.OnItemCorrection` → `ApplyAuthoritativeState` | Applies condition, favourited, liquids, component states and contents recursively, addressed by instance id. **This is the "explicit apply path" the design demands — already written, already id-addressed.** | reuse |
| `ItemWorldSync.OnItemInstantiated` (the `Item.Start` hook) | `IsReplayedFact \|\| IsGenerating() \|\| !IsStandaloneWorldItem(item)` then `if (idComp != null) → Skipped/AlreadySynced`. Created with the id attached in the same frame: silent. Created one frame earlier: a fresh id is allocated and a spawn is reported. | constraint: attach the id before `Start` |
| `ItemWorldSync.OnItemDestroyed` | Reports `SendItemDestroyed(idComp.Id)` for any id-bearing object — no `IsWorldItem` test. Its four gates are `IsReplayedFact`, `HarmonyTraverse.IsGenerating()`, `_suppressDestroys` (the world-teardown edge the next row is about) and the marker-based `IsDisplayProxy`, which a standing object does not have; the report itself needs `idComp.Id != 0`. The host's backstop is the kernel's own rule: `KernelCommandGateway.MayReportDestroyed` answers `Ignore` (audited, unanswered) for an item that `IsCarried` by another member — "item {id} is neither a world item nor carried by the sender". | an ordinary destroy would be reported; safe by arbitration, loud by design |
| `BodyItemPatches` pickup/drop hooks, `PickupSync.OnPickedUp` | Suppression is `item.GetComponentInParent<RemoteCloneRender>() != null`; a standing object has no marker, so a pickup or drop of one **would** be reported (and `IsWorldItem(item) ? Indeterminate : Committed` would make the pickup verdict "landed"). Reachability is the only thing between the design and a false report. | needs care — see §4 |
| `HeaterCookSync`, `CraftSyncService` | The cook capture is one event-scoped `Item.allItems.Contains(steak)` plus an exact id/condition/position fingerprint; the craft family filters on `IsWorldItemRegistered`, false for a carried row. | safe |
| `CloneFactTable` / `CharacterDataSync` / `CloneInventoryRenderer` | The carried data edge is `CloneSnapshotUpdated`, and today its only scene consumer is the display-proxy category (`IsDisplayProxy` = `RemoteInventoryItemId` or a `RemoteCloneRender` ancestor). The new category needs its own consumer of that same edge. | the other seam |
| Session teardown | `GameAdapterSessionBinding.OnSessionEnded` ends with `domains.Renderer.DestroyAllClones()` — the proxy category's lifetime is explicit. The standing category needs its own rule, because an object that outlives the world dereferences `WorldGeneration.world` in `Item.Update` every frame (`world-null`): the batch `20261002-h` storm was 251 objects and 42 MB/min. | needs care |
| Container contents recursion | The proxy path materializes remote container contents as real children of a real `Container` — `Character/CloneInventoryRenderer.cs` (`RestoreRemoteContents` / `RestoreRemoteContent`), which calls `container.LoadItem(child)` for the ordinary case and **attaches by hand** for a nested container ("Native `Container.LoadItem` refuses a container that already holds items (stacking guard), but remote display proxies must be able to represent a nested container with contents"), then recurses. Doing the same for the new category inherits the zero-condition spill (`Container.ContainerBroke` → `UnloadAllItems`) and `Container.UnloadItem` (`SetParent(null)`, `item.rb.simulated = true`, `position += Vector3.up * 1.5f`), which converts a standing object into a live world item. | constraint |

### 4. Counter-evidence: nothing in the game is ownership-gated — reachability is the whole defence

- **Pickup**: `Body.PickUpItem` (`Body.cs:1390`) checks only a pickable slot, "not already held", an empty target slot, `DoPickupCheck` and the hand-only rule; `DoPickupCheck` (`:1356-1385`) is "within 10 units and no `Ground` in the line". No ownership test exists anywhere — and an **unparented** object with no `Collider2D` component throws NRE at `item.GetComponent<Collider2D>().bounds.center` (`:1362`), so a standing object must be parented (a *disabled* collider still satisfies that call).
- **The click**: `PlayerCamera`'s drag start takes any `Item` collider under the cursor before it even considers `Body`/`Limb` (`:1423-1437`), so an object on the local player steals the click.
- **No collider needed**: `RepopulateContainer` (`PlayerCamera.cs:2824-2843`) gives every child of an opened container an `InvButton` with `refItem` set, and `InvButton.GetItem` returns `refItem` — so an object that is a child of a container whose window a player opens is draggable with no collider at all. The existing proxies are guarded against exactly this by `RemoteDragMutationPatches` (an open release window captures the intent and skips the native mutation) — an unmarked object inherits none of it.
- **Inventory capacity**: every accounting method is body/container-scoped (`HoldingItem(int slot)` = `childCount > 0`; `GetAllItemsThorough`; `Container.GetHoldingWeight` / `CanHoldItem`; `GetTotalEncumberance`). A standing object consumes space only for the body or container it is a child of, so under a CUO holder it consumes none; parented under the local body it would block a slot and enter every one of them at once.
- **Reporting**: the guards are the `RemoteCloneRender` marker (§3), and the kernel then refuses a non-owner's destroy. There is no "a client may not write another player's item" rule in the local object model at all — the game's item model has no ownership concept (`PlayerCamera.ItemHoverDescription` reads name, stats, battery and liquid only).
- **Conclusion**: the object must be **born unreachable by the player and inert towards the world**, not switched off: it stays an ordinary running item (so it can age, be found by id and be written by the data, and so nothing about it is a special case), with `rb.simulated = false`, its collider disabled, its renderer off and — the part that matters — the components that write **outside** the object disabled (§6.3). A disabled collider takes it out of every query in the row above; disabled writing components take it out of the row's *consequences*. Leaving either on is what makes the recipe sweep able to turn another player's item into a crafting ingredient.

### 5. Scale

- The host's world table held 259 → 261 → 263 rows in one recorded session (the `w0/w1/w2-host-tables` reads in `docs/backlog/done/second-drop-report-loses-its-world-object.md`), and the keyframe sent 266 and 286 rows in two others (`docs/backlog/done/sandbox-client-null-reference-bursts.md`, `-j.md`; the j-run's own census read `total=289 withId=287 noId=2`). Those are world items — objects that already exist and already pay `Item.Update`.
- The new objects are the **carried** rows: per remote player one per occupied slot, one per worn item and one per container content, recursively — the top-level half is `CharacterDataMsg.Items.Count` (slots and wearables only; `CharacterDataCapture` puts contents nested inside each entry), which the clone renderer logs as `[CloneRender] apply {Count} items to clone slots ({Slots} slots)` at Debug, so that line is a **lower bound** and the recursive set is what the acceptance rows must count. The per-session number is a runtime reading (see §7).
- Per frame each new object adds one `Item.Update` plus the surviving components' work — the same per-object cost the game already pays for 260-290 world items, and the writing components are off (§6.3), so nothing here grows the game's per-frame *effects*. **No new wire traffic**: the data already travels (the 1 Hz character snapshot and the carried events carry condition and recursive contents), so the batch cost is unchanged; the 10 Hz / 5 s streams would only touch the new objects if the classification stays as it is (§3).

### 6. What this means for the plan (constraints, not a redesign)

**The split this is built on**: a world item's position and physics are the host's simulation (`ItemPositionAuthority` streams them, the guest's copy is soft-corrected); a carried item's *state* is its holder's fact — its own character snapshot and the carried events are how it is reported — and the item's **position** is not simulated by anybody while it is carried, because it is parented to the holder's body and travels with the body sync. The host arbitrates in both cases: it owns the table, decides who owns what (first valid claim wins) and refuses a destroy reported by anyone but the holder. So a standing object is the mirror of somebody else's carried item: it may age with the data, and it must not be a source of truth and must not write the world.

1. **Category first**: a named marker for the new kind, anchored on the data, and **every site of the §3 census** consulted in the same change. The data fact was one query away — `_worldTable.ContainsKey` behind `ItemMessageFlowService.IsWorldItemRegistered`, wrapped by the Runtime-internal `IItemActionWorldAccess.IsWorldItem` (consumed by `ItemActionSync` alone) and not on `IItemControl` — so exposing that one query to the adapter was part of this step: `IItemControl.IsWorldItemRegistered` is that query, and it landed with the category (*The category, landed* below holds the pieces and every census site's disposition). This is the hard prerequisite: the recipe below keeps the object a normal item, so without the category the reconcile kills it on the first keyframe, the host streams its parked position, and the guest's follow pump switches it to local physics.
2. **It runs, but it is a non-authoritative copy.** Keep the object active and ordinary — in `Item.allItems`, full lifecycle, findable by id, writable by the data, and usable by the game's own machinery (which is what the eat needs) — and make it inert the way CUO already makes a guest's world-item copy inert: `rb.simulated = false` (the game's own "not in the world" switch, `Item.Update` sets it for a parentless item off-chunk), collider disabled (`CloneInventoryRenderer`'s "never pickable/blocking"), renderer off, parented to the CUO holder. The price of this shape is that §3's census stays live in full and constraint 1 becomes the blocker for any materialization — the switched-off variant (create it, write it, `SetActive(false)` before `Start`, so it is never registered in `Item.allItems` and never runs) would have made most of those rows moot; it was **rejected** as the shape to build on, because it turns the object into a component that never ran `Start` — outside the game's own item list, with no lifecycle, and a special case every future reader would have to learn.
3. **Turn off the components that write outside the object.** §2's four writers are what force this: `WaterContainerItem` drinks the local fluid (on a guest the host's 1 Hz full viewport overwrites it; on the host it **is** the authority and the change is broadcast), `CustomItemBehaviour` (a parked `gravbag` explodes, an `exposedcore` spawns two crystal enemies, a `craftingbottle` destroys itself — real world writes on the host, local phantoms on a guest), and the two presentation components that make a parked copy noticeable (`LightItem`, `WatchScript`). Disabling a component stops its `Update` without stopping the data path — `ItemStateCodec` reads and writes those components' fields directly, so capture and restore keep working.
4. **Never under the local body**, and never as a child of a container whose window a player can open unless that window is guarded.
5. **Containers**: the recursion has two shapes and picking one is the next cycle's call. Real `Container` children (what the display proxies do) bring the game's own machinery with them — including the zero-condition spill and `Container.UnloadItem`, which turn a standing object into a live world item — unless those two are handled. A CUO-owned parent link has neither risk, but then `Container`-based capture (`ItemStateCodec`'s contents walk, `Container.itemCount`, `GetHoldingWeight`) no longer sees the contents, so the apply path, not the game's hierarchy, must be their source of truth.
6. **Lifetime**: parented, so the game's own clear does not take the object with the layer (`WorldGeneration.Clear` destroys only unparented items and `DOSPAWN` children) — CUO therefore owns the destroy: on session end and on the data's destroy signal.
7. **Live world only**: materialize under the existing `HarmonyTraverse.HasWorld` gate, the same one `SpawnWorldItem` uses — this one matters again with a running object, because `Item.Update` dereferences `WorldGeneration.world` every frame and an object outside a live world is the batch `20261002-h` NRE family (251 objects, 42 MB/min).
8. **Decay**: the copy ages per side and the carried data re-aligns it (the 1 Hz character snapshot plus the carried events) exactly the way the keyframe re-aligns a world item's condition. The zero-condition destroy is the bounded race both families share — a local copy can blink out and be re-materialized while the owner's own destroy is still in flight, and a non-owner's destroy report is refused by the kernel; if that blink is ever observed, freeze decay with the game's own `decayMultiplier` rather than adding a CUO guard.

### 7. Readings the acceptance batch owes (real machine, not L0)

- the per-session standing-object count and the per-frame cost against the pre-change baseline (§5), plus the shape check that makes the recipe's premise observable: every standing object present in `Item.allItems` **and** answering the category query as a carried row (not a world row);
- the presentation judgement: nothing visible, no dust or collision sound, **no item-side audio at all** (the
  Geiger counter's clicks and a gun's trigger/rack sounds are the ones a restored flag would start), no hover
  tooltip, no alt-hover label, **no light** (`LightItem` and the `Light2D` itself), no watch chatter
  (`WatchScript`) — this is the check that the disabled components and the collider/renderer switches really took
  (batch `20261011-i` judged its frame half on the machine read: see *Row 5's visual half, re-worded* below);
- the local-effect judgement: the fluid table at the parked spot and at the map edge is unchanged (`WaterContainerItem`'s clamped read — measured with a **damaged** bottle, since a pristine one does not drink), no entity or explosion appears at the parked spot, and the parked objects' condition tracks the data rather than a locally pinned 0 (`BatteryItem`);
- the prefab facts that are asset data rather than C#: which layer an item collider sits on, trigger vs solid (`reversing/` holds no prefab data);
- whether a standing object's local decay actually reaches the zero-condition destroy between two data refreshes;
- Unity's behaviour for a `simulated = false` body whose velocity is written (the explosion path writes `rigidbody2D2.velocity`);
- **added by step 2: the per-session `[ERR][Unity:Exception]` count from every peer's log.** Restoring owner-local
  component state onto a live copy is exactly how a script whose dependencies only exist on the owner's machine
  starts throwing, and an NRE storm is a per-frame log line nothing else in this list would notice (the window is
  short — one snapshot of divergence is enough — so a quiet run is not a proof unless the run covered each family).

**Row 5's visual half, re-worded (batch `20261011-i`).** The row above asks for a frame-level "nothing
visible" judgement at the parked spot. That batch measured that a frame cannot carry it there, so the half is
judged on the machine read — every `Renderer` and every `Light2D` in every standing subtree disabled, which is
the check the row's own sentence names. The measurements, all from that run: the parked spot is inside solid
rock (columns x=0…6 read block 14 solid from y=30 down); the terrain tilemap that covers it draws at sorting
order **1000** while an unheld item's sprite carries order **0**, so nothing unheld is drawn over the rock
whatever its own renderer says; two window captures taken back to back with no state change differ over
284,218 of 637,332 pixels; and the two controls the run tried came out inside the world's own change rather
than at the spot — the real item moved onto the spot differs over 279,603 pixels (below that floor) and all
seven renderers plus both lights forced on differ over 297,052 (4.5% above it, spread over the whole frame).
The machine half was already the row's own intent,
and the census is read long after creation, so a component that builds its own renderer inside `Start` would
show up as a larger renderer count. A future design that parks the copies where a camera can see them brings
the frame half back, and this paragraph is what it starts from.

## The category, landed (step 1 of §6)

The category exists in code and every site of §3's census answers for it. The pieces:

| Piece | Where | What it is |
|---|---|---|
| The named marker | `src/CasualtiesUnknownOnline.GameAdapter/Items/StandingItemObject.cs` | the component the materializer will stamp on the object it creates as a carried row's local incarnation. It records what the object was CREATED as, and it is deliberately not the decision — `CloneInventoryRenderer` retires a stale display proxy by deactivating it before its deferred destroy, so a category a default component lookup can stop answering is the batch `20261006-h` hazard again |
| The classifier | `src/CasualtiesUnknownOnline.GameAdapter/Items/StandingItems.cs` | `Is(item)` = the marker is present AND the item data does not hold its id as a world row. Both arms are load-bearing: without the marker, every parentless id-bearing object would classify as standing — a local drop whose report the host has not accepted yet is exactly that shape (the world table learns it from the next keyframe) — and without the data arm an object would stay standing after the data moved its id into the world |
| The data anchor | `src/CasualtiesUnknownOnline.Runtime/Session/Items/IItemControl.cs` | `IsWorldItemRegistered(ulong)`, the one query §6.1 asked for, on the surface the adapter already composes; `ItemService`'s internal method became the interface implementation, still answered by the world table (`ItemMessageFlowService`) |
| The patches' door | `src/CasualtiesUnknownOnline.GameAdapter/IItemCategoryPatchPort.cs` + `PatchBridge.ItemCategory` | a per-domain patch port, because the aggregate is frozen and a patch class is static; the port-shape gate pins the seam's census and the reflective port contract pins the compiled composition |
| The shared classifiers | `ItemWorldSync.IsWorldItem` / `IsStandaloneWorldItem` | the parent-chain walk is now the SCENE half only (`IsInInventoryOrBody`) and one predicate adds the category. §3's census is precisely these two predicates' call-site list, so every site below answers for a standing object by construction rather than by twenty local fixes |

Per-site dispositions, one line per §3 row:

| §3 row | Disposition |
|---|---|
| `ItemUseSync.OnItemUsed` + `UseItemPatches` | **own verdict.** The use report refuses both existing routes for a standing object with a named log line: the world branch would publish a correction for an id the projection holds no row for, and the carried branch would publish another member's item as this side's own fact. The report that reaches the owner's real item is the food chain's step (§3's open row). The hook keeps letting the use run, which is what the eat needs |
| `ItemReconcile` kill loop | fixed by the predicate: a standing object is `continue`d, not killed — the direct answer to §3's load-bearing finding |
| `ItemReconcile` late id-less sweep, alignment loop | unchanged and safe (the sweep skips id-bearing objects, the alignment loop reads snapshot rows only) |
| `GeneratedItemReconcile.Apply`, `GeneratedItemAuthority` | excluded twice: both gates ask for an id-LESS object first (a standing object always carries its id), and the predicate excludes it as well |
| `ItemPositionAuthority` (10 Hz moves, 5 s refresh) | skipped by the predicate: no parked position rides the wire as a world fact, and the 5 s refresh no longer touches it. This is also what keeps the guest's receive half quiet: `ItemPositionFollow`'s follow set is fed ONLY by this stream |
| `ItemPositionFollow` | two halves, both closed. The authority no longer streams a standing object's id, so no target is registered for it in the first place; and the receive half (`StartLocalPhysics`, reached from `OnRemoteItemMove` at a target's first registration — before any pump pass) refuses a standing object itself, because a move tick can still be in flight for an id the data moved out of the world after the host streamed it. The per-frame pump would only prune such a target on its next pass, which is too late for `bodyType`/position writes |
| `RemoteItemSceneOps.FindWorldItem` / `ItemInstanceId`'s index | unchanged BY DESIGN: an id-stamped standing object must stay that id's domain object, because the apply path addresses it there (`ItemApplication.OnItemCorrection` → `ApplyAuthoritativeState`) |
| `ItemApplication` (`OnRemoteItemPickedUp`, `OnRemoteItemDestroyed`, `ApplyTrapDropPresentation`) | the predicate now leaves a standing object alone at all three, which is what the existing comments already asked for ("a carried item … must never be killed by a remote destroy"). The fourth handler of the same file, `OnRemoteItemDropped`, has no world-item gate at all and is the transition edge below |
| `ItemDropState` | a departure on a standing object is never owed (`HasReportOwed` answers false, so it cannot hold the owner's snapshots back) and `Settle` never turns it into a report. The entry itself is not cancelled: `DropPendingState.TrySettle` keeps an entry that cannot report yet, so it waits for another carrier (a re-pick, a destroy, the session teardown's `ResetPending`) |
| `BodyPatches` (`WearWearable` prefix), `PickupSync.OnPickedUp`, `OnItemDropped` / `OnItemThrown` verdicts | the predicate answers "not a world item" / "not a standalone world item", so no false landed verdict is produced; the gesture itself is refused outright at the pickup gate below |
| `ContainerItemSync` + `ContainerItemPatches` | the load prefix captures "not a world item" (so a load classifies as an inventory-internal move rather than a world→body pickup) and the unload's landed check rejects the departure. The container-contents shape stays §6 constraint 5's open call |
| `NonAuthoritativeItemImpactGuard` + `NonAuthoritativeItemImpactPolicy` | neither half claims the impact, so a standing object's native presentation is neither suppressed as a guest copy nor reported as an authority's (the collider is off, so the hooks cannot fire) |
| The drag-window family | unchanged: reachability is the guard (§4), and it is now a RULE rather than the collider alone — see the pickup gate row |
| The carried/body-scoped marker selectors | safe by scope, unchanged (a standing object is never in the local body's subtree) |
| `ItemProjection` + `ItemActionSync` | safe, unchanged — the stream writes (`ApplyRefresh`, `ApplyUpdateState`) are behind `_worldTable.TryGetValue`, and the command paths write the projection only after the kernel accepted the transition |
| `ItemWorldSync.OnItemInstantiated` | excluded by the predicate, so §3's "attach the id before `Start`" is now belt-and-braces instead of the only defence: a standing object never allocates a fresh id and never reports a spawn |
| `ItemWorldSync.OnItemDestroyed` | **own verdict.** Silent for a standing object: its destruction is CUO's own retire step or the session ending, never a fact about the owner's item — and the kernel would answer `Ignore` for a report about an item carried by another member, so the report could only be loud, never right |
| `HeaterCookSync`, `CraftSyncService` | safe, unchanged (`IsWorldItemRegistered` already filters the craft family to world rows) |
| `CloneFactTable` / `CharacterDataSync` / `CloneInventoryRenderer` | step 2's other seam: the category needs its own consumer of the carried-fact edge |
| Session teardown | step 2 owns the standing category's lifetime (an object that outlives the world dereferences `WorldGeneration.world` every frame) |
| Container contents recursion | step 2, under §6 constraint 5's open choice |
| *not a §3 row* — the pickup gate | new: `DoPickupCheckPatch` refuses a standing object outright. That method is the one native gate the pickup, the ground wear and the recipe probe all pass through, so the object is unreachable by a local gesture as a rule, where the disabled collider alone would only make it unreachable by accident; the refusal is reported as itself, never as a distance/line-of-sight failure |

**The one transition the category does not settle, named so step 2 does not miss it**: when the data moves
an id from CARRIED to WORLD — its holder dropped it — the standing object's category correctly ends, but the
object still carries the recipe's switches (`rb.simulated` off, collider disabled, renderer off, the writing
components disabled). Two sites find the row's object by id and therefore treat the world row as already
materialized: `ItemApplication.OnRemoteItemDropped` re-places that object instead of materializing a world
copy, and `ItemReconcile.Land` returns early on the same lookup. The local copy would then be driven by the
position stream while being invisible, non-colliding and unsimulated. Convert it or retire it — the retire
and let the ordinary world path materialize a proper copy is the shape the rest of this ticket assumes — is
step 2's call, made at those two sites.

What that step deliberately left open, and where each one was answered: the materialize/update/destroy path (*The materialize path (step 2 of §6)* and *What landed* below), the host-as-eater use report (still step 3, a named refusal rather than a silently wrong route), the four container-swap foods, and the two container shapes of constraint 5 (decided by step 2: CUO-owned parent links under one holder). The category's per-frame cost is one component lookup per classification (the marker is tested before the data arm, so unmarked items pay one `GetComponent` and no table lookup).

## The materialize path (step 2 of §6) — the shape, decided before the code

Step 1 made the category answerable and nothing creates a standing object yet. This is the shape step 2 builds, with the two calls §6 deliberately left open — constraint 5's container form and the CARRIED→WORLD transition — made here together with the evidence each rests on.

**1. The data edge is the carried fact table, not a second observer of the wire.** Every item the data
carries as a member's carried row is already in `CloneFactTable`: the 1 Hz snapshot per owner (wholesale
and recursive, `ApplySnapshot`), the single-fact merge (`ApplyCarriedSync`), the starting-supply merge
(`ApplyCarriedInventory`) and the drop (`RemoveCarriedItem`). Each of those fires
`CloneSnapshotUpdated(owner)`, whose only scene consumer today is the display-proxy renderer — §3's "other
seam". That edge is NOT item-only: the same table fires it for the enemy bite/lunge/effect, the medical
state and the limb event as well (eleven fire sites in all), because the clone renderer re-renders on those
too. The materializer becomes that edge's second consumer, which answers §6.1's "the full table on world
entry and reconnect" and "container contents recursively" without a new wire shape and without a second
reading of the item tables; the price is that its reconcile must stay cheap, which is why a row whose data
did not move costs one value comparison and no reflection (see the landed table below). The session end is
the one thing that edge does NOT carry: `Clear()` drops the table silently, and the session binding's
teardown is what retires the objects.

**2. The container form (§6 constraint 5): CUO-owned parent links under ONE CUO root, flat.** Real
`Container` children are what the display proxies use, and the game's own load path cannot build that
tree for a non-authoritative copy: `Container.LoadItem` (`reversing/Assembly-CSharp/Assembly-CSharp/Container.cs:116-151`)
refuses a child that already holds weight (`:119-123`) and refuses outright when the receiving container
itself sits inside another one (`:125-129`) — and each refusal is a `PlayerCamera.main.DoAlert` with a
localized player-facing line before it, so a nested container of contents would put "cannot stack
containers" on a player's screen. What is left is the proxy path's answer, hand-attaching
(`CloneInventoryRenderer.RestoreRemoteContent` does exactly that), and that shape is the one §6.5 named:
`Container.itemCount` is `transform.childCount` (`Container.cs:11-17`), so hand-attached children make the
standing container's own `ContainerBroke` → `UnloadAllItems` (`:46-77`, reachable from `Item.Update`'s
destroy-at-zero, `Item.cs:157-164`) spill every standing child into the local world — `SetParent(null)`,
`item.rb.simulated = true`, sprite on, `+1.5` up — i.e. duplicate live items out of another player's bag.
The CUO root has neither refusal nor spill: the standing tree exists only in CUO's own bookkeeping (each
object records its data parent), the objects are siblings under one plain, non-`Container` holder, and the
apply path — never the game hierarchy — is what keeps nesting true. The price is the one §6.5 named:
`Container`-shaped reads of a standing bag see no contents, which is correct for a copy whose contents are
the data's.

**3. The recipe: born inert, and quietly so.** Creation is `ItemPrefabResolver.Load` → `Instantiate` →
the instance id AND the `StandingItemObject` marker attached in the same frame, before `Item.Start` runs
(so `ItemWorldSync.OnItemInstantiated` never allocates a fresh id — §3's constraint, now redundancy on top
of the category), then: parent under the CUO root; `rb.simulated = false`; every `Renderer` in the subtree
disabled (not just the sprite: an item prefab may present itself through a line, a trail or a particle
renderer); every `Collider2D` disabled; every `Light2D` disabled (matched by type name, the adapter does
not reference the URP assembly, the same convention the proxy renderer uses); and the components that would
act on OWNER-LOCAL state this side does not have disabled — §6.3's four writers (`WaterContainerItem` drinks
the local fluid, `CustomItemBehaviour` explodes and spawns entities, `LightItem` and `WatchScript` present
the copy) plus five more, each with its own evidence:

| Component | Why it must not run |
|---|---|
| `WaterContainerItem` | drinks the local fluid every frame (and deletes it) |
| `CustomItemBehaviour` | per-item behaviours that explode, spawn entities or destroy the item |
| `LightItem` | a live light at the parked spot |
| `WatchScript` | the item's own talker narrates the LOCAL player's readouts |
| `EPdaScript` | re-enables its own glow renderer every frame (`EPdaScript.cs:34-44`) |
| `GrapplingHook` | the restored `fired`/`pulling` flags make `Update` dereference `this.hook`, which only `Use` ever assigns — a copy NREs every frame (`GrapplingHook.cs:63-88`) |
| `GunScript` | the restored trigger/rack flags make `Update` fire the real gun: a gunshot sound, `Fire()` writing the LOCAL body, and a real casing/round item instantiated into the world at the parked spot (`GunScript.cs:105-182`) |
| `GeigerCounterAudio` | the restored `active` flag plays the counter's clicks at the parked spot (`GeigerCounterAudio.cs:21-43`) |
| `AutoPump` | the worn flag drives the LOCAL body's blood pressure |

The last three, and the two flags before them, are the family the display proxy's own path already answered (`RemoteItemPresentation.Apply` disables `GrapplingHook`, `WatchScript` and `AutoPump` on a clone, and says why: "running it would NRE the moment the restored fired flag is true"). A standing object needs the same answer for the same reason, with one difference: it is invisible, so the presentation half of that helper (which re-draws the fired sprite and can switch the dynamite fuse child ON) must NOT run on it.

`BatteryItem`, `Item.Update`'s decay and the zero-condition destroy stay as they are: they run on the
holder's own client too, so the data already carries their result, and §6.8 owns the bounded blink if one is
ever observed.

**4. The CARRIED→WORLD transition: retire the standing object and let the ordinary world path
materialize.** The category note named two sites, and the change that creates the objects turned out to
need six answers, because the id is now HELD by something the world path can see. `SpawnWorldItem` is the
one entry every world materialization that reaches it goes through (the spawn event, the drop, the cook
replay, the reconcile's landing, the restored-cut reconcile), and its "never materialize a second copy"
guard would read the invisible, unsimulated incarnation as that copy — so it retires one for that id first.
The four sites that decide over the same id BEFORE they get there ask on their own, because a skip or a
re-place is what their own branch would do: `ItemApplication.OnRemoteItemDropped` (whose else-branch would
re-place the standing object), `ItemApplication.OnRemoteItemDestroyed`, `ItemApplication.ApplyTrapDropPresentation`
(whose "already left the world — initial drop state skipped" branch would swallow the drop) and
`ItemCookReplayApplier.OnRemoteItemCooked` (whose duplicate check would swallow the cooked row);
`ItemReconcile.Land` retires instead of returning early on "already present". All of them are decided by the
MARKER (what the object was created as), never by the category — the data may already have moved the id into
the world by the time the message arrives, and then `StandingItems.Is` is false while the object still
carries every switch. Retirement zeroes the instance id BEFORE the deferred `Object.Destroy`, so the world
path's own idempotency lookups (`FindWorldItem`, the adopt scan's "already synced" clause) answer "absent"
in the same frame.

**5. Lifetime is CUO's, from four signals.** (a) The data stops carrying the id for that owner — the
reconcile retires it, with its standing descendants, on the very edge that carries the change; (b) the
destroy report for that id (`ItemApplication.OnRemoteItemDestroyed`, which today logs and ignores a
non-world item) retires it immediately rather than up to a second later; (c) the owner leaves the world —
`RemoteSceneChanged(false)` retires its set, because the data no longer carries live rows for that member;
(d) the session ends — the session binding's teardown retires everything and drops the holder, and the
adapter teardown does the same, which is also what keeps an object from outliving the world it dereferences
every frame in `Item.Update` (batch `20261002-h`). Materialization is gated on `HarmonyTraverse.HasWorld`
(§6.7) and on the owner being in the world.

**6. The objects are parked, not placed.** They are all parented to ONE plain CUO holder — a `GameObject`
named `CUO Standing Items`, never a `Container`, never the local body, never a clone — and that holder sits
at the world origin, so every standing object is at (0,0). Position is not a fact for a carried row (nobody
simulates it; the owner's body sync is what moves it in the world), the objects are invisible and
non-colliding, and a fixed spot makes the count and the effect readings of §7 readable in one place. The §7
fluid-table row should be read against that spot: it is trivially green now, because `WaterContainerItem` —
the only component that touched fluid — is disabled, and the row is kept as the check that nothing else
learned to drink.

**7. The objects are found by id, and the id index is the registry's fallback.** `RemoteItemSceneOps`
keeps its id-addressed lookups answering for a standing object (§3's decision), and the materializer keeps
its own id → object record with the owner and the data parent, because the flat root gives Unity no
hierarchy to walk back.

What this step deliberately leaves open, unchanged: the host-as-eater use report (step 3), the four container-swap foods, and the measurements §7 lists — none of them is observable until a standing object exists in a live session, which is what this step changes.

### What landed (step 2 of §6)

The objects are created, kept aligned and retired. The pieces:

| Piece | Where | What it is |
|---|---|---|
| The wanted set | `src/CasualtiesUnknownOnline.GameAdapter/Items/StandingItemPlan.cs` | one owner's carried tree read as the rows that must be incarnated — parents before children, one row's data parent recorded, and the rows the data does not ask for (no instance id yet, or the data holds the id as a world row) left out |
| The materializer | `src/CasualtiesUnknownOnline.GameAdapter/Items/StandingItemMaterializer.cs` | the fact edge's second consumer: reconcile the scene against the plan, create/update/retire, the id → object record (owner + data parent + creation frame), the one holder, the lifetime. The reconcile is gated on the item tree itself (`StandingItemFingerprint`, by reference), because the fact edge also fires for enemy/medical/limb events, which leave every list and entry instance in place — a tree that really changed rebuilds the plan and realigns every row against the data |
| The reconcile gate | `src/CasualtiesUnknownOnline.GameAdapter/Items/StandingItemFingerprint.cs` | one owner's tree by reference: the list, its entries and their contents. Pinned in both directions by `StandingItemFingerprintTests`, including the one shape it cannot see (an in-place field write to a stored entry, which two host-side writers do) and the safety net that bounds it to one interval — the owner's own 1 Hz report is deserialized fresh, so it replaces the message and its list every second |
| The recipe | `src/CasualtiesUnknownOnline.GameAdapter/Items/StandingItemRecipe.cs` | how one object is built and made inert — §6.2/§6.3's switches plus the nine disabled components as one small class, which is what the source-shape gate reads |
| The wiring | `GameAdapterDomains` (built before the item application), `GameAdapterSessionBinding` (Bind / Unbind / OnSessionEnded), `GameAdapter.Dispose` | the materializer is a domain like the others: its teardown rides the session binding's teardown, and the adapter teardown takes it beside the clones |
| The site answers | `ItemApplication` (`OnRemoteItemDropped`, `OnRemoteItemDestroyed`, `ApplyTrapDropPresentation`, `OnItemCorrection`), `ItemCookReplayApplier.OnRemoteItemCooked`, `ItemReconcile.Land`, `RemoteItemSceneOps.SpawnWorldItem` | the one funnel every world materialization that reaches it goes through retires a standing incarnation before its own "already present" guard; the four sites that decide over the same id before they get there ask on their own; a correction is routed to the materializer's flat apply instead of the container-recursive one |
| The pins | `tests/CasualtiesUnknownOnline.Tests/Items/StandingItemPlanTests.cs`, `tests/CasualtiesUnknownOnline.Tests/Items/StandingItemFingerprintTests.cs`, `tests/CasualtiesUnknownOnline.NormativeGates.Tests/StandingItemGateTests.cs` | the plan's rules as a truth table, the reconcile gate's reference semantics (its blind spot included) as a second one, and the recipe / lifetime / transition shape as a source-shape gate (fourteen scanned bodies, matchers pinned by positive and negative samples, and the assertions written against syntax so a renamed, inverted or reordered statement fails rather than passing on an identifier) |

Per-signal dispositions, one line per edge this step had to answer:

| Signal | Disposition |
|---|---|
| the 1 Hz character snapshot (`CloneSnapshotUpdated`, wholesale and recursive) | the reconcile: rows the plan wants are created, existing ones get their state realigned, rows the plan no longer carries are retired |
| a carried fact (use / slot / wear / pickup) | the same edge (the fact table fires it), so an existing object is realigned within the event, not the snapshot |
| the starting-supply merge | the same edge; rows with no id yet are not incarnated, and a bound content under an unbound container keeps the nearest bound ancestor as its parent |
| the drop (`ItemDropped` → `RemoveCarriedItem`) | `ItemApplication.OnRemoteItemDropped` retires the standing object by MARKER before its own "not present" branch, which materializes the world copy in the same pass (zeroing the id first is what makes the id-addressed idempotency lookups answer "absent") |
| the destroy report (`ItemDestroyed`) | `ItemApplication.OnRemoteItemDestroyed` retires the standing object instead of logging and ignoring it |
| a world row landing on an id that still stands (`ItemReconcile.Land`) | the standing object is retired first and the row materializes |
| any world materialization at all (`SpawnWorldItem`) | the funnel retires a standing incarnation of that id before its own "already present" guard, so the spawn event, the cook replay and the restored-cut reconcile cannot be answered with the invisible object |
| a drop or a conversion that decides over the same id before reaching the funnel (the trap-drop presentation, the cook replay's duplicate check) | both retire the standing incarnation first, so their own "already present / already left the world" branch cannot swallow the world row |
| the host's correction (`ItemCorrectionReceived`) | routed to the materializer's flat apply (contents addressed by id, never through a `Container`); a row the data has not delivered is still the fact table's to create — one create path |
| the owner leaving the world (`RemoteSceneChanged(false)`) | its whole set is retired, and nothing is materialized for an owner outside the world |
| the session ending | `ResetSessionState` retires everything and drops the holder; the session binding's teardown and the adapter teardown both call it |
| no live world (`HarmonyTraverse.HasWorld` false) | nothing is created (the §7 gate), every owner's reconcile gate is dropped (a scene loss takes the objects without changing a single reference), and the next data update re-delivers once the world is live |
| an id that already has a local object this side did not create (a cross-player transfer in flight, a world copy) | never incarnated; and if the local object appears while a standing object already stands for that id, the standing one is retired — one id, one domain object |
| an edge of the fact table that did not touch the items (enemy bite/lunge/effect, medical state, limb event) | the reconcile runs but writes nothing: each row is compared against the state last applied to it, so the reflection-backed digest is reached only by a row whose data moved |

**The one place step 2 goes beyond §6.3's written recipe, and why.** §6.3 named four components; the recipe
disables nine. Five more joined it, each because it acts on OWNER-LOCAL state that a copy does not have:
`EPdaScript` (its `Update` re-enables its own glow renderer every frame — `reversing/Assembly-CSharp/Assembly-CSharp/EPdaScript.cs:34-44`),
`GrapplingHook` (the restored `fired`/`pulling` flags dereference a `hook` that only `Use` assigns, so a copy
NREs every frame — `GrapplingHook.cs:63-88`), `GunScript` (the restored trigger/rack flags make `Update` play
the gunshot, call `Fire()` against the LOCAL body and instantiate a real casing/round item at the parked spot
— `GunScript.cs:105-182`), `GeigerCounterAudio` (the restored `active` flag plays the counter's clicks —
`GeigerCounterAudio.cs:21-43`) and `AutoPump` (its worn flag drives the LOCAL body's blood pressure). The
display proxy's own path had already answered three of them for a clone
(`RemoteItemPresentation.Apply`, "running it would NRE the moment the restored fired flag is true"); a
standing object needs the same answer and must NOT take that helper's presentation half, which re-draws the
fired sprite and can switch the dynamite fuse child on. The renderer sweep is stated as every `Renderer`
for the same reason (an item prefab may present itself through a line, a trail or a particle renderer, not
only a sprite).

**What step 2 does not prove**: every §7 reading stays the acceptance batch's, because none of them is
observable in-process — the per-session count and per-frame cost, the "nothing visible / no light / no sound"
judgement, the parked-spot fluid, the condition tracking the data rather than a locally pinned 0, the
prefab-level facts (collider layer, trigger or solid) which are asset data `reversing/` does not hold, whether
local decay reaches the zero-condition destroy between two refreshes, and Unity's behaviour for a
`simulated = false` body whose velocity is written.

**Three named limits of the recipe's reach, and one of the reconcile gate's.** The sweep runs once, at
creation and before any `Start`: a component §2's census does not list, that builds its own renderer inside
its `Start`, is not covered by it, and that is one of the things the "nothing visible / no light" reading is
for. Disabling a particle renderer hides its effect but does not stop the system simulating, so an item
prefab carrying a live particle system still pays that cost — the per-frame reading against §5's baseline is
what would show it. And the gate's disabled-component list is an exact-equality contract: it fails when the
code and the list disagree, not when both are missing a component that acts on owner-local state SILENTLY
(no throw, no sound, no visible change) — the criterion, the proxy path as precedent, the per-name evidence
above and the per-session `[ERR][Unity:Exception]` reading are the substitute, and the silent class is caught
by reading. The reconcile gate's own limit: an in-place FIELD write to an entry the fact table already stores
keeps every reference, and two host-side writers do that (`ItemArbitration.AdoptEvidence` on a
transfer-table entry the clone table also holds, `TransferTableRestoreMerge.TakeState` on a stored snapshot);
it is bounded to one interval because the owner's 1 Hz report is deserialized fresh and replaces the message
and its list every second — a change that stopped replacing that instance would turn the gate from a delay
into a blind spot, which is why the fingerprint's doc says so and its test pins the shape.

## What landed (step 3)

The eat is the game's own code, run on the affected side, and the item it writes travels back to its owner. The pieces:

| Piece | Where | What it is |
|---|---|---|
| The family verdict | `src/CasualtiesUnknownOnline.Runtime/Session/PlayerInteraction/ISolidFoodSemantics.cs`, `SolidFoodAdmission.cs`, `SolidFoodVerdict.cs` + `src/CasualtiesUnknownOnline.GameAdapter/Content/GameSolidFoodFacts.cs` | the item's OWN use-action shape, answered by the Game Adapter from `Item.GlobalItems` and, when there is a use action, from that delegate's compiled body — read through the instruction reader the adapter's own transpilers are handed instructions by (`PatchProcessor.GetOriginalInstructions`), never by RUNNING it |
| The one rule's two questions | `SolidFoodAdmission.Classify` / `IsFeedable` | `Classify` is the family (all three shapes) and `IsFeedable` is what the one-shot path carries — the replacement shape is refused, the others are the family |
| The host's request half | `PlayerItemUseService`'s family arm | commits NOTHING: it records the admission and publishes the result with `TargetEatsTheItem = true`, which is the whole of the host's part |
| The admission | `SolidFoodEatGrants.cs` + `PlayerSolidFoodEatService.cs` | one entry per (eater, item) the host admitted, consumed by the one outcome report it authorizes — the item belongs to somebody else, so without it that report would be one member writing another member's item |
| The eat | `src/CasualtiesUnknownOnline.GameAdapter/NativeSolidFoodEat.cs` + `PlayerInteractionApply.OnPlayerItemUseReceived` | the target's own client runs `Body.UseItem` → `Stats.useAction` against its own body and the standing object, inside the item-use sound scope and outside the `RemoteApply` scope (a real effect's clips are relayed, as a local eat's are) |
| The report back | `Items/ItemUseSync.OnItemUsed` + `Runtime/Protocol/Messages/PlayerItemEatOutcomeMsg.cs` | the standing object's use takes the chain's third route: the item's post-eat condition is reported to the host instead of being published as this side's own fact |
| The commit + the result | `PlayerSolidFoodEatService.HandleOutcome` + `PlayerItemUseCommit.cs` | the state lands on the item's OWNER (character snapshot / guest transfer table / kernel) and is published as the ordinary use result, so the owner's own item and every peer's clone learn it through the path every other family uses |
| The pins | `tests/…/Session/SolidFoodAdmissionTests.cs`, `tests/…/NormativeGates.Tests/SolidFoodChainGateTests.cs` | the admission rule and the tree gate as behaviour cases (the vanilla edibles the deleted table never carried included), and the chain's shape as a source gate: no id-keyed table in its Runtime sources, the verdict read from the delegate's body, the eat on the affected side, the outcome reported from the standing branch, matcher pinned both ways |

**Which items are feedable, and why that is the answer.** The deleted table carried 25 ids; the item's
own action answers for **42** (the 41 vanilla items whose delegate calls `Body.Eat`/`Body.Drink`, plus the
component-driven `nondescriptcan`, which does so one call away — which is why the reader follows the
delegate's own direct callees exactly one level). The alternative data answers were measured over the
vanilla table and rejected: `ItemInfo.category == "food"` holds 25 ids but is a DISPLAY classifier (the
unidentified-item label reads it), so it files 18 edibles under `"custom"` (a fruit, a mushroom, a
cactus flesh, internal organs …) and calls `ketchup` food although it is a drink — 4 ids the deleted
table carried would have been lost; and the shape flags (`usable`, not left-click, not a liquid
container, not wearable) still admit 24 items that act on the USER's own world — a watch that talks, a
geiger counter that clicks, dynamite that arms, a drain that empties fluid where the eater stands, a
present that spawns items. Reading the delegate is the only side-effect-free way to ask the code itself,
and it is what the family's own census (41 + the can) already named.

**The four container-swap foods, answered by name.** Two of them (`bucketofchicken`, `popcorn`) do feed a
body and are in the family, but their last bite instantiates a replacement object and hands it to the
eater; on the affected side that object would be created in the EATER's world (a phantom item at the
parked spot, plus the game's own "too far" alert when it tries to put it in the eater's hand) and the
eater does not own the item, so there is nothing to hand it to. The family refuses that shape by name,
before the chain, and the operator's own gesture falls through to the native drop exactly as it did
before the family existed. The other two (`stonefruitclosed`, `rosepod`) never call `Body.Eat`/`Body.Drink`
at all: they were never in the deleted table and are not in the family now, so nothing about them changes.

**What step 3 does not prove**: every §7 reading stays the acceptance batch's, because none of them is
observable in-process — the per-session standing-object count, the presentation judgement, the parked
fluid, and Unity's behaviour for a `simulated = false` body. Two of the family's own readings join them:
the eater's own body really moves by the food's own amounts (the clamp at 125, the vomit/burp rolls, the
talker reactions), and the item's condition really follows the bite on its owner's item. The named limits
of this step: a mod whose use action feeds the body through a helper of its own (two calls away) is not
recognised and keeps the behaviour it has today; a report is matched to the admission by (eater, item),
so two eats of the same item in flight at once — by one eater or by two — settle in report order rather
than being told apart; and the nesting the host-as-eater path needs is proven at the message level (the
kernel, the wire and the result projection), not through `Body.UseItem` or the other `BatchCommitted`
subscribers.

## The earlier candidate designs (kept for the record)

Both keep the invariants the migrated chains established: the host owns admission, the resource and the arbitration; the affected side judges on its own picture; the numbers come from the game, never from a CUO table.

**A — the affected side runs the item's own delegate.** *Its scratch-object form and its
transfer-the-item-first form are both rejected above.* What survives is the split the constraint
forces: the body half on the eater's client, the item half where the item is real — and with the
settled "objects follow data" rule the item half runs on the eater's own local object of the feeder's
item, whose change then rides the ordinary report path back to the real one.

**B — the operator measures the delegate's body deltas and the patient applies them.** The operator runs
the item's own `useAction` against the affected player's render clone inside a capture window, and the
body fields it moved become the effect the host carries; the patient applies that delta through the
existing health apply. Costs: the patient's half is CUO arithmetic rather than the game's own code
(the family's whole point), the clone is momentarily fed (a talker bubble, an eat animation, the
calories counter), the clamping/random branches are evaluated on the clone's state rather than on the
patient's own, and the item-level half (the condition cost, the container transforms) cannot come from
the clone at all, because the clone holds no item. Not needed under the settled design; kept as the
record of the alternative.

## Scope

Two things now, and the first is the platform change the settled design needs:

- **Objects follow data** (the section above): the item materialize / update / destroy path that today exists
  only for world items, extended to every item the synchronized data carries, with the side-effect
  investigation done before the code.
- **The food chain itself**: with the object present, the eat is the game's own `Body.UseItem` →
  `useAction`, and the routing predicate asks the game's own data (a `useAction`-bearing item whose
  class is not one of the other families) exactly the way the drink chain asks `usable`.

## Hard acceptance

Delete `RemoteConsumeCatalog` (both the table and the type) and every existing case of the chain stays green, with each deleted case's disposition listed in the self-check — the standard the injection, topical and drink chains were held to. The deleted cases are named one by one in the cycle's self-check (`docs/evidence/selfchecks/players/cross-player-solid-food-semantics-selfcheck.md` §6), together with their successors and the ones that have no successor by construction. The platform half carries its own acceptance: the side-effect investigation's findings are answered one by one, and a session shows what the change is supposed to show — the same **world** item count with no duplicate objects, the standing set matching the synchronized carried rows **recursively** (every nested `Contents` entry, not the top-level `Items.Count`), and no per-frame cost beyond one `Item.Update` per standing object against the pre-change baseline (the 2026-10-08 investigation's §5 fixes what that baseline is and §7 lists the readings the acceptance batch owes).

## Non-goals

- Not a mod-API surface change: a mod still cannot author an item's `useAction` (Part 3 A of the ceiling
  ticket), so this ticket's content win is the vanilla items the table never carried.
- Not a re-litigation of the drink chain's shape.

## Verification by build

- **2026-10-08, build `f416a1f26`**. Repeat with `log-level`, `container-read`, `item-provide`, `container-fill`, `remote-gesture`. Cases — 14 passed, 1 unverified. World 1 (host): data `topLevel:6, recursive:8` → 8 objects, the two nested rows (`geigercounter`, `exposedcore`) recorded with their data parent (`ParentId:guest-item-2` in the eight-entry `objects[]`); world 2: `topLevel:2, recursive:2` → 2, and the guest's side `topLevel:2, recursive:2` → 1 object + one id-less row. Unverified — Presentation: nothing visible, no dust/collision sound, no audio, no hover tooltip, no alt-hover label. Machine: every renderer in every subtree disabled (`renderers:{count:1,enabled:0}`), every collider disabled (`colliders:{enabled:0}`, `triggers:0`), and every component that PLAYS a sound disabled (`GeigerCounterAudio:"false"`, `WatchScript:"false"`, `CustomItemBehaviour:"false"`), with the items' own `LiquidAffect` and `BatteryItem` left enabled by design. The corner is the map's own edge (world 1024×1024, parked spot = cell 0,0): seeded cells (0,0) and (1,0) = 1 and the control (8,8) = 1. Host→guest: hunger 83.03 → 92.01, thirst 75.76 → 77.74, `weightOffset` 5.919 → 6.416. The two random rolls (20% vomit, 10% burp) did not fire in either bite and the talker reaction was not read — limits below. The guest's bread: 0.9979 → 0.658 → 0.3179 across two bites, logged on the owner's own client as `[ItemUse] local item guest-item-11 condition set to 0.66 by cross-player use.`. The host's bread: 0.991 → 0.6511.
- **2026-10-11, build `46056270d`**. Repeat with `draw-at`. Cases — 15 passed. The host materialized **7** objects for the guest's 7 recursive rows. Every one reads `inItemList:true`, `classifierIs:"true"`, `worldRow:false`, `parent:"CUO Standing Items"`, and the materializer's own line reads `[StandingItem] <guest>: 7 carried row(s) in the data, 7 standing object(s) alive.` (host 20:46:36). The data side of the same pass: owner `<guest>` reads `topLevel 6, recursive 7`, the nested `geigercounter` (id guest-item-3) recorded under its data parent `trashbag` — and 7 objects stand; the guest's side reads `topLevel 4, recursive 4` with the `emergencylight` row at id `0` — and 3 objects stand. Final counts, read after both clients exited (0 game processes left): host **8,105** lines, `[ERR]` **0**, `Unity:Exception` **0**, `[WRN]` 18. Guest **14,267** lines, `[ERR]` **0**, `Unity:Exception` **0**, `[WRN]` 42. The warnings are named families — host: `SteamTransport` send-recovery 8, `CloneFactTable` 7, `HandshakeHandler` 2, `TrapEffectApplier` 1. Host→guest: hunger 67.44 → 75.85, thirst 65.57 → 66.75, `weightOffset` −11.146 → −10.742. The guest's bread 0.40 → 0.0598 with `[ItemUse] local item guest-item-4 condition set to 0.06 by cross-player use.` (guest log 20:49:23). The chain's own steps are in the same windows: `[Visibility] clear …`, `offers bread — the eat runs on the eater's own client`, and `ran the game's own eat of bread (id) on the local body`.
