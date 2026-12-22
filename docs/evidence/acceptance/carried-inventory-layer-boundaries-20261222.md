# Acceptance record — Carried inventory across layer boundaries

- Ticket — [`direct-custody.md`](../../backlog/in-progress/direct-custody.md).
- Run — 2026-12-22 22:48:48–22:51:56 UTC, fresh isolated local IP-direct host and guest.
- Game build — `27388784`.
- Deployed plugin — `0.1.0+2e5745d3012b2a6db255423316093e45644bccce`.
- Enclosing case — `layer-arrival` **failed** at the layer-10 body-clearance assertion. The custody checks below completed before that assertion.

| Check | Verdict | Reading |
|---|---|---|
| Complete guest inventory on both clients | **pass** | At all 12 checkpoints, the guest read four distinct nonzero item IDs. The host's four root custody rows had the exact same ID set. |
| Current owner | **pass** | All four root rows were assigned to the guest at every checkpoint. |
| Marked water bottle through layer changes | **pass** | The marked instance `18664923935` remained in the guest inventory and kept its identity at all 12 checkpoints. |
| Returning guest character | **pass, limited** | The same character and four-item inventory returned after the depth-1 and depth-2 member re-entries. A different character and Continue remain untested here. |
| Container descendants | **not exercised** | The staged inventory contained no nested items. |

The checkpoints were before the first transition, after the depth-1 transition,
after each of the depth-1 and depth-2 member re-entries, after the depth-2
transition, and after native transitions into GUI layers 4 through 10. The local
inventory and host custody rows were read at each point. This establishes the
tested full-set equality on one local pair and seed. It does not establish the
different-character hand-over or Continue outcome.

The enclosing case ended after 184.3 seconds with 1,032 host and 1,288 guest
case warnings and zero case errors on either client. Its separate layer-10
failure is recorded in the [journey acceptance record](native-skiplayer-layer10-20261222-e.md)
and does not change the completed custody readings.

Raw report and client logs remain in the ignored local directory
`.acceptance/direct-custody-complete-set-final-20261222-2248/`.
