# Retail 1.1.0 inventory, generation and Continue

The [retail audit](../../backlog/in-progress/retail-multiplayer-audit.md) identifies the game assembly.
The case names and build IDs below identify the CUO versions used on each pair.

## Carried items

`retail-audit-20261216-pair-ai` on `2f786b7b7` recorded the same 150 mL bottle on both peers.
The host refused the guest's first use about 0.2 seconds after pickup because the character report
still described the previous inventory. A teammate gesture now resolves the current owner and item
tree from the ledger. The next character report can follow the action.

`retail-audit-20261216-pair-aj` on `dd73ae1f5` passed `medical-blood-draw`, `retail-food` and
`remote-item-pair` over IP in 145.3 seconds. Host/member warning counts were 0/0, 1/2 and 6/5, with
no errors. Two guest drags gave the host 100 and 50 mL from 30 mL hot sauce and 120 mL ice cream.
Only the recipient got the native heat (5 and 2.5) and cooling (12 and 6) effects. The bottle went
from 150 to 50 to 0. Cooked flesh triggered one member `Eat(8.5, 1, 1)` and one terminal row.
Opening the fruit by hand kept its ID and slot on both sides. Both transfer directions combined
tweezers and bandages from 0.75/0.5 to 0.25/1. The inserted, ejected and reinserted favourite battery
retained 0.375 charge and capacity 50 after rejoin. The logs also showed a second destroy request
at the end of the food frame and clone rows lingering until the next report after battery insertion.

`retail-audit-20261216-pair-ak` on the same build showed the native bag sprite and half-alpha swatch,
one pinned canvas count of 1/2 and canvas as a rippable example in English. The guest's wrench fell
to 0.99333 after opening a packed fruit. The local 250-minute canvas and rope aged under accelerated
native decay, while the host rows stayed full for the entire 12 second check. Continue was not reached.

`retail-audit-20261216-pair-al` on `6db1582f2` passed `retail-food`, `retail-inventory` and
`remote-item-pair` in 164.0 seconds over IP. Warnings were 0/0, 9/4 and 3/2 respectively, with
zero case errors. The second destroy was absent. Both peers saw the worn pouch accept scrap metal
and exclude ammunition. The belt accepted the torch. The guest selected a recipe using a fruit in
a swatch 3 duffel bag. Its icon and tint matched, and the pin and rippable example matched `-ak`.
Crafting retired the closed fruit, gave its new open item to the guest and left the wrench at
0.99333334. Continue preserved those IDs, owner, wear and the aged canvas and rope at 0.85 and
0.75 on both peers. Each log still recorded one stale battery row after reinsertion.

`retail-audit-20261216-pair-am` on `6263065a7` passed `starting-supplies`, `remote-trade`,
`layer-arrival`, `drop-mid-transfer`, `retail-inventory` and `battery-charger` in a 335.8 second IP run.
Neither client logged a case error or stale battery row. `remote-item-pair` failed on the host's
first merge after the guest completed all operations. Both peers still showed 0.75 and 0.5 bandages
after a valid release over the guest's instance. The host refused the pair before asking its owners.
Delaying either bag's character report reproduced that refusal in the session tests.

`retail-audit-20261216-pair-an` on `8c5641fb8` passed all seven IP cases in 351.5 seconds.
`console-completion`, `medical-peo`, `remote-backpack-nested`, `remote-liquid`, `retail-inventory`,
`remote-item-pair` and `remote-container-transfer` recorded 0/0, 3/1, 0/1, 5/3, 9/3, 5/2 and 4/3
host/member warnings and zero case errors. Both transfer directions now combined the actual pair.
The guest's recipe preview matched the bag sprite and swatch. With the installed Chinese language
table temporarily selected it showed `帆布背包`, one `帆布 (1/2)` line and the canvas example.
Both copies of the same flashlight showed the local suffixes `高`, `低`, `爆闪` and `关闭` at 37%.
The base name had already been cached in English. This exercise changed the suffix in memory and
restored the locale, it did not test a fresh Chinese launch.

Both clients used the forced native Unifont path, scrolled and skipped native text and kept the
chat draft. The offhand minigame hand rotated about 100 degrees with opposite blade and grasp
directions. Native prosthetic repair missed at 31 units and snapped at 29 on scales 0.75 and 1.5.
Patient muscle went from 70 to 75. A 0.1175 sheet was spent, and a 0.12 sheet retained 0.0215.

## Deep layer controls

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

## Load and traffic

`retail-audit-20261216-full` used `d4d5303de` and game `27388784` in two concurrent IP pairs.
The first pair passed 57 of 59. `medical-bandage` sampled the patient before host convergence.
An older vital report could also overwrite a newer wound. `retail-layer-8` passed the crystal
comparison but exceeded the 40 s session wait on Continue. The second pair passed 38 of 42.
`battery-charger`, `battery-charger-gift`, `scrap-eater` and `machine-continue` reached their
checks but logged `GeyserScript.Update` grid overflows. Those windows counted 263 host and 324 guest errors.
All four clients exited. Ten protected files, 28 preferences and 12,306 save entries matched.

`retail-audit-20261216-pair-ap` used four isolated local clients on `4f93b1b81` and game
`27388784`. Pair A passed `mounted-building`, `lockpick`, `medical-bandage` and `medical-shrapnel`.
At the upper grid edge the host wrote 12 cells and the guest wrote none in 100 frames. Both
restored the inactive glowplant at 39 health after a hit from 40. A guest opening a food box
produced one drop and both sides retained the same 391 ground IDs across reconnect. After
wrapping, bleeding fell from 6.941 to 6.661 on the guest and from 6.935 to 6.647 on the host.
Pair B passed `mine-blast` and `sawblade-contact`. Of 2,029 layer 8 crystals with 844 effects,
a neighbouring crystal was at (64.23217, 355.936737) and (64.4636, 355.8718) in the two live
poses. `retail-layer-8` stopped before the guest touch. All four clients exited and the
protected files, preferences and saves matched.

`retail-audit-20261216-pair-ar` used `b45f7af70` on game `27388784` in two IP pairs. All eight
cases passed with no errors. `crystal-shatter`, `retail-layer-8` and `electric-crystal-contact`
recorded 0/0, 10/4 and 0/0 warnings. Both live fragile targets were displaced in opposite
directions by 0.25 units on each client. Each produced one glass and one shatter sound locally,
no items on this roll, and one exact consumption per client. The nearest neighbour at 0.189
units survived. The 289 ground IDs matched and Continue did not replay either sound.
`mounted-building`, `battery-charger`, `battery-charger-gift`, `scrap-eater` and `machine-continue`
recorded 7/5, 2/3, 6/8, 4/3 and 5/2 warnings. No geyser overflow recurred. All clients exited
and the same protected data matched. The preceding `pair-aq` did not reach a game case. Three
sandboxed clients failed to load Mono while the sandbox service reported a communication error.

`retail-audit-20261216-pair-as` used `173866c99` on `27388784`. `retail-layer-8` passed in
139.8 s with 7/4 warnings. The healing crystal went black on both screens. Guest hunger rose
from 60 to 76.242 and remained 59.990 on the host after a second touch. The shy crystal chose
the host's first native hit despite a guest offset of 0.25 units and 25 degrees. Both exchanged
poses matched, including rotations of 263.74 and 80.69 degrees. Kinetic speed was 50 on the
guest and cooldown started on both copies. All three contacts produced one sound per client.
Continue restored the two persistent effects silently and left the kinetic cooldown clear.
`lockpick`, `medical-bandage` and `medical-shrapnel` passed with 0/0, 1/0 and 0/0 warnings.
No case errors occurred. All four processes exited and the protected data matched.

That guest started at full blood. With an injured character the host retained 70 instead of
73 after accepting a heal and receiving a stale report. `FirstContactTests` now checks the
host's blood and bleed values, the winning guest and a second touch. The native owner still
reports the other body fields. The live case samples the member's limb and both blood readings.

In `layer-arrival`, depth 1 had 2,162 buildings, 396 items and two bodies per scene. The next
description sample was 562 host frames and 484 guest frames later, about 6.1 s of unscaled game
time. Depth 2 had 5,979 buildings, 16 items and two bodies before and after rejoining. Total
objects went from 8,903 to 8,823 and 8,926 to 8,837 respectively. Managed memory changed from
373 to 433 MB and 360 to 285 MB over 36 s. These point readings cannot establish long-term growth.

`NetworkTraffic` samples cover the entire group including generation and menus. Each cell reports
the upper median, nearest-rank 95th percentile and maximum in bytes per second. A client with no
active transport can have fewer readings than its partner.

| Client | Windows | Send | Receive |
|---|---:|---:|---:|
| A host | 148 | 9,792 / 33,575 / 51,978 | 536 / 2,026 / 3,399 |
| A guest | 115 | 827 / 2,223 / 3,401 | 10,267 / 37,291 / 59,070 |
| B host | 185 | 8,917 / 29,398 / 43,108 | 827 / 2,156 / 4,780 |
| B guest | 147 | 1,108 / 2,304 / 4,857 | 9,488 / 33,231 / 40,346 |

## December 16 regression

All clients below used retail `27388784`. `retail-audit-20261216-full2` ran `707ab35c8` in two
concurrent IP pairs for 1,946.5 s. A passed 54/60 and B passed 38/42. Neither pair logged the
geyser overflow or a packet with an illegal direction for role None. The two IP-only clients
reported Steam unavailable at startup. The corrupt-snapshot case exercised recovery. All four
clients exited. Ten protected files, 28 preferences and 12,306 save entries matched.

- A guest had 72.297 blood and 75 skin after a healing crystal but reported 17.7 bleed again
  74 ms later. Returning a negative native bleed value to zero on an intact limb had been
  classified as an injury. A medical station could also treat nearby observers.
- The trader, backpack and remote trade cases had no trader on a Desolate roll. A control can
  start a world with guaranteed stock if both scenes are empty. A disagreement still fails.
  A slow poll left the cactus guest in contact past the second injury until the cactus broke.
  The fixture now moves the guest off on the first physics tick that observes an injury.
- Cargo animation had not advanced five game seconds at the deadline. The charger and gift
  cases found a partial charge and no common site respectively. The pod wait case missed a
  refusal. At the last gate the guest advanced 145 frames and 0.483 game seconds in 35.4 wall
  seconds at time scale one. The underlying slowdown remains unattributed. The tests sample
  game time and return a rejoining guest near the host. Production time scale is unchanged.

`retail-audit-20261216-pair-at` used `3ab42edc3`. A passed 4/4 in 234.4 s and B passed 7/7 in
311.3 s. These include all ten failed cases and the medical station. No case errors, illegal
directions or unknown player references occurred. Warnings are host/member, including 256
Unity sprite tiling warnings per client in several pod scenes.

| Pair | Cases and warnings |
|---|---|
| A | `retail-layer-8` 7/4, `pod-team-wait` 257/256, `last-layer-gate` 6/7, `medical-station` 0/0 |
| B | `trader` 0/0, `trader-backpack` 1/0, `remote-trade` 4/0, `cactus-contact` 0/0, `cargo-pod` 262/262, `battery-charger` 2/1, `battery-charger-gift` 6/8 |

The host's guest record went from 69.981 to 72.970 blood, 17.987 to 7.974 bleed and 50.000 to
75.013 skin. The guest saw 69.982 to 72.970, 17.988 to 7.974 and 50.007 to 75.013. Continue
restored the spent crystal silently. The station showed its beam on both clients for three
seconds before treating the winner. Guest hunger went from 60 to 79.992, skin from 50 to
65.029 and bleed from 17.99 to 8.954. The host stood 1.25 units away and retained 60 hunger,
50.21 skin and zero bleed. Its guest record read 65.032 skin and 8.946 bleed. Both cargo clocks
reached about 5.05 seconds. Trader ran before Desolate here, so this run did not exercise the
empty-world fallback.

## Replaying a saved world

`full2` passed `host-after-continue` despite 20 host messages referencing an unknown player.
Loading an IP world solo under Steam and reopening it over IP changed a carried item's owner
without updating the roster. The stronger case tracks a marked bandage across both changes
and checks the receiving member. Claimed characters, contained items, installed limbs and
applied items follow the same player mapping. An unclaimed body waits for its owner.

`retail-audit-20261216-three` on `3ab42edc3` passed settings, command completion and private chat
in a four-case run lasting 156.9 s. Frames showed the Chinese menu, settings rows and completion
list. The fourth case restored only three of four building health records. Two solo replays of
the same archive reproduced the miss. A generated item's expiry destroyed a `hydreed` while
generation was still running. A generated object also fired a spike before restore.

`retail-audit-20261216-reprofinal` replayed the same archive on `823d73727`. The host restored
all four health records and all 367 ground items, binding 318 and materializing 49. It removed
47 unclaimed generated items. A live sample found the `hydreed` at (-371.169, 131.282) with
43.63897 health and the jump pad at (-457.252, 120.000) with 326.649. The spike at (-229.201,
-50.000) remained spent. The host exited and the protected data matched.

`retail-audit-20261216-au` on `823d73727` passed five of six cases in 309.3 s. `crafting-vessel`,
`trader`, `retail-layer-5`, `two-member-continue` and `two-member-private-chat` recorded 1/2,
1/0, 9/3, 4/2 and 1/1 host/member warnings with zero case errors. The third client had no
Steam session and joined over IP. History moved from 246 to 270 when a line arrived, then back
to zero with the draft intact. The first handshake in `host-after-continue` retained bandage
`5072356376577` exactly once. The host remapped its owner and neither endpoint logged an
unknown player. The case failed with 8/2 warnings and two host errors about one missing crack.

The mid-run archive contained 508 block changes and 26 cracks. None of the cracks had an
explicit material row. On a separate boxed host `retail-audit-20261216-damage` replayed 25/26
again. The generated grid captured before replay had 25 solid cells at those coordinates.
Only (413, 679) was air, despite 30 saved damage. Three more cells broke after play resumed.
The original material of the missing cell cannot be established from that archive.

`retail-audit-20261216-crash` ran `host-crash-restart` separately on `823d73727`. The boxed
host stopped after saving. The member left the world on disconnect and recorded zero host
baselines both before and after the loss. The restarted host retained 1,935 objects and block
8 at (512, 1006), (513, 1006) and (510, 1006). The member returned in 17.2 s with one marked
item `8981141277`. The case passed in 64.7 s with 3/1 warnings and zero errors. Both clients
exited. The protected files, preferences and save inventory matched after all three runs.

## December 16 shared build

The `retail-audit-20261216-pair-*` runs below used retail `27388784` with acceptance artifact
`0.1.0+c1aa71d39a6d09e526092aaaca898bb54e211776`. Each pair used a separate IP session and save
root. A ran on the desktop and the licensed sandbox. B ran in two IP-only sandboxes where Steam
initialization failed at launch. These startup messages precede the case windows.

`av` completed all nine core cases and fourteen related cases in 369.4 s. `host-after-continue`
took 57.9 s with 7/2 host/member warnings and zero errors. At (24, 1000) the fixture set material
1 directly on an air cell and applied 30 damage. The saved `nativeBlockDamage` had `block: 1`
and `damage: 30`, with no `block-state` for that cell. All 268 terrain rows were accepted. Three
already matched the regenerated grid, so `WorldBlockStateTable` wrote 265. All 38 cracks applied.
The host read 1 and 30 after solo Continue, placed material 2 at (25, 1000) and opened the world.
The joining member read the same crack and the adjacent 2. One temporary missing carried object
during restore cleared on the next comparison. Bandage `6446745911297` appeared once before the
save and once after the first handshake. No unknown player reference appeared on either client.
