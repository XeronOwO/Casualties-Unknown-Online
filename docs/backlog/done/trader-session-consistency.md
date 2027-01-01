# Trader state

- Status: Done
- Priority: Critical
- Playtest 2027-01-01 · Cases 1, 2, 3, 4, 18, 20, 21, 22, 23

## Design

Audit the complete trading and hostility flow on both peers.

See [`docs/design/model/authority-and-judgement.md`](../../design/model/authority-and-judgement.md).

## Run sheet

Audit the whole trader interaction from first contact through switching merchants, simultaneous use, loss of access and reopening. Compare the native model, host decisions and each live view per trader and customer.

- [x] **1, 2, 18, 20** — At 100 reputation the bar can draw as empty instead of half full on the native 200-point scale. A new merchant can display 60 unspendable coins instead of a starting credit of zero earned through sales. Host sales can fix only the host display. Switching from a Dune trader to an Experiment can retain the previous portrait or species, reputation and credit. Establish which values are personal or shared and refresh them together.

- [x] **3, 4** — A guest panel can close unexpectedly. Isolate concurrent host actions. Sell painkillers for 14, buy juice for 14 and show zero immediately. An unaffordable purchase still triggers the native reputation penalty. Let the attempt reach that logic exactly once, without charging the buyer or transferring goods. Check the penalty and its visibility after reopening on both peers, including when the displayed balance is stale. Verify inventory, stock, credit and reputation after success and refusal, including stale responses.

- [x] **21, 22** — Check visible and audible feedback to threats. At reputation 11 reopening can undo a threat. Preserve the correct outcome and block both opening trade and completing purchases with a hostile trader on either side. Check already open panels and attempts after combat.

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

## Resolution and verification

Verified on `8c3f23563`, Release Acceptance with Casualties Craft, on two
isolated direct-IP clients. Both installs matched the deployed build.
The host owns credit, lifetime sales, stock, reputation and hostility
per trader. Only the purchasing customer receives the product. Resolve
registered item prefabs in the native inventory builder, keep a valid
selection across render gaps and replay replies on the trader's own talker.

- **1, 2, 18, 20, 23.** Both peers found 39 traders with 719 listings,
  including 54 add-on entries. Open the same Dune trader via native use.
  At a staged 100 reputation the bar was half full and credit zero on both
  peers. All 14 product rows including two add-on items matched. After
  the transactions below, the guest opened an Experiment with 22 products,
  zero credit and its own name and reputation. The host stayed on the Dune
  trader with seven credits and 106 reputation.
- **3.** Run the camera's late update and update without a render nomination
  while still in range. The previous build lost the panel at 3.62 units.
  Both valid panels stayed open at 4.37 units on this build, including
  during concurrent use. Leaving reach releases the panel. This reproduces
  a closure path. The original intermittent closure had no input trace.
- **4.** With a 14-credit juice offer, give painkillers via the trade
  control on the guest, then click buy. Both saw 14 then zero, lifetime
  14, and 13 products. Only the guest received one juice. Click an
  unaffordable quiver. Both saw 107 drop to 105 through reopen, unchanged
  stock and no quiver. A stale guest balance of 60 and a host refusal each
  cost two more points. Two host sales then showed 28 available and 42
  lifetime on both. A stale zero on the guest cost two points once
  without spending. At the corrected balance the same 21-credit purchase
  left seven, removed one listing and delivered one guest quiver.
- **21, 22.** With only the guest near the Experiment, click Threaten
  twice. Success and warning replies appeared. Both models went from
  118.24 to 35.47 to 10.64. Reopening preserved the value and disabled
  Threaten. Anger reached 100 and closed the panel. After combat neither
  peer could reopen or buy, and all 22 offers remained. A further guest
  threat at a fresh trader triggered a playing speech source at the
  talker and a host reply. Perceived audio quality was not assessed.

Neither live log recorded an inventory refresh failure or null reference.
The Release build had no warnings or errors. All 8,909 functional and
1,014 normative tests passed, as did the solution formatting check.
Track list geometry and final-row input in the [storefront ticket](../done/trader-shop-layout.md).

## Reopened during storefront verification

- [x] **23, bargaining.** On `165ad2b3d` the guest clicked Haggle and
  briefly saw 126.08 reputation. The host evaluated the same click at
  124.09, which replaced the guest's result. The guest runs the native
  roll and the host rolls again. Check disagreement in sign, the resulting
  line, skill award, prices and attempt count. Check Dune bite costs and
  credit too, including prosthetics, missing limbs and the lifetime cap.
  A shared change needs one outcome and the corresponding personal
  effects once, on the acting body. Check other similarly split actions.
  Preserve the settlement and hostility checks above.

### Interaction decision

One click has one shared outcome. The player keeps using the existing
buttons. The host rolls the price change and chooses the reaction.
The acting client alone receives the corresponding skill, mood, push
or bite once. A refusal has no bodily cost. A repeated request reuses
its receipt. Two different players can still act on the same merchant.
Keep the native eligibility tests and one-time rules. Choose a possible
bite site on the character's own body, preserving the prosthetic discount.
A delayed result must not affect a replacement character. Include
refused hugs and movement requests in this check because the existing
guest path also decides those locally before asking the host.

### Follow-up evidence

On Release Acceptance `75532fdbd` the host install and the guest copy
matched all 61 delivered files. Use two isolated direct-IP clients with
Casualties Craft and the Paradise preset. Open one Experiment merchant
on both and click the guest's native Haggle button through virtual input.

- Ten clicks produced ten decisions. Both displays moved from 104.005
  to 88.747 and agreed at each step. Three losses and four wins preceded
  three final attempts without a skill reward. Guest intelligence
  experience rose from 420 to 432.5, exactly four native awards of 3.125.
  Host experience stayed at 420. Neither button accepted an eleventh
  attempt. Both peers displayed all 16 correctly priced items.
- A temporary Milky refusal sent no request. At a staged reputation
  of 140, two guest hugs produced one bonus and one ordinary reply.
  Reputation reached 145 and the guest gained 2.5 mood once.
- At a Dune merchant the guest took one bite for eight credit and 22.20
  reputation. One limb bled. The host had no wound. Staging prosthetic
  eligibility for the selection yielded two more credit and 10.83
  reputation. With every site excluded or lifetime credit set to 60,
  another attempt left credit, reputation and muscle health intact
  apart from natural recovery. These probes changed eligibility flags
  only for the call. They do not exercise surgical installation.
- A move request at 65 left the merchant in place at 62. At 110 it
  moved from x 337 to 341.5 on both clients and ended at 109. The
  guest's move button disappeared. Reopening on the host showed the
  same ten offers, reputation, credit and lifetime total.
- Buy the seven-credit medication with ten available. Only the guest
  gained a bottle. Both showed three remaining, nine offers and 116
  reputation. A 25-credit cutter then cost two reputation on both,
  left the balance and stock unchanged and delivered no cutter.

The guest received 18 interaction receipts before the two purchases.
Both logs contained the expected Steam startup errors for isolated
direct IP and no trade exceptions. UI names and prices followed the
local language. The existing speech channel sends the selected line
verbatim, so the Chinese guest saw the English host's merchant dialogue.

Five regression cases failed before the change. Release built with
zero warnings and errors. The solution run passed 8,938 of 8,939
functional checks and 1,012 of 1,014 normative checks. Split the large
test class, shortened the coverage row and removed a redundant qualifier.
All three checks then passed in the 247 and 28 focused reruns. Solution
format verification passed. Simulated retries covered duplicate
requests and separate actors.
