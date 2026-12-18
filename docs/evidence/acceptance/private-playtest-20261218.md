# Private playtest: item visibility and Continue

Use this record to identify the December 18 private ZIPs, check the inventory and
room-exit regressions, and distinguish a full run from focused confirmation.
Retail 1.1.0, Steam build `27388784`, Windows x64, `Assembly-CSharp.dll` SHA-256
`5F6C7BB747CD1F7D65756CAF41ECA3AC9162F8CF956DDF8DCB59A09464911773`.
See [installation](../../en/start/install-and-play.md) and the
[original controls](private-playtest-20261217.md#ground-items).

## Current private packages

The `Full` Standard and Pinyin archives in
`artifacts/playtest/friends-20261218-final/` are private friend-test packages,
not a public release. The package builder was run from a clean signed commit;
its revision is embedded in both install notes and the plugin build identity.
Each archive has 56 or 58 entries respectively, including BepInEx 5.4.23.4 x64,
`steam_appid.txt` (`4576490`), the CUO plugin folder, and separate English
`CUO-install.txt` and Simplified Chinese `CUO-install.zh-CN.txt`. Standard omits
Pinyin Search; Pinyin adds only that client-side extension. The builder verifies
all expected files and hashes before writing the ZIP.

The two clean package copies reached chainloader completion, verified 351 patch
targets, reported the session available, and logged no startup warnings or
errors. No game binaries, user data, acceptance channel, evaluator, or sample mod
are included. The previous full-package launch measured 5.88 s for Standard and
6.08 s for Pinyin. Embedded Mono passed 15 checks with compiler
reference-unification warnings. The localized-notes change does not alter runtime
code; the final ZIPs were rebuilt with a clean revision stamp.

## Superseded pt18f package

`pt18f`, `0.1.0+a0a109ee07f947fd3f2bc2f08111de02be721a0d`. These older archives
were rebuilt after testing; relative paths and SHA-256 digests matched every
entry of their respective test ZIPs. They are retained here only as historical
evidence, not as the current friend-test download.

| Full ZIP | Entries | Bytes | SHA-256 |
|---|---:|---:|---|
| Standard | 55 | 4003487 | `3F2F4E547EAF5041682D489E2FCF145F54AE8A400D80CDBE85EC3647C05C5EAC` |
| Pinyin | 57 | 4145848 | `A6CD67D52F0BFEC3771D9C89253AE2131F33388F243D07E49F5E5E4121388078` |

## Scope of confirmation

The complete 108-case IP matrix below is historical `pt18e`,
`0.1.0+95fd304d750ebd2c65111fb93ab307bc2a3eb4ba`. On production build
`383006c5`, 106 cases passed; two apparent failures were acceptance-fixture
false negatives. The fixtures were corrected, and both `medical-station` and
`electric-crystal-contact` passed against the later candidate with clean
host/member logs. That candidate's production source matches `383006c5`; the
intervening change was fixture-only.

After Sandboxie service recovery, the final two-client Steam checks completed:
cold friends-only join, reconnect, Steam-to-IP-to-Steam handoff, expired-lobby
rejection and joining the replacement lobby. `/heal @a` showed player names,
not numeric IDs. `/save`, a 30-point tile-damage change and one ordered menu
return were followed by Continue in a new lobby; the marked items and tile state
persisted. The Steam client remained running in Steam1 after the game test exited.

The warning audit covered the test logs rather than treating every warning as a
failure. All 68 item-custody windows in the full-run rollup resolved in the same
world. Twelve empty carried-item captures occurred during explicit inventory
reset, transfer or layer transitions; case readings confirmed their intended
outcomes. The save-write-interrupted case deliberately produced two corrupt
archive errors. Four exceptions from the earlier crystal fixture did not recur
after its repair. The Steam pair also logged expected stale-epoch/lobby and
fresh-test-directory recovery messages; no unresolved state divergence remained.

The friend's earlier screenshot is not fully reconstructed as an identity-by-
identity visual comparison. The repeated pile came from a transfer fixture that
deliberately dropped and replaced starting supplies, not a normal new game. In
the paired `pile18e` census both clients had the same sampled counts and
positions, including nine dog food and nine lantern objects. Keep the reported
two-light discrepancy and the trash-bag/food overlap as a visual playtest
follow-up; this record does not claim that exact screenshot was reproduced.

These checks establish a real friends-only Steam session and package startup,
not general public-WAN reachability. No tag was moved and no public release was
created.

The following times are first to last timestamp in the respective `pt18f` client
log, including startup and exit. W/E counts include startup. The live probes read
landed native items, kernel identities, occupancy and player slots, not a visual
comparison of unrelated camera projections.

| Control | Seconds | W/E | Result |
|---|---:|---:|---|
| `dryheat18f`, IP host | 38.4 | 1/0 | Desolate layer 9: 82 ground, 80 offscreen, 0 early; `33852E93ECDD77A1` |
| `drylight18f`, solo | 30.7 | 1/0 | Paradise layer 9: 192 ground, 184 offscreen, 0 early; `54AA03CD2667EB02` |
| `wake18f`, IP host | 38.0 | 1/0 | Same 192; native item updates enabled 8 visible bodies, no offscreen simulation |
| `contact18f`, IP host | 35.9 | 1/0 | 78 offscreen, 0 early; one forced host lava contact left 77 |
| `drywipe18f`, IP host | 41.3 | 1/0 | Four temporary slots emptied immediately; 372 ground plus three carried |
| `lobby18f`, Steam host | 64.7 | 2/0 | Same run in a new friends-only lobby; marked emergency light, tile damage 30, 276 ground |

All six custody intervals resolved in the same world (1.006 to 1.184 s). The
other warning was rebuilding the index in a new empty test directory. There
were no unknown, missing or duplicate ground objects at the recorded censuses.
The original plugin trees and temporarily parked patchers matched their receipts
after cleanup. Ten file hashes, 28 protected preferences and the path, size and
write-time inventory of 12,306 save files matched the pre-test baseline.

## Ninth-layer restore

On `pt18e` both peers saw both player registrations at start and after Continue.
Each still held its own challenge item: Paradise `7829725380609` and `40458409376`,
Desolate `10252086935553` and `60492305213` (host then member). Both scenes
agreed after Continue, but the Paradise ground set went from 192 to 190 and the
Desolate set from 82 to 80. Comparing only with the *current* kernel missed it.

The Desolate archive SHA-256 was `21A4CE4A54030E891D96145950FD4517B9F6E10685A22B9D057BD1DC877C1253`.
The host bound 76 items and recreated six. At frame 6380 on the desktop 10 of 80
outside enabled chunks were simulating. `smallmagazine` and `internalorgans`
were dry at (610,575) and (612,575). At frame 6381, fixed steps before the first
native visibility check put both in liquid 6 at row 574. Both were destroyed.
The boxed replay showed the same transition at frames 3803 and 3804. In Paradise
(`2ABB7A9BB3808B8D09E1B56E928E23F43F4A28285E5A597DD33A990AEB3CE896`)
the missing pair was `epda` and `circuitboard`.

`pt18f` defers restored ground physics to the native chunk and time-scale check
in `Item.Update`. Desolate frames 937 and 938 showed both items dry, outside
visible chunks, with simulation off. Paradise frame 481 had no early simulation
either. After `/save` every original ground ID was still on the ground and none
moved over 0.01 units. Total archive rows changed from 84 to 83 and 202 to 197:
the missing rows were all carried by the absent guest, confirmed by matching each
ID against the original guest character record. This follows the [present-player
rule](../../decisions/active.md) for a new cut, not a ground loss.

## Contact and inventory controls

- The earlier guest-only lava reproduction lost ground despite the host's dry
  item. In `heatc391e` the dormant host body retained vertical velocity -4.4;
  the guest received zero. Sending the guest copy through native lava contact
  at (700,683) left both at 78 (`29E6048BA959B5A2`), immediately and on recheck.
  Contact on the host left both at 77 (`48EB404E38BE0F5B`). In `contact18f`
  the same archived body started at y=173.934464 with zero vertical velocity;
  the same forced host contact at frame 1096 produced the same 78 to 77 change.
- On `pt18e` the returning dead guest restored three saved items but briefly
  published a fourth, temporary trash bag. A desktop control staged the same
  unconscious state on the host. At frame 6041 all four temporary items still
  occupied slots after the wipe. `InventorySlot.Update` dropped the bag before
  deferred destruction, allocating a new ID and a terminal row. This was not a
  persistent duplicate. Replaying the staged state on `pt18f` at frame 839 left
  zero occupied slots immediately. All four objects were detached before
  destruction. Unregistered departures stayed at zero, and slots 3, 4 and 5
  held the saved lantern, food and water. The desktop control is not an actual
  second-client death.
- In `lobby18f`, the host command save committed at 13:34:17.783. A tile at
  (24,1000) then took 30 damage. The one menu-return save committed at
  13:34:21.620 before the session ended at .625. Continue in another lobby
  restored that damage and the original emergency light with label and swatch 5.
  The 276-item ground fingerprint was `4FA7717B0D2F5AE6`.

## Repeated starting supplies

The repeated supplies in the earlier transfer fixture came from actual drops
while clearing inventories and issuing replacements. That setup is not a normal
new game. Its screenshot alone cannot establish the identity of the two reported
missing lights. In `pile18e` the two IP clients restored a copy of that pile and
repeated the kit drops. Each view had 41 visible objects of the sampled types:
9 lanterns, 9 dog food, 8 trash bags, 6 duffel bags and 9 water bottles. Both
scenes also contained two lanterns at (-366.57,-97.04) and (-218.63,409.07), a
trash bag and a duffel bag outside the view. These were present on **both** sides.

In guest frames 12894 through 12897 the resting position error against the
received targets was zero; maximum angular error was below 0.001 degrees.
After a nudge and settling, frames 15005 through 15008 also showed zero position
error and less than 0.001 degrees of angular error. A separate lantern spinning
at 0.29 degrees/s stayed supported without vertical drift. The break-drop control
skipped two objects already gone before publication; only the control bandage
remained in the sampled cell in both scenes and the saved ledger. `/heal @a`
used the displayed names for the host confirmation and guest notice. No raw peer
ID appeared. The earlier numeric answer was a presentation issue, not a failed heal.

## Full IP run on pt18e

All 108 distinct listed cases passed, including two three-player cases, the
owned host crash and the separately loaded sample mod. Four groups used two
concurrent pairs. The run took about 42 minutes, well over the eight-minute
routine target. All 23 client logs were also checked outside the case windows.

- The 74 custody warnings formed 62 intervals. All cleared in the same world.
  The sole carried-kind disagreement lasted 1.01 s during `drop-mid-transfer`
  with five acknowledgements deliberately dropped. The later drop converged.
- The two in-case errors were the corrupt-save and recovery paths in
  `save-write-interrupted`. Whole logs also contained 17 pairs of Steam and Unity
  initialization errors in offline clients and 4,864 native tiling warnings.
- Three eight-frame capture timeouts retained the prior guest snapshot. The
  transient drop, layer modifier, trap layout and crafting warnings were checked
  against later observations, not treated as proof of permanent loss. The layer
  arrival control had 340 matching items. The layer 5 control ended at 603 on
  both sides after a spike drop and two actual losses. Layers 6 and 8 matched at
  822 and 258. Cargo retained the expected four slots on both players across
  descent. The dead guest's extra terminal row is isolated above.
- The example content warnings concerned effects not registered by the example
  mod, which is not distributed. Two rejected skin events were in the staged
  medical chart case; the host sent a 15-limb correction. A late member report
  arrived 26 ms after a kick. These readings do not prove all latency conditions.

Times below are seconds. Group is shared wall time for a pair of suites;
`solo` means a separately scheduled suite, not a single player. Host and Member
are warning/error counts from the acceptance report. They are separate from
whole-log counts and are not added a second time. **All rows below are pt18e.**

| Run | Cases | Group | Suite | Shared setup | Host | Member | Host outside | Member outside |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| azA | 12 | 290.7 | 266.5 | 39.2 | 12/0 | 3/0 | 2/0 | 0/0 |
| azB | 12 | shared | 278.9 | 42.3 | 8/0 | 2/0 | 1/0 | 2/0 |
| baA | 22 | 562.3 | 550.3 | 39.7 | 538/0 | 773/0 | 4/0 | 4/0 |
| baB | 12 | shared | 504.1 | 4.1 | 29/0 | 10/0 | 1/0 | 0/0 |
| bbA | 9 | 617.7 | 598.7 | 5.4 | 545/0 | 520/0 | 1/0 | 0/0 |
| bbB | 13 | shared | 477.0 | 43.3 | 26/2 | 8/0 | 0/0 | 3/0 |
| bcA | 17 | 655.1 | 567.0 | 38.4 | 781/0 | 779/0 | 4/0 | 2/0 |
| bcB | 7 | shared | 642.9 | 39.7 | 553/0 | 529/0 | 5/0 | 4/0 |
| three | 2 | solo | 147.6 | 37.9 | 6/0 | 3/0 | 0/0 | 0/0 |
| crash | 1 | solo | 109.2 | 33.9 | 1/0 | 0/0 | 0/0 | 1/0 |
| example | 1 | solo | 43.3 | 34.7 | 0/0 | 0/0 | 1/0 | 2/0 |

## Case Windows

| Run | Case | Verdict | Connect | Setup | Body | Total | Host | Member |
|---|---|---|---:|---:|---:|---:|---:|---:|
| azA | `world-fingerprint` | PASS | 0.2 | 0.9 | 4.2 | 5.3 | 0/0 | 0/0 |
| azA | `starting-supplies` | PASS | 0.2 | 0.8 | 3.2 | 4.2 | 0/0 | 0/0 |
| azA | `crafting` | PASS | 0.3 | 0.8 | 5.2 | 6.3 | 0/0 | 0/0 |
| azA | `crafting-vessel` | PASS | 0.3 | 0.0 | 31.5 | 31.7 | 2/0 | 1/0 |
| azA | `lockpick` | PASS | 0.2 | 0.7 | 12.5 | 13.5 | 0/0 | 0/0 |
| azA | `medical-bandage` | PASS | 0.2 | 1.9 | 7.6 | 9.7 | 0/0 | 0/0 |
| azA | `give-item` | PASS | 0.2 | 3.4 | 11.4 | 15.0 | 0/0 | 1/0 |
| azA | `mine-blast` | PASS | 0.3 | 2.5 | 10.0 | 12.8 | 0/0 | 1/0 |
| azA | `sawblade-contact` | PASS | 0.2 | 0.0 | 30.9 | 31.1 | 4/0 | 0/0 |
| azA | `enemy-pairing` | PASS | 0.2 | 0.8 | 4.0 | 5.1 | 0/0 | 0/0 |
| azA | `enemy-kill` | PASS | 0.2 | 0.7 | 3.6 | 4.5 | 0/0 | 0/0 |
| azA | `mounted-building` | PASS | 0.2 | 21.3 | 59.4 | 80.9 | 6/0 | 0/0 |
| azB | `save-continue` | PASS | 0.4 | 26.4 | 43.6 | 70.4 | 4/0 | 0/0 |
| azB | `block-sync` | PASS | 0.3 | 3.4 | 5.0 | 8.7 | 0/0 | 0/0 |
| azB | `world-fingerprint-after-mutation` | PASS | 0.3 | 0.9 | 3.8 | 4.9 | 0/0 | 0/0 |
| azB | `block-idle-drift` | PASS | 0.3 | 0.9 | 8.3 | 9.5 | 0/0 | 0/0 |
| azB | `block-reconcile` | PASS | 0.3 | 1.0 | 7.4 | 8.7 | 0/0 | 0/0 |
| azB | `player-deaths` | PASS | 0.3 | 1.2 | 33.0 | 34.4 | 2/0 | 2/0 |
| azB | `medical-station` | PASS | 0.4 | 1.0 | 9.2 | 10.5 | 0/0 | 0/0 |
| azB | `jumppad-contact` | PASS | 0.4 | 3.8 | 6.4 | 10.6 | 0/0 | 0/0 |
| azB | `jumppad-object` | PASS | 0.3 | 3.7 | 5.7 | 9.8 | 0/0 | 0/0 |
| azB | `block-place-sound` | PASS | 0.3 | 2.5 | 6.8 | 9.5 | 0/0 | 0/0 |
| azB | `block-break-sound` | PASS | 0.3 | 2.2 | 5.7 | 8.3 | 0/0 | 0/0 |
| azB | `late-join` | PASS | 0.3 | 23.5 | 19.4 | 43.2 | 2/0 | 0/0 |
| baA | `medical-chart` | PASS | 0.2 | 0.9 | 7.3 | 8.4 | 6/0 | 0/0 |
| baA | `item-restings` | PASS | 0.2 | 4.5 | 5.6 | 10.3 | 0/0 | 0/0 |
| baA | `item-customization` | PASS | 0.2 | 2.0 | 3.4 | 5.6 | 0/0 | 0/0 |
| baA | `flare` | PASS | 0.2 | 2.4 | 4.1 | 6.8 | 0/0 | 0/0 |
| baA | `crystal-shatter` | PASS | 0.2 | 2.1 | 3.3 | 5.6 | 0/0 | 0/0 |
| baA | `overlay-sound` | PASS | 0.3 | 10.9 | 6.5 | 17.7 | 0/0 | 0/0 |
| baA | `settings-page` | PASS | 0.2 | 0.7 | 9.4 | 10.4 | 0/0 | 0/0 |
| baA | `console-completion` | PASS | 0.3 | 0.9 | 9.0 | 10.2 | 0/0 | 0/0 |
| baA | `world-clock` | PASS | 0.2 | 1.0 | 4.9 | 6.1 | 0/0 | 0/0 |
| baA | `pause-clock` | PASS | 0.2 | 1.1 | 5.0 | 6.3 | 0/0 | 0/0 |
| baA | `clone-probe` | PASS | 0.2 | 1.3 | 6.0 | 7.5 | 0/0 | 0/0 |
| baA | `spectator-presentation` | PASS | 0.2 | 2.3 | 16.9 | 19.3 | 0/0 | 0/0 |
| baA | `trader` | PASS | 0.2 | 3.5 | 5.7 | 9.4 | 1/0 | 1/0 |
| baA | `trader-backpack` | PASS | 0.2 | 3.9 | 11.1 | 15.2 | 0/0 | 0/0 |
| baA | `remote-trade` | PASS | 0.2 | 3.5 | 43.2 | 47.0 | 0/0 | 0/0 |
| baA | `world-drink` | PASS | 0.3 | 3.4 | 4.7 | 8.3 | 0/0 | 0/0 |
| baA | `layer-panel` | PASS | 0.2 | 0.9 | 25.1 | 26.2 | 256/0 | 257/0 |
| baA | `layer-arrival` | PASS | 0.2 | 47.9 | 106.1 | 154.1 | 264/0 | 514/0 |
| baA | `craft-panel` | PASS | 0.3 | 0.7 | 5.2 | 6.2 | 0/0 | 0/0 |
| baA | `prosthetic` | PASS | 0.3 | 0.8 | 5.1 | 6.3 | 0/0 | 0/0 |
| baA | `run-settings` | PASS | 0.2 | 0.0 | 32.2 | 32.4 | 2/0 | 0/0 |
| baA | `extra-challenges` | PASS | 0.2 | 19.3 | 58.2 | 77.7 | 9/0 | 1/0 |
| baB | `retail-layer-5` | PASS | 0.3 | 16.7 | 92.9 | 110.0 | 3/0 | 1/0 |
| baB | `host-after-continue` | PASS | 0.3 | 0.8 | 61.5 | 62.6 | 2/0 | 2/0 |
| baB | `native-slots` | PASS | 0.4 | 20.8 | 73.7 | 94.9 | 6/0 | 1/0 |
| baB | `medical-tourniquet` | PASS | 0.3 | 1.3 | 11.1 | 12.7 | 5/0 | 4/0 |
| baB | `medical-splint` | PASS | 0.3 | 3.9 | 8.4 | 12.5 | 2/0 | 2/0 |
| baB | `medical-injection` | PASS | 0.3 | 4.1 | 14.4 | 18.8 | 0/0 | 0/0 |
| baB | `medical-peo` | PASS | 0.3 | 0.0 | 37.8 | 38.1 | 2/0 | 0/0 |
| baB | `medical-blood-draw` | PASS | 0.3 | 1.4 | 19.0 | 20.7 | 0/0 | 0/0 |
| baB | `medical-cpr` | PASS | 0.3 | 3.6 | 12.3 | 16.2 | 3/0 | 0/0 |
| baB | `medical-shrapnel` | PASS | 0.3 | 3.4 | 9.8 | 13.5 | 0/0 | 0/0 |
| baB | `retail-food` | PASS | 0.3 | 3.5 | 13.1 | 16.9 | 0/0 | 0/0 |
| baB | `retail-inventory` | PASS | 0.4 | 18.7 | 56.1 | 75.1 | 6/0 | 0/0 |
| bbA | `retail-layer-6` | PASS | 0.2 | 23.2 | 93.7 | 117.1 | 519/0 | 514/0 |
| bbA | `retail-layer-8` | PASS | 0.2 | 28.5 | 110.7 | 139.5 | 6/0 | 0/0 |
| bbA | `retail-layer-9` | PASS | 0.2 | 14.3 | 73.3 | 87.8 | 6/0 | 1/0 |
| bbA | `retail-layer-9-desolate` | PASS | 0.2 | 13.2 | 70.0 | 83.3 | 10/0 | 0/0 |
| bbA | `world-census` | PASS | 0.2 | 0.8 | 3.1 | 4.1 | 0/0 | 0/0 |
| bbA | `remote-removal` | PASS | 0.2 | 0.8 | 5.8 | 6.8 | 0/0 | 0/0 |
| bbA | `pod-team-wait` | PASS | 0.2 | 40.6 | 19.1 | 59.9 | 1/0 | 1/0 |
| bbA | `last-layer-gate` | PASS | 0.2 | 21.2 | 60.7 | 82.1 | 3/0 | 3/0 |
| bbA | `character-solo-lock` | PASS | 0.2 | 0.6 | 6.4 | 7.2 | 0/0 | 1/0 |
| bbB | `ground-glass` | PASS | 0.4 | 0.8 | 7.2 | 8.4 | 0/0 | 0/0 |
| bbB | `coil-contact` | PASS | 0.3 | 4.0 | 34.9 | 39.2 | 1/0 | 0/0 |
| bbB | `cactus-contact` | PASS | 0.3 | 5.1 | 9.9 | 15.3 | 0/0 | 0/0 |
| bbB | `barbedwirefence-contact` | PASS | 0.4 | 4.0 | 5.2 | 9.6 | 0/0 | 0/0 |
| bbB | `electric-crystal-contact` | PASS | 0.4 | 4.1 | 4.8 | 9.3 | 0/0 | 0/0 |
| bbB | `give-container-sound` | PASS | 0.4 | 4.2 | 9.3 | 13.8 | 0/0 | 1/0 |
| bbB | `crafting-outcome` | PASS | 0.3 | 3.7 | 4.4 | 8.5 | 0/0 | 0/0 |
| bbB | `real-drag` | PASS | 0.3 | 2.0 | 7.1 | 9.4 | 0/0 | 0/0 |
| bbB | `drop-mid-transfer` | PASS | 0.4 | 28.8 | 16.8 | 46.0 | 2/0 | 1/0 |
| bbB | `save-write-interrupted` | PASS | 0.3 | 2.2 | 31.2 | 33.7 | 1/2 | 0/0 |
| bbB | `save-continue-reentry` | PASS | 0.4 | 44.5 | 71.0 | 115.9 | 9/0 | 0/0 |
| bbB | `remote-item-pair` | PASS | 0.4 | 30.9 | 54.4 | 85.7 | 6/0 | 3/0 |
| bbB | `remote-container-transfer` | PASS | 0.5 | 3.7 | 25.2 | 29.4 | 7/0 | 3/0 |
| bcA | `medical-dose` | PASS | 0.3 | 0.8 | 11.7 | 12.8 | 1/0 | 1/0 |
| bcA | `console-heal` | PASS | 0.2 | 6.1 | 7.3 | 13.6 | 0/0 | 0/0 |
| bcA | `eat-sound` | PASS | 0.3 | 1.7 | 5.4 | 7.3 | 0/0 | 1/0 |
| bcA | `flare-continue` | PASS | 0.3 | 23.9 | 31.0 | 55.1 | 4/0 | 0/0 |
| bcA | `worlds-page` | PASS | 0.3 | 0.7 | 6.4 | 7.4 | 0/0 | 0/0 |
| bcA | `radiation-line` | PASS | 0.2 | 0.8 | 4.7 | 5.8 | 0/0 | 0/0 |
| bcA | `role-clearing` | PASS | 0.3 | 1.0 | 15.6 | 17.0 | 0/0 | 0/0 |
| bcA | `run-end` | PASS | 0.3 | 7.2 | 9.7 | 17.2 | 0/0 | 2/0 |
| bcA | `character-choice` | PASS | 0.2 | 0.0 | 23.7 | 24.0 | 0/0 | 0/0 |
| bcA | `character-continue` | PASS | 0.2 | 20.6 | 28.1 | 48.9 | 3/0 | 0/0 |
| bcA | `late-layer-switches` | PASS | 0.2 | 0.8 | 2.9 | 3.9 | 0/0 | 0/0 |
| bcA | `remote-backpack-refresh` | PASS | 0.3 | 0.8 | 15.2 | 16.3 | 0/0 | 0/0 |
| bcA | `remote-backpack-nested` | PASS | 0.2 | 2.6 | 70.7 | 73.5 | 0/0 | 0/0 |
| bcA | `remote-liquid` | PASS | 0.2 | 35.7 | 71.8 | 107.8 | 2/0 | 0/0 |
| bcA | `endless-heart` | PASS | 0.2 | 2.3 | 47.9 | 50.5 | 769/0 | 774/0 |
| bcA | `net-conditions` | PASS | 0.2 | 0.7 | 37.7 | 38.7 | 2/0 | 1/0 |
| bcA | `host-rule-toggles` | PASS | 0.2 | 3.1 | 13.7 | 17.1 | 0/0 | 0/0 |
| bcB | `cargo-pod` | PASS | 0.4 | 12.6 | 67.9 | 80.9 | 261/0 | 260/0 |
| bcB | `battery-charger` | PASS | 0.2 | 50.2 | 30.1 | 80.6 | 2/0 | 0/0 |
| bcB | `battery-charger-gift` | PASS | 0.3 | 26.8 | 33.8 | 60.9 | 6/0 | 6/0 |
| bcB | `scrap-eater` | PASS | 0.3 | 52.3 | 45.4 | 98.0 | 5/0 | 0/0 |
| bcB | `machine-continue` | PASS | 0.3 | 23.9 | 55.4 | 79.7 | 10/0 | 2/0 |
| bcB | `mercenary-route` | PASS | 0.3 | 22.9 | 77.4 | 100.5 | 262/0 | 257/0 |
| bcB | `ending` | PASS | 0.4 | 19.9 | 77.5 | 97.7 | 7/0 | 4/0 |
| three | `two-member-continue` | PASS | 0.2 | 1.2 | 50.0 | 51.4 | 3/0 | 1/0 |
| three | `two-member-private-chat` | PASS | 0.2 | 2.6 | 53.5 | 56.4 | 3/0 | 2/0 |
| crash | `host-crash-restart` | PASS | 0.3 | 20.9 | 52.9 | 74.1 | 1/0 | 0/0 |
| example | `sample-mod` | PASS | 0.2 | 0.7 | 6.6 | 7.4 | 0/0 | 0/0 |
