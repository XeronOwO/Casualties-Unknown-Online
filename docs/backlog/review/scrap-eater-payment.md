# Scrap eater payment

- Priority: High
- Status: Review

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

Still needs a two-client game check. Have the guest pay 1 from a bag and the
host pay 0.5, then swap roles. Compare the two paid IDs, the gauge and nearby
reinforced doors on both sides. Expect no sound on partial payment, one beep
on completion and none on rejoin or Continue. Save after the first payment and
finish after loading. Race two pieces for the last 0.5: only one should leave
its owner's inventory. A second machine in the same cell must stay unchanged.
