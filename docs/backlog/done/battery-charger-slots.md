# Battery charger slots

- Priority: High
- Status: Done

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

`coop-parity-20261214-f` on game `26666273`, CUO `0.1.0+8e421cf776c00232f5bc364b8496341b9f9a0f2f`,
used 46.5 s shared setup. `battery-charger` passed in 56.3 s including 25.7 s setup.
Host and guest recorded 25/0 and 42/0 warnings/errors. Both attached guest battery `60736906653`
and host battery `1447403978753` at the correct anchors and saw both charges increase. The host
kept the third battery. Taking the first left the second in slot 1. After rejoin both saw that
slot full, the same first battery and empty MP3 `1443109011457` carried by the returning guest,
and no repeated sounds or gifts. `item-restings` passed in 6.9 s including 0.8 s setup with
0/0 on both. `give-container-sound` passed in 9.9 s including 2.2 s setup with 4/0 and 0/0.

`coop-parity-20261214-n`, game `26666273`, CUO `0.1.0+597fbaaa73ba77189304eefe8eb66e3702f56f8d`,
used 37.7 s shared setup. `battery-charger` failed in 58.5 s including 21.1 s setup, host 26/0 and
guest 40/0 warnings/errors. With 1800 ms outbound latency on the host, both saw one free socket.
Only `1640677507073` attached and the guest kept `26747654108`. On rejoin the guest's last gift
replay preceded station creation by 33 ms. Both clients saw one MP3, no replayed sound and only
slot 1 occupied, but the guest's native `firstTime` was true.

`coop-parity-20261214-o`, game `26666273`, CUO `0.1.0+aeae8bcce1cf6139f1adcd69c02ede3721d7a220`,
used 33.3 s shared setup. `battery-charger` passed in 45.0 s including 19.4 s setup. Host and guest
recorded 21/0 and 48/0 warnings/errors. The guest retained battery `27557098241` in the race.
On rejoin the last replay preceded station creation by 25 ms. Both clients saw `firstTime=false`,
only battery `1524713390081` in slot 1, one empty MP3 `1520418422785` carried by the guest and no
replayed sound. Reinserting `1529008357377` produced one sound on each client. Both agreed on
the two joints and the same single MP3.

In `coop-parity-20261214-v`, game `26666273`, CUO `0.1.0+3c2c66d122b5c5d27fc4231478eaf352af5d0ce5`,
`battery-charger-gift` failed in 50.1 s including 24.0 s setup after 45.8 s shared setup. Host and guest logged
6/0 and 43/0 warnings/errors. The guest left before receiving the insertion. MP3 `1468878815233` stayed
on the ground with no replayed sound. The guest restored battery `25304189178` from a stale character report
as well as the world checkpoint. Its scene showed 24.5% while the host showed 100%. The second setup
could not place the submitted battery in the selected wearable.

`coop-parity-20261214-w`, game `26666273`, CUO `0.1.0+1c8bcf247e2861b394c36f7ae965261ff3023faf`,
used 42.3 s shared setup. `battery-charger-gift` failed in 61.5 s including 23.8 s setup. Host and guest
logged 16/0 and 53/0 warnings/errors. After rejoin both saw just one battery `24063386158` at 100%,
one empty MP3 `1516123455489` on the ground and no sound. On the second machine the guest stowed
`29777111562` after host insertion but before receipt. The delayed container report detached it.
Both clients recorded a contained item with no scene instance and heard two sounds.

`coop-parity-20261215-b`, game `26666273`, CUO `0.1.0+a57b50f8eadf1dc4174b5af44b81e6f1112fd26b`,
used 42.4 s shared setup. `battery-charger` passed in 52.8 s including 23.0 s setup with 25/0 and
41/0 host and guest warnings/errors. `battery-charger-gift` passed in 52.8 s including 24.4 s setup
with 17/0 and 50/0. The stations at x=2.125 and 2.375 used distinct sockets and gifts. On rejoin
each client saw one copy of `49253232693` at 100%, one empty MP3 on the ground and no sound.
Stowing `52885135719` during the delay left one copy on the joint and one empty MP3 in hand.
Dropping `61475070311` and filling every slot during the delay left one copy on the joint and
one empty MP3 on the ground. Both delayed insertions played once per client.

`machine-continue` passed in `coop-parity-20261215-h` on game `26666273`, CUO
`0.1.0+d542e2148a0b78716fe2b9e5df5eb02e64e73233`. Shared setup took 51.1 s. The case took
80.3 s including 25.2 s setup, host 45/0 and guest 78/0 warnings/errors. At a generated medical
building both clients restored slot 0 empty and exactly one copy of `32123868549` on the joint
in slot 1. Both reported committed charge 0.9203, the same MP3 `3255585210369`, a spent gift
and zero insertion sounds after Continue.

## Steam build 27388784

On 2026-12-15 the guest received charge corrections before the station existed during generation.
The adapter keeps the committed kernel charge available to the joint at attachment. Per-frame custody
checks wait for a live world and sample the owners whose bodies belong in that scene once per second.

`coop-parity-20261215-ag` used `0.1.0+4a682f591a17d529aa274176b54abc63e9224e24` on two boxed IP clients.
All four cases passed in 253.9 s including 28.0 s shared setup. The last columns count warnings/errors.

| Case | Total / setup | Host | Guest |
| --- | --- | --- | --- |
| `battery-charger` | 40.8 / 17.1 s | 9/0 | 6/0 |
| `battery-charger-gift` | 46.3 / 19.7 s | 24/0 | 11/0 |
| `scrap-eater` | 81.5 / 39.9 s | 18/0 | 19/0 |
| `machine-continue` | 54.9 / 17.1 s | 11/0 | 13/0 |

After Continue, both clients had slot 0 empty, battery `162797049174` in slot 1, one MP3 `3070901616641`
and a spent gift. The guest still logged one missing battery correction at 04:52:25.500. The object
appeared 145 ms later and the next correction applied at 04:52:25.660. The guest reported zero custody
mismatches by 04:52:26.733. Both clients showed the partially paid door at 67%.
