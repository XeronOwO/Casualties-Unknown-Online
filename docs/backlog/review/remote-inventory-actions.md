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
