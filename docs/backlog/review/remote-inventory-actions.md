# Remote inventory actions

- Priority: High
- Status: Review

## Design

See [docs/design/mechanics/remote-inventory-entries.md](../../design/mechanics/remote-inventory-entries.md).
The operator chooses the action and amount. Each holder confirms their own items.
The host settles both items together for pours, ordinary combinations and battery insertion.
Shift transfers direct children in order through the receiving body's placement checks.

## Verification

`RemoteLiquidTransferTests` cover the paired commit, stale answers, changing
custody and invalid stacks. In two live clients, swap host and guest roles
with opposite Shift states. Check that only the operator gets the picker,
quick transfer respects available space, and cancel or losing access spends
nothing. Check mixed liquids, a shared bag, a bottle on each body, weight, sound and reconnect.

`CrossPlayerPairTests`, `CrossPlayerBatteryTests` and `ContainerChildTransferTests` cover both
directions in simulation. In game, insert a starred cell, unload it with a tool and reinsert it.
Check charge and identity after reconnect. Combine two partial items in different inventories.
Try a bag with room for some, all or none of the direct children. Neither bag should drop.
Listen for one load sound on success and none when nothing fits. `remote-backpack-refresh`
checks that the first item entering an open empty bag animates once.

### Trade and layer edges

`GiveGestureModeTests` covers the [backpack positioning and release rules](../../design/mechanics/backpack-view.md#rules-and-states).
The following two-client checks are pending.

The [`trader-backpack` case](../../../tests/CasualtiesUnknownOnline.AcceptanceSuite/Cases/TraderBackpackCase.cs) records sound on both clients.
The host clicks the trader and then a carried bag using `iteminteract`. Expect one local click after the first action,
two in total after the second, and no clicks or trade menu on the member. Check the bag and bandage instance IDs,
the close button and the return to the docked ring. Crafting must stay closed in both trade views and open after trade.
At the layer floor, the visible local ring should be within one pixel of screen centre while the visible body's projection
is more than ten pixels off centre.

Separately, focus a teammate during trade in both host and member roles. Check hover, favourite and click against the
same docked slot. Release a local item over an empty slot, a wearable and the teammate's open bag. Expect an unavailable
cue, one denial per release and unchanged items on both clients. Check that the trader still accepts local items and
permitted teammate items when its target is in front. Switch focus and revoke access with a bag open. The previous
bag must close and the wearable buttons must match the displayed body.
