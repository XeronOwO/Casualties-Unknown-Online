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
`coop-parity-20261214-a` used two offline sandboxes on game `26666273`, CUO `0.1.0+7fc2230700440ae567bb4b62e41465e371b171a2` with 45.5 s shared setup. Times include case setup. Log counts are warnings/errors.

| Case | Host and guest observations | Time and logs |
| --- | --- | --- |
| [`trader-backpack`](../../../tests/CasualtiesUnknownOnline.AcceptanceSuite/Cases/TraderBackpackCase.cs) PASS | One host click on trade, two total after opening bag `1455993913345` with bandage `1460288880641`. Guest saw no trade and heard zero clicks. Native close restored the docked ring. Crafting opened only after leaving trade. Floor ring offset was 0 px with the body 323.64 px off centre. | 12.3 s, setup 1.0 s. Host 89/0, guest 5/0. |
| `remote-backpack-refresh` PASS | The open guest view grew from zero to three entries. Removing middle item `3680786972673` left two adjacent slots. Reordering swapped the surviving IDs. | 17.7 s, setup 0.8 s. Host 0/0, guest 4/0. |

Both directions of [nested bag navigation](../../design/items/container.md#top-edge-reachability) passed in `coop-parity-20261214-b`.

Separately, focus a teammate during trade in both host and member roles. Check hover, favourite and click against the
same docked slot. Release a local item over an empty slot, a wearable and the teammate's open bag. Expect an unavailable
cue, one denial per release and unchanged items on both clients. Check that the trader still accepts local items and
permitted teammate items when its target is in front. Switch focus and revoke access with a bag open. The previous
bag must close and the wearable buttons must match the displayed body.
