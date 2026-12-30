# Remote inventory: the entry table

The gestures a player performs on **another player's** inventory, and the native call each one is. This page is the reference the intent names
are keyed to: a remote operation travels as the native call it replays, so the table below IS the vocabulary. It was extracted from
`docs/architecture/remote-inventory-native-parity.md` §2 and §3.3 when that page was retired into this corpus.

## What the player does

Drags with the `iteminteract` bind over somebody else's displayed backpack: picks an item up out of it, moves one inside it, drops one onto a
slot or a container, uses or wears one from it, loads a battery into it, pours from it, hands it to a trader, or releases their OWN item onto it
(a GIVE). The expectation is always the same: the thing happens exactly as it would in their own inventory, with the game's own sounds and
animations, exactly once.

A drag can leave the inventory without ending the gesture. Rest over a body and
choose the [chart](medical-view.md) to use the selected supply on a limb. The
item keeps its original holder. Within its own pack the native centre still
handles use and wear. If a different pack is selected, a centre use identifies
the new recipient separately. Inventory transfers require the operator to be
one of the two parties. An attempt to move a slot directly between two other
people cannot rearrange the first person's inventory.

To pour, drag a carried bottle onto another bottle. The two bottles can belong to different players. Hold `expanddesc` at release to pour as much as fits,
or release without it, choose an amount in the native picker and confirm. `iteminteract` or `pause` cancels the picker.

## What the game itself does

The game dispatches the drag in three phases. All line references below use `reversing/release-1.0.2/Assembly-CSharp/`.

```text
GetKeyDown(iteminteract) -> HandleStartDragging      (PlayerCamera.cs:1509-1511)
GetKeyUp(iteminteract)   -> HandleReleaseDragging    (PlayerCamera.cs:1513-1515)
every frame              -> HandleWhileDragging      (PlayerCamera.cs:1517)
```

**Drag start** selects a hovered label (`:1561`, `this.dragItem = itemLabel.refItem`), an overlapping inventory button
(`:1567`, `this.dragItem = invButton.GetItem()`) or a world item (`:1593`). A player collider opens the ring. A usable
object in range receives `OnUse` (`:1596-1605`).

**While dragging**, the water container drains over the drain object each frame (`:1892-1895`). The favourite bind writes
the hovered item's field on key down (`:1908-1915`).

**Release** runs `DoPickupCheck(dragItem, false)` (`:1621`). `TryPerformUIActions` (`:1651-1666`) tests inventory,
radial and special actions for each hit in order. Only an unconsumed release reaches `TryPerformWorldActions` (`:1626-1630`).

| # | Native condition | Native call | Anchor |
|---|---|---|---|
| R1 | the hit's `InvButton` holds the dragged item | consumed without a move | `:1687-1690` |
| R2 | hit item has a battery, dragged item has tag `tool` | `item.battery.UnloadBattery(false)` | `:1696` |
| R3 | hit item has a battery, dragged item has tag `battery` | `item.battery.LoadBattery(this.dragItem)` | `:1701` |
| R4 | hit item is a `Container`, R5 does not apply | `container.UnloadItem(this.dragItem, null)` then `container.LoadItem(this.dragItem)` | `:1746-1748` |
| R5 | hit item is a `Container`, `expanddesc` held, hit differs from the dragged item | unload and load every direct child that passes `CanHoldItem` | `:1708-1737` |
| R6 | `this.body.CanCombine(item, this.dragItem)` | `this.body.CombineItems(item, this.dragItem)` | `:1753-1756` |
| R7 | hit is a body slot, the wearable cannot be held | `alertpickupwearable`, consumed | `:1762-1765` |
| R8 | the same character holds both items directly in body slots | `this.body.SwapSlots(invButton.slot, this.body.SlotOf(this.dragItem))` | `:1767-1770` |
| R9 | any other body slot hit | drop the dragged item if held, drop the slot occupant if present, then `this.body.PickUpItem(this.dragItem, invButton.slot, false)` | `:1772-1783` |
| R10 | hit is tagged `RadialCenter`, the radial is open, the pointer is inside | unless blocked, `WearWearable` and `UseItem` each run for their flag | `:1790-1809` |
| R11 | hit carries a `WoundViewLimb` | `ApplyWoundItem` then `useLimbAction` or `ApplyToLimb` | `:1816`, `:886`, `:892` |
| R12 | hit is tagged `TradeThing`, a trader is open | `currentTrader.GiveItem(dragItem)` | `:1821` |
| R13 | hit is tagged `ContainerBack`, a container window is open | the container pair again | `:1826-1828` |
| R14 | item customizer or craft button | `OpenItemCustomizer` or `SeeRecipesWithItem` after opening the craft screen if needed | `:1831-1843` |
| W1 | the item's parent is a `Container` | `container.UnloadItem(this.dragItem, null)` | `:1854` |
| W2 | directly held, wound view closed, pointer moved > 10 px | `this.body.DropItem(this.dragItem)` | `:1859` |
| W3 | wearable on the body, pointer moved > 10 px | `this.body.DropWearable(this.dragItem)` | `:1863` |
| W4 | a world `Container` under the pointer, the item is not a container | the container pair | `:1870-1871` |

**The owner executes the native guards.** `Container.cs:128-172` checks weight, tags, stacking and distance before
loading. `Body.cs:1380-1422` checks direct slot children in `HoldingItem`. A child of a bag takes R9 even when the
same character holds the bag. `DoPickupCheck` and `PickUpItem` (`:1435-1489`) check reach and slot compatibility
before unloading the child. `SwapSlots` (`:1492-1508`) runs only for R8 and still respects `onlyHoldInHands`.

**R6 with two liquid containers** in 1.0.2: `Body.cs:1344-1353` requires `waterContainerItem.SpaceLeft > 0f && it1.id != "craftingbottle"`.
The quick branch calls `CombineLiquids` with the receiver's free space. Otherwise `LiquidTransfer.cs:19-39` displays `Mathf.RoundToInt(this.ml)`
but confirms with `CombineLiquids(this.transferTo, this.transferFrom, this.ml)`. `Body.cs:1305-1324` drains the source proportionally, adds
each liquid to the receiver, unloads the receiver if it now exceeds the bag's limits and plays `waterpour`. The source sheds residues below
0.5 mL per stack (`WaterContainerItem.cs:190`, `s.amount < 0.5f`).

## Rules and states

- **Across two inventories**, `DragGiveTargetResolver` checks R2 through R6 on the first hit before either body can drop or replace
  an item. This applies in both directions, including dragging a teammate's item onto your own open ring. A blocked interaction
  consumes the release. If a local panel takes focus after the pointer targets a teammate's slot, the preview
  marks the slot unavailable and release leaves both items unchanged. The local panel can still handle its own
  controls. Both the preview and release use the operator's current `expanddesc` binding.
- **Within the displayed inventory**, CUO opens a window when the dragged item is a display proxy. There is a release window in
  `HandleReleaseDragging`, a WHILE-DRAGGING window per frame for the two continuous sites — and closes it in the same patch's finalizer, so a
  throwing native body cannot leak a window into the next frame. Inside the window the native mutation calls above are recorded and their originals
  skipped. The game's ordering, predicates and early exits all run. A projection rebuild, a packet pump or any
  other Unity callback cannot be captured by construction, because each window spans exactly one native invocation.
- **The bracket answers the body-shaped predicates from the body the RING shows**, because the native branch reads the LOCAL body while the ring and
  the dragged item belong to the displayed clone. Without that, R8's swap guard never passes, the world fallbacks never fire, R9 resolves a slot of
  the requester's own body, and the release's first gate measures the distance between the local body and a proxy standing where the remote player
  stands — dropping the whole release silently. Every such answer happens BEFORE the game's own body runs, because those bodies keep reading the
  local state behind the guard that answered them (decision 218).
- **One native mutation call is one intent.** The wire carries the call's identity plus its operands, keyed by authoritative instance ids — never
  a CUO taxonomy and never a mirrored result. The members are the calls above: move into a container, take out of one, the container-children
  loop, pick up to a slot, swap slots, drop, drop a wearable, use, wear, combine, load a battery, unload a battery, drain (carrying the AMOUNT
  the frame removed, never the viewer's stack list), apply to a limb, hand to a trader (position-keyed, because the owner has no trader open).
- **A manual [give or take](give-and-take.md) follows R9 in both directions.** `GiveToBody` names the teammate's
  slot and `TransferToBody` names the operator's slot. In either case the receiver alone drops the observed occupant
  on an accepted replacement. No other slot is eligible. R1 through R7 still take priority over displacement.
- **The unload/load pair on the SAME container is one move**; an unload with no matching load on its own container is a take into the world. The
  merge is per container on purpose: a take-out of one container followed by a move into a DIFFERENT one is two intents, because the native code
  never makes the take-out conditional on the second container accepting.
- **Cross-player releases publish the operator's inventory before the request.** A pickup can already have a custody row
  while the host's last character snapshot still lacks the tool or cell. The snapshot travels ahead of the discrete request
  on the reliable channel. An outstanding drop keeps its existing event-before-snapshot order.
- **R2 and R3 use the device's socket.** The tool stays with its owner. The device owner runs `UnloadBattery(false)` and native
  auto-pickup. Insertion checks the battery type, rated capacity and empty socket. A discharged cell still occupies the socket.
  The host consumes the cell and records its type, charge and favourite flag on the device in one operation (`BatteryItem.cs:87-130`).
- **R5 is one gesture.** One owner can run the native loop. Across two players, `ContainerChildTransfer` visits direct children
  in order, checking the receiving bag's live capacity after each move. Ineligible children stay behind. The first success sounds
  once. If nothing fits, neither bag moves. A timeout stops further moves and leaves completed ones in place.
- **Ordinary R6 combinations** move only the condition the target can accept (`Body.cs:1358-1377`). The items retain their
  own positions. The receiving body checks the new weight against the actual parent container's limits.
- **R6 reads the operator's input.** Quick pour sends once on release. Manual release only opens the operator's picker; its confirmation
  sends the unrounded positive amount once. Closing the view, losing write access, switching owners or losing either proxy invalidates the
  picker. The owner's keyboard never chooses a mode or amount.
- **One pour changes both bottles or neither.** The host reserves both ids together and asks each owner for their live contents without pouring.
  It limits the transfer to the available liquid, the free capacity and, for a manual pour, the selection. One commit updates both mixtures
  and fill levels. The saved inventory keeps their positions and customizations, including when both bottles are in one bag.
- The receiving body reports the native `waterpour` or `combine` sound when it applies the pair. The device owner reports
  `batteryinsert` for both insertion and removal (`BatteryItem.cs:99-117`). Each peer plays the sound once.
  Selecting an amount, cancelling, losing access and rejoining are silent.

## Refusals

- A native guard's refusal is the native refusal: the owner reports it, the host records it, and one observable line names the intent, the item
  and the native reason (container full, blocked slot, `onlyHoldInHands`).
- A consumed release without an intent is logged as unclassified unless it is a known no-op (R1, R7, R14 or R10 with an item that is neither
  wearable nor usable) or a local UI action such as opening the R6 picker.
- A full receiver or `craftingbottle` cannot receive a pour. A malformed amount, viewer-supplied contents or a generic combine request for
  two liquid containers fails admission. A busy pair, empty source, expired query or stale answer cannot change either bottle.
- A ground give requires a world item known to the host. The receiver's `PickUpToSlot` uses the named slot and
  observed occupant or the named container. An unknown item or a changed destination leaves both items in place.
- A destination body that is neither the owner nor the requester is refused by the host with one logged line — that is how cross-player
  remote-to-remote handoff stays out of scope without becoming a silent no-op.

## Who judges

The requester's client decides the gesture and the intent; the host decides permission, ownership and first-writer-wins arbitration; the owner's
client performs the native call with its real guards and reports the result. The permission itself is `RemoteBackpackAccess` (decision 263), and
the three roles' boundaries are stated on `../model/item-custody.md`.

## What travels

The intent (the native call identity plus operands) and the authoritative result. The requester never mutates a display proxy, and the owner never
executes an intent the session did not admit.

For a cross-player slot release `TargetItemInstanceId` names the occupant at release, or zero for an empty slot.
The [placement query and result](give-and-take.md#what-travels) carry that ID as `OccupantId` for a carried item.

`OwnerSteamId` names the source owner. `TargetBodySteamId` names the other holder when the pair spans two bodies. The receiver is
`TargetItemInstanceId` for an item action or `TargetContainerInstanceId` for the contents loop. `QuickTransferLiquid` carries zero
and `TransferLiquid` carries the chosen mL. For a pour, battery insertion or ordinary combination spanning two players, each
owner answers `PairQueryId` for their own item only. A single owner reports both bottles for a local pair in the remote pack.
The host checks access, run, layer, custody, item revisions and capacity again within two seconds. One batch uses the query ID
as its operation ID. Each owner applies only their part of that batch. During confirmation, a second local drag,
combination or battery insertion cannot reuse the confirmed item. A host refusal or timeout sends `PairCancelled`
to the holders. An accepted batch can still arrive after the host's confirmation window closes.

## What the player sees and hears

The branch-level feedback the game's own branch makes runs on the requester's client (backpack sound, alerts, slot scale, radial and container-window
state), while a sound or animation produced INSIDE a mutation call happens where the mutation happens — on the owner's client. The limits that
remain are on `../model/item-custody.md`'s `Gaps`.

Only the operator sees the amount picker. Across two inventories each client applies its final liquid stacks. Only the receiver
checks weight and plays the pour sound. A single owner runs `CombineLiquids` once if both live bottles still match the
answer. If their contents have changed in transit, the owner applies the committed amounts without a second drain, weight check or sound.

`PlayerCamera.ItemHoverDescription` checks the viewer's own `Recognition` threshold. For the
[mixed bottle](../../backlog/done/retail-multiplayer-audit.md#inventory-controls), INT 1
shows the native warning and hides the amounts. INT 2 reveals the same amounts on either display,
independent of the owner's score.

## Records

The stage decisions 218, 219, 220 and 221; decision 258 for the favourite mark; decision 263 for `RemoteBackpackAccess`; decision 240 for the
accepted cross-player release-animation limit. The ticket this table came with is
[`done/remote-inventory-native-parity-rework.md`](../../backlog/done/remote-inventory-native-parity-rework.md), the stage-4 audit that traced
every row to its mechanism is
[`remote-inventory-native-intent-stage4-audit.md`](../../evidence/selfchecks/items/remote-inventory-native-intent-stage4-audit.md), and the
display half this page leaves untouched is
[`projection-framework.md`](../../architecture/projection-framework.md).

The [P10 evidence](../../evidence/sync-coverage-evidence.json) ties the two writes to one operation. The paired inventory case is
`SameBag_OwnerRegistersBeforeFirstUse_OneBatchUpdatesBothRowsAndTheSavedBag` in
[`RemoteLiquidTransferTests.cs`](../../../tests/CasualtiesUnknownOnline.Tests/Session/RemoteLiquidTransferTests.cs).

## Gaps

- [Two-client checks](../../backlog/done/remote-inventory-actions.md) cover the picker, sound, weight, trade, device and container actions in both directions.
- The table is the `PlayerCamera` drag pipeline; the medical panel's and the craft screen's own mutation calls were audited against the same
  capture seam (stage 3) and are recorded as audit results rather than as coverage.
- `UIUtil.IsPointerOverContextMenu` exists in the build and no code calls it or sets its tag, so that half of the context-menu family has no
  counterpart to cover; a prefab-carried tag cannot be ruled out from the decompiled tree.
