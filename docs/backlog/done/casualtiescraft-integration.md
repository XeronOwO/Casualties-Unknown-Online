# Migrate CasualtiesCraft to the CUO mod framework

- Status: Done
- Priority: Medium
- Category: Mod integration

## Outcome

Install CasualtiesCraft separately and keep progression across joins and saves. The MIT contribution
lives in `src/CasualtiesCraft` with its own notice. A repository split remains optional.

## Run sheet

- [x] Import the licensed artwork and port the declarations, translations and recipe data.
- [x] Wire the five options, recipe controls, crafting qualities, gating and commands.
- [x] Adapt tools, wearables, containers, projectiles, structures and interactions.
- [x] Adapt medical effects, surgery, world events and persistence.
- [x] Verify the standalone package, restart selection, host and guest behavior and saves.

## Player journey

Use native inventory, crafting and medical screens. Keep base worlds independent. Detect missing or
mismatched copies before entry. A wearer chooses belt visibility. Only the user spends fuel or applies
a dose. Distinguish drinking, injection, drawing blood and topical treatment. Fill the jetpack, belt
and held tool in order. Check blackout, early recovery, relapse, removal, transfer, death and restore.

A placed charge arms on contact. A skilled user can disarm it safely. Damage or fuse expiry detonates
it once. Tables and notes are selectable without obstructing movement or inheriting crate actions.
Preserve facing and sterility. Check rejection, removal, late arrival and restore.

Draw with a shaft in the other hand or load it into an empty hand from eligible storage. Swapping hands
or losing the bow cancels the draw. Everyone sees one release. Only the shooter sees a guide. Check
wear, damage, breakage, recovery, support removal, loading restrictions, friendly fire and self-hits.

Learning from the note or checklist lasts for the reader's expedition. Give the note bonus once.
Show equipment, table and blood requirements in the reader's language. Use the declared cell sizes
in the checklist, roll and consumption (pump 300, feeder 50, jammer 100). The source swapped two.
Explain unsafe attempts. Reserve one table per operation and release it on interruption. Only the
patient incurs costs and complications or receives a chip and the personal story change.

## Source inventory

The 1.4.0 port includes 39 items, three liquids, three placed objects, two crafting qualities, 62 sprites
and English and Chinese catalogs. Its MIT notice covers the contribution. Exclude local builds, the old
loader and multiplayer libraries. Keep the 138 active [recipes](../../design/mechanics/crafting.md) distinct,
including 943 ingredient slots, 26 repairs, 19 liquid outputs and 25 prior-craft checks. The plushie starts
disabled. Six personal surgery gates are independent of ten exclusions from random blueprints.

Five inactive recipes have no definition (foliage cereal, salvaged circuits, open stone fruit and both wood
scrap conversions). Both syringes hold 200 ml despite one obsolete translation. Check CUO battery saves
independently of the unused legacy provider. Test the eight commands alongside the five options and recipe rules.

## Content identity and registration

Use `casualties_craft` for the mod and `casualties_unknown` for the game. Declarations own paths such as
`arrow`. Check kind and owner before resolving references. The recipe key `casualties_craft:recipe.dryfoliage`
is distinct from its output `casualties_unknown:dryfoliage`. Reject old prefixes, aliases, malformed or bare
keys, ambiguous slots, wrong kinds and shadowed entries. These checks include initial vessel contents.
Only this catalog treats an absent minimum as zero. The import drops 518 explicit zeroes, writes 55 former
implicit thresholds of 0.9 and keeps the native default in the public API. The source checks found all
110 native items and 25 liquids. The 159 focused, 8,565 functional and 950 repository checks passed.

Two simulated peers registered 183 declarations each. The game assembly and a snapshot of its liquid
registry accepted all 138 recipes in order without duplicates after refresh. Both ends of quality matching
use the same identifiers, including five native item qualities, blood and the two custom workbench qualities.
Trader and corpse pools use five and two entries for the two source weights. Absolute drop rates can vary.
The 228 focused, 8,573 functional and 950 repository checks passed after isolating test loaders from installed
assemblies and [fixing the music tests](../done/player-music-sync-playback.md#parallel-test-reliability).
Use the root Release build, test and format commands for these checks. They do not instantiate Unity prefabs.

## Reverse crafting

The native recipe packs scrap at 90% condition or better with 10 ml of biochemical fluid. Unpacking one cube
produces one scrap at 90%. The panel and console resolver now preserve intermediate condition, reject trials
without a net gain and bound alternatives as well as cycle depth (eight). The game still decides skill rolls
and consumes materials. Two tests first reproduced inflated condition and loss of a fallback. The 68 checks
then covered empty cycles, insufficient fluid, summed conditions, a wide graph and repeated production.
The real chain reader could neither start with fluid alone nor get pristine metal from one cube.

## Recipe access and settings

Local preferences control wearable order and belt visibility. The host controls loading, arrow self-injury,
[damage to other players](../../design/game/combat.md#player-combat) and five recipe categories.
Store the shorter allow or deny list for each category. Preserve choices across language
and order changes. The simulated pair restored the guest's own rules on disconnect. All 138 switches
round-tripped within packet limits. Personal unlocks never bypass host restrictions. Keep recipe indices,
learned blueprints and history. Exclude disabled intermediates and random blueprint results. The policy
passed 218 focused and 950 repository checks.

On the [treatment build](#direct-treatment), give the guest a scrap cube. Use `craft-drive` to list and
pin the scrap metal recipe that takes a cube. In Rules open Materials and operate its checkbox through
`online-toggle`. A generic button intent leaves the checkbox unchanged. Disabling the recipe cleared the
pin and changed selection from 141 to 0 in the open guest panel. A queued make left the same cube intact.
Re-enabling restored row 141 without repinning it and crafting succeeded. Each peer counted 358 objects
and zero missing rows. Both logged six warnings in total, two offline Steam errors and no exceptions.

## Liquid effects and recovery

Five liquid handlers distinguish ingestion, injection and topical use. Transfusions add blood and oxygen.
Breathing replenishes the reserve, which covers a deficit. Five indicators show its state. The host stores
each patient's balance by run. Report doses at initialization and changes every half second. Only the
returning patient needs oxygen. Observers receive volume for rendering.

`CasualtiesCraftMedicalTests` exposed two wrong topical actions and a missed single guest. A simulated reset
restored 750 ml and 100 oxygen on the host, 375 ml and 50 on the guest. A 75 ml dose during loading gave
450 ml and 60 on the guest. The host rejected another player's row. A new world reset both. Release based
on `552bb1bbe` passed 125 focused, 8,583 functional and 950 normative checks and changed-file format.

### Blood appearance

The health panel scales the selected patient's blue fraction to blood volume and body size. At 2,500 ml
new bleeding turns blue. Old stains and vomit stay unchanged. A three-peer test sent each stain once
per observer. Invalid or replaced definitions fell back to normal blood.
Release based on `b47d8b834` passed 74 focused, 8,599 functional and 950 normative checks and format.
On the [command build](#commands-and-inventory), open the guest's chart locally and on the host.
After Continue and a descent, `craft-blood` read a full overlay and 15 blue air and water emitters on
each chart. At 1,250 ml both read 5/19 fill and no blue emitters. Removal hid both overlays. The host's
own chart stayed clear. The images never took input. This measures emitters, not rendered stains in water.

## Equipment and vessel checks

The belt delivers up to 500 units per tank. Shock follows three seconds of blackout or a relapse within five.
The coil offsets five weight units and keeps mass positive. A powered bag cancels contents weight.
Ten failing admission cases exposed ambiguous vessel actions. In `fcba0f192` the towel, bottle, jug,
syringe, injector and spray declare distinct native actions. In `ef25213ea` a simulated guest received
a ground battery at 20% then 70% charge. Pickup removed both ground rows. Restoring a checkpoint
produced one belt containing one charged cell. These tests substitute scene readings.

Release passed 226 focused, 8,634 functional and 950 repository checks and format (workspace load warning).
Use `CasualtiesCraft`, `ItemDeclarationParity`, `ItemSnapshotSimulation`, `RestoredWorldItem` and
`WorldItemCondition`. See the carried power and surgery checks below.

## Salvage, cutting and placement

Cut the main-hand device from inventory at 10 INT or higher. Protect favorites. Recover batteries, contents
and liquids before dismantling. A powered machete can cauterize a bleeding limb. Other cases use native
amputation. Check empty cells, occupied inventory slots and placement refusal.

The 26 salvage recipes contain 83 parts. Comparing the catalog against the declarations confirmed every part,
its condition and its order. Tests cover the skill threshold, favorites, missing owners, namespaces, final use
and action registration. A charged machete uses the native attack and medical routes. A successful board
placement uses the game's block writer.

Two failing tests identified missing placement sounds and swing. Recognize the native placeable tag and
swing only on a condition cost. Admit wood, rubber and steel sounds. The Release build, 253 focused and
950 repository tests and format passed. See the [live checks](#commands-and-inventory).

## Installing and updating

Extract the base once. Install Pinyin Search locally and CasualtiesCraft on every peer using that world.
New mods start enabled. Change that preference under Mods and restart. Package paths stay distinct.

Release checks on the working tree based on `ead63fd60` passed with no build warnings or errors. Run
`tools/test-plugin-files.ps1 -Configuration Release -BepInExDir <game-dir>` to create disposable full installs.
Both orders passed initial base installation, single and paired add-ons, a base update and an add-on update.
Settings stayed unchanged. Verification rejected both a corrupted add-on and a missing DLL. The manifest checks
covered all three player packages and all four development and acceptance selections. A temporary
`-Edition All -Acceptance` deployment matched all 65 files. The loose and packed Mono probes and 950 normative
tests passed. On the [treatment build](#direct-treatment) use `native-mod-settings` to find the installed
add-on, disable it and read `mod-startup`. The restart notice appeared while the active list retained it.
Submitting the switch restored the original choice. `CasualtiesCraftStartupTests` booted the real add-on
against separate configuration files on simulated peers. Restarting either side disabled it, the mismatch
prevented entry, and re-enabling it on the next boot admitted both.

## Buildings and explosions

The three sprites belong to their structures. Only the charge is solid. The host checks ownership,
position and permissions. A charge has a 0.8-second fuse. A bag needs a cell and condition at or below
0.0005. The host uses the carrier's position. Guests play the blast once. Simulation covered foreign
assets and scenes, spoofed centers, unknown bags, invalid health and duplicates. The 165 focused tests,
950 repository checks and format passed.

On Release `ae9228a89` both offline IP clients verified 61 files and passed `crafting`. Use
`item-provide` and guest `item-use` at (6, 3). In `craft-structures` the 1 × 1 explosive had 20 health
and cost 0.1. Disarming failed even with 10 INT. Host contact left one mark each. Logs showed unreadable
textures and a refusal. Retain readable textures and match one-based hands to zero-based slots.

Release `094cb4448` passed 8,662 functional and 950 normative tests and format verification. Both isolated
offline IP installs matched 61 files, with identical CasualtiesCraft assembly SHA-256
`0413DC7F0EF7D7FD2E0375C45516AC5D176DD24164C28550BFBD1AD20984AB72`. Both verified patches and enabled
the add-on. `crafting` passed. Repeating the placement steps above left one charge at 7 INT and removed it on
both peers at 10 INT with no mark. The guest picked up the same pack at 0.9, placed another charge aiming
(-6, 3) and retained 0.8. Host contact left zero charges and one mark per peer. No texture or packet errors.
Each client logged two Steam errors in offline mode. Ten host and eleven guest warnings included offline mode,
examples and seven actions still to port. Four guest objects briefly awaited custody rows at join, then matched.

Give the guest one scrap cube. In `craft-drive` list the visible scrap metal recipe using that cube and make
its reported index. One cube disappeared. The guest held one new piece at 0.90 and the host recorded the
same instance and condition on the guest. Both `item-row-check` reads counted 404 live objects and zero
missing rows. These actions exercise the actual game methods, without testing pointer hit areas.

## Archery in two offline IP clients

Each Release below verified 61 files per client and passed `crafting`. Provide a bow and a shaft with
`item-provide`. Use `aim-at-world`, hold and release attack with `stage-bind`, and read `craft-archery`
on both sides. Each run logged two offline Steam errors per client.

- `efd8c8e79` passed 82 focused and 950 normative checks and format. A guest shot arrived stationary.
  A three-peer test confirmed both directions. Preserve rotation, spin and velocity on relocation.
- `816cc22fb` passed 8,680 functional tests, 950 repository checks and format. Both saw full draw
  and matching velocities, only the archer a guide. A shaft at 0.721 fell on both after `block-break-at`.
  A guest recovered the same shaft at 0.881. A seated shot aimed down. Twelve static writes warned.
- `73a3d9423` passed 246 focused, 950 normative and format checks. Drawing after 51 seconds seated
  worked. No static warnings. Continue restored 0.92747 condition and physics but the sprite lagged.
  Move both the body and the visible transform.
- `48def80be` passed the same focused, normative and format checks. Both assemblies matched SHA-256
  `C93285CDDC59B4BA67CBA1AB15924CF885F032C59E459C2813C2D3D4DEC9C72F`. The aiming ray identified
  the closed shuttle door as the first obstacle. Place block 6 at (515, 1017–1019) in front of it.
  The seated guest fired at (11, 505.6). Both saw one shaft at (2.50086, 506.6416), 263.03 degrees,
  0.87440 condition and 62.80219 damage on support (515, 1018). Use `/save`, `leave-world`,
  `continue-run` and guest `character-confirm`. Both recovered the same identity, condition, visible
  and physical poses and support. Pick up the shaft, wear a quiver and load it with `craft-equipment`.
  Drawing emptied the quiver into the free hand. Release pinned the same shaft at 0.75634 on both.

## Carried power

On `48def80be` equip the guest with a charging belt, half-powered coil and half-powered reboot device
using `item-provide` and `craft-equipment`. The coil changed weight from 0.5 to -5. A shock ended the
blackout at 0.4 charge. Continue kept the dropped bag, cell and bandage but reverted both worn charges.
Two tests reproduced the gap. Apply passive wear revision and custody checks to direct contents.

Release `390def8bd` passed 128 focused, 8,683 functional and 950 normative tests and format. An initial
temporary acceptance-host build failed. The functional suite passed on rerun. Both offline IP deployments
matched 61 files and add-on SHA-256 `D02D98300EF60ABF8521BC3703C1C7F14BF3A1CAED97EFD279B5856ED91AC44B`.
Both verified patches and passed `crafting`. Repeat the power check after the coil reaches full charge.
Before and after Continue both ledgers and the guest showed 0.4 on the device, 0.94999 on the belt and
1 on the coil. The bag continued draining under load. The host picked up that same bag with the bandage.
A guest dispenser spent 5 ml filling the belt. Both ledgers showed 1 on the belt and 0.975 on the dispenser.
The metered injector drew blood. Each client counted 376 objects with no missing rows. Each logged two
offline errors. Fourteen host and thirteen guest warnings included transient custody, examples, unbound
actions and a stale stream during re-entry. Both clients quit normally.

## Surgical equipment and discovery

The host checks the reader's checklist or nearby note, grants the bonus once and saves personal
knowledge. Six recipes and two liquids still obey host rules. Tables lose sterility every ten minutes
and 0.2 on removal. Only occupancy is transient. A restored survivor keeps their story state and chip.

`CasualtiesCraftSurgeryTests` covers intelligence thresholds, missing and weak equipment, each complication,
a second user, release, decay and dismantling. A two-node test denied a foreign checklist, a different item
and insufficient intelligence. It restored only the reader's knowledge and chip status and cleared both
for a fresh world.

Two offline IP clients ran Release `2a8eb9793` (61 installed files verified on each endpoint, add-on SHA-256
`D3C1DFD441727CF3359BC4B510754C1E997D368F7997CE0D6E7680EF3861054E`). In `craft-surgery`, only the
guest reader at INT 21 learned the recipes. Placing a pack produced one right-facing table per client.
The prepared guest operated at INT 25 with 5 L of blue blood and 93% sterility. Both saw the lamp and
occupancy. A host wielding a wrench could not dismantle it. Only the patient lost control, regained it
after 57.5 seconds, drained three cells and received one chip. Continue retained knowledge, blood, empty
cells and chip removal without another reward. This exercise used prepared gear and a successful operation.

The kit ended at 71.89% locally but both ledgers retained 100%. Continue lost the table and dismantling a
second one left a guest copy. Delayed wear now uses the carrier's revision-checked report for the kit and
all three bows. Even small losses count. The host refuses repairs through this path.

## Installed objects and delayed wear

The host records the three installed objects in the current visit, including depth and endless loop.
Continue clears the old scene as usual. The host reconstructs surviving objects only after entry.
Destruction retires the saved row and reaches current peers. A disarmed charge cannot detonate on return.

Both offline IP clients ran Release based on `77a734f8a` with the building changes, 61 verified files each,
loaded add-on SHA-256 `F3D82853E45CE48849F61F8E560C3A82EF213C6DAEE894BB77BEE5B9AF0FEA3B`.
Repeat the surgical check, place a wall charge and summon a lime note. Save, return to the menu and
continue. The kit read 0.764899254 on both ledgers before and after. The patient kept one chip. Each end
had one right-facing table with decreasing sterility, one charge at 20 health and one note at 50.
Use a wrench to pack the table at 67% and disarm the charge at INT 10. Both disappeared on both ends.
A second Continue kept the single pack at 47.4% and just the note in the world. An INT 7 reader learned
from the note as in the source. The lower skill changes its ending. Each client logged two offline Steam
errors and no exceptions. Warnings included transient inventory, vitals and stale epoch reports during
the run. There were no invalid transfusion reports. Wording was refined after this run.

## Lime pod and story notes

Layers 5–9 may replace a non-trader pod until a living member comes within 40 units. A guest can make
this discovery for the expedition. Only a reader learns the recipes. The host picks a site by depth and
sorted position, starts the heater off, marks the shower spent and supplies the items once. Preserve later
heater changes and the source table's zero starting sterility. Append four Milky notes and one traveller
note to the current language without removing another author's text.

Two offline IP clients ran Release based on `72116e181`, 61 files verified per client, add-on SHA-256
`3E0400A3E53377237FD0AA2BAFDA4BB7D0133BCC2859438E5754B7BEA621D4E5`. After `crafting`, use
`stage-layer-descent` at depth 3 and compare `craft-pod` on both ends. Of 36 pods, both selected
(-218, 138.5). Each had one note and one table, 150 ml of blue blood and 120 ml of stimulant, no original
chest, light or lore note. Move only the guest near the note and read it with `craft-structures`. INT rose
from 21 to 22 and only the guest learned. Use `craft-pod` in heat mode through the native button.
Both reached hot and kept that state and one set of supplies through Continue. The next layer had 36 pods
and no replacement, note or table. Each side logged two offline Steam errors and 256 Unity sprite tiling
warnings on descent, with no exception. Layer staging skipped travel. The note pool checks cover repeated
loading and preservation of prior entries, not random selection frequencies.

## Commands and inventory

The working tree based on `73548ecb2` passed 104 focused tests, 950 repository checks and format. Two
offline IP clients verified 61 Release files each and passed `crafting`. The add-on hash was
`7E8E1B2BDB5AD3B5728933124E76DBF74A16AE43C73F1587A06612087C685CEF` before copy edits.
That build prefixed the actions with the mod ID and defaulted to the cursor. [Current commands](../../design/mechanics/console.md#casualties-craft-commands) use short names and player selectors. Both cheat
gates refused guests independently. After a grant the overlapping host used `level_18 player`, the guest
`level_25 @s` then `level_21 player`. Each changed only their skills. A multi-target unlock was refused.
Guest `blueblood` set 250, added 125 and removed the reserve. Host queries read 373.59 after decay and
zero on the host. Only the guest learned from `unlock_brainsurgery`. Use `brainsurgery_prepared @s`
and read `craft-surgery` and `craft-structures`. Both saw one table. A duplicate was refused.
Host `oploots`, save and Continue retained 203 carried entries on both, including three powered bags,
60 shells, the guest's kit, three full devices, 5,001 ml and personal discovery. On layer five
`locate_lime_lifepod` matched both pod readings at (-257, -141.5). No pod was reported on layer one.
The guest's loadout left the held machete in place. Both counted six bags and 120 shells across 1,223
live items without duplicates or missing rows. Each logged two offline Steam errors and no exceptions.
The 15 host and seven guest warnings included stale streams and temporary inventory discrepancies.

Use `item-provide` and `item-use` on the guest. Cutting a screen returned glass and a board for 0.05 wear.
Both read block 11 at (514, 1021) after one board cost 0.1. Swinging a powered machete cost 0.01.
After `wound-seed` on limb 4, select it and use `limb-use`. The blade fell to 0.48 and skin lost 12.
Bleeding fell from 7.61 to only 7.49. The host overwrote the local reduction.

## Direct treatment

The host subtracts each dose once per limb, independently of passive clotting. Use `wound-seed` on limb 4,
select it with the panel closed and use the powered blade via `limb-use`. Read both sides with `limb-read`.
Heal, prepare a guest kit and use the table. Read the head throughout surgery and check the patient.

An initial full report failed when muscle health also changed. Isolate each treatment from that report.

After separating the report, 241 focused tests, all 8,715 functional and 950 repository checks and format
passed. Release built cleanly. Format warned while loading the workspace. Both offline IP clients verified
61 files and passed `crafting`. SHA-256 on the working tree based on `9134b8681` matched across the pair.

- CasualtiesCraft `8E7177DAC4F5EE2F2F210C424FECD0502C5E52D8EA69E19978516064EBB5FBEB`
- Game Adapter `7DD6C50DD39754B00FB6B536CC0CB6920B441D1EA6241DC05CA56D6F95852F50`
- Runtime `B546C5D1AB377EE82AAF552F6F3319B7493333FEECE43BA02CCD03861D829BF5`

The injury dropped the blade. After pickup the same blade spent 0.01 and the guest lost 12 skin.
Bleeding fell from 10.819 to 2.106 locally. The host read 2.07 and credited 8.59 once. After 61 seconds
of surgery the patient regained control. Both had 357 objects and zero missing rows. Continue kept one
chip, kit condition 0.612447 and head total 6.291. No refusal or exception. Before Continue the host
logged four warnings and the guest five, including transient inventory and a stale stream. Both logged
two offline Steam errors.

## Player contact under latency

Render clones lack colliders. Each real body checks its visible path and records the limb and body
velocity at contact. The host checks the sender, release, scene, rules and unobstructed trajectory. Take
the earliest valid contact along the path. After a solid impact, allow earlier reports up to 350 ms
from passage. Never infer a hit from silence. Arrow damage to others and self remain off by default.

On Release based on `3ed2935bd`, both offline IP installations verified 61 files each and passed
`crafting`. Clear (12, 481) to (48, 489) with `/fill`. Add a wood floor at y 480 and wall at x 42.
Use a metal bow at (18, 483.65) and a plastic shaft. Aim at (31, 484.6). Start `arrow-crossing` on
each peer before release. Set `net-conditions` to 65 ms outbound on each side. Enable friendly fire
in Rules. The guest saw x 22.35, 25.16, 22.35. Apply each moving sample once.

With adapter SHA-256 `A86C68D730B6A33ACAE8B47739D19C234068B4EC0470AFE43F094F3A3A23AA88`,
stage a 4.5-unit upward displacement at x 36 on first sight (`before`) or just after contact (`after`).
The early move avoided a low shot. The late move left one wound on limb 2. A rising player intercepted
a higher shot on limb 13. At 210 ms each way the guest saw contact but the report expired. Neither
body was hurt and both saw the same shaft in the wall. With damage off neither reported a hit.
Reversing roles wounded the host once but the guest saw x 42.57 revert to 20.09 on the drop echo.
`item-restings` passed. Both peers had 382 rows with none missing.

With adapter `59518C17DC4995F8E06E31E3A14B1981FA3BAFDD1CA8A184ABBFAAEC8CDE1B01` the guest
saw one release from x 22.70 to 41.49. The host sustained one wound. With damage off both saw
the same shaft at (41.499, 483.342), condition 0.87174. The local arrow slid to y 481.51 before
confirmation. Hold the first wall contact briefly pending the pin or removal. Guests leave wall damage, wear
and pinning to the host. `item-restings` passed with 397 rows and zero missing per peer.

On add-on `8DC07BAC6` (SHA-256 prefix) the guest stopped at y 483.16 and matched the pin at
483.05 without sliding. A deflected shaft later rolled back and triggered a report, which the host
rejected. Test only forward travel that began above strike speed, including the last step to a wall.

On 2026-12-29 both clients verified 61 Release files and 378 patches. SHA-256 matched per assembly.

- CasualtiesCraft `8A9C701C854008631C95FF02056FB8ABE2BF4E0ECAD906EA45C3265E5BD2DE1A`
- Game Adapter `ACDD1BF3DDC9564C645AC50C8B69EC933B88F7FB77FF74FA9A1F7BDC6870CA7F`
- Runtime `1005D4390DB3F226037096F1FD020F8C2177C9EC577D623E6A129D54E3A4F7F1`

At 65 ms each way, `after` left one wound on guest limb 2 and `before` left none. Both saw the
same pin at (41.499, 483.379), condition 0.87174. A second pass slowed to 23, rolled at 2 and stopped
at (41.494, 481.509) without a contact report. The guest shot back. Both saw the same path to x 36.96.
Only the host received a wound, once on limb 2. The guest saw one flight and no slide or rewind.
Both had 375 rows and none missing. Movement tests used a scripted displacement on an offline IP pair.
They measure timing and damage, not human reaction time or internet play. Earlier contacts from
two different targets were tested in `ArrowPassageTests`. The host cannot detect a withheld report.

The source uses relative speed. The first port applied it only to the host. Both now use velocity
at contact. Four tests included motion at 12 with and against a shaft moving at 100, giving 88 and
112. Invalid reports are rejected. Only the add-on changed on the final pair, SHA-256
`4ACCA2872F7275F515AE362E78DF57505E85EDB09F5193E357C25A2BF478F0FB`. Repeat `after` and reverse
the shooter at 65 ms each way. Both shots wounded only the target, once on limb 2. Each side had 364
rows with none missing. Both passed `crafting` and had two offline Steam errors and no exceptions.
Three host and six guest warnings included offline play, examples and temporary inventory differences.
After clearing latency, two guest warnings requested missing revisions. The host resent 1118–1119.
Both still reported 364 rows with none missing before shutdown. No separate replay receipt was measured.

## Scope and acceptance

Accepted on 2026-12-29. The source inventory maps to the optional package, startup control, rules,
commands, crafting, equipment, care and world interactions above. Joins and Continue preserve personal
and shared state in their respective scopes. The source's inactive recipes remain absent. The host
orders arrow hits by travel. See [player guidance](../../en/start/install-and-play.md#host-a-session).
Release built cleanly. The 228 focused and 8,736 functional tests passed. Format required no edits
and warned of five project references without matching metadata in its workspace.
