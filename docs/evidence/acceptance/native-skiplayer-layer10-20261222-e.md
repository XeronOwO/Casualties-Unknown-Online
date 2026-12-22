# Acceptance record — Native `skiplayer` brings both clients to layer 10

- Ticket: [`direct-journey.md`](../../backlog/in-progress/direct-journey.md), report 18 — paired layer arrival passed, while explicit body-to-block clearance remains a residual.
- Batch: `20261222-e`, focused `layer-arrival` case.
- Commit: `97462fb4c3b85bf84e178f2189f3f230efa36c70`.
- Deployed artifact: `0.1.0+97462fb4c3b85bf84e178f2189f3f230efa36c70`, game build `27388784`.
- Run: 2026-12-22 17:24:52–17:28:08 local, one host and one guest, fresh isolated world and saves.
- Verdict: `layer-arrival` passed in 162.6 seconds with 1 passed and 0 failed. The case windows contained 1,031 host warnings and 1,287 guest warnings, with 0 errors on either client. Most were repeated Unity Sprite Tiling warnings (1,024 host and 1,280 guest). Both clients also logged `[LayerArrival] No supported entrance at depth 9; retaining native placement.`
- Raw artifacts: the ignored local directory `.acceptance/continuation-layer10-native-20261222-e/`, especially `report/report.md`, `report/timeline.txt`, `frames/host-106.png` and `frames/guest-106.png`.

## Acceptance plan and readings

| Row | Class | Verdict | Reading |
|---|---|---|---|
| Native command reaches each target layer | machine | **pass** | Starting at `biomeDepth=2`, the host called the native `ConsoleScript.ExecuteCommand("skiplayer")` route seven times. Each call reported the expected next layer, and both clients completed generation before the following call. The CUO panels were closed for this sequence. |
| Both clients finish layer 10 together | machine | **pass** | Both probes read `biomeDepth=9`, `worldExists=true`, and `generating=false`, `regenerating=false`. |
| Bodies share the same landing coordinate | machine | **pass** | Both local bodies read `positionX=0`, `positionY=504.615`, `standing=true`, `alive=true`, and `inWorld=true`. The game adapter did not select a supported entrance and retained each native placement. |
| Both clients generate the same layer | machine | **pass** | Both full-world probes reported the same 1024×1024 fingerprint, ending `total F11E95D45B5A75EF`. |
| Each view identifies the destination layer | visual | **pass** | The final host and guest frames both display `Layer 10 — WHERE WE MUST REACH`. |

This local paired run did not reproduce the reported host/guest layer-10 divergence. Both players were standing at the same coordinate and saw identical terrain. However, the adapter's supported-entrance search failed on both clients and fell back to native placement. The case therefore verifies the observed paired arrival but does not establish that the adapter found a supported location or that each full body collider cleared every solid block. The harness invokes the native command method directly and does not simulate typing it into the window. This single local world does not establish behavior across remote networks or world seeds. The remaining warnings included transient item-custody and peer-reconnect messages during the fixture. The raw report lists them, so this run should not be summarized as warning-free.

This record does not cover story dialogue, researcher escape state, mixed-chip endings, or story-scene waits. Reports 19–22 remain open.
