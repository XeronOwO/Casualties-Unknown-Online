# Battery charger slots

- Priority: High
- Status: Review

## Design

`BatteryRecharger.OnUse` in 1.0.2 inserts the held battery into the first free
target. Reporting only the first MP3 gift omitted both item-to-joint bindings.
The host must admit the exact carried battery before any client releases it.

`BatteryChargerAuthority.TryInsert` validates the item and allocates the slot.
On first use, `CarriedInventoryReporter` registers a missing hand item before
the intent. The host still requires the matching owner and revision.
`EntityEventMsg` tags 11 and 12 identify the battery and its observed revision.
`WireItemLocation` tags 7 and 8 identify the station and slot in the committed
move, checkpoint and mid-layer save. The first move also consumes the gift
and spawns a battery-free MP3 with a host-assigned ID. The inserter attempts
native pickup once. A missed batch leaves the same item in the world.
See [docs/design/mechanics/item-use.md](../../design/mechanics/item-use.md) and
[sync coverage E2](../../evidence/sync-coverage-matrix.md).

## Verification

`coop-parity-20261214-d` on game `26666273`, CUO `0.1.0+1f7390742476c80ec89b49fd044abe4837ba9d4c`,
used 41.3 s shared setup. `battery-charger` failed in 22.1 s including 3.5 s setup.
Host and guest recorded 4/0 and 0/0 warnings/errors. The guest picked up and used the battery in
one frame. Both clients retained it in the guest's hand with empty sockets. The host received
the insert after spawn and pickup had advanced the item to revision 2. `BatteryChargerTests`
exercises the matching pickup acknowledgement and a hand or layer change before it arrives.

`coop-parity-20261214-e` on game `26666273`, CUO `0.1.0+27cc630ead251f857d638f79ea96999275e036da`,
used 40.9 s shared setup. `battery-charger` failed in 23.2 s including 2.8 s setup.
Host and guest recorded 13/0 and 0/0 warnings/errors. Both saw the guest insert ID `45391170616`,
one sound and one empty MP3. Only the guest kept the battery attached. The host re-placed the
world copy just before its queued pickup deletion ran. `RemoteItemSceneOps.KillRemoteItem` now
retires the IDs of the whole subtree immediately. Only object destruction waits for native Start.

Check `BatteryChargerTests` and the native field contracts. Two-client evidence
is still needed: insert depleted batteries as guest then host, compare both
instance IDs, joint anchors and increasing charge, and try a third battery.
Take the first out, rejoin and Continue. Only slot 1 should remain attached.
Race for the last slot and verify the loser keeps its battery. Count exactly
one MP3 for the first inserter and no new gifts or insert sounds on restore.
Repeat with a full inventory and with the inserter disconnected before pickup:
the same MP3 should remain on the ground. Also move the submitted battery to
a bag before the commit arrives and check that the joint uses the same item.
