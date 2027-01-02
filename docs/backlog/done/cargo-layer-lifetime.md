# Cargo and layer changes

- Status: Done
- Priority: High
- Playtest 2027-01-01 · Cases 42, 43, 51

## Design

On returning to an ordinary layer, both players should see and feel that
layer's conditions immediately. An ascent should bring back only the cargo
the current run still owns. A party that carries cargo into the laboratory
needs the delivery or removal route to remain playable. Show each implant
on the right patient in the world and in medical views. Extraction should
clear that patient's visual on both clients. At the supply point each
participant needs a usable dose without pushing the others out of reach.
After any travel, commands should target the world everyone has entered.
Messages belonging to the earlier world must stay there.

See [`docs/design/mechanics/layer-advance.md`](../../design/mechanics/layer-advance.md).

## Run sheet

- [x] **42** — Travel from layer 10 to 8, return to 10 and use the advanced drill ship to reach 11. Check pressure, cargo objects and glow, and availability of explode at each step. Separate intended persistence on 10 from stale state on 8 and 11.

- [x] **43** — With both players embedded, verify that each sees the other's cargo in the world and in the medical view. Check restoration and removal.

- [x] **51** — Provide one local anaesthetic per participant at cargo removal surgery. Keep overlapping supplies stable and individually collectible. Check multiplayer counts, collisions and repeat entry.

### Log findings

- [x] At internal depths 1 and 9, compare chunk backdrops with the
  unmodified game. Both logs contain three 256-warning bursts during
  tiled background creation, including the return to depth 9. Check
  seams and missing graphics separately from pressure and cargo.
- [x] Three host and five guest speech events were discarded while
  the remote speaker had no visible body at entry or layer changes.
  Check which lines still matter when the speaker appears. Avoid
  replaying old dialogue or exposing names during a cutscene.

### Additional reproduction for case 42

On the two-client Release acceptance build with runtime 8F2F9BEDE8DC,
skip directly from depth 0 to depth 2. After the member rejoins, the
host can still teleport both players. The native world and command view
both report depth 2 and the view is readable. The shared generation
reports layer index 1 on both machines. The host rejects an in-bounds
`/explode` with `travel.unavailable`. Check how the layer index is
defined, then audit every comparison with native depth, including skips,
returns, ordinary travel and restore. Keep stale-layer rejection intact.

## Findings and verification

Native Clear destroys buildings and the map grid but leaves the
free-standing Heart active. Before the fix both peers kept its light
and about 18 pressure units on returning to displayed layer 8. Both
then had two live Hearts on 10 and still had two on 11. The command
check compared the number of visits with the physical depth. Three
regressions demonstrated that a wrong map could pass while a valid map
failed. Commands now compare physical depths. Network events still
carry the visit stamp.

The two Direct IP pairs used isolated Steam build 27388784 installations
with matching 61-file Release plugin sets from f2ad832c9 plus the changes
under test. SHA-256 prefixes in plugin, adapter and runtime order were
20FD79DB16CA / 550A539AC19D / 46673C121D1D for the travel and pickup
checks, then 97FDEE0988A1 / 638069C53028 / 81FE8116583A for the suite
including speech. Depths below are zero-based.

- **42** — Skip to 1, 9, 7 and 9. At 9 both players accumulated 4.818
  pressure units. On 7 both read zero and had no Heart or pod. Returning
  to 9 restored one of each. Stage both implants, move into range and
  use the generated high-powered pod as the guest. Both landed at 10
  with zero pressure, no loose Heart or pod and both implants intact.
  The host accepted an in-bounds zero-damage explosion at every stop,
  including the fifth transition at depth 10. The block editor also
  accepted a request on 7. Tests cover placement, edits, skips,
  repeated visits and mismatched native depth.
- **43** — Both cameras reported a visible cargo sprite for each body.
  In `medical-chart` the guest implant appeared and disappeared in the
  host world and open chart without changing the host's body. In
  `cargo-pod` both players completed native implantation and retained
  visible local and remote cargo through descent, Continue and an IP
  reconnect. The guest completed extraction in `last-layer-gate`.
- **51** — At depth 11 both peers found two frozen 347-unit doses at
  the surgery point with one clickable item. The guest picked up one
  through native pickup, exposing the other to the host. Both inventories
  then held one dose. The separate ordinary saline retained zero
  anaesthetic and native physics. A fresh visit in `last-layer-gate`
  again produced exactly two doses on both machines. The restore path
  bypasses the extra-copy pass. A mid-surgery restore was not exercised.
- **Tiling** — Native WorldGeneration.CreateBackground requests tiled
  sprites for the shipped soil and deep-layer textures. Both machines
  reported the same native import warning and 256 distinct enabled
  64-unit renderers at depths 1 and 9. Their bounds covered the map from
  -512 to 512 on each axis. Render copies of the central four backgrounds
  to an unlit 256-pixel square at 16 and 2 pixels per unit respectively.
  The 16-pixel bands around both seams matched one texture period inward
  with zero missing pixels or mismatches, including the return to 9.
  No assets or warnings changed. This isolates tiling from scene light.
- **Speech** — All eight reports preceded the speaker or local world
  becoming visible. The first was 1.16 seconds early. Keep the newest
  line per speaker in the current visit and advance the native typing
  clock by its age on arrival. The second pair replayed 10 and 12 player
  lines on host and guest, including delays up to 0.13 and 0.92 seconds,
  without missing-body drops. Tests cover replacement, expiry, departure,
  stale relays and wrong speakers.
- The final Debug solution built without warnings. All 9,070 functional
  tests, 1,010 normative checks and the solution format check passed.
  Debug avoided a locked older Release test assembly. After the live runs
  the capability catalog gained the existing music hooks and a named
  unsubscribe handler replaced an equivalent delegate.
