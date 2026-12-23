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

## Replaying the blocked entrance on Continue (2026-12-23)

Build `0.1.0+cd571a09215c3ddb7553a9094eec4a0ad8f575cd`, game build
`27388784`, loaded 366 verified patches on each isolated IP-direct client.
The host continued a copy of the failed run's layer-end snapshot, world
`w-20261222-93d8`, revision 5678, depth 9. Its SHA-256 was
`1F4367625772753C7AE1860968AE7612F053A8E842831ECDFD94FC8E1E02A8B9`.
The guest dismissed the native content warning with a virtual pointer and
resumed its saved character. Both clients reported run 2 in the world.

The original layer transition and both restored clients logged generation
state `1B5A616FE140ADA4C036559B52B42AEF`. They also agreed on the states
immediately before and after `FinishWorldGeneration`,
`1CA10B489539448D7A7954AC9940A9CC` and `59869436300A1B9F042DC1CCCD611B17`.
Both restored 1024×1024 terrain fingerprints ended in `DB680AD464431277`.

| Reading | Host | Guest |
| --- | --- | --- |
| Standing Experiment body | (−0.632234, 474.615448) | (−0.729516, 474.615448) |
| Ground / standing-box overlap | true / true | true / true |
| First clear-to-solid boundary | 479 | 479 |
| Probe samples / surface hits / clear centers | 130 / 27 / 3 | 130 / 27 / 3 |
| First supported candidate after generation | x 4, row 476, feet 473.000519 | x 4, row 476, feet 473.000519 |

**Clearance failed on both clients.** The candidate was eight steps away,
inside the twelve-step search. The host queued a character restore with no
saved position. Neither client logged a `LayerArrival` search on Continue.
`WorldGenPatchAdapter.OnWorldGenerated` skips placement for a pending
character restore. This explains the absent search on Continue. The original
fresh transition logged a search with no candidate and needs a separate test
at generation time. Replaying the preceding layer and calling `skiplayer`
alone drew a different map with fingerprint `8A562C07521FC773`.

From 09:44:09 through 09:45:14 local, the complete timestamped logs had
259 host and 257 guest warnings, with zero errors. Each included 256 Unity
Sprite Tiling warnings and one example-item warning. The host also reported
dropping the layer-end world-item set and four temporary carried-item
mismatches during guest entry. The next custody reading returned to zero
in 0.999 seconds. The local evidence directory
`.acceptance/layer-landing-replay-20261223-e/` holds both logs, readings and
full-window frames. The original save remained untouched.

## Fixed-seed generation replay after clearance correction (2026-12-23)

- Build `0.1.0+df60b63952416333dffe3cf47337315ddbfbf7fd`, game build
  `27388784`, with 366 verified Game Adapter patches on both clients.
- The focused `layer-arrival-replay` fixture applied the failed generation
  baseline `1B5A616FE140ADA4C036559B52B42AEF` at layer 10 and observed the
  real `LayerLanding.Find` callback on the host and guest. The fixture was run
  twice in separate fresh local IP-direct pairs and isolated save roots.
- Both runs passed. The first ran 2026-12-23 02:48:43–02:50:41 UTC and its
  case took 113.4 seconds. The repeat ran 03:01:16–03:03:29 UTC and took
  126.7 seconds. Case-window warnings/errors were host 1,026/0 and guest
  1,032/0 in the first run, then host 1,027/0 and guest 1,032/0 in the repeat.
  Each report records zero warnings or errors outside the case windows.
- Both native mixed-character selections remained Dune (`charType=2`) on the
  host and Milky (`charType=1`) on the guest. Each real generation callback
  found the same entrance at `(x=4, row=476)`, eight steps from the boundary,
  with both side-support checks present. The tracked floor readings were
  `473.000488` during the callback and `473.000519` after settling. At both
  values the corrected standing-box query was clear. Both live bodies reached
  `x=4`, stood at their character-specific heights (about `475.715` and
  `475.240`), and reported `ground=true, blocked=false`.
- Both clients produced the same 1024×1024 terrain fingerprint ending
  `DB680AD464431277` in both runs. The layer-10 title and each character were
  visible in the paired frames.
- Raw reports, timelines and frames are in `.acceptance/layer10-regression-20261223-i/`
  and `.acceptance/layer10-regression-20261223-j/`. Each run captured 108 or
  111 client frames. The replay covers the fresh layer transition. It does
  not include a live Continue from a positionless layer-end character restore.

This verifies the reported failed seed's fresh-generation path twice with the
corrected clearance. At the time of these two runs, the separate positionless
Continue path was still pending live paired verification. The queue's
position-precedence decision had unit coverage, but that was not evidence of
the live world-generation callback. The positionless replay is recorded below.

## Positionless Continue replay on the retained layer-end cut (2026-12-23)

- The new `layer-arrival-positionless-continue` acceptance case used an
  isolated copy of the retained `w-20261222-93d8` layer-end archive. Its source
  SHA-256 was `1F4367625772753C7AE1860968AE7612F053A8E842831ECDFD94FC8E1E02A8B9`.
  The fixture was independently rehashed as
  `02ABEAA4A1594308F89C5C844299CEA6E8E508ACC24E0D8F3A69535F4DCDC796` after
  both character records were changed to `position=null`. The source archive
  remained unchanged.
- Build `0.1.0+df60b63952416333dffe3cf47337315ddbfbf7fd`, game build
  `27388784`. The paired run passed on 2026-12-23 from 04:04:54 to 04:05:25
  UTC. The case took 29.5 seconds and recorded host 259 warnings/0 errors and
  guest 257/0, with zero warnings or errors outside the case window.
- Continue restored `w-20261222-93d8` from the layer-end cut at layer index 9.
  Both clients then reached settled depth 9 with `worldExists=true`, and each
  client emitted one fresh `[LayerArrival] depth=9` line. Both callbacks selected
  `(x=4, supported y=475.63)` from native positions near y=473.
- The host and guest bodies were both in-world, standing and alive at
  `(x=4, y=475.616)`. The clearance probes on both clients reported
  `ground=true, blocked=false` at cell `(516,987)`.
- Both clients produced the same terrain fingerprint ending
  `DB680AD464431277`. The restored bodies in this positionless fixture were the
  native Experiment body on each endpoint. The fresh-transition replay above
  remains the evidence for the Dune/Milky mixed-collider path.
- The raw report and timeline are in
  `.acceptance/layer10-positionless-continue-20261223-k/report/`. This closes
  the live positionless Continue boundary for the retained layer-end cut. The
  fixture preparation script and proof remain in the task-owned ignored
  directory beside the report.
