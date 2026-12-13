# Remote liquid transfer

- Priority: High
- Status: Review

## Design

See [docs/design/mechanics/remote-inventory-entries.md](../../design/mechanics/remote-inventory-entries.md).
Only the operator chooses quick transfer or an exact amount. The owner reports
both actual containers without pouring. The host settles both or neither.

## Verification

`RemoteLiquidTransferTests` cover the paired commit, stale answers, changing
custody and invalid stacks. In two live clients, swap host and guest roles
with opposite Shift states. Check that only the operator gets the picker,
quick transfer respects available space, and cancel or losing access spends
nothing. Check mixed liquids, a shared bag, weight, sound and reconnect.
