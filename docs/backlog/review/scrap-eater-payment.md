# Scrap eater payment

- Priority: High
- Status: Review

## Design

The old one-shot `ScrapEaterProgress` reported a truncated local percentage.
Even a payment of 1 followed by 0.5 could miss the native target of 1.5.
The rule in [docs/design/mechanics/world-interaction.md](../../design/mechanics/world-interaction.md) now
requires one committed batch for the exact scrap item and cumulative amount.
Older saves can supply only their recorded percentage, and only where the
machine is unambiguous. Lost precision cannot be recovered.

## Verification

`ScrapPaymentTests` covers both payment orders, replayed item IDs, competing
finishers, invalid senders' items, carried containers, separate machines,
kernel batch replay and partial progress through an archive and checkpoint.
Runtime-created machines follow the session checkpoint only. Continue restores
generated mounts and keeps the spent items consumed in both cases.
See [sync coverage E2](../../evidence/sync-coverage-matrix.md).

Still needs a two-client game check. Have the guest pay 1 from a bag and the
host pay 0.5, then swap roles. Compare the two paid IDs, the gauge and nearby
reinforced doors on both sides. Expect no sound on partial payment, one beep
on completion and none on rejoin or Continue. Save after the first payment and
finish after loading. Race two pieces for the last 0.5: only one should leave
its owner's inventory. A second machine in the same cell must stay unchanged.
