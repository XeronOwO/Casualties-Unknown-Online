# Retail multiplayer audit

- Status: In progress
- Priority: High
- Category: Native parity and multiplayer verification

## Scope and evidence

The installed Steam build on December 15 is `27388784`. Its `Assembly-CSharp.dll` SHA-256 is
`5F6C7BB747CD1F7D65756CAF41ECA3AC9162F8CF956DDF8DCB59A09464911773`.
Recheck the install before a new run. Preserve native controls, shared-world ownership and each
player's own input and body judgments. Group compatible checks and identify both client builds.
The [previous sweep](../done/1.0-regression-sweep.md#december-15-repeat-and-recovery) combined three builds.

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
- [ ] Compare the consumed fraction for hot sauce and ice cream, the cooked flesh use action and
  food handoff. Check spent ingredients and ownership for the closed stone fruit recipe, combined
  tweezers, belt storage, material pouch exclusions and rope/canvas ageing across a save.

### Deep layer controls

`retail-audit-20261215-pair-q` and `-r` ran over IP on retail `27388784` with `0b214791a`
and `54b4025ef` respectively. Both clients finished each tested layer once. Both excluded Foggy
on entry and lost the native 10-point armor bonus at the first observed tick at or after five seconds.
Layer 3 had 388 and 395 ordinary stalactites, all below the native limit. Layer 6 matched on both
clients and after Continue with 158 and 156 ice stalactites and 881 and 867 ground items. Layer 8
matched with 2,093 and 1,831 shatterable entities, 892 and 743 crystal effects and 269 and 283
ground items. These runs measured placement and effects, leaving live crystal breaks open.

On layer 5 Desolate, both clients placed four elders. In `-q` the member remade three on entry and
all four on Continue. The host reused 201 of 205 bodies on restore. In `-r` both clients retained all
four elders through entry and rejoin, only the host simulated them, and it reused all 216 bodies.
The initial terrain still diverged after placement. Three guest block hits arrived during generation.
The save and restore each held 676 item rows. A later foliage drop entered break operation 348,
then 351, 353 and 355 replaced it before flush. Only 355 closed, leaving one host object without a row.
Host/member warnings for layers 5, 6 and 8 were 5/2, 521/514 and 11/3 in `-q`, then 29/3,
529/516 and 11/3 in `-r`, with zero in-case errors. Each layer 6 run included 512 Unity sprite
tiling warnings per client. `-q` also reproduced a member reporting a replayed mine press despite
the old case passing. Its crate reader treated the census array as an absent count.

`retail-audit-20261216-pair-s` ran `96be5034d` on the same retail build over IP. On layer 5 the
two clients agreed on all four original elders, the terrain at placement and completion, and 607
ground items on arrival. The host saved and restored `610/1BA02F7261FDABAF`. Both clients matched
all 610 live items on rejoin. A loading probe still caught `SpiderHandler.CheckForBlockDamage`
once on the guest on arrival and once per side on restore, even though the terrain hashes matched.
Host/member warnings were 7/2. Block sync, reconciliation and break sound all passed with 0/0
warnings. Neither side logged an in-case error.

`retail-audit-20261216-pair-t` ran `fa7ecf59f` over IP on `27388784`. Layer 5 passed with zero
loading hits on both sides on entry and rejoin. Each retained four elders and both matched the terrain.
The save and first Continue matched `651/116299D5C099E031`. Both live scenes then matched 659 items.
A spike at (-65.8, 252.0) fired and lost its support. All three scrap drops survived the second Continue.
The host restored 91 surviving seats but refused the missing spike's earlier activation, one of ten
world-entity rows. The host-contact leg of `mine-blast` then produced one native result on the host,
one replay on the guest, one warning sound and one result sound per side and 672 matching items.
The guest-contact leg lacked a clear site. Host/member warning and error counts were 5/0 and 3/0
for layer 5, 10/2 and 1/0 for the second Continue and 1/0 and 0/0 for the contact case.

`retail-audit-20261216-pair-u` used `9b555ba42` over IP on `27388784`. Both clients heard one
spike activation, lost the same seat, matched 668 ground objects and restored without a second
sound. The host applied six world-entity rows with none refused. Layer 5 and the later Continue
passed. Layer 8 started with 2,020 crystals, 848 effects and 271 ground objects on each side.
Each native touch played both sounds once per side and rolled zero drops. Repeated guest replay
at a cell centre after Continue removed the next crystal 0.131 units away. The host kept it.
The contact case found one host simulation, one guest replay and 272 matching objects but failed
its immediate log check. The final host log contained one flush for that position. Host/member
warnings were 5/2, 9/5, 6/3 and 1/0 respectively, with no errors in the four cases.

`retail-audit-20261216-pair-v` ran `645c74756` over IP on `27388784`. Both clients counted
1,985 crystals and 869 effects. Each invoked the native touch on a different generated target.
Both saw one break per target, one of each sound and no collateral break on repeated silent restore.
The two rolls yielded no items. Nonempty loot is covered in simulation. The saved and restored
ground fingerprint was `270/2DAD39A83D3BF834`. Each side also pressed a mine. Each press had one
host result and one guest replay, with matching ground counts of 271 then 273. Host/member warnings
were 8/5 for layer 8, 1/0 for the two presses and 0/0 each for the pad and electric crystal. No errors.

`-w` on the same build triggered 4,353 rejected player or limb updates. The permanent addiction
challenge can place two players' supplies before either scene report. Every later attempt to add
one owner then failed validation against the other. `-x` on `9c020ff0c` registered both before
entry. Both kernels retained both identities at start, arrival and Continue. The native boundary
test found rock under both players. With the ordinary roll chance at zero on layer 9, the member
received 300 seconds and 40 units with zero withdrawal. The host recorded only the member's result.
The save and restore matched `166/668783D2761A8691`. A separate two-Continue test kept the guest
item ID and owner. Host/member warnings were 24/8, 8/3, 7/2 and 10/2 for layer 9, run settings,
Continue and repeated re-entry. No rejected player updates or case errors.

`retail-audit-20261216-pair-ab` ran `e56833e1b` on retail `27388784` over IP. The two challenge
items kept their original, distinct identities in both kernels and each owner's hand or slots at
start, layer 9 and Continue. Each owner kept one permanent effect with tolerance 40. All five
items per player fit the restore without appending any. The member's last stand reached the host
at 300 seconds with no host roll. Both `starting-supplies` and `retail-layer-9` passed with 0/0
and 9/5 host/member warnings and no errors. A transient missing carried projection was logged
while the member rejoined. The final inventory check found no extra grant.

### Native presentation and data

- [ ] Check native crafting container names and swatches, pinned duplicates, rippable examples and
  dynamic item labels in Chinese. Keep translated suffixes local. Exercise forced Unifont, scrolling,
  offhand minigame orientation and prosthetic repair at two scales with CUO overlays active.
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

- [ ] Compare native interactions, items, medical effects, environmental events and quest outcomes
  with the retail game. Start with successful lockpicking, the exact object opened on each client,
  adjacent objects and restore. The old case passed with progress 0.948 and the crate still at 2,000 health.
- [ ] Check reconnects, repeated layer changes, resource growth and stale events. Trace the 275 late
  packets in the [Steam test](../done/1.0-transport-handover-identity.md#steam-and-ip-on-build-27388784),
  distinguishing duplicate presentation from repeated effects. Keep same-lobby handshakes working.
- [ ] Exercise concurrent item operations, nested containers, trade, death, treatment and departures.
  Compare item IDs and owners on reconnect, including a third member where needed.
- [ ] Review menus, native frames, scaling, focus, mouse gestures, command completion and Chinese text.
  Check screenshots, drafts, scrolling, empty Enter and input after modal dismissal.
- [ ] Audit ownership across the adapter, kernel and Mod API. Follow the [enemy decisions](../done/enemy-combat-order-policy-kernel.md)
  with the three [engineering tasks](../README.md#todo). The [difficulty switches](../todo/retail-difficulty-options.md)
  are a separate run settings task. Keep Together compatibility low priority.
- [ ] Measure frame costs, allocations, reflection, network traffic and high object counts. Use the
  same workload for before and after readings. Look for avoidable setup and wait costs in acceptance.
- [ ] Verify the solution, package and install identity. Run compatible IP groups from one build,
  including crash recovery and two-member cases. Record failures, retests, coverage gaps and the
  separate Steam invitation path. Keep release ZIP evidence distinct from the acceptance build.

## Session boundary

The packet receiver admitted bidirectional frames without a lobby and repopulated cleared traffic
and peer timestamps. The registry-wide regression failed before the receive guard. Sixteen focused
network and lifecycle tests passed after the guard. A Steam repeat remains open.

## Openables

The IP control on `fb0d4d1a5` used build `27388784` on both clients. In `retail-audit-20261215-lock-c`
the host reached native progress 1 with zero pain and zero remaining health. Its crate disappeared.
The same runtime identity on the guest, displaced six units, still had 2,000 health after eight seconds.
Both clients had zero case errors. The live lookup used a point collider and the restore reduced identity
to a cell centre. E1 now carries the generation and exact building identity. Check both opener directions,
the surviving same-cell sibling, the original generated mount after Continue and concurrent drop ownership.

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
Unity emitted 256/512 sprite tiling warnings across the client logs. Inspect seven unresolved
point-addressed damage events per client and the item custody diagnostics independently.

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
  Neither client reported a case error. Check the timing of bleed and inventory reports separately.

## Continue and character selection

`retail-audit-20261216-pair-ae` used `b80b2b592` on retail `27388784` over IP. The fixture routed
the native writer and menu enumerator to a separate directory on each client. In a new run each
native writer produced two distinct GUID names with readable compressed data. Directory reads
stayed at the two setup accesses per client through menu return, portrait selection, Continue and
rejoin. All four name and content hashes survived. Both real filesystem views also kept their
two existing `.sv` hashes. No native menu row or selected path appeared. `native-slots` passed in
69.4 s with 6/4 host/member warnings and no errors. This exercises the original writer in a CUO
run, without opening a standalone single-player session.

The `retail-audit-20261215-pair-` runs below used two isolated IP clients on `27388784`. Each
verified 39 deployed files. Warning counts are host/member. Errors are noted separately.

- `m` on `668c01660` passed all three in 249.8 s. `flare-continue` (7/8) saved a single lit flare
  at 0.599796 condition. The new owner and observer objects retained its ID, open sprite, light
  and decay of 1 at 0.593223 and 0.593191. `worlds-page` (0/0) named two save points and a limit
  of ten backups. `save-continue-reentry` (11/14) retained the guest item ID, two marked enemy
  positions and one removal across two restores. All 93 geysers started. On each menu return
  the guest built a new host body in `PreGen` and logged six `BrokenItemUpdate` warnings for the
  flare. The roster still reported the remote in-world after this client's world disappeared.
- `n` on `668c01660` passed two of three in 97.6 s. `character-choice` (1/1) selected Milky on
  the host and Dune on the guest. `character-continue` (4/1) switched both picks to Experiment
  at the menu. The host recovered Milky and ignored a further same-frame pick. The guest received
  its record before starting but spawned as Experiment on both screens. Both native files per
  client retained their name and content hashes throughout, with no native rows or file selected.
  `late-layer-switches` (0/0) retained Unchipped on both clients.
- `o` on `17d9fe572` passed four of five in 222.8 s. `flare-continue` (6/3) kept the guest's
  creation count at one through menu return. Neither client logged a broken item update. The
  restored lights and sprites matched at 0.593340 and 0.593599 condition. `character-continue`
  (4/1) restored Milky and Dune on both screens, with the native slots unchanged. `late-layer-switches`
  (0/0) passed. `remote-removal` (0/0) saw the host's clone count go from one to zero, then the
  host sent another run 2 invitation to the guest who had just left. The guest started loading the
  old world during `character-choice` (3/2) and reported one missing layer decision when the session
  ended. The Continue retry must stop for each member that has already arrived.
- `p` on `0b214791a` passed all six in 267.4 s with zero case errors on either client.
  In `layer-arrival` (263/518), both clients finished once per layer and showed one correct title.
  At depth 1 both drew modifier 13 and matched all 329 ground items on arrival and rejoin. An item
  removed while the guest was loading stayed absent. At depth 2 the host cleared the ground and
  both counts stayed zero through rejoin. Unity sprite tiling accounted for 256/512 warnings.
  Temporary custody mismatches cleared on both clients. `flare-continue` (5/2) kept the guest's
  body creation count at five through menu return. Both clients restored the same lit flare with
  its open sprite and decay of 1 at 0.593795 and 0.593922 condition (stored 0.599646).
  In `remote-removal` (0/0) the guest stayed in the lobby with no body or pending entry. All four
  subsequent retries for that run had zero recipients. `character-choice` (1/1) and `character-continue`
  (4/1) restored Milky and Dune on both screens without touching the native slots. `late-layer-switches`
  (0/0) retained Unchipped. Steam IPC was unavailable at startup, so this run covers IP only.
  Both managed clients closed and the existing save and configuration hashes matched after exit.

## Three-client UI and restore

`retail-audit-20261215-ui-a` ran `0bb78e4a2` on three isolated copies of `27388784` over IP.
All seven cases passed in 249.3 s. `settings-page`, `console-completion`, `worlds-page`,
`host-rule-toggles` and `two-member-private-chat` recorded 0/0 warnings/errors on the host and
first member. `run-settings` recorded 3/0 and 1/0. `two-member-continue` recorded 6/0, 15/0
and 16/0 on the host, member and second member. Their own bandages retained swatches 3, 5 and 7.
The host saw two distinct owners with one item each and zero orphans. A new line while reading
history moved the offset from 246 to 270, left one unread and preserved the draft. Returning to
the latest line cleared the unread count. An offline recipient left the unsent draft intact with no echo.
Frames showed the settings rows and Chinese descriptions beside literal selector values.
All three managed clients closed. The pre-existing save and settings hashes matched after exit.
