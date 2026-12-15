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
- [ ] Break naturally generated layer 8 crystals from both clients and check identities and loot.
- [x] Compare flare activation on a previously seen item with the same remote copy.
- [ ] Check an already active flare on a new replica and after Continue.
  `FlareScript.activated` is saveable. `Update` drives decay and light, but the sprite is set by
  `Activate` or startup. Compare sprite, remaining condition and light without repeating item use.
- [ ] Verify shared ground glass removal for shoes, prostheses and bare feet. `GroundGlass` destroys
  itself in all three paths. Keep skin loss and embedded glass on the affected player. Check the
  `CactusScript.OnCollisionStay2D` cooldown and spine, including a second touch after extraction.
- [ ] Check wildlife contact with moving traps across host simulation and guest playback. Trace each
  health write and removal once. In the earlier `mine-blast` window both clients emitted damage for
  the same seven cells and each failed to resolve seven incoming events. The guest also had three
  `TrapDropUnaccounted` refusals. Verify who executed the world effects and who owns each drop.

### World entry and character state

- [ ] Keep decision 165's CUO worlds separate from native slots. `PreRunScript` enumerates `*.sv`
  and `SaveSystem` writes GUID names. Check every native slot before and after CUO play, switching
  character during loading, repeated Continue, reconnect and the selected character on both ends.
  The three-player restore below covers distinct inventories, not multiple native slots.
- [ ] Compare arrival and restore at depths 4, 5 and 7. `run-settings` samples `eldercount`, but
  verify the resulting layer 5 population. Check the layer 6 layout, layer 8 crystal state, first
  layer Foggy exclusion and the spawn-relative stalactite check against the shared generation.
- [ ] Measure each player's first five seconds after generation. `Limb.GetArmorReduction` adds 10
  while `timeSinceFinishedGeneration < 5f`. Leave the native calculation in charge. Check standing
  at the layer boundary and last stand from depth 8 with permanent addiction on the owning client.
- [ ] Compare the consumed fraction for hot sauce and ice cream, the cooked flesh use action and
  food handoff. Check spent ingredients and ownership for the closed stone fruit recipe, combined
  tweezers, belt storage, material pouch exclusions and rope/canvas ageing across a save.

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
  with the three [engineering tasks](../README.md#todo). Keep optional gameplay and Together compatibility low priority.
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
