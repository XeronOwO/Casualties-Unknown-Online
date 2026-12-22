# Acceptance record — Native `skiplayer` brings both clients to layer 10

- Ticket: [`direct-journey.md`](../../backlog/in-progress/direct-journey.md), report 18 — the initial run is retained below, followed by a clean mixed-character clearance run that passes on its tested seed.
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

This first local paired run did not reproduce the reported host/guest layer-10 divergence. Both players were standing at the same coordinate and saw identical terrain. The adapter's supported-entrance search failed on both clients and fell back to native placement, so this run alone does not establish the selected entrance or body clearance. The harness invokes the native command method directly and does not simulate typing it into the window. Its warning counts include transient item-custody and peer-reconnect messages. A later clean mixed-character run is recorded below.

## Clean mixed-character clearance follow-up (2026-12-22)

- Batch: `continuation-layer10-character-clearance-20261222-l`, case `layer-arrival-character-clearance`.
- Commit and deployed artifact: `049f7475592e73258cab471a0cb9bd3632beb023`, artifact `0.1.0+049f7475592e73258cab471a0cb9bd3632beb023`, game build `27388784`.
- Run: 2026-12-22 11:53:56–11:56:01 UTC, fresh local host and sandbox guest, isolated new run and saves. Both clients logged `Game Adapter patches installed and verified (366 targets)`.
- Verdict: 1 passed, 0 failed. The case took 119.6 seconds. Host warnings/errors were 1,026/0 and guest warnings/errors were 1,029/0. Logs outside the case windows were 0/0 on both clients.
- Character and layer readings: native host selection retained Dune (`charType=2`) and native guest confirmation retained Milky (`charType=1`). Both reached `biomeDepth=9` with generation complete, standing, alive and in-world bodies. Both displayed `Layer 10 — WHERE WE MUST REACH` in captured frames `host-064.png` and `guest-064.png`.
- Entrance and clearance: `LayerArrival` logged a supported landing at `(3.00, 497.72)` for Dune and `(3.00, 497.25)` for Milky. These positions match the local-body readings `(3, 497.72049)` and `(3, 497.245483)`. The adapter finds a clear-to-solid boundary from the top of the layer, then searches within 12 columns around that entrance. Both live-body clearance probes reported `ground=true, blocked=false`; the Y difference was about `0.475`, within the case's `0.5` tolerance. At GUI layer 9 (`biomeDepth=8`), both clients still logged a native-placement fallback. The tested GUI layer 10 (`biomeDepth=9`) found a supported landing on both clients.
- Generation: both 1024×1024 world probes produced the same fingerprint, ending `total 8193833123D6CFA7`.
- Warning detail: the guest emitted three finite `[LayerMod] Local draw ... differs from committed draw ...` warnings while receiving host-authoritative choices at earlier layers. Each was followed by a `picked` entry equal to the host's committed draw. These are retained as diagnostic warnings. They are separate from a persistent baseline-divergence storm. Most remaining warnings were Unity Sprite Tiling messages.
- Raw artifacts: ignored directory `.acceptance/continuation-layer10-character-clearance-20261222-l/`, especially `report/report.md`, `report/timeline.txt`, `frames/host-064.png` and `frames/guest-064.png`. The host and guest logs were inspected separately at their own installed BepInEx log roots.

This establishes the tested layer-10 arrival and live-body clearance for one local fresh-world seed with the mixed Dune/Milky pair. The native `skiplayer` method was invoked directly by the acceptance driver, not typed through an active console window. Different seeds and remote-network play remain unverified. Reports 19–22, story dialogue and ending behavior are outside this case.

This record does not cover story dialogue, researcher escape state, mixed-chip endings, or story-scene waits. Reports 19–22 remain open.

## Additional clean-seed repeat — layer-10 clearance failure (2026-12-22)

- Run — 2026-12-22 22:48:48–22:51:56 UTC, fresh isolated local IP-direct host and guest.
- Deployed plugin — `0.1.0+2e5745d3012b2a6db255423316093e45644bccce`, game build `27388784`.
- Enclosing case — `layer-arrival` **failed** after 184.3 seconds. Host and guest each had 0 case errors. The case contained 1,032 host and 1,288 guest warnings.

At GUI layer 10, both clearance probes read `ground=true` and `blocked=true`.
The host body was at `(-0.729515612, 474.615448)` and the guest body at
`(-0.729515612, 474.615417)`. Both clients logged that the supported-entrance
search found no candidate at biome depth 9 and retained native placement. The
same seed also produced no-candidate fallbacks at biome depth 2. The fixture
stopped at the layer-10 clearance assertion, before its final terrain
fingerprint comparison.

This additional seed disproves a general pass claim for layer-10 clearance.
It does not yet establish why the supported-entrance search failed, whether a
safe candidate existed beyond the current search area, or whether the native
fallback caused the observed overlap. The earlier mixed-character seed still
passes its measured clearance checks. Keep report 18 open while diagnosing
both outcomes. Raw logs and timeline are retained in the ignored local run
directory `.acceptance/direct-custody-complete-set-final-20261222-2248/`.
