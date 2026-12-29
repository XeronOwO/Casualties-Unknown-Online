# Migrate CasualtiesCraft to the CUO mod framework

- Status: In progress
- Priority: Medium
- Category: Mod integration

## Outcome

Players can install CasualtiesCraft as a separate CUO mod, use its features in a shared world and retain their
progress across joins and saves. Keep the project under `src/` with a clear boundary so it can move to its own
repository later. No split is scheduled.

## Run sheet

- [x] Import the licensed artwork and port the declarations, translations and recipe data.
- [ ] Wire the five options, recipe controls, crafting qualities, gating and commands.
- [ ] Adapt tools, wearables, containers, projectiles, structures and interactions.
- [ ] Adapt medical effects, surgery, world events and persistence.
- [ ] Verify the standalone package, restart selection, host and guest behavior and saves.

## Player journey

Players deliberately install the add-on, see it in the Mods tab, and use the game's inventory, crafting list,
equipment slots and medical screen. A player without the add-on can continue to play a base world. A shared
world using the content requires compatible active copies. Switching off the mod must leave the current world
untouched until shutdown. A missed dependency or a mismatched join must explain the problem before play.

Wearing a charged reboot device should wake its wearer after a sustained blackout. Recovery, death, removal or a
change of wearer cancels a pending shock. A second blackout shortly after a shock needs a shorter delay. A
charging belt powers loose cells and installed batteries until it runs out of fuel. Each viewer can hide or show
the contents without affecting any other player. Using the dispenser fills the jetpack, then the belt, then the
fuel-powered tool in hand. Other liquids stay in the bottle. A charged coil offsets carried weight and a powered
gravity bag cancels its contents' weight. Check loss of power, handoffs, drops and restores on both peers.
Observing a copy of the equipment must never spend fuel or repeat effects.

When treating someone, a syringe should start its usual injection activity, a metered injector should give one
dose or draw blood from inventory, and a spray should stay on the skin. Drinking should retain each bottle's
dose. Filling equipment with fuel should never offer to feed another player. Use the same declaration to
identify these actions on the operator and host.

Placing an explosive uses one charge at the aimed surface. A dynamic collision arms it. Removing it with a
wrench and sufficient intelligence must not detonate it. Damage or an expired fuse must produce one blast,
including for a nearby guest. Placing the table consumes the carried table and preserves its sterility and
facing. It loses sterility over time and when dismantled. The table and note can be selected without blocking
movement. They must display their own art and have no inherited crate behavior. Check rejected placement, late
arrival, removal and restore.

Holding a bow and an arrow should let the archer draw, aim and release in one action. A free second hand
can take a shaft from suitable worn storage, without displacing another item. Other players should see the
draw and one shot. Changing hands or losing the bow must cancel the draw. A wall can hold a surviving arrow
until it is collected or its support breaks. Check damage, wear, breakage and the host's separate loading,
friendly fire and self-hit rules. A spectator cannot fire a second copy of the same shot.

A player who reads the lime pod note or understands the checklist learns the surgical recipes for this
expedition. Other players still explore for themselves. The note grants experience only on first discovery.
Returning, changing layers and restoring a save must keep that knowledge. Show the actual kit, nearest table
or carried spare, worn equipment and transfusion status in the reader's language. A fully charged device
must count as ready. The source's final roll swapped the two smaller cell sizes. Use the declared sizes and
the item descriptions for the checklist, roll and consumption (pump 300, feeder 50, jammer 100).

With a kit in hand the player uses the installed table. Show why an unsafe attempt cannot start. Reserve
the table for one patient and show the occupied table to everyone. Interrupt cleanly on death, lost table,
departure or world change. Apply costs, complications and recovery only to the patient. A survivor receives
one chip and keeps the resulting personal story state. No other player's controls or story should change.

## Source inventory

The 1.4.0 source has 39 item declarations, three liquids, three placed objects, two crafting qualities and 138
active recipe declarations. Keep repair and alternate outputs distinct. The five options cover wearable order,
belt contents and three arrow rules. Preserve per-recipe controls. There are eight command registrations. The
gameplay work includes arrows and bows, cutting and salvage, batteries and containers, the fuel dispenser,
portable cooking, explosives, equipment, the lime pod and note, blue blood, mind recovery, the surgical
checklist, equipment, operation and aftercare. Treat commented examples separately from live registrations. The
legacy provider for battery saves is commented out at startup. Check real battery state through the CUO
persistence path.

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

Two local preferences control wearable order in inventory and belt visibility. Three arrow rules and five
recipe categories belong to the host. Each category stores the shorter list of allowed or disabled names in
the mod's BepInEx file. Reordering the list, changing language or closing a category must preserve choices.
Distinguish repairs and variants, explain restrictions to guests and restore their own rules on disconnect.
Two simulated peers tested disabling and restoring scrap recovery. All 138 controls round-tripped through
reopen within packet limits. Check the panel, pins and rule changes during play.

Hide disabled entries, clear stale selections and pins, reject queued crafts and exclude disabled intermediate
steps. Keep indices, learned blueprints and craft history. Personal unlocks can bypass intelligence without
overriding a host restriction. Exclude restricted outputs from random blueprint rolls without retry loops.
The optional recipe access policy passed 218 focused and 950 repository checks. The 15 music tests and the
remaining 8,555 functional checks passed separately before the parallel test repair above.

## Liquid effects and recovery

The five liquid handlers distinguish drinking, intravenous use and skin contact. Topical use cannot deliver
a transfusion or food. Drinking concentrated nutrients uses the neutral food type. Injection raises viscosity.
A transfusion adds blood and an oxygen store. Breathing replenishes the store. A deficit draws from it.
Five indicators cover the reserve and four lasting stages. The host stores the last accepted balance per
patient and run. Report doses immediately after initialization and changes every half second. Other members
receive volume for rendering. Only the returning patient needs the saved oxygen balance.

`CasualtiesCraftMedicalTests` exposed two wrong topical actions and a missed single guest. A simulated reset
restored 750 ml and 100 oxygen on the host, 375 ml and 50 on the guest. A 75 ml dose during loading gave
450 ml and 60 on the guest. The host rejected another player's row. A new world reset both. Release based
on `552bb1bbe` passed 125 focused, 8,583 functional and 950 normative checks and changed-file format.

### Blood appearance

In the health panel, show the selected patient's blue fraction, bounded by total blood. Scale with body
size. At 2,500 ml turn new bleeding blue, leaving old stains and vomit alone. Resolve the active patient
through the registered native API and send the liquid's canonical ID with each stain. Three simulated
peers received one stain per observer, no echo. Invalid or replaced definitions fell back to normal blood.
Release based on `b47d8b834` passed 74 focused, 8,599 functional and 950 normative checks and format.
Use `WorldBlood`, `CasualtiesCraft`, `CraftingQualityLabel` and native API tests. Live patient changes,
gauge and indicators, air and underwater stains, layer changes and saves still need checks.

## Equipment and vessel checks

The charging belt spends up to 500 charge units per tank on installed batteries and loose cells. Each viewer
controls belt visibility. The wearer owns the reboot timer. A sustained blackout triggers a shock after three
seconds, or one second on a relapse within five seconds. A charged coil offsets five units of carried weight
while keeping its physics mass positive. The large bag suppresses its contents' weight while powered. A depleted
battery now uses the shared blast path.

The dispenser fills equipment in order and consumes fuel only. The towel, medicine bottle, jug, syringe, metered
injector and spray use native actions. Ten failing admission cases exposed ambiguity between inventory and
medical actions on liquid vessels. The declaration and validation in `fcba0f192` distinguish drinking, blood
draws, injections, topical and local uses.

A simulated join initially received stale fuel and battery levels. `ef25213ea` samples live conditions at entry,
on periodic updates and at a save. A simulated guest received a ground battery at 20% then 70% charge. Pickup
removed both ground rows. Restoring a kernel checkpoint produced one belt containing one charged cell. These
tests substitute scene readings.

Release built with no warnings or errors. All 226 focused checks, 8,634 functional tests and 950 repository
checks passed. Solution format passed with a workspace loading warning. Reproduce with the root commands, using
Release for build and test. Focus on `CasualtiesCraft`, `ItemDeclarationParity`, `ItemSnapshotSimulation`,
`RestoredWorldItem` and `WorldItemCondition`. See the carried power and surgery checks below.

## Salvage, cutting and placement

Use the wire cutter in inventory while holding the device to dismantle. A protected, unsupported or inaccessible
target stays in hand with no wear on the cutter. With at least 10 INT, recover the battery, contents and liquid
before breaking down one device. Return the specified parts in order and charge one use. The electric machete
swings under normal attack controls. On a bleeding limb a powered blade cauterizes, otherwise it follows the
game's amputation rules. A wood pack places one board in an empty cell within reach, up to ten times. Check
occupied cells, empty batteries, full hands, failed attempts and what the other peer sees.

The 26 salvage recipes contain 83 parts. Comparing the catalog against the declarations confirmed every part,
its condition and its order. Tests cover the skill threshold, favorites, missing owners, namespaces, final use
and action registration. A charged machete uses the native attack and medical routes. A successful board
placement uses the game's block writer.

The placement feedback tests first reproduced a missing swing and sound on tagged items. Direct placement now
recognizes the game's exact `placeable` tag on usable hand items. Only a condition cost triggers the swing. The
placement sound scope admits wood, rubber and steel alongside the original clips. All 253 focused tests and 950
repository checks passed. The Release solution built with no warnings or errors. Format passed with a workspace
loading warning. Repeat the root checks and focus on `CasualtiesCraft`, `CharacterSound`, `DirectPlaceable`,
`ItemDeclarationParity` and `LimbTool`. Live salvage, combat, board placement and peer presentation remain open.

## Installing and updating

Publish a base archive and two independent add-ons. A player extracts the base once, then adds Pinyin Search
locally or CasualtiesCraft on all peers in the world. A new add-on follows the normal enabled-by-default startup
rule. Changing that choice takes effect after restarting. The archives must have disjoint paths including
instructions and notices, carry matching symbols and leave configuration and saves alone. Test each add-on
independently, both installation orders and a base update. The development and acceptance profiles select the
same content through the deployment manifest.

Release checks on the working tree based on `ead63fd60` passed with no build warnings or errors. Run
`tools/test-plugin-files.ps1 -Configuration Release -BepInExDir <game-dir>` to create disposable full installs.
Both orders passed initial base installation, single and paired add-ons, a base update and an add-on update.
Settings stayed unchanged. Verification rejected both a corrupted add-on and a missing DLL. The manifest checks
covered all three player packages and all four development and acceptance selections. A temporary
`-Edition All -Acceptance` deployment matched all 65 files. The loose and packed Mono probes and 950 normative
tests passed. These checks do not establish whether the game loads the new content.

## Static building artwork

The three declarations now use the owner's actual PNGs. Only the explosive is solid. Static sprite buildings use
an optional visual interface that leaves the existing building content contract intact. The adapter rejects
ambiguous sources, missing or foreign images and invalid starting health. The binding test failed before support
was added. All 76 focused checks, 8,649 functional tests, 950 normative tests and the solution format check then
passed. The formatter reported its workspace loading warning. Actual rendering, interactions and replication
still need game checks.

## Blast authority

A charge and a gravity bag have different damage profiles. Each trigger must resolve once. A host applies
terrain and building damage, while a guest plays the live event and applies local body effects only. The
experimental explosion service checks the role, scene, shared mode, permissions and parameter bounds. The
existing replay logic handles local effects. No archived blast is replayed.

The Release solution built cleanly and all 8,650 functional tests passed. After moving the native projection
into the world domain to meet the source size limit, all 106 affected tests, 950 normative tests and the format
check passed. The formatter emitted a workspace loading warning. This verifies the framework boundary. The two
mod triggers require separate game checks.

One charge costs a tenth of the pack at a clear target. A nearby collision arms it for 0.8 seconds. A wrench and
10 INT let the local player disarm it. The host checks the guest's hand and distance before acting. A bag needs
an installed cell and condition at or below 0.0005. The host uses the carrier's position for guest reports. A
visitor cannot choose a blast center by sending a guest packet. A live event carries the run and layer, and
repeat events and spent bag identities cannot produce a second hit.

Seven new cases cover fuse timing, disarming, bag thresholds, host-only damage and guest replay. The simulated
pair rejected a guest request for an arbitrary explosion, an unknown bag, a repeated event and a foreign scene.
All 165 focused tests including patch contracts, 950 normative tests and the solution format check passed.
Verify physical contact, battery depletion, terrain, dismantling, local injury and late entry in the game.

## First in-game placement check

Release `ae9228a89` verified 61 files on both offline IP clients. Both enabled the add-on, registered three
buildings and passed `crafting`. Provide a guest pack with `item-provide`, call `item-use` aiming at (6, 3)
and read `craft-structures` for `plasticexplosive`. One solid 1 × 1 charge at 20 health used 0.1. With a
wrench, modes `use` and `wrench-10` both failed to disarm at 7 and 10 INT. Host `contact` left one mark
on each peer. Six host and four guest errors included two offline Steam errors each and unreadable break
textures. Twelve host and eleven guest warnings included unfinished actions, examples and a refusal.
Resolve one-based hands against zero-based slots in `HeldItem`. Retain pixel data for break particles.

## Retest and reverse craft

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

- `efd8c8e79` passed 82 focused and 950 normative checks and format. The observer saw a resting bow.
  The guest fired at (121.5, -64.4) but the host received zero velocity. A three-peer test reproduced
  lost motion for both throwers. Carry speed, rotation and spin through command and relocation. Resolve
  the display copy's identity without registering another item. Warnings numbered seven and nine.
- `816cc22fb` passed 8,680 functional and 950 normative checks and format. After a step, both saw full
  draw, a guide only on the archer and matching velocities. A host's plastic shaft stuck at 0.721 and
  fell on both sides after `block-break-at`. The guest recovered the same shaft they shot at 0.881.
  After twelve idle seconds the seated bow fired into the floor. Seven host and twenty guest warnings
  included twelve guest velocity writes to static bodies. Leave the sitting pose and guard static writes.
- `73a3d9423` passed 246 focused and 950 normative checks and format. Drawing after 51 seconds seated
  worked. No static warnings. Save and Continue restored a shaft at 0.92747 and matching physics poses,
  but the sprite stayed at its spawn point. Fifteen host and thirteen guest warnings included unfinished
  actions, transient custody and a missed guest confirmation. Align both the static body and transform.
- `48def80be` passed the same focused, normative and format checks. Both assemblies matched SHA-256
  `C93285CDDC59B4BA67CBA1AB15924CF885F032C59E459C2813C2D3D4DEC9C72F`. The aiming ray identified
  the closed shuttle door as the first obstacle. Place block 6 at (515, 1017–1019) in front of it.
  The seated guest fired at (11, 505.6). Both saw one shaft at (2.50086, 506.6416), 263.03 degrees,
  0.87440 condition and 62.80219 damage on support (515, 1018). Use `/save`, `leave-world`,
  `continue-run` and guest `character-confirm`. Both recovered the same identity, condition, visible
  and physical poses and support. Pick up the shaft, wear a quiver and load it with `craft-equipment`.
  Drawing emptied the quiver into the free hand. Release pinned the same shaft at 0.75634 on both.

## Carried power

On the same `48def80be` pair, supply a charging belt, a half-powered coil and a half-powered reboot
device to the guest with `item-provide` and use `craft-equipment`. The coil's weight changed from 0.5 to -5.
The belt spent 0.05 to fill it. A sustained blackout ended at 0.4 charge and zero shock. A dropped gravity
bag retained its cell and bandage across Continue. The belt and reboot device reverted to 1 and 0.5.
Both `remote-bag` ledgers still held 0.5 during a second shock. Each client logged 19 warnings including
pending actions and custody events. Two owner tests reproduced the gap. Use the same revision and
custody checks as passive wear. Allow charging only for direct contents of a charging container.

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

The reader owns intelligence and readability. The host checks the checklist identity or the nearby note,
stores personal discoveries and grants the note bonus once. The six gated recipes and two related liquids
remain subject to the host's recipe switches. The carried table can start at zero sterility. The host tracks
its position, direction, sterility and single occupancy. A ten-minute decay and a 0.2 dismantling cost apply.
Keep occupancy transient. Death, leaving and losing the table release local controls. The survivor's chip
state is durable. A restored record must not grant another item.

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

## Catalog checkpoint

The standalone project embeds 62 referenced sprites and paired English and Chinese catalogs. Its own license
covers the contribution. No local build output, original loader, multiplayer dependency or unrelated library is
included. The active source contains 943 ingredient slots, 26 repairs, 19 liquid outputs and 25 previously
crafted flags. Preserve the six per-character surgery gates independently from the ten outputs excluded from
random blueprints. The plushie recipe starts off.

The old configuration also names five inactive recipes. No active definitions exist for cereal from foliage,
salvaged circuit boards, opened stone fruit or either wood scrap conversion. The two syringe declarations and
both main translations specify 200 ml. An obsolete translation fragment specified 100 ml.

Apply [crafting](../../design/mechanics/crafting.md) to shared results and ingredient consumption.

## Scope and acceptance

- Map the original features and dependencies to implementations and checks. Identify each remaining gap.
- Keep independent MIT attribution and ship the add-on notice. Exclude IDE data, local builds and private files.
- Use public mod registration and settings. Verify shared authority, late joins, reconnects and restores.
- Exercise the separate base, Pinyin and gameplay packages. Updates must preserve startup choices.
- Test matching and mismatched peers, restart activation, ordinary crafting and shared saves.
- Document installation and limits.
