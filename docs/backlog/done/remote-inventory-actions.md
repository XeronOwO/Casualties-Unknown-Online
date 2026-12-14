# Remote inventory actions

- Priority: High
- Status: Done

## Design

See [docs/design/mechanics/remote-inventory-entries.md](../../design/mechanics/remote-inventory-entries.md).
The operator chooses the action and amount. Each holder confirms their own items.
The host settles both items together for pours, ordinary combinations and battery insertion.
Shift transfers direct children in order through the receiving body's placement checks.

## Verification

`RemoteLiquidTransferTests` cover the paired commit, stale answers, changing
custody and invalid stacks. `coop-parity-20261214-g` on game `26666273`, CUO
`0.1.0+4e7b6e383bf48547840332e0df6a981a0584e078`, used 34.1 s shared setup.
`remote-liquid` passed in 15.0 s including 0.6 s setup. Host and guest logged 4/0 and 1/0
warnings/errors. With one bottle on each body and opposite Shift states, both operators
cancelled without spending, confirmed 125 mL and quick-poured the last 125 mL that fit.
The receiver held 437.5 mL water and 62.5 mL milk at weight 1.25. The source retained
187.5 mL water and 62.5 mL milk at weight 0.675. Each client's kernel matched the holders.
Only the operator saw the picker. Frames `host-048` and `guest-055` showed the tooltip
over the amount and a nameplate over the dial.

On game `26666273`, `coop-parity-20261214-i` with CUO `0.1.0+1464500e868f52be19f088481f1704d37c103479`
recorded two `waterpour` clips on each receiver and none on either operator. Both directions passed
in `coop-parity-20261214-j` with CUO `0.1.0+9ec21dd0e40609121d48b9bfeda1c7142ed59e04`.
Each client heard two pours, one per commit. Cancellation, revocation with 125 mL selected and
rejoin were silent. Revocation closed the picker and backpack without spending. The two bottles
kept their identities, contents, fill levels and weights after rejoin. The dial remained readable
in `guest-093`. The case took 65.8 s including 27.4 s setup after 37.2 s shared setup.
Host and guest logged 33/0 and 19/0 warnings/errors. Both inventory projections converged.
The guest log also showed four extra starting supplies after restoring one bottle.

`coop-parity-20261214-k` on game `26666273`, CUO `0.1.0+0beaead27b3b9a02d8413ebb9fa379f6f186ec2d`,
used 45.9 s shared setup. `starting-supplies` passed in 4.3 s including 0.8 s setup, both logs 0/0.
The guest had four native items in slots 1, 3, 4 and 5. `remote-liquid` passed in 71.7 s including
29.7 s setup, host 29/0 and guest 18/0. The guest's entire inventory before and after reconnect
was bottle `28922442112` in slot 0 with 187.5 mL water and 62.5 mL milk. Both clients retained
the same source and receiver.

`coop-parity-20261214-m` on game `26666273`, CUO `0.1.0+597fbaaa73ba77189304eefe8eb66e3702f56f8d`,
passed `remote-liquid` in 94.0 s including 31.8 s setup after 37.7 s shared setup. Host and guest
logged 33/0 and 23/0 warnings/errors. Each operated the two visible slots of the other's duffel
bag. Both bottles stayed in their original bag through cancellation, revocation, a manual 125 mL
pour and a quick 125 mL pour. The owner's live amounts, fill, weights and parent matched both
kernels. Each client heard one pour per commit and none on cancellation or revocation. The
cross-body cases also passed, including rejoin with only bottle `39468127474` in slot 0.

`coop-parity-20261214-r`, game `26666273`, CUO `0.1.0+27b2fefef028773bf7b6cb3f748b3e8d6e487351`,
used 43.9 s shared setup. `remote-liquid` passed in 112.2 s including 38.1 s setup, with host 35/0
and guest 27/0 warnings/errors. `remote-item-pair` failed in 27.0 s including 3.0 s setup, with
11/0 and 3/0. The guest combined two bandages and installed starred cell `64456357444` at 37.5%.
Both clients played one insertion sound. Both kernels then showed wrench `68751324740` carried
by the guest. The host refused the removal 125 ms before its character snapshot gained the wrench.

`coop-parity-20261214-s`, game `26666273`, CUO `0.1.0+ae8beb6cc5e4ea1e8e690465a0099f30454638bd`,
passed `remote-item-pair` in 65.8 s including 28.3 s setup after 39.8 s shared setup. Host and guest
logged 36/0 and 20/0 warnings/errors. Both roles merged 75% and 50% bandages into 25% and 100%
in place, installed a starred cell, used a newly acquired wrench and reinserted the new cell.
Each client heard one combine and three battery sounds per direction. Guest flashlight `41466637984`
kept its 37.5% starred cell after rejoin with no loose copy and no replayed sound.

`coop-parity-20261214-u` on the same game and CUO build passed `remote-container-transfer`
in 22.2 s including 0.8 s setup after 46.3 s shared setup. Host and guest logged 7/0 and 4/0
warnings/errors. In both directions two full bandages moved into an empty duffel. A duffel
holding four accepted only the first, then refused the remaining one on the next release.
Both bags stayed in their original slots. Both kernels and the native child lists agreed on
each ID and parent. Only the receiver heard a backpack sound, once per successful release.
Neither side heard it when full. `remote-backpack-refresh` checks that the first item
entering an open empty bag animates once.

### Trade and layer edges

`GiveGestureModeTests` covers the [backpack positioning and release rules](../../design/mechanics/backpack-view.md#rules-and-states).
`coop-parity-20261214-a` used two offline sandboxes on game `26666273`, CUO `0.1.0+7fc2230700440ae567bb4b62e41465e371b171a2` with 45.5 s shared setup. Times include case setup. Log counts are warnings/errors.

| Case | Host and guest observations | Time and logs |
| --- | --- | --- |
| [`trader-backpack`](../../../tests/CasualtiesUnknownOnline.AcceptanceSuite/Cases/TraderBackpackCase.cs) PASS | One host click on trade, two total after opening bag `1455993913345` with bandage `1460288880641`. Guest saw no trade and heard zero clicks. Native close restored the docked ring. Crafting opened only after leaving trade. Floor ring offset was 0 px with the body 323.64 px off centre. | 12.3 s, setup 1.0 s. Host 89/0, guest 5/0. |
| `remote-backpack-refresh` PASS | The open guest view grew from zero to three entries. Removing middle item `3680786972673` left two adjacent slots. Reordering swapped the surviving IDs. | 17.7 s, setup 0.8 s. Host 0/0, guest 4/0. |

Both directions of [nested bag navigation](../../design/items/container.md#top-edge-reachability) passed in `coop-parity-20261214-b`.

`coop-parity-20261215-g`, game `26666273`, CUO `0.1.0+d542e2148a0b78716fe2b9e5df5eb02e64e73233`, used 43.9 s shared setup.
[`remote-trade`](../../../tests/CasualtiesUnknownOnline.AcceptanceSuite/Cases/RemoteTradeCase.cs) passed in 49.5 s
including 0.9 s setup, host 6/0 and guest 3/0 warnings/errors. Each operator hovered, starred and opened the same
docked bag. The owner's star and swatch stayed unchanged. Empty slot, earmuffs and bag contents each showed the
unavailable cue, played one denial and kept both inventories unchanged. Revoking access closed the bag and restored
the viewer's wearable buttons while trade stayed open. Both clients confirmed shared credit 10, 20, 30 and 40
after each operator sold a teammate's bandage and then their own.

### Liquid amounts on hover

`coop-parity-20261215-z` used game `27388784`, CUO `0.1.0+c50131312f0416743728483814e337c042cc3e6a`
and 27.4 s shared setup. `remote-liquid` passed in 78.4 s including 22.8 s setup. Host and guest
logged 28 and 17 warnings respectively and zero errors. Both players took turns viewing a bottle
in the other's hand. Reading each active slot through `InvButton.GetItem()` and the native hover
formatter gave `26/500mL Clean water (17mL), Milk (7mL)` on both clients. `PlayerCamera.cs:1270-1300`
rounds the 25.7 mL total and floors the 17.9 and 7.8 mL components. Stored amounts stayed unchanged.
The same run covered cancellation, revoked access, manual and Shift pours, and reconnect.
