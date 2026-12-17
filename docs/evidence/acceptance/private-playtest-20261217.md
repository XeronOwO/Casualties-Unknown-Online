# Private playtest: game-root ZIP verification

Retail `1.1.0`, Steam build `27388784`, Windows x64. `Assembly-CSharp.dll` SHA-256
`5F6C7BB747CD1F7D65756CAF41ECA3AC9162F8CF956DDF8DCB59A09464911773`. These are local
archives for a private playtest, not a public release. The installation procedure is in
[Install and play](../../en/start/install-and-play.md).

## Installed builds

| Batch and CUO ProductVersion | Full ZIP | Entries | Bytes | SHA-256 |
|---|---|---:|---:|---|
| `pt17a` `0.1.0+c17c9c38769ef768405ba9f51a992e016c5e406a` | Standard | 55 | 4000378 | `393642CCFC2E13A723D964F4CDCA900739DD5986E6CA6ABF313DD18A3CBC7863` |
| Same, superseded | Pinyin | 57 | 4142745 | `0D4A32304D90D6A501BAC88351B0A5D1DDD2614693909C50AC24721B9A0D5523` |
| `pt17b` `0.1.0+aa7c0ea2e33b94ab307bd12b03d68aa2aca23dd1` | Standard | 55 | 4000616 | `7D9652CCD0211DAA30B617E2EDFBAA5A13A61BD1AADE3F63482B88047B2C1A49` |
| Same, revised | Pinyin | 57 | 4142974 | `AA7EE73AC8A015CE3616FC6D3B8C5C51E5864799140F70735B1F72AC801CDF5A` |

Both `pt17b` archives matched their Release outputs after extraction. The root contains
`winhttp.dll`, `doorstop_config.ini`, `steam_appid.txt` (`4576490`), `CUO-install.txt` and
`BepInEx/`. The two client-side Pinyin assemblies and the installation note were the only
differences. No game assemblies, Steam client, settings, saves, test channel, example plugin
or evaluator are distributed. Standard has 37 CUO DLLs; Pinyin has 39.

Each ZIP was extracted over a separate clean game copy and started **without** development
plugins. The offline startup checks reached chainloader completion in 6.5 s each, with all 351
targets installed, session available, Music Share and Recursive Crafting present. Pinyin Search
loaded and was enabled only on the Pinyin copy. The offline box logged the expected Steam IPC
initialization failure, not a test of online service. Embedded Mono passed 15 checks, with four
compiler reference-unification warnings. Debug and Release built without warnings or errors;
7,776 behavior tests and 888 normative gates passed.

For live IP checks each host ran Standard and each first guest ran Pinyin. The desktop pair
and second sandbox pair used independent ports and isolated saves. The optional second guest
ran Standard. Before launch the CUO payload was compared to the verified ZIP; the acceptance
channel and evaluator were separate test-only additions, and the example case temporarily
added its own plugin. Raw timelines and per-case connect/setup/body costs stay local.

## Reproductions

`pt17a` covered 108 registered cases, with 101 unique passes before focused replays. The
preliminary `az` group was excluded because an unrelated updater patcher was still present.
Its `enemy-kill` setup had compared the nearest actor at two different times (3.018 units
apart). Tracking the replicated identity instead verified both copies disappeared, 95 to 94
actors with one blast. `clean` still failed `medical-station` on concurrent result recording;
serialized measurement and timeline writes fixed that fixture. The retest in `ba` observed
bleeding 18 to 9, skin 50 to 65, and no observer healing.

- Trading: the old point probe placed the body 4.65735 units away; collision displaced it to
  6.039771 before native use. With the same generator state `13903BBA9B7EFE11911428440C3F8EDA`,
  the whole-body standing check yielded 3.015 at the same trader `(-44,348)`. All three cases
  passed without changing the native six-unit limit. The first diagnostic run blocked the
  other pair at launch; `replay2` ran the missing layer separately. The launcher now takes
  its candidate snapshot before enumerating the sandbox processes.
- Layer 6: entry `5D853230EB8E783F1C732684856EB8B3`, layer `D86C23F4FF04D01B723D1981D9CEC103`.
  `pt17a` placed 167 ice spikes both times and saved 167. Both clients lost the spike at
  `(-138.749084,-358.500275)` during Continue, before layout capture. `BuildingEntity.CheckDamage`
  traced back to `StalactiteDropper.OnCollisionEnter2D`. On `pt17b` the same inputs produced
  167 at placement and finish on both clients with no generation damage and the unchanged
  fixture hash `EED5637DB5703592`. Saved and restored ground identities: `872/859FFF3A1C6AD36A`.
- Remote inventory: the native console was active while the Online UI modal and pause were
  both false. The staged console key never reached `ConsoleScript.HandleConsoleActiveState`;
  the acceptance channel now redirects that specific key read as it does for inventory.
  In `pt17b` the diagnostic deliberately opened the console once per client. `replay1` then
  recorded one synthetic press delivered on frames 8243 and 8244; the second edge reopened
  the console. `replay2` used the same player ZIPs and an acceptance-only fix: only the first
  reader's frame supplies the edge, including any other readers that frame. Both clients
  counted 6 → 7 → 8 key answers as the console closed and Tab dismissed the backpack. Focus,
  drag and container IDs were zero; the panel and radial were closed. Four new key tests
  brought the behavior run to 7,780 passes and the gates remained at 888.
- Battery insertion: the guest picked up the battery at 22:28:03.496. A repair at revision
  690 arrived 29 ms later, preserving both item reports but discarding the queued insertion.
  A failing simulation reproduced the missing wait. Only the matching outstanding pickup in
  the same run and layer survives repair. A second failure after delayed delivery or rejoin
  had one correctly charged battery but the guest's 20 Hz joint was 0.2372497 units off target.
  The connected anchor is now the native socket, independent of physics resuming on the guest.
  On `pt17b` the receiver saw one joint-bound copy and one gift through leave, stow and full
  inventory. The gift remained on the ground on leave and full inventory. Continue retained
  the second socket alone with charges 0.9383/0.9393 and both ground counts at 400 with
  identity fingerprint `79D48B74E80D0281`.

## Ground items

The captured scene was `pt17b` `bbB`, `remote-container-transfer`, near 23:31:41 on December 17.
The suite clears inventory through native drops, then `SessionDriver.RestoreMemberKitAsync` replaces
missing Paradise supplies before the next case. These are real items in an isolated test save. The
guest materialized eight nearby ground lanterns at 23:31:05 and dropped a ninth at 23:31:22. The
23:31:39 custody mismatch concerned a contained bandage and was clear at 23:31:40.842. The original
screenshot has no per-object frame capture: neither the exact overlap nor two missing GameObjects
can be established from it.

`pile18a` on `ca775fdf5` restored a copy of the preceding 23:28:41 save. The two IP clients each
had 7 lanterns, 7 dog foods and 6 trash bags near spawn. After the two kit drops and six duffels,
the counts were 9, 9, 8 and 6 respectively, with one visible world renderer per ID on both sides.
At end of frame the guest was up to 1.05 units off the host for a duffel. Relative to the received
stationary targets, guest frame 49303 still had 0.72 units and 14.86 degrees of error for a duffel
and 0.29 units for a trash bag. The guest collision matrix omits item support. Interpolating from
the solver result every frame reintroduced drift, and position tolerance also stopped rotation.

In the 39 archived `pt17b`/`pt17c` client logs (including retries), 106 custody warnings formed 84
intervals ending in a clean reading, sometimes only in a new world. The one interval explicitly
naming a missing world object was unrelated to the screenshot. In `baB` after `retail-layer-5`, the
host captured a `ryebulb` for a support break at 23:15:47.866, destroyed it at .936, then published
the queued drop at .974. The guest built it at 23:15:48.033. Seven host warnings preceded the save
and exit. Continue materialized the same ID at 23:16:27.892. The drop had outlived its native object
because only trap events discarded destroyed, unsent drops. The block queue now does so for both
block and building drops. The 4,864 Unity tiling warnings were in the background-generation phase
(`WorldGeneration.CreateBackground`, `WorldGeneration.cs:1877`), not evidence of missing items.

**December 18, intermediate `pt18a` (`0b5952f31`).** The full Standard and Pinyin ZIPs both
started on clean game copies. Two IP pairs passed 13 cases in 271.2 s, including 667/667 ground
identities after layer 5 Continue and 83/83 after layer 9 Desolate Continue, no missing, duplicate
or unknown identities. The `/save` wait reached its eight-frame bound once. Both labelled bandages
and swatches were present in the actual archive and visible again after Continue. Two warnings
about missing spikes followed projection of an already consumed checkpoint, after their original
triggers. The local layer modifier draw differed twice, but both clients applied draw 3 and the
same initialization state. No case errors. Four logs contained 12 custody warnings in 10 intervals,
all followed by a clean sample and none naming a missing world object.

`pile18b` used the same isolated save. All 41 nearby items matched by ID and were visible on
both clients. In guest frames 13241–13244 all 41 were stationary, with zero position error and
less than 0.001 degree of rotation error against the received pose. A host impulse woke the same
guest lantern with velocity (5,14) and spin 60. Another lantern near the pile had velocity
(-0.01,0) but spin 0.29 degrees/s: its guest copy was 2.14 units low. In an isolated control the
host held a test lantern's centre stationary with spin 0.29. Guest frames 30252–30256 fell from
2.27 to 2.75 units below it before the 3-unit snap. Spin alone must not release the centre.

In the same run, native `DamageBlock` broke cell (532,994). A probe supplied two building drops
and one block drop to the creation hook, then requested native destruction of the `ryebulb` and
the block drop before the frame ended. Both cancellations were logged at 00:41:09.083. Only the
control bandage remained in the host and guest scenes and ledgers and in `items.json` at revision
1016. The cell was air on both. This forced the event order, not the random fifth-layer roll.

## December 18 controls

`pt18b` (`d5c6750ce`, spin fix) passed 105/108 cases. Concurrent IP pairs az, ba, bb and bc took
291.1, 552.3, 621.1 and 641.2 s. Three-player, host crash and example suites took 147.7, 112.3
and 42.5 s. The two errors in `save-write-interrupted` were the expected corruption and fallback.
`spectator-presentation` still expected a numeric ID despite the correct name and selected peer.
At 1.5 scale `medical-peo` filled a hole but the assertion ignored sequential snaps in native
`ProsthesisRepairMinigame.Update`. Corrected tests passed on the same binaries (18.9 and 33.0 s).

`host-after-continue` had two restore errors for one fallen stalactite: 4.6 units from the saved
cell centre (-500.5,-390.5), outside the three-unit lookup. An isolated copy of that layer 5 save
(`stal18b`, SHA-256 `8E4D0A44CAF78C5B3AB4AF2866D115908D28D53A0B116182F13267C60E829504`)
restored before the fall. Both clients initially matched the saved cell. Moving their bodies to
(-494,-392) activated the chunk. The same living `skullcrusher` fell to (-479.01,-442.99) on
both. Neither lookup found it among 245 candidates. The same offline Continue withheld the
host bandage as owner zero and reported the first loose scrap metal as ID zero. The latter row
stayed unmatched on both sides through exit (340 custody warnings across both client logs).

Three other warnings named a missing run baseline on room close. In the old-build control a
command save committed at 01:37:55.656, followed by a 30-damage test tile. The host session ended
at 01:37:58.770. The menu save was refused at .833. Solo Continue returned air at (24,1000).

Of 81 custody warnings in the 23 full-run logs, 65 of 66 intervals resolved before leaving the
world. The remaining one was a carried host trash bag on `cargo-pod`. In `cargocapture` the
fixture teleported the parked body while the implantation ragdoll was still active. Frame 5013:
body y=-499, bag y=-631.97. Frame 5014: grip zero, `InventorySlot.Update` dropped it. The
`cargostand` control used native `Stand(false)` before placement. Both players retained slots
1/3/4/5 (trash bag, lantern, dog food, water) through descent; both custody intervals resolved.
This tests the staged approach, not a player travelling while incapacitated.

## Superseded package

`pt17a` reached 104 distinct passes after replay. The unresolved cases were layer 6,
remote nested backpack and both charger cases. These passes do not count toward `pt17b`.
`replay1A` produced no report because of the launch guard; `replay1B` ran alone after
its peer failed to start. `baB` includes a second attempt at the medical station.

In both sets of tables all durations are seconds. Group is the wall clock for concurrent
pairs A (desktop and first sandbox) and B (two further sandboxes). Solo rows show the
suite time only. Shared setup is included in suite time. Host and member cells report
warnings/errors within case windows; outside counts cover the rest of the suite.

| Run | Cases | Group | Suite | Shared setup | Host | Member | Host outside | Member outside |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| cleanA | 12 | 414.6 | 384.1 | 83.1 | 18/0 | 2/0 | 1/0 | 1/0 |
| cleanB | 12 | shared | 375.6 | 84.8 | 10/0 | 4/0 | 0/0 | 1/0 |
| baA | 22 | 713.3 | 693.9 | 78.9 | 535/0 | 772/0 | 0/0 | 2/0 |
| baB | 13 | shared | 687.2 | 11.6 | 44/0 | 15/0 | 1/0 | 0/0 |
| bbA | 9 | 745.2 | 721.2 | 6.5 | 542/0 | 523/0 | 1/0 | 1/0 |
| bbB | 13 | shared | 631.1 | 57.5 | 22/2 | 9/0 | 3/0 | 3/0 |
| bcA | 17 | 762.9 | 689.0 | 51.5 | 788/0 | 774/0 | 0/0 | 0/0 |
| bcB | 7 | shared | 746.4 | 54.7 | 558/0 | 542/0 | 5/0 | 15/0 |
| three | 2 | solo | 233.6 | 70.6 | 3/0 | 3/0 | 3/0 | 1/0 |
| crash | 1 | solo | 138.1 | 42.9 | 5/0 | 0/0 | 0/0 | 1/0 |
| example | 1 | solo | 74.1 | 60.8 | 0/0 | 1/0 | 1/0 | 2/0 |
| replay1B | 4 | n/a | 203.9 | 45.8 | 3/0 | 1/0 | 0/0 | 3/0 |
| replay2 | 1 | solo | 139.8 | 3.5 | 518/0 | 514/0 | 0/0 | 0/0 |

## Revised package

`pt17b` used the player assemblies from `aa7c0ea2e` throughout. Only the separate test
channel changed after `replay1` (`465d8b565`). The first two replays used the diagnostic
driver; the rest used the normal suite. All 108 registered cases have a pass on this payload.
The two original failed attempts are retained below. The `save-write-interrupted` host errors
were the two injected failures. The counts include repeated native sprite tiling warnings.

- After Continue and rejoin, both clients read `0100000` (only concealed traps enabled).
  The same jump pad rendered at order 249 behind foliage at 250, versus 251 in the stock
  control. On the host 377/378 overlapping pixels showed foliage, versus 399/414 on the
  member. The exposed control showed the pad at all 378 and 414 pixels respectively.
  The seven menu descriptions and nine preset selections were checked on both clients.
- On layer 3 each client found 424 ordinary stalactites, zero unsafe ceilings. On layer 5,
  arrival and Continue gave terrain `62F7979F4FC30474` and four original elders on each
  client. Only the host simulated their four bodies. Neither client recorded generation damage.
- On layer 8 both observed 2,202 crystals, 924 effects and terrain `20501A8E6EA54786`.
  The saved and restored item census matched (`275/0D99ABFFB06D7FE3`). On layer 9 both
  clients agreed on the roster and two distinct held challenge items through Continue
  (`145/55CCF86ED17F1AE7` for the world items). Only the member consumed the 300 s reprieve.
- In `bbA` on Desolate, both bodies registered one item each. The two clients reported
  separate drops 109 and 134 ms after the start gate opened. Both original items were still
  on the ground after Continue (`83/05E57D30B0886D58`), not in their owners' hands. The
  held-item check failed. `retry1` used the unchanged package and assertions on a fresh world:
  both items remained held and both players known after entry and Continue. Each client
  saw 64 ground items (`C75D835C4DE6BC9D`); the saved and restored census was
  `64/8AC5AE3146E56A4C`. Desolate did not grant the reprieve.
- A separate diagnostic replay (`replay3`, outside the pass count) restored the original
  entry and layer RNG states. It reproduced terrain `416ED146B1123E84` and both held-item
  failures. On both clients the trace was native `InventorySlot.Update` → `Body.DropItem(int)`
  → `Body.DropItem(Item)` at Y 498.62. The native branch requires `dropWhenUnconscious`, a
  limb and `!canPickUp`. The probe did not distinguish loss of consciousness from limb
  weakness. Both clients agreed on 85 visible ground items at arrival and 81 after Continue;
  saved and restored records matched (`85/2D502F5E1AE5A493`). No drop suppression or weaker
  assertion was added. Setup 12.3 s, body 80.3 s, total 92.9 s, suite 100.5 s, host 3 warnings,
  guest 0, no case errors. The held-item expectation remains sensitive to native play.
- The old `/heal @a` answer contained the member peer ID in `bcA`. The member's wound was
  healed. This is a presentation observation, not a failed treatment or a failed case.

## Revised package runs

| Run | Cases | Group | Suite | Shared setup | Host | Member | Host outside | Member outside |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| replay1A | 2 | 318.2 | 155.2 | 3.7 | 518/0 | 514/0 | 0/0 | 0/0 |
| replay1B | 6 | shared | 305.4 | 42.7 | 14/0 | 10/0 | 0/0 | 1/0 |
| replay2 | 1 | solo | 112.6 | 36.7 | 0/0 | 4/0 | 0/0 | 1/0 |
| azA | 12 | 319.9 | 307.5 | 46.1 | 14/0 | 3/0 | 2/0 | 2/0 |
| azB | 12 | shared | 301.8 | 45.2 | 10/0 | 3/0 | 0/0 | 3/0 |
| baA | 19 | 572.9 | 507.4 | 42.7 | 532/0 | 774/0 | 1/0 | 2/0 |
| baB | 12 | shared | 559.3 | 5.3 | 40/0 | 8/0 | 5/0 | 1/0 |
| bbA | 8 | 558.3 | 545.7 | 4.1 | 20/0 | 6/0 | 2/0 | 0/0 |
| bbB | 13 | shared | 505.5 | 41.1 | 24/2 | 8/0 | 0/0 | 3/0 |
| bcA | 16 | 552.3 | 539.7 | 43.8 | 785/0 | 775/0 | 0/0 | 3/0 |
| bcB | 4 | shared | 490.0 | 46.0 | 538/0 | 524/0 | 5/0 | 10/0 |
| three | 2 | solo | 151.6 | 35.8 | 4/0 | 2/0 | 1/0 | 1/0 |
| crash | 1 | solo | 112.2 | 33.8 | 3/0 | 0/0 | 0/0 | 1/0 |
| example | 1 | solo | 41.8 | 33.4 | 0/0 | 0/0 | 1/0 | 2/0 |
| retry1 | 1 | solo | 104.0 | 5.6 | 5/0 | 1/0 | 0/0 | 0/0 |

## Case Windows

| Run | Case | Verdict | Connect | Setup | Body | Total | Host | Member |
|---|---|---|---:|---:|---:|---:|---:|---:|
| replay1A | `retail-layer-6` | PASS | 0.2 | 23.9 | 98.9 | 123.0 | 518/0 | 514/0 |
| replay1A | `remote-backpack-nested` | FAIL | 0.2 | 0.9 | 25.2 | 26.3 | 0/0 | 0/0 |
| replay1B | `trader` | PASS | 0.4 | 1.2 | 5.5 | 7.0 | 0/0 | 0/0 |
| replay1B | `trader-backpack` | PASS | 0.2 | 3.1 | 15.9 | 19.2 | 0/0 | 0/0 |
| replay1B | `remote-trade` | PASS | 0.3 | 3.0 | 50.6 | 53.8 | 0/0 | 0/0 |
| replay1B | `battery-charger` | PASS | 0.2 | 24.4 | 29.1 | 53.8 | 3/0 | 1/0 |
| replay1B | `battery-charger-gift` | PASS | 0.3 | 21.8 | 30.5 | 52.5 | 6/0 | 7/0 |
| replay1B | `machine-continue` | PASS | 0.3 | 24.6 | 46.4 | 71.2 | 5/0 | 2/0 |
| replay2 | `remote-backpack-nested` | PASS | 0.3 | 1.0 | 73.1 | 74.5 | 0/0 | 4/0 |
| azA | `world-fingerprint` | PASS | 0.5 | 1.1 | 4.3 | 5.8 | 0/0 | 0/0 |
| azA | `starting-supplies` | PASS | 0.4 | 1.3 | 5.2 | 6.9 | 0/0 | 0/0 |
| azA | `crafting` | PASS | 0.3 | 1.3 | 6.4 | 7.9 | 0/0 | 0/0 |
| azA | `crafting-vessel` | PASS | 0.5 | 0.0 | 43.8 | 44.3 | 3/0 | 0/0 |
| azA | `lockpick` | PASS | 0.3 | 1.0 | 15.6 | 17.0 | 0/0 | 0/0 |
| azA | `medical-bandage` | PASS | 0.3 | 1.9 | 7.9 | 10.0 | 1/0 | 0/0 |
| azA | `give-item` | PASS | 0.3 | 3.5 | 13.5 | 17.3 | 0/0 | 1/0 |
| azA | `mine-blast` | PASS | 0.2 | 2.8 | 9.7 | 12.7 | 0/0 | 1/0 |
| azA | `sawblade-contact` | PASS | 0.3 | 0.0 | 32.0 | 32.2 | 4/0 | 0/0 |
| azA | `enemy-pairing` | PASS | 0.2 | 0.7 | 3.5 | 4.5 | 0/0 | 0/0 |
| azA | `enemy-kill` | PASS | 0.2 | 0.7 | 3.7 | 4.7 | 0/0 | 0/0 |
| azA | `mounted-building` | PASS | 0.3 | 24.6 | 64.4 | 89.2 | 6/0 | 1/0 |
| azB | `save-continue` | PASS | 0.5 | 32.2 | 56.6 | 89.3 | 5/0 | 1/0 |
| azB | `block-sync` | PASS | 0.3 | 7.7 | 4.5 | 12.5 | 0/0 | 0/0 |
| azB | `world-fingerprint-after-mutation` | PASS | 0.3 | 1.2 | 3.9 | 5.4 | 0/0 | 0/0 |
| azB | `block-idle-drift` | PASS | 0.3 | 0.9 | 8.4 | 9.6 | 0/0 | 0/0 |
| azB | `block-reconcile` | PASS | 0.3 | 0.9 | 7.4 | 8.6 | 0/0 | 0/0 |
| azB | `player-deaths` | PASS | 0.3 | 1.3 | 32.3 | 33.9 | 2/0 | 2/0 |
| azB | `medical-station` | PASS | 0.3 | 1.0 | 7.7 | 9.0 | 0/0 | 0/0 |
| azB | `jumppad-contact` | PASS | 0.4 | 3.6 | 5.8 | 9.8 | 0/0 | 0/0 |
| azB | `jumppad-object` | PASS | 0.4 | 3.8 | 4.9 | 9.1 | 0/0 | 0/0 |
| azB | `block-place-sound` | PASS | 0.2 | 2.0 | 5.7 | 7.9 | 0/0 | 0/0 |
| azB | `block-break-sound` | PASS | 0.3 | 2.0 | 5.3 | 7.6 | 0/0 | 0/0 |
| azB | `late-join` | PASS | 0.3 | 25.5 | 19.9 | 45.8 | 3/0 | 0/0 |
| baA | `medical-chart` | PASS | 0.2 | 1.0 | 8.1 | 9.3 | 6/0 | 0/0 |
| baA | `item-restings` | PASS | 0.2 | 4.6 | 5.6 | 10.4 | 0/0 | 0/0 |
| baA | `item-customization` | PASS | 0.2 | 2.3 | 3.7 | 6.3 | 0/0 | 0/0 |
| baA | `flare` | PASS | 0.2 | 2.3 | 4.3 | 6.9 | 0/0 | 0/0 |
| baA | `crystal-shatter` | PASS | 0.2 | 2.4 | 3.8 | 6.4 | 0/0 | 0/0 |
| baA | `overlay-sound` | PASS | 0.3 | 4.5 | 6.5 | 11.3 | 0/0 | 0/0 |
| baA | `settings-page` | PASS | 0.3 | 1.0 | 9.9 | 11.2 | 0/0 | 0/0 |
| baA | `console-completion` | PASS | 0.2 | 0.9 | 9.7 | 10.8 | 0/0 | 0/0 |
| baA | `world-clock` | PASS | 0.3 | 1.0 | 5.0 | 6.3 | 0/0 | 0/0 |
| baA | `pause-clock` | PASS | 0.3 | 1.3 | 6.0 | 7.5 | 0/0 | 0/0 |
| baA | `clone-probe` | PASS | 0.2 | 1.3 | 5.7 | 7.3 | 0/0 | 0/0 |
| baA | `spectator-presentation` | PASS | 0.2 | 2.3 | 17.6 | 20.1 | 0/0 | 0/0 |
| baA | `world-drink` | PASS | 0.2 | 3.6 | 5.2 | 9.0 | 0/0 | 0/0 |
| baA | `layer-panel` | PASS | 0.3 | 2.0 | 31.6 | 33.9 | 256/0 | 256/0 |
| baA | `layer-arrival` | PASS | 0.3 | 52.2 | 107.0 | 159.4 | 262/0 | 514/0 |
| baA | `craft-panel` | PASS | 0.2 | 0.9 | 5.1 | 6.2 | 0/0 | 0/0 |
| baA | `prosthetic` | PASS | 0.3 | 0.8 | 5.0 | 6.0 | 0/0 | 3/0 |
| baA | `run-settings` | PASS | 0.3 | 0.0 | 33.3 | 33.6 | 2/0 | 0/0 |
| baA | `extra-challenges` | PASS | 0.3 | 22.6 | 67.3 | 90.2 | 6/0 | 1/0 |
| baB | `retail-layer-5` | PASS | 0.3 | 17.5 | 103.2 | 121.0 | 3/0 | 1/0 |
| baB | `host-after-continue` | PASS | 0.4 | 1.1 | 71.3 | 72.8 | 11/0 | 1/0 |
| baB | `native-slots` | PASS | 0.5 | 24.8 | 81.0 | 106.3 | 7/0 | 1/0 |
| baB | `medical-tourniquet` | PASS | 0.3 | 1.4 | 10.7 | 12.4 | 4/0 | 3/0 |
| baB | `medical-splint` | PASS | 0.3 | 3.8 | 8.5 | 12.7 | 2/0 | 2/0 |
| baB | `medical-injection` | PASS | 0.3 | 4.8 | 23.0 | 28.1 | 3/0 | 0/0 |
| baB | `medical-peo` | PASS | 0.2 | 0.0 | 39.8 | 40.0 | 2/0 | 0/0 |
| baB | `medical-blood-draw` | PASS | 0.3 | 1.3 | 21.6 | 23.1 | 0/0 | 0/0 |
| baB | `medical-cpr` | PASS | 0.3 | 4.7 | 11.8 | 16.8 | 2/0 | 0/0 |
| baB | `medical-shrapnel` | PASS | 0.3 | 3.9 | 12.1 | 16.3 | 0/0 | 0/0 |
| baB | `retail-food` | PASS | 0.3 | 4.0 | 14.6 | 18.8 | 0/0 | 0/0 |
| baB | `retail-inventory` | PASS | 0.3 | 18.9 | 57.8 | 77.0 | 6/0 | 0/0 |
| bbA | `retail-layer-8` | PASS | 0.2 | 34.1 | 118.5 | 152.7 | 6/0 | 3/0 |
| bbA | `retail-layer-9` | PASS | 0.3 | 16.5 | 87.3 | 104.2 | 7/0 | 1/0 |
| bbA | `retail-layer-9-desolate` | FAIL | 0.3 | 15.2 | 71.1 | 86.5 | 5/0 | 0/0 |
| bbA | `world-census` | PASS | 0.2 | 3.1 | 3.6 | 7.0 | 0/0 | 0/0 |
| bbA | `remote-removal` | PASS | 0.2 | 0.8 | 6.9 | 7.9 | 0/0 | 0/0 |
| bbA | `pod-team-wait` | PASS | 0.2 | 46.5 | 22.9 | 69.7 | 1/0 | 1/0 |
| bbA | `last-layer-gate` | PASS | 0.2 | 25.1 | 74.4 | 99.7 | 1/0 | 0/0 |
| bbA | `character-solo-lock` | PASS | 0.2 | 0.6 | 6.5 | 7.3 | 0/0 | 1/0 |
| bbB | `ground-glass` | PASS | 0.4 | 1.0 | 7.1 | 8.5 | 0/0 | 0/0 |
| bbB | `coil-contact` | PASS | 0.3 | 3.4 | 34.2 | 37.9 | 1/0 | 0/0 |
| bbB | `cactus-contact` | PASS | 0.3 | 4.8 | 11.7 | 16.9 | 0/0 | 0/0 |
| bbB | `barbedwirefence-contact` | PASS | 0.3 | 4.2 | 4.8 | 9.3 | 0/0 | 0/0 |
| bbB | `electric-crystal-contact` | PASS | 0.3 | 4.3 | 4.7 | 9.4 | 0/0 | 0/0 |
| bbB | `give-container-sound` | PASS | 0.3 | 4.3 | 9.2 | 13.8 | 1/0 | 0/0 |
| bbB | `crafting-outcome` | PASS | 0.4 | 4.3 | 4.8 | 9.5 | 0/0 | 0/0 |
| bbB | `real-drag` | PASS | 0.3 | 3.0 | 7.4 | 10.7 | 0/0 | 0/0 |
| bbB | `drop-mid-transfer` | PASS | 0.4 | 34.2 | 17.7 | 52.3 | 4/0 | 2/0 |
| bbB | `save-write-interrupted` | PASS | 0.4 | 2.6 | 36.4 | 39.4 | 1/2 | 0/0 |
| bbB | `save-continue-reentry` | PASS | 0.3 | 55.1 | 68.5 | 123.9 | 7/0 | 0/0 |
| bbB | `remote-item-pair` | PASS | 0.4 | 35.1 | 55.6 | 91.0 | 3/0 | 2/0 |
| bbB | `remote-container-transfer` | PASS | 0.4 | 4.0 | 27.0 | 31.4 | 7/0 | 4/0 |
| bcA | `medical-dose` | PASS | 0.2 | 1.0 | 12.5 | 13.8 | 0/0 | 0/0 |
| bcA | `console-heal` | PASS | 0.2 | 7.2 | 9.0 | 16.4 | 0/0 | 0/0 |
| bcA | `eat-sound` | PASS | 0.3 | 2.9 | 6.5 | 9.6 | 1/0 | 0/0 |
| bcA | `flare-continue` | PASS | 0.3 | 30.3 | 44.4 | 75.0 | 5/0 | 1/0 |
| bcA | `worlds-page` | PASS | 0.2 | 0.8 | 6.4 | 7.5 | 0/0 | 0/0 |
| bcA | `radiation-line` | PASS | 0.3 | 1.1 | 5.2 | 6.6 | 0/0 | 0/0 |
| bcA | `role-clearing` | PASS | 0.2 | 0.9 | 15.4 | 16.5 | 2/0 | 0/0 |
| bcA | `run-end` | PASS | 0.3 | 8.5 | 9.7 | 18.5 | 1/0 | 0/0 |
| bcA | `character-choice` | PASS | 0.2 | 0.0 | 25.7 | 25.9 | 0/0 | 0/0 |
| bcA | `character-continue` | PASS | 0.2 | 22.1 | 28.6 | 51.0 | 3/0 | 0/0 |
| bcA | `late-layer-switches` | PASS | 0.2 | 0.8 | 2.5 | 3.5 | 0/0 | 0/0 |
| bcA | `remote-backpack-refresh` | PASS | 0.2 | 0.7 | 15.9 | 16.7 | 0/0 | 0/0 |
| bcA | `remote-liquid` | PASS | 0.2 | 39.3 | 74.7 | 114.1 | 2/0 | 2/0 |
| bcA | `endless-heart` | PASS | 0.3 | 2.3 | 52.5 | 55.2 | 769/0 | 771/0 |
| bcA | `net-conditions` | PASS | 0.2 | 0.9 | 36.3 | 37.5 | 2/0 | 1/0 |
| bcA | `host-rule-toggles` | PASS | 0.2 | 2.5 | 13.8 | 16.6 | 0/0 | 0/0 |
| bcB | `cargo-pod` | PASS | 0.3 | 17.1 | 76.9 | 94.4 | 262/0 | 261/0 |
| bcB | `scrap-eater` | PASS | 0.3 | 78.5 | 46.9 | 125.8 | 5/0 | 0/0 |
| bcB | `mercenary-route` | PASS | 0.3 | 24.0 | 84.3 | 108.6 | 262/0 | 257/0 |
| bcB | `ending` | PASS | 0.5 | 23.4 | 88.1 | 112.0 | 9/0 | 6/0 |
| three | `two-member-continue` | PASS | 0.2 | 1.2 | 53.7 | 55.2 | 3/0 | 1/0 |
| three | `two-member-private-chat` | PASS | 0.2 | 2.5 | 55.9 | 58.6 | 1/0 | 1/0 |
| crash | `host-crash-restart` | PASS | 0.3 | 23.6 | 53.2 | 77.0 | 3/0 | 0/0 |
| example | `sample-mod` | PASS | 0.2 | 0.7 | 6.3 | 7.2 | 0/0 | 0/0 |
| retry1 | `retail-layer-9-desolate` | PASS | 0.5 | 12.4 | 84.2 | 97.0 | 5/0 | 1/0 |
