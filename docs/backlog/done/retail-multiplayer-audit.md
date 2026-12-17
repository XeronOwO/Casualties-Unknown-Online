# Retail multiplayer audit

- Status: Done
- Priority: High
- Category: Native parity and multiplayer verification

## Scope and evidence

The installed Steam build on December 15 is `27388784`. Its `Assembly-CSharp.dll` SHA-256 is
`5F6C7BB747CD1F7D65756CAF41ECA3AC9162F8CF956DDF8DCB59A09464911773`.
Recheck the install before a new run. Preserve native controls, shared-world ownership and each
player's own input and body judgments. Group compatible checks and identify both client builds.
The [previous sweep](../done/1.0-regression-sweep.md#december-15-repeat-and-recovery) combined three builds.
The closeout is recorded in the [December 17 acceptance record](../../evidence/acceptance/retail-multiplayer-audit-20261217.md).

## Retail 1.1.0 priorities

The installed Unity product version is `1.1.0` on build `27388784`. The December 15 runs below
already used this version. The comparison used the publisher's notes and matching dnSpyEx exports
of this assembly and 1.0.2 build `26666273` (SHA-256
`48C7F2296FC4A659FAAE3B1822884CA5B7FF73D6767EF159E6A6C2BC0B2D38F1`). Excluding comment-only
differences and the generated script registry, 25 C# files differ. The same adapter resolves 335 of
336 attribute targets in the installed game DLL. `SceneManager.LoadScene` lives in Unity. The
contract report flags the native `LoadRun` parameters, which the current prefix already accepts.
The focused patch, replay and field checks passed 170 tests. Neither these checks nor the assembly
comparison establish prefab contents, live ownership or asset-only changes.

### Shared effects and state

- [x] Reproduce the native tint and sound on both crystal destruction paths. Check ordinary
  destruction and silent snapshots separately.
- [x] Break naturally generated layer 8 crystals from both clients and check identities and loot.
- [x] Compare flare activation on a previously seen item with the same remote copy.
- [x] Check an already active flare on a new replica and after Continue.
  `FlareScript.activated` is saveable. `Update` drives decay and light, but the sprite is set by
  `Activate` or startup. Compare sprite, remaining condition and light without repeating item use.
- [x] Verify shared ground glass removal for shoes, prostheses and bare feet. Preserve other
  shards in the same cell and keep the injury on the stepping player.
- [x] Check cactus contact, native extraction and a second contact after cooldown.
- [x] Check repeated coil and fence contacts and a limb launch on a jump pad.
- [x] Check an immediate second touch on the host after a member triggers the same electric crystal.
- [x] Check rearming after one player leaves the camera area, and a loose object's pad contact.
- [x] Check wildlife contact with moving traps across host simulation and guest playback. Trace
  health writes, removal and the ground ledger alongside the mine ownership checks below.

### World entry and character state

- [x] Check both clients' existing native saves before and after CUO play, the loading portrait lock,
  repeated Continue and character selection on both sides of a reconnect.
- [x] Check decision 165 with native GUID-named slots from a fresh 1.1.0 run.
- [x] Compare arrival and restore at depths 4, 5 and 7. `run-settings` samples `eldercount`, but
  verify the resulting layer 5 population. Check the layer 6 layout, layer 8 crystal state, first
  layer Foggy exclusion and the spawn-relative stalactite check against the shared generation.
- [x] Measure each player's first five seconds after generation. `Limb.GetArmorReduction` adds 10
  while `timeSinceFinishedGeneration < 5f`. The game owns that calculation.
- [x] Check standing at the layer boundary and last stand from depth 8 with permanent addiction on the owning client.
- [x] Compare hot sauce and ice cream by consumed fraction, the cooked flesh handoff and combined tweezers.
- [x] Check spent ingredients and ownership for the closed stone fruit recipe, belt storage, material
  pouch exclusions and rope/canvas ageing across a save.

See the [inventory and generation checks](../../evidence/acceptance/retail-1.1-inventory-and-continue.md)
for paired readings, comparison builds and failure controls.

### Native presentation and data

- [x] Check native crafting container names and swatches, pinned duplicates, rippable examples and
  dynamic item labels in Chinese. Keep translated suffixes local. Exercise forced Unifont, scrolling,
  offhand minigame orientation and prosthetic repair at two scales with CUO overlays active.
  The [paired checks](../../evidence/acceptance/retail-1.1-inventory-and-continue.md#carried-items)
  include the installed Chinese table, native scrolling and four owner and display suffixes.
- Let the game supply recipe qualities, weight, decay rates, seasonal dates, visibility shader,
  scenery, sorting, text spacing, credits and content removals. Compare installed resources when a
  mismatch affects shared play. Do not encode a second content catalogue from the announcement.

### Presentation control

`retail-audit-20261215-110-control` ran `283912c1d` over IP on two copies of build `27388784`.
Both cases failed with zero warnings or errors on either side. The same carried flare remained
present on both screens. After native use, both lights came on and both decay multipliers were 1.
The owner's sprite opened, the member's existing sprite stayed closed. Conditions were 0.9980 on
both sides to four decimal places. Each process also ran `CheckDamage` on temporary buildings
with a native crystal sprite and no loot. Native destruction played one tinted crystal particle
and one matching sound. Remote death played neither. Restoring a destroyed building incorrectly
played a common break particle. This fixture covers the presentation branch in each process.
It does not demonstrate a naturally generated crystal's identity or loot across the network.

## Work and acceptance

- [x] Compare native interactions, items, medical effects, environmental events and quest outcomes
  with the retail game. Start with successful lockpicking, the exact object opened on each client,
  adjacent objects and restore. The old case passed with progress 0.948 and the crate still at 2,000 health.
- [x] Check reconnects, repeated layer changes, resource growth and stale events. Trace the 275 late
  packets in the [Steam test](../done/1.0-transport-handover-identity.md#steam-and-ip-on-build-27388784),
  distinguishing duplicate presentation from repeated effects. Keep same-lobby handshakes working.
- [x] Exercise concurrent item operations, nested containers, trade, death, treatment and departures.
  Compare item IDs and owners on reconnect, including a third member where needed.
- [x] Review menus, native frames, scaling, focus, mouse gestures, command completion and Chinese text.
  Check screenshots, drafts, scrolling, empty Enter and input after modal dismissal.
- [x] Audit ownership across the adapter, kernel and Mod API. Follow the [enemy decisions](../done/enemy-combat-order-policy-kernel.md)
  with [prediction](../done/generic-prediction-runtime.md), [member reports](../done/strict-validation-anti-cheat.md)
  and [mod tools](../done/phase5-tooling-ecosystem.md). The [difficulty switches](../in-progress/retail-difficulty-options.md)
  are a separate run settings task. Keep Together compatibility low priority.
- [x] Measure frame costs, allocations, reflection, network traffic and high object counts. Use the
  same workload for before and after readings. Look for avoidable setup and wait costs in acceptance.
  `CarriedProjectionCostTests` uses 1,024 world items and 32 packs with four children each. In a
  40-pass Debug run, indexing children once per projection brought the average rebuild from 7.761 ms
  and 179,517 allocated bytes to 0.304 ms and 68,720 bytes. These are isolated rebuilds, not frames.
  Resolving fields on 1,024 components over 40 Debug passes took 1.832 ms and 335,883 bytes
  per pass via reflection and 0.018 ms with no measured allocation from cached metadata. See
  [live load and traffic](../../evidence/acceptance/retail-1.1-inventory-and-continue.md#load-and-traffic).
- [x] Verify the solution, package and install identity. Run compatible IP groups from one build,
  including crash recovery and two-member cases. Record failures, retests, coverage gaps and the
  separate Steam invitation path. Keep release ZIP evidence distinct from the acceptance build.

The [closeout record](../../evidence/acceptance/retail-multiplayer-audit-20261217.md) names the 106-case
matrix, the three failed-row retests, the three-player and crash checks, the separate Steam run, and
the distinct release/acceptance artifact identities.

## Inventory controls

`retail-audit-20261216-pair-bc` passed 22 of 24 IP cases on `27388784` and `c5960e645`.
The host ring stayed open for 22 s after `toggleinventory`. That run had no frame-level input
trace. The guest saw the native INT 2 requirement instead of liquid amounts. In `ending` the host
also rejected eight duplicate destructions immediately before logging eight materials and zero
products. Both peers had eight terminal rows. `CraftWorldProjectionTests` reproduced the extra
command and repeated scene notifications, including a third peer observing a failed craft.

`retail-audit-20261217-pair-a` used the same installed build and revised probes. All 18 cases
passed in 363.4 s with zero case errors. Warning pairs below are host/member.

- `remote-backpack-nested` (76.9 s, 0/0) recorded Tab down at host frames 6599 and 6705 and
  member frames 10212 and 10348. Each viewer's key-down answers advanced from 6 to 7 and 11 to 12.
  `HandleInput` ran twice across each sample. Pause and the Online modal were off. Both center and
  top-edge closes cleared focus, ring, panel and slots. The earlier timeout remains unexplained.
- `remote-liquid` (132.0 s, 2/1) started with host/member INT 12/0. Swapping 1 and 2 in both
  ownership directions produced eight native English readings. Only INT 2 showed 26/500 mL and
  the two components at 17 and 7 mL. The probe restored both scores. Manual and quick pours
  produced two sounds per client. Cancel, denial and rejoin added none.
- `retail-layer-9` (94.6 s, 8/3) kept one permanent effect at tolerance 40 per player through
  arrival and restore. Both clients kept 185 ground items with fingerprint `94F69E821772D639`.
  `save-continue` (54.1 s, 5/2) and both character cases passed in the same group.

## Session boundary

The packet receiver admitted bidirectional frames without a lobby and repopulated cleared traffic
and peer timestamps. The registry-wide regression failed before the receive guard. Sixteen focused
network and lifecycle tests passed after the guard. In the [two-client Steam repeat](../done/1.0-transport-handover-identity.md#december-16-invitation-and-transport-checks),
the expired room left both receive counters empty. The live invitation triggered one callback.
Both marked lights survived reconnect and both transport changes. Neither client logged a packet
with an illegal direction while disconnected. The number of packets Steam sent is unknown.

The [shared build](../../evidence/acceptance/retail-1.1-inventory-and-continue.md#december-16-shared-build)
also checks ownership across solo Continue and hosting. The joining player received both the
saved partial damage and a block placed during the solo interval. The archive and the host's
snapshot carry the material of each damaged block, including cells with no terrain-diff row.

## Openables

The IP control on `fb0d4d1a5` used build `27388784` on both clients. In `retail-audit-20261215-lock-c`
the host reached native progress 1 with zero pain and zero remaining health. Its crate disappeared.
The same runtime identity on the guest, displaced six units, still had 2,000 health after eight seconds.
Both clients had zero case errors. The live lookup used a point collider and the restore reduced identity
to a cell centre. E1 now carries the generation and exact building identity. The December 17 `lockpick`
case passed with each client opening a distinct same-cell creation while both peers retained the untouched
sibling. `mounted-building` checked the generated mount and openable contents before and after Continue;
`drop-mid-transfer` kept the item on the host through a lost acknowledgement and member rejoin. These
cases do not claim pointer-targeting coverage: the lockpick fixture invokes the native open call and drives
the native hand. See the [closeout record](../../evidence/acceptance/retail-multiplayer-audit-20261217.md).

`retail-audit-20261215-pair-a` on `0bb78e4a2` and game `27388784` passed `lockpick`, `role-clearing`
and `late-join` in 117.9 s of suite time. Both openers reached 1 with zero pain. Both scenes lost only the
first creation, kept its same-cell sibling at 2,000 and then lost the sibling after the guest's own turn.
Case warning/error counts (host, guest) were (0/0, 0/0), (3/0, 0/0), (3/0, 2/0). The test entered
`Openable.OnUse` directly and drove the native hand with virtual input. It did not exercise pointer targeting.

## Repeated entity snapshots

On the same pair, eight one-entry snapshots of an existing crate grew the guest's scene cleanup list from
2 to 10 in 24.194 ms while there was still one matching object. The allocation counter returned zero even
for the old allocating path, so it is unavailable on this runtime. Replaying a spent spike returns
`AlreadyInState` before effects run.
Expected duplicates go to debug logging. Missing targets and unapplied states remain visible.

`retail-audit-20261215-pair-b` on `283912c1d` and `27388784` passed seven IP cases in 292.5 s.
The same eight snapshots took 1.763 ms in this sample. The count stayed at two and the member kept
the original instance. Both openers completed. Host and guest counted 359 ground items on arrival
at depth 1 with the same fingerprint and zero missing, duplicate or unknown IDs. They paired 39
animals and both saw the selected shadecrawler before removal. Host/member warnings were 0/1 for
`lockpick`, 265/516 for `layer-arrival`, 1/0 for `mine-blast`, 0/0 for both `enemy-pairing` and
`enemy-kill`, 6/5 for `late-layer-switches` and 2/1 for `late-join`. All case error counts were zero.
Unity emitted 256/512 sprite tiling warnings across the client logs. Seven point-addressed
damage events per client found no target. In `retail-audit-20261216-pair-aw` on `c1aa71d39`,
one member logged the same lookup failure at (7.9, 403.7) for 14.97765 damage. The logs did
not identify the original entity. The send path treated a moving animal as a building and
could save a health fact at a position the animal had already left.

Moving targets use their host roster ID. The host applies a member's hit only to that live
binding. Other clients play the confirmed effects and take live health from the roster stream.
The building tables and their proximity checks exclude animals. An animal can still contribute
its native drops to a trap event. A missing binding never falls back to the body at that point.

On `e7ca7842c`, `retail-audit-20261216-pair-az` passed 23 of 24 cases. The member reported
seven damage with its copy at the blade, four units from the host copy. The blade stayed at
400. Both peers saw 113 then 33 health, but the member counted three decreases. In `-be`,
recording every change showed 120, 113, 106 on the member against 120, 113 on the host.
Neither peer ran the member's local collision. The first batch after a hit already included
its damage. Initializing the prediction from that batch charged the same seven twice. The
guest now starts from the last known host health at the time of the attack.

`retail-audit-20261216-pair-bf` on `0450abab0` passed 24/24 in 304.1 s. The two IP pairs
recorded 18/0 and 8/0, then 17/0 and 7/0 host and member warnings/errors. Both copies showed
120, 113, 33. Only the host ran the death routine. Both counted two sounds, blade wear 168.762
and 141 ground items with fingerprint `8C67235FE16FAB7F`. No repeat damage appeared.

## Retained materials

After `crafting-vessel` in both `-az` and `-bf`, the host saw the guest's same surviving canteen
go from slot -1 to 0 three times, once per carried registration. The case had only checked the
20 mL left and the owner. A state digest without a slot replaced the known slot in the kernel.
Repeated registration projected -1 back to the host's view until the next character snapshot.
The native owner never moved the vessel. In simulation the host's own and a nested guest vessel
also kept the original 30 mL, and a stale transfer entry could change a pack's former contents.
The [crafting rule](../../design/mechanics/crafting.md#rules-and-states) applies the final state
through the current holder. The live check also reads the slot on both peers and the native owner.

On `742882a57`, `-bg` passed 24/24 in 344.9 s. In `crafting-vessel` (39.3 s, 3/1 warnings,
zero errors) each vessel went from 30 to 20 mL. Both clients kept the guest's canteen in slot 0
and the host's in a pack in slot 3. Each product went to its crafter. Neither vessel moved in the
following 20 seconds. The launcher cancelled `-ba` on a pause. The independent `-bl` run passed
both cases in 170.1 s. `retail-inventory` (90.6 s, 8/4 warnings) kept tube 674309865473 in pouch
622770257921 and tube 670014898177 in slot 2 across Continue on both peers. `layer-arrival`
(150.8 s, 262/517 warnings) also passed. Neither case logged an error.

## Remote body lifetime

In `-bg` the host still removed a lantern from a former connection's display cache 179 seconds
after departure. A separate `/heal` stored 100 blood and zero bleeding, but the display first
learned of the mended limb from a snapshot. Another report still claimed 98.38 blood and a limb
bleed of 12.19. Four regressions reproduced stale clone ownership, reapplication of old bleeding,
the missing display event and a pending heal after `/kill`.

Member removal drops the display cache and pending instruction. The archive keeps the character.
Only a successful heal instruction awaits a reset result. Once accepted, the body updates the host
and the other members through the limb event. Each display copies the settled values and keeps
the inventory. Vitals rows carry the accepted reset ID. The owner ignores earlier rows even after
confirmation. A failed send budget, instruction expiry or body exit releases an unconfirmed wait.

## Retail effects and medical controls

`retail-audit-20261215-pair-c` ran `50eb692ae` on both IP clients with build `27388784`.
Eleven of twelve cases passed in 238.8 s. Both clients kept the same flare identity and their
original local copies. Both saw the open sprite, light and decay 1 after activation. Remaining
conditions were 0.999901 and 0.999920. Each client's staged native and remote shatter produced
one common particle, one tinted special particle and one sound. Ordinary destruction played only
the common particle. Restoring a destroyed object played nothing. These checks used a staged
sprite and flag without a loot roll. The [enemy pair](../done/enemy-combat-order-policy-kernel.md#verification)
passed. `run-settings` gave `eldercount=4` on both clients under Desolate.

Host/member warnings were 1/0 for `crafting`, 5/0 for `crystal-shatter`, 0/5 for `prosthetic`,
9/1 for `run-settings`, 10/10 for `save-continue` and zero for `lockpick`, `flare`, `world-census`,
`craft-panel`, `enemy-pairing`, `enemy-kill` and `medical-shrapnel`. All error counts were zero.
`medical-shrapnel` failed. Its driver sent positions without a held piece. The host counted three
removals and no slips. In tests both operator roles could remove a piece after losing their grip.

`retail-audit-20261215-medical-control` used the same pair and build, with a seeded limb and
virtual hand hits in `ShrapnelMinigame.Update`. A normal host slip left three pieces, took 5.235
skin and added 11.366 pain on the patient. Lifting each piece produced 2, 1, 0 and `Completed`.
On an immediate guest slip the operator saw skin loss 4.691 and pain gain 13.314. The patient's
skin stayed at 100 and pain stayed at zero. Host/member warnings were 3/0 with no errors.
`BreakGrasp` can run before the first update postfix observes the grab. Report that grab at the
shared position before the slip and reject unheld coordinates on both send and receive.

The census matched 1,901 buildings and no live shards. The `glassshards` prefab had
`BuildingEntity` and `GroundGlass` but no `Item`. `WorldGeneration.DamageBlock` (build `27388784`,
lines 877-963) sets the drop bounds. Block 25 can drop `foliage` at condition 0.5 to 1.
Block 7 can spawn a building and cannot produce an inventory item.

`retail-audit-20261215-pair-d` used `fdb7b350a` and the new ground-glass probe on two isolated
IP clients running `27388784`. Four of five cases passed in 87.2 s. `medical-shrapnel` passed
with 4/0 host/member warnings. The host slip left the guest at 94.765 skin and 11.366 pain.
The same-frame guest slip reached the host at 95.309 skin and 13.314 pain. Each patient retained
three pieces until extraction and finished at zero. `world-census`, `block-sync` and
`block-reconcile` passed with 0/0 warnings. `ground-glass` failed with 0/0 warnings. The guest's
prosthetic lost 10 skin and the contacted copy disappeared. After six seconds the host still had
both same-cell copies and the contacted creation in its recovery table. No case logged an error.

## Retail contacts

`retail-audit-20261216-pair-af` on `b80b2b592` moved a runtime blade into a bound shade on
the member only. Native entry and stay both decreased the copy's health. Roster refresh hid both
writes by restoring 120 HP, but the member retained wear 260.7 instead of 400 and played a sound.
In `-ag` on `2f786b7b7`, both member physics callbacks fired with zero native writes or sounds.
Two host contacts took the shade from 120 to 40 and then removed it on both sides. Only the host
ran the death routine. Both blades went from 400 to 260.7 to 168.762 with two sounds apiece, and
both clients counted the same 145 ground ids without omissions or duplicates. `mine-blast` passed
in the same IP run. Warning/error counts were 5/0 and 1/0 for the blade and 0/0 and 1/0 for mines.
The test uses the native colliders with staged motion. Body contact correction is covered in the
three-peer relay test. Native limb presentation and loose-item contact need separate live evidence.

`retail-audit-20261216-pair-y` on `9c020ff0c` left the offscreen host coil at 29.47 seconds
when the member's had rearmed. A loose bandage rose 17.38 units on both sides but only the host
heard the launch and entered cooldown. On `6c63dfeac`, `-z` rearmed both coils after 30 seconds
with the host camera still away. Only the member took damage. The fence, limb launch and electric
crystal passed. Host/member warnings were 1/0, 2/0, 0/0 and 0/0. The object probe could not find
its declared type. `-aa` used the same IP build with the corrected probe. Both launches passed
without warnings. The loose bandage had one native host launch, one sound on each side, no shake,
matching IDs and 353 matching ground items. All three pairs ran on `27388784` with no case errors.

Each `retail-audit-20261215-pair-` group here ran over IP on two isolated copies of retail
`27388784`. Both clients verified 39 deployed files. Warning pairs below are host/member.

- `e` on `3310e8d68` passed four of five cases in 67.2 s. The census matched 1,993 buildings.
  `world-census`, `block-sync` and `block-reconcile` had 0/0 warnings and `medical-shrapnel` 5/0.
  `ground-glass` failed with 0/0 warnings. Its probe missed the single-frame loss of 10 skin.
  `Limb.Update` converts that loss to 0.5 prosthetic wear and restores the skin on the next update.
- `f` on the same build passed one of two cases in 40.7 s. The revised glass check passed with
  0/1 warnings (a carried boot recovery). Guest prosthetic muscle ended at 199.5, host boot
  condition at 0.99. Bare host and guest lost 39.236 and 37.556 skin, 20 muscle and acquired five
  pieces each. The other body stayed intact. Only the contacted token disappeared from both scenes
  and the host's recovery table, for both creators' same-cell pairs. `coil-contact` failed with 0/0
  warnings. Two guest `Shock` calls in one frame lowered skin from 1,500 to 1,279.069 once. The
  host played two shocks and still emitted charged particles at cooldown -0.290.
- `g` on `743d38696` passed six cases in 98.1 s. The host received and applied one shock. Guest
  skin was 1,286.844 after each call, host skin stayed at 1,500. Both stopped emitting, with 30 s
  and 29.837 s left respectively. `world-census` (1,874), `block-sync` and `block-reconcile` had
  0/0 warnings. `medical-shrapnel` had 5/0 including a redundant end after completion, `ground-glass`
  1/0 (bleed divergence) and `coil-contact` 4/0 (inventory recovery). No case errors in `e` to `g`.
- `h` on `743d38696` passed two of three in 81.7 s. Two calls to the native fence trigger with
  separate guest foot colliders injured both feet. Guest skin fell to 1,466.221, host stayed at
  1,500. Both displayed the hit sprite, with 10 and 8.187 seconds of sound cooldown respectively.
  A physical guest limb collision launched at vertical speed 65. The host stayed standing at zero
  vertical speed. The pad cooldowns read 15 and 14.473 seconds. Each event arrived and applied
  once. A side placement failed to sustain contact with the cactus.
- `i` on the same build failed the single cactus case in 55.7 s. Landing on top without moving
  away caused five separate native hits while the observer was sampled. Each sent 10 damage.
  `j` passed in 51.4 s after moving the guest back on first injury. Guest skin went from 1,500 to
  1,490 then 1,480.008, staying upright. A virtual hand lifted the spine in the native minigame.
  The piece count went 1, 0, 1 after recontact. Each touch reported once with 0.472 and 0.476 s
  remaining. Both copies went from 100 to 90 to 80 health. The host retained 1,500 skin and zero
  pieces. All `h` through `j` case windows had zero warnings and errors on both clients.
- `k` on `743d38696` failed both controls in 70.9 s. `medical-shrapnel` recorded 5/0 warnings,
  including an extra guest end request after the last piece already completed the operation.
  `electric-crystal-contact` recorded 0/0 warnings. Both staged copies carried one native electric
  effect. The guest's first touch left 1,373.438 skin and started a 30-second cooldown. The host
  applied that event once, then its own touch 0.55 s later reduced it to 1,398.824 skin and knocked
  it down. Neither case logged an error. This tests `Touched` on a known effect, independent of
  the layer 8 property roll and the crystal's loot.
- `l` on `668c01660` passed all nine in 115.6 s. Each operator removed three pieces after a slip.
  Each session completed once with no refused end. The electric crystal event arrived and applied
  once. Guest skin fell to 1,385.172 and both copies reported 30 seconds of cooldown. The host's
  immediate touch left it standing with 1,500 skin. `crystal-shatter`, `world-census` (1,944),
  `ground-glass`, `coil-contact`, `barbedwirefence-contact`, `jumppad-contact` and
  `electric-crystal-contact` recorded 0/0 warnings. `medical-shrapnel` recorded 4/0 (two slip
  reports and two bleed discrepancies) and `cactus-contact` 4/0 (inventory snapshot corrections).
  Neither client reported a case error. See [remote body lifetime](#remote-body-lifetime) and
  [retained materials](#retained-materials) for the follow-up checks.

The [Continue and three-client checks](../../evidence/acceptance/retail-1.1-inventory-and-continue.md#continue-and-character-selection)
cover menu return, late join, portraits, slot isolation and command drafts.
