# Give and take: moving an item between players

Handing an item to a teammate, and taking one from their displayed backpack.

## What the player does

Open a teammate's backpack through the member menu or by dragging an item over them. To **give**, release
an item from your inventory or the ground over their slot or container. To **take**, drag an item out of
their backpack, bring up your own ring while holding the drag and release over one of your slots. Releasing
on an ordinary slot while the teammate's ring is still open rearranges their inventory.

**The selected slot is final.** If an ordinary item already occupies it, a successful give or take drops
that item at the receiver's feet. This applies even with another slot free. Only two items already in
direct slots of the same character can swap places.

## What the game itself does

In `reversing/release-1.0.2/Assembly-CSharp/`, `PlayerCamera.cs:1080-1083,1507-1538` toggles the ring on
`toggleinventory` and starts or releases the drag on `iteminteract`. A conscious character with `allowUseItem`
can drag the item on a label, a button passing `Overlaps`, or the ground (`this.dragItem = item` at `:1593`).
The game checks the UI before the world on both press and release (`:1550-1595,1621-1630,1651-1666`).
The ring buttons use `num <= 281f && num > 152f` in `InvButton.cs:31-38`.

The [inventory entry table](remote-inventory-entries.md) gives the full order. In `PlayerCamera.cs:1687-1766`
the same item, battery actions, container loading, combining and the alert for wearables that cannot be held all precede
ordinary slot placement. A higher-priority interaction that cannot run across players consumes the release
without displacing the target.

`PlayerCamera.cs:1767-1783` calls `SwapSlots` only when `this.body.HoldingItem(invButton.slot)` and
`this.body.HoldingItem(this.dragItem)` both hold. `Body.cs:1380-1422` checks each slot's direct child. A hand or a
backpack slot counts. An item inside a bag, on the ground or on another character fails that test. `SlotOf`
returns `0` for a missing item, so the slot number alone cannot establish that the character holds it.

| Source of the dragged item | Result at an ordinary occupied slot after the checks pass |
|---|---|
| Another direct slot on this same character | `SwapSlots` moves the two items into each other's slots. |
| A bag on this character | The old item drops. `PickUpItem` unloads the child into the selected slot. The bag loses one child. |
| Another character, giving or taking | The receiver drops the old item and picks up the incoming item in that slot. Nothing goes back into the source slot or bag. |
| The ground | The receiver drops the old item and picks up the world item directly. The giver never carries it. |

An empty slot needs no displacement. A normal pickup requires `canPickUp`, reach and a compatible slot.
`Body.cs:1467-1508` checks `!item.Stats.onlyHoldInHands || this.slots[slot].isHand` even for the forced
pickups in a swap. Only an accepted pickup unloads a child from its parent container.

**One release, one destination.** Hold the dragged item over a teammate for a quarter second to open
their pack. The native rounded outline brightens over the body during that interval. Crossing another person,
leaving the body, losing reach or opening your own inventory resets it. A refused attempt can be retried by
moving away and back. Moving from the body to a displayed slot preserves its owner.
A hit on the displayed slot or container takes
priority over centre use. Only a release outside both keeps the game's world action. The [drag cue](../surfaces/drag-cue.md)
and release use the same checks. A rejected hit never falls through to self-use or a drop.

`PlayerCamera.cs:1642` plays the release click. A container load can also play `PlayBackpackSound()`
(`PlayerCamera.cs:1746-1748,1826-1828`). The giver adds no cloth sound for a slot-to-slot move.

## Rules and states

- **An item action precedes placement.** When the two players each hold one item, the operator can insert or
  remove a battery, transfer liquid, combine two ordinary stackable items or hold `expanddesc` to move bag
  contents. The [entry table](remote-inventory-entries.md#rules-and-states) gives their order and checks.
  A failed pair action leaves the slot occupied. A ground item can still be given directly to a slot or bag,
  but the paired actions require two carried items.
- **A release names one destination.** A give targets a body slot or a container. A manual take targets
  the operator's own body slot. A blocked slot, an incompatible item or a full container ends the attempt.
  Neither drag direction searches for another slot. Automatic delivery, including the `/give` command's
  [choice of a free slot, container or world drop](../../backlog/done/give-item-to-a-player-command.md),
  follows its own rules.
- **A take waits for approval before dropping anything.** The game runs its release checks on the proxy.
  [RemoteDragIntentCapture.cs](../../../src/CasualtiesUnknownOnline.Runtime/Session/PlayerInteraction/RemoteDragIntentCapture.cs)
  records the pending `DropItem(int)` in `TryCaptureLocalSlotDrop`. `CapturePickUp` requires the same
  slot and occupant before sending one `TransferToBody` request. Closing a read-only backpack during the
  drag still leaves the local occupant in place.
- **A local drag never mutates a display proxy.** In `GameAdapter/DragGiveTargetResolver.cs`, an ordinary item in
  a remote container must still belong to the displayed bag (`parent != camera.currentContainer` rejects the hit). Its `InvButton` is not a body
  slot (`InvButton.cs:26,181-187`). A container is itself a destination, so a nested bag cannot redirect the item
  into the parent if the native stacking rule forbids the move. A body slot can be empty. A stale proxy or
  missing container identity consumes the gesture without sending it.
- **An open bag follows its instance.** The native panel holds `currentContainer` and child `refItem` references
  (`PlayerCamera.cs:3081,3131-3142`). `CloneInventoryRenderer.CanReuseProxy` never retags a bound object as a
  different instance. When two identical bags trade places, `RemoteBackpackView` finds the opened ID on the
  same owner after the old proxies disappear. If it is gone, only the container panel closes. During that
  refresh, a release on the old panel neither gives nor drops an item, even when dragging a teammate's proxy.
- **The player's own UI comes first.** [GiveGestureModePolicy.cs](../../../src/CasualtiesUnknownOnline.GameAdapter/GiveGestureModePolicy.cs)
  checks `OwnUi`, `DisplayedBackpack` and `World` in that order each frame. A body under the pointer can open
  the ring even when the player never pressed the inventory key.
- **The incoming item changes hands once.** The host removes the exact instance from the source's item tree.
  A child can come from a carried or worn bag. Its parent's slot in the snapshot does not make the child
  worn or directly held. A worn item itself remains ineligible. The incoming carried item never passes
  through the world. Only the displaced item becomes a world drop.
- **The centre acts on the displayed character.** The ring's `radialCircle.color` highlights use or wear
  (`PlayerCamera.cs:1957-1982`). Releasing there follows R10 (`:1790-1809`) on that character.
- **A trade is priced from the item's own value, and the trader's multiplier is a curve over reputation.**
  `ItemInfo.GetValue` (`ItemInfo.cs:28-50`) is "`value * condition`", scaled by remaining rounds for ammo and by the item's
  liquids ("`amount * 0.001f * valuePerLiter`", capped at `50f`); `DefaultValue()` caps a default liquid stack at `1.5f`; and
  `TraderScript.ValueMultiplier()` is `valueMultiplierCurve.Evaluate(reputation * 0.01f)` — so a trade is arithmetic on the
  item's own state and the trader's standing, never a CUO price table.

## Refusals

| Condition | Feedback |
|---|---|
| the pack is view-only | `remote_backpack.gesture_refused` |
| identity missing or wrong owner on the hit | `remote_backpack.not_synced` |
| the item requires a hand or the wearable cannot be held | `remote_backpack.hand_only` or `remote_backpack.cannot_hold` on a give, native `alertpickupwearable` for R7 |
| a higher-priority battery action, combination or pour is unavailable | `remote_backpack.cannot_use` |
| incompatible container | `remote_backpack.cannot_store` |
| wound-only action or unsupported centre use | `remote_backpack.medical` or `remote_backpack.cannot_use` |
| source out of reach or blocked | native `alertitemfar` or `alertitemblocked` (`Body.cs:1449-1460`) |
| the other player is out of sight | `remote_backpack.out_of_sight` |
| the host refuses the selected destination or access | `InventoryIntentRefused` with the reason in the requester's log |
| the receiver cannot apply a committed placement | `interaction.alert.transfer_refused` on the receiver |

Local give notices come from `DragUseCuePolicy.Refuse` in `GameAdapter/Items/DragUseCuePolicy.cs`. A guest's
[refusal handler](../../../src/CasualtiesUnknownOnline.Runtime/Session/Handlers/InventoryIntentRefusedHandler.cs)
logs `msg.Reason` from the host. A rejection before approval leaves both items where they were.

**Only the native world branch can supply a missing drop.** In `reversing/release-1.0.2/Assembly-CSharp/PlayerCamera.cs:1626-1630,1812-1873`,
`TryPerformUIActions` consumes releases onto the trader, a container background, a wound or a local UI control before `TryPerformWorldActions`.
The absence of a slot or centre hit does not imply a world release. For a slotted proxy the native `HoldingItem` check can still fail, as in
the [empty-space drop record](../../backlog/done/drop-out-of-a-remote-backpack-keeps-the-item.md). The required Items hook
`PlayerCameraDragUsePatch.ProxyWorldReleasePatch` waits for the native world action to finish. `RemoteDragIntentCapture.CompleteWorldActions`
supplies a single `DropItem` only for the same slotted proxy with the wound view closed, a drag **over** 10 screen pixels and no captured
action, refusal or deliberate no-op. A captured container move or wearable drop never gets an extra held-item drop.

## Who judges

The operator names the destination and its occupant at release. The host checks access, custody and the
destination. For a carried item, [RemotePlacementService.cs](../../../src/CasualtiesUnknownOnline.Runtime/Session/PlayerInteraction/RemotePlacementService.cs)
asks the receiver to confirm the exact slot or container in either direction. `Resolve` rejects a different
answer. `PlayerInventoryTakeService.HandleTakeCore` rechecks `ItemDestinationResolver.MatchesSlot` before
[InventoryTransferSettlement.cs](../../../src/CasualtiesUnknownOnline.Runtime/Session/PlayerInteraction/InventoryTransferSettlement.cs)
publishes the custody change and transfer together.

The receiver rechecks the live slot with `RemotePlacementResolver.CanPlaceInSlot` before
[PlayerInventoryPlacement.cs](../../../src/CasualtiesUnknownOnline.GameAdapter/PlayerInventoryPlacement.cs)
runs `PlaceReleasedItem`. An empty slot becoming occupied, an occupant leaving or another identical item
replacing it invalidates the release. The receiver alone calls `DropItem` and reports the old item's state
and world position. The receiver also reports where the incoming item landed. A conflicting outcome starts
the [return to the original owner](../../backlog/done/placement-outcome-never-returns.md).

[GivenItemReturnService.cs](../../../src/CasualtiesUnknownOnline.Runtime/Session/PlayerInteraction/GivenItemReturnService.cs)
stores the original container or body slot and the observed occupant in `ReturnAddress`. A failed placement
returns the incoming item to its original location first. Only when that location is unavailable can an
automatic return choose another place. The host restores a missing occupant to an empty slot only if the
kernel still places that item there. A confirmed world drop or a newer slot assignment takes precedence.

For a ground give, `Runtime/Session/PlayerInteraction/PlayerRemoteInventoryIntentService.cs` requires
`_take.IsWorldItem(msg.ItemInstanceId)` before `ForwardWorldPickupToDestination(msg)`. The receiver's
[RemoteIntentApplier.cs](../../../src/CasualtiesUnknownOnline.GameAdapter/RemoteIntentApplier.cs) checks the
observed occupant in `PlanPickup` or loads the named container. The receiver's native pickup report moves
the item out of the world. An unknown source stays put.

## What travels

`GiveToBody` and a manual `TransferToBody` carry the selected slot and `TargetItemInstanceId`. A ground
give forwards both on `PickUpToSlot`. For a carried item the [placement query](../../../src/CasualtiesUnknownOnline.Runtime/Protocol/Messages/PlayerPlacementQueryMsg.cs)
and [transfer event](../../../src/CasualtiesUnknownOnline.GameState/Domains/Players/PlayerInventoryTransferEvent.cs)
call that instance `OccupantId`. Zero on a slot means the slot was empty at release. A container destination
has a parent ID, no body slot and zero occupant. The intent, query, answer and outcome encode a body slot as
`slot + 1`, so `1` selects the first hand and `0` means no slot.

Each transfer names the players, the item instance and its destination. The recipient gets the item's label and colour
swatch, including those of every child. A return or a world drop uses the same fields. The recipient does not recalculate
the colour from their own favourite settings. A viewer's [private star](../model/item-custody.md#a-players-own-marks-on-an-item)
is separate. The native writes are in `reversing/release-1.0.2/Assembly-CSharp/PlayerCamera.cs:841-865,1908-1915`.

The [transfer projection](../../../src/CasualtiesUnknownOnline.Runtime/Session/PlayerInteraction/PlayerInteractionKernelCodec.cs)
uses `ItemKernelCodec.ToCharacterItem` at every depth. The [item state](../../../src/CasualtiesUnknownOnline.GameState/Domains/Items/ItemData.cs)
comparison treats a label or swatch edit alone as a change, even if the item stays in the same container. On reconnect,
the [restore merge](../../../src/CasualtiesUnknownOnline.Runtime/Session/CharacterData/TransferTableRestoreMerge.cs) keeps the
owner's customization on an existing snapshot item and takes the transferred state when adding a missing one.

## What the player sees and hears

The [drag cue](../surfaces/drag-cue.md) warns the giver before replacing an item. On success, the incoming
item appears in the chosen slot and the old one appears on the ground at the receiver. A bag that supplied
the incoming item shows one fewer child.

## Records

The [ground hand-over ruling](../../backlog/done/give-from-the-ground-swallows-the-item.md) specifies
“the aimed slot's occupant drops into the world”. Its full-body example places a plastic chunk in slot 0
and leaves the lantern in `World`. [ManualSlotTransferTests.cs](../../../tests/CasualtiesUnknownOnline.Tests/Session/ManualSlotTransferTests.cs)
specifies `OccupiedSlot_OnlyTheReceiverDropsTheOldItem` for both directions. See also the
[access rule](../../backlog/done/remote-backpack-access-policy.md) and [item custody](../model/item-custody.md).

## Gaps

- Check both directions with two clients, including an occupied first hand, another free slot and a full
  inventory. Verify the old item's ID and position after the drop and the source bag's contents after a take.
- Change the occupant during the request and verify that the replacement stays put. Compare the click and
  slot animation for a local refusal and a later refusal from the receiver.
