# Trader state

- Status: In progress
- Priority: Critical
- Playtest 2027-01-01 · Cases 1, 2, 3, 4, 18, 20, 21, 22, 23

## Design

Audit the complete trading and hostility flow on both peers.

See [`docs/design/model/authority-and-judgement.md`](../../design/model/authority-and-judgement.md).

## Run sheet

Audit the whole trader interaction from first contact through switching merchants, simultaneous use, loss of access and reopening. Compare the native model, host decisions and each live view per trader and customer.

- [ ] **1, 2, 18, 20** — At 100 reputation the bar can draw as empty instead of half full on the native 200-point scale. A new merchant can display 60 unspendable coins instead of a starting credit of zero earned through sales. Host sales can fix only the host display. Switching from a Dune trader to an Experiment can retain the previous portrait or species, reputation and credit. Establish which values are personal or shared and refresh them together.

- [ ] **3, 4** — A guest panel can close unexpectedly. Isolate concurrent host actions. Sell painkillers for 14, buy juice for 14 and show zero immediately. An unaffordable purchase still triggers the native reputation penalty. Let the attempt reach that logic exactly once, without charging the buyer or transferring goods. Check the penalty and its visibility after reopening on both peers, including when the displayed balance is stale. Verify inventory, stock, credit and reputation after success and refusal, including stale responses.

- [ ] **21, 22** — Check visible and audible feedback to threats. At reputation 11 reopening can undo a threat. Preserve the correct outcome and block both opening trade and completing purchases with a hostile trader on either side. Check already open panels and attempts after combat.

## Initial evidence

On the playtest build, the host accepted both the painkiller hand-in and
the subsequent purchase of juice at 14. Both logs contain inventory
refresh exceptions. The next displayed balance cannot establish whether
a purchase settled.

On `252c788a8` with the content add-on, both clients had the same 700
listings across 36 traders. Native resource lookup missed 77 mod entries.
Using a trader whose first item was a quiver reproduced the exact refresh
failure at offset `0x0019b` on both clients. The product row still had
its placeholder fruit, 12.5u weight and empty cost. Credit was zero while
the label showed 60, and the bar was empty at 100. The failed refresh
precedes the native update of totals, identity and scroll extent.

Keep the open panel tied to the chosen merchant while in reach. Refresh
that merchant in place after a shared change. Releasing the panel,
leaving range or losing access ends that interaction. A second customer
cannot choose the first customer's merchant or close a valid panel.
