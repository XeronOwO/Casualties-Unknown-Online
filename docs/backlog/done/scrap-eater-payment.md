# Scrap eater payment

- Priority: High
- Status: Done

## Design

`ScrapEaterProgress` names the carried item and the machine's original mount
or full runtime creation key. The host spends the item and adds its entire
condition in one batch. A payment of 1 followed by 0.5 reaches 1.5 in either
order. Only the gauge rounds to a percentage.

The rules in [docs/design/mechanics/world-interaction.md](../../design/mechanics/world-interaction.md)
require a positive, finite cumulative amount on the machine's state row.
Neither a cell nor a one-shot consumption identifies a payment. Continue
reports invalid rows individually and keeps valid mounts in the same cell.

## Verification

`ScrapPaymentTests` covers both payment orders, replayed item IDs, competing
finishers, invalid senders' items, carried containers, separate machines,
kernel batch replay, malformed rows and partial progress through an archive and checkpoint.
Runtime-created machines follow the session checkpoint only. Continue restores
generated mounts and keeps the spent items consumed in both cases.
See [sync coverage E2](../../evidence/sync-coverage-matrix.md).

`coop-parity-20261214-d` on game `26666273`, CUO `0.1.0+1f7390742476c80ec89b49fd044abe4837ba9d4c`,
used 41.3 s shared setup. `scrap-eater` took 21.7 s including 3.0 s setup.
Host and guest recorded 5/0 and 0/0 warnings/errors. Both clients saw 67% then 100%, two spent IDs,
the door opening and no change at the second machine. The sound check failed because it recorded
both calls in the native string-to-clip chain. The recorder now measures the clip dispatch.

`coop-parity-20261214-e` on game `26666273`, CUO `0.1.0+27cc630ead251f857d638f79ea96999275e036da`,
used 40.9 s shared setup. `scrap-eater` passed in 10.3 s including 2.7 s setup.
Host and guest recorded 6/0 and 2/0 warnings/errors. In both orders the first payment came
from a bag. Both saw 67% or 33% then 100%, two spent IDs, no remaining objects, one beep
at completion and only the intended machine and door open. `overlay-sound` passed in 15.2 s
including 8.2 s setup with 0/0 on both. `eat-sound` passed in 7.5 s including 0.8 s setup
with 1/0 on the host and 0/0 on the guest.

`coop-parity-20261214-f` on game `26666273`, CUO `0.1.0+8e421cf776c00232f5bc364b8496341b9f9a0f2f`,
used 46.5 s shared setup. `scrap-eater` passed in 84.4 s including 45.6 s setup.
Host and guest recorded 47/0 and 25/0 warnings/errors. Rejoining at 67% preserved one spent
ID and a closed door. The host completed the payment. On the second machine, rejoining at
100% preserved both spent IDs and the open door. Neither rejoin replayed the beep or affected
the adjacent machine in the same cell.

`coop-parity-20261214-n`, game `26666273`, CUO `0.1.0+597fbaaa73ba77189304eefe8eb66e3702f56f8d`,
used 37.7 s shared setup. `scrap-eater` passed in 89.7 s including 48.6 s setup, host 27/0 and
guest 29/0 warnings/errors. With 1800 ms outbound latency on the host both operators saw 0.5
remaining. The host spent `1649267441665` and the guest still held `59726664154`. Both saw
100%, two spent IDs, one beep, an open door and an unchanged adjacent machine.

`machine-continue` passed in `coop-parity-20261215-h` on game `26666273`, CUO
`0.1.0+d542e2148a0b78716fe2b9e5df5eb02e64e73233`. Shared setup took 51.1 s. The case took
80.3 s including 25.2 s setup, host 45/0 and guest 78/0 warnings/errors. Both restored the
generated machine at `(199,456)` with one spent ID, 67%, a closed door and no beep. The guest
paid 0.5 more. Both sides reported two spent IDs, 100%, the same door open and one beep each.
