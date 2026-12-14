# Container: items that hold items

Backpacks, pouches and bags — the items whose contents are other items.

## What the player does

Puts an item into a container, takes one out, and looks inside. In co-op the container may belong to another player, and
the player expects its contents to be live and its capacity to be the game's own.

## What the game itself does

A container holds items through the game's own container path: it loads an item when the item fits, unloads one when the
player takes it, and answers weight and space questions for the items offered to it. A backpack is an item that is also a
container, so it can be carried, dropped, given and looked inside while it holds things.

## Rules and states

- A container's contents are not a body slot: an action that reads a body's slot cannot see an item that sits inside the
  body's pack, and an action that must run on a carried item must not be handed a container's child.
- Capacity rules (weight, kind, space) are the container's own; an item that does not fit is refused rather than silently
  placed elsewhere.
- **The fit test is the game's own, applied twice — once to choose, once to accept.**
  `src/CasualtiesUnknownOnline.GameAdapter/Items/ItemContainerFit.cs` reads "the definition's `Container` component and applies
  the SAME rule the receiving client's native `Container.CanHoldItem` applies when the item arrives —
  `item.totalWeight <= maxWeightPerItem`, `holdingWeight + item.totalWeight <= maxWeight`, and the tag restriction when the
  container declares one". It also mirrors the adjustment `Container.Awake` makes to both limits
  (`reversing/Assembly-CSharp/Assembly-CSharp/Container.cs:20-32`, where `maxWeight += 0.001f` and
  `maxWeightPerItem += 0.001f`) "rather than under-reporting a live container's room
  by one gr[am]", and takes the item's weight from `Item.totalWeight`'s own formula ("the definition weight, scaled by
  condition when the definition says so", `reversing/Assembly-CSharp/Assembly-CSharp/Item.cs:13-23`) — which is `Mathf.Lerp(0.1f, Stats.weight, condition)` when
  `Stats.scaleWeightWithCondition`, so a nearly-wrecked item weighs a tenth of its new weight. A definition this build cannot
  read fails the fit rather than guessing.
- The contents travel with the container: dropping, giving or storing a container moves what is inside it.
- A container with something inside cannot be handed over as "just the container"; the design decides per item whether it
  may be emptied first or refused.
- A view-only pack accepts no change in either direction.
- Holding `expanddesc` while dragging one bag onto another moves the direct children that fit, in order.
  The [R5 loop](../mechanics/remote-inventory-entries.md#rules-and-states) leaves both bags in place.
- The remote window remembers the item IDs visible when it opens, including an empty set. A refresh with
  exactly one new ID animates that slot. Reordering, opening a full bag or adding several items together is silent.
  Removing the last item clears the set, so putting that same item back counts as a new arrival.
- **Taking a child into a slot updates both locations.** The bag loses one child and the child takes the selected slot.
  `Body.HoldingItem` checks only direct slots (`reversing/release-1.0.2/Assembly-CSharp/Body.cs:1380-1422`). A bag's
  child therefore follows [R9](../mechanics/remote-inventory-entries.md) even on its own character. An ordinary occupant
  drops to the ground on success. It never enters the source bag. A refused pickup leaves the child inside the bag.
  The [container event record](../../backlog/done/container-content-event-gap-on-repick.md) reports "the bag reading one
  child fewer on the owner's tree, the host's kernel record and the third client's proxy tree".
- **The host tracks each child under its container.** A child stays there until a move commits. The previous defect was "Guest carried container contents periodically appear as world drops on the host view".
- **Two departures in one frame both commit.** A pending report is never overwritten by a same-frame second one: the accepted reading is "its two departures register out of ONE frame and BOTH commit, BOTH children reach the host's world table" with no `InvalidTransition` in the session.
- **A container move is reported as an event, not left to a snapshot.** The accepted record's shape is "the owner's client reporting the TARGET root's contents fact once per child and both viewers at zero divergence" — a viewer learns of a move from the event that carries it, because a snapshot alone would leave a stale child on one client.
- **Auto-pickup tries the worn thigh pouch first for non-wearables.** `Body.AutoPickUpItem`
  (`reversing/release-1.0.2/Assembly-CSharp/Body.cs:544-586`) refuses a `noautopickup` item, then tries `thighback` with
  `CanHoldItem`, the first empty slot, and finally the surface containers. A wearable takes its native equipment slot, dropping
  the previous occupant through `GetWearableBySlotID` → `DropItem` → `WearWearable` → `UpdateWearables`.
- A world item loaded before it has an ID is registered from its pre-load position. The pickup retires its world placement,
  and the carried root's content report places the child under that container in the host's table.
- The native `RecipeResult.SpawnResult` can add liquid to a matching bottle in a carried bag and call `UnloadItem` if the
  new weight exceeds the bag's limits. Both clients use the bottle's existing ID, liquid content, label and swatch on the ground.
- **The inventory is a TREE and the game walks it.** `GetAllItemsThorough` (`Body.cs:530-560`) recurses into each held item's
  `Container`, which is what `FindByIdThorough` and every "does this body have X" rule rely on.
- **Loading refuses four shapes, and two of them are named.** `Container.LoadItem` (`reversing/Assembly-CSharp/Assembly-CSharp/Container.cs:116-155`)
  refuses a container that already holds something with `alertcontainerstacking`, refuses when the receiving container is itself
  inside another container with `alertcontainerstackingalt` (no bag in a bag), refuses itself, and requires
  `Vector2.Distance(item.position, container.position) < 10f` before `CanHoldItem` is even asked. The two named refusals are the
  game's own answer to a nesting intent the corpus's tree rule allows but the game refuses — the difference is worth knowing
  before a CUO transfer tries to nest one container in another.
- **Taking an item out lifts it: `+= Vector3.up * 1.5f`.** `UnloadItem` (`Container.cs:157-175`) unparents, sets
  `rb.simulated = true`, moves the item up by one and a half units, re-enables its sprite and restores the light — so the
  game's own answer to "where does a taken-out item appear" is just above the bag, not at the bag's centre and not at the
  player's feet.

## Refusals

| Condition | The player reads |
|---|---|
| the container cannot hold the item | a line naming the container and the reason |
| the container is view-only | the backpack notice's gesture refusal |
| the item would leave a container behind when handed over | `use.refused.food_leaves_something` (the food case; other kinds are refused by their own rule) |

## Who judges

The container's contents are the holder's state: the host owns the fact, the holder's client writes its own side of a
change, and the host arbitrates a conflict.

## What travels

The container's identity, its contents (their identities and states), and the holder.

## What the player sees and hears

Opening a container shows what is inside with the game's own layout; an item placed or taken plays the game's own
handling sound and the container refreshes. A move another client performs plays it on the client that performs it:
`Body.PickUpItem` calls `PlayerCamera.PlayBackpackSound` when an item leaves a container
(`reversing/release-1.0.2/Assembly-CSharp/Body.cs:1467-1483`), and the camera's own container branches play it when a
drag lands inside one (`PlayerCamera.cs:1748`, `:1828`, `:1855`). A give into another player's container runs CUO's
container intent instead of the drag, so the same call is made there — once per gesture, on the receiver's client,
because a body-slot arrival is silent by that same native rule (2026-11-19 reading).

## Records

Decisions 155, 156 and 161. Human detail: `../model/item-custody.md`. Accepted:
`../../backlog/done/remove-legacy-view-items-remote-inventory-detail.md`,
`done/remote-inventory-native-parity-rework.md`, `done/tab-backpack-open-close-immediately.md`.

### Release 1.0.2 verification

Two boxed IP clients on game build `26666273` and CUO Debug `65ae3e00b` exercised the native `WearWearable`,
`AutoPickUpItem`, `LoadItem` and `RecipeResult.SpawnResult` paths on 2026-11-30. The probe staged the items, recipe
inputs and bag limit. The guest auto-picked scrap `26085721827` into the worn material pouch `21790754531`. The host's
scene and custody table both placed the scrap under the pouch. Bottle `34675656419` was created and loaded into bag
`30380689123` in one frame, and the host recorded it as contained before crafting. The recipe raised its biochem from
20 mL to 30 mL, exceeding the per-item limit of 0.156. Both clients saw the same bottle on the ground with label
`CUO Edge Bottle` and swatch `4`. The host recorded the bottle as `World`. This run included the
[favourite gestures](../model/item-custody.md#a-players-own-marks-on-an-item) and took 52.1 s through cleanup.

The same Debug artifact passed 10/10 registered cases in 124.6 s through cleanup. The cases covered starting supplies,
crafting, customisation, giving, the crafting panel, Continue, container handoff sound, crafting outcomes, real drag and
remote backpack refresh. The case windows and the inter-case windows recorded zero errors on both clients.

### Nested bags in 1.0.2

`nested-item-native-01` used game build `26666273` and Debug CUO
`0.1.0+03a8bfe4eb70ee36a5cdc0e0330f8e8003071665` over IP direct. The guest
used native `Container.LoadItem` to put a bandage into a trashbag. An attempt
to put the loaded trashbag into a duffelbag was refused. After native unload,
the empty trashbag entered the duffelbag, and loading a bandage into the
nested trashbag was refused.

Both clients' item tables recorded the inner bag as `Contained` under the
carried outer bag. The native hierarchy matched on the carrier. On the
host, the carried remote previews shared a neutral scene holder, as defined
by `StandingItemMaterializer`. After the guest's native `Body.DropItem`,
both clients recorded the outer bag as `World` and the inner bag as
`Contained` with the same parent ID. Both native scenes attached the inner
bag to the outer bag and classified only the outer bag as standalone.
Both game processes exited and the native save and settings hashes matched
their pre-launch values.

### Viewing a teammate's nested bag

On 2026-12-04, two boxed IP-direct clients on game build `26666273` and Debug CUO
`0.1.0+4ebf59ea027afffcb8dfed4ea1767e3767a735aa` each opened the other's pack
from the Players tab. Native `Container.LoadItem` staged the supported shape:
a carried duffel with an empty trashbag and a bandage beside it. The viewer's
`iteminteract` press and release passed through the game's raycast and native
container entry; the fixture never set the open container or built the slots.

| Reading | Host viewing member | Member viewing host |
| --- | --- | --- |
| Outer panel | `1.15/5u`, two visible slots, exact trashbag and bandage IDs owned by member | `1.15/5u`, two visible slots, exact trashbag and bandage IDs owned by host |
| Inner panel | Same trashbag ID, member owner, `0/4u`, zero slots | Same trashbag ID, host owner, `0/4u`, zero slots |
| Reselect outer, then close | Same two slots return, then no focus or panel | Same two slots return, then no focus or panel |
| Owner before and after | Duffel still carried, both children in duffel, inner empty | Duffel still carried, both children in duffel, inner empty |

`nested-06` captured both clients' outer and inner panels and the member's
view-only inner panel. The view-only member still opened both levels; a live
change to `deny` cleared focus, panel and slots and removed the Players-tab
entry. The fixture set the test camera's orthographic size from `22.5` to `8`
to keep the panels in frame in the 1280×720 windows. The capture run finished
in 88.8 s through cleanup. The view window had no errors and one member-side
custody warning during item staging.

The registered [`remote-backpack-nested` case](../../../tests/CasualtiesUnknownOnline.AcceptanceSuite/Cases/RemoteBackpackNestedCase.cs)
passed separately in `nested-07` on the same artifact: 36.7 s in the case,
one staging warning on each client and zero errors. In `nested-08` it passed
again after `remote-backpack-refresh` in the same run (23.2 s and 5.9 s in the
respective cases, 83.2 s through cleanup). The nested case counted two host
warnings during item staging (the next carried snapshot supplied the bags),
zero member warnings and zero errors. The refresh case counted two member
warnings and zero errors. Each run shut down its own clients and listeners;
Steam, display and the checked native save and settings files were unchanged.

### Top-edge reachability

In `nested-10` and `nested-11`, the fixture used the native free-camera target to
place the body near the top of a 1280×720 viewport at the default zoom (22.5).
On the original artifact, the local ring eased inward and the inner-bag slot
was reachable (Y 655.62–701.62). The remote ring stayed on the teammate at
Y 591.85, putting that slot at Y 771.54–817.54 and the header above it. The
native raycast found no target there. Applying the local ring position in the
probe made those same slots reachable; centred local and remote views were
already reachable in `nested-09`.

The [viewport patch](../../../src/CasualtiesUnknownOnline.GameAdapter/Patches/RemoteBackpackContainerViewportPatch.cs)
fits the remote container panel after native layout, including its header and
slots. [The remote ring](../../../src/CasualtiesUnknownOnline.GameAdapter/RemoteBackpackView.cs) follows the teammate
until the hit area reaches the edge. `VisibleAxis` keeps `289f` scaled units clear where space allows.
If the content cannot fit, the header side takes
priority. The local backpack does not use this patch.

On game build `26666273` and Debug `0.1.0+daf3ef56b282a198dc0e476292b6b402a68578d9`,
`nested-12` passed the registered refresh and nested cases in one boxed IP run.
Both viewers used the actual inner-bag slot at default zoom, at the centre and
near the top. At the top, the ring and teammate remained at Y 589.85; the outer
panel's visible content spanned Y 642.46–720.00 (host) and Y 642.08–720.00
(member). Both opened the exact inner bag and closed without a custody change;
view-only navigation and live deny also passed. The cases took 7.1 and 40.7 s,
with zero errors and host/member warnings of 0/2 and 1/1 respectively; the full
run took 107.0 s through cleanup. `nested-13` repeated the same-point native
local and remote clicks for both viewers: at ring and teammate Y 591.85, remote
slots were at Y 642.08–688.08 and the header at Y 688.08–720.00. Both captures
also show the optional CUO Example overlay. Both runs closed their own clients
and left Steam, display and the checked native files unchanged.

On the same game build, `coop-parity-20261214-b` on 2026-12-14 used CUO `0.1.0+f6ae5388d6a2dcdfb132ea0a57f9d8a0fb354a1e`.
After 40.8 s shared setup, `remote-backpack-nested` passed in 68.1 s including 0.8 s setup. Both viewers
projected the teammate at Y 589.85 and the ring at Y 527.33. The visible panel spanned Y 642.08 to 720.00
on both screens. Both opened the exact nested slot and closed without changing ownership. Each had one warning and zero errors.

## Gaps

- The live edge check covers the top at 1280×720, not other edges or extreme UI
  sizes. It does not test moving items into the inner bag or Steam transport.
