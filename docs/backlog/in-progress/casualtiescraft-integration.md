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

Someone receiving an injection gains its effects on their own body, including when another player operates the
syringe. Drinking the same liquid has a different cost. Topical use cannot deliver a transfusion or intravenous
food. A concentrated drink uses the neutral food type, while injection raises viscosity over time. Fuel tastes
bad even in a small dose.

A transfusion increases blood volume and stores oxygen. During normal play the recipient sees a reserve
indicator while oxygen remains and a second indicator once the transfusion reaches the lasting threshold for
that character. A breathing character can replenish the store. When breathing stops it can supply a deficit
until depleted. Another player's body must never draw from it. Verify the four transplant stages, depletion,
later joins, layer changes and reopening the same world. A new character in a different world starts empty.

The mod registers five liquid handlers and five HUD indicators. The patient simulates their own reserve. The
host stores each patient's volume and oxygen in that world's mod data. The sender determines the save row and
the run id must match. A dose is reported immediately after initialization. During play, changed balances are
sampled every half second. Other members receive volume for rendering. The host sends the saved oxygen balance
only to the returning patient. The world-state readiness query no longer reports a denied write when no
operation was attempted. Unauthorized operations still log a refusal.

The focused tests first caught two injectable liquids incorrectly marked for topical use. A two-node test then
caught a missing host update when only one guest was present. The peer list excludes the local member. The
corrected test restored 750 ml and 100 units of oxygen on the host and 375 ml and 50 units on the guest. A 75 ml
dose before the host finished loading yielded 450 ml and 60 units on the guest. A report naming another member
was refused. An empty world carried over neither balance. The tests exercise archive rows via the world store,
with simulated resets. They do not cover real save timing, a native level change, the appearance of the
indicators, or wounds and particles. Check those in game. A save can only include the last balance accepted by
the host.

Run `CasualtiesCraftMedicalTests` for the dose, indicator, supply and recovery cases. On the changes based on
`552bb1bbe`, 125 focused cases passed. The Release build had no warnings or errors, 8,583 functional tests and
950 repository checks passed, and the changed files passed the format check.

## Blood appearance

Opening the health panel shows the selected patient's blue blood within the existing blood gauge. Switching
patients or leaving the world clears the previous reading. A transfusion cannot make the gauge show more than
the patient's total blood. At 2,500 ml the patient's bleeding turns blue for observers as well. The gauge scales
with body size while the original droplet threshold is absolute. Keep the original sounds, stain positions,
lifetimes and opacity. Existing stains keep their appearance when the patient's balance changes. Vomit and
unrelated bodies keep their own art.

Resolve a Body component on the game thread through the permission-checked native API. Keep the instance ID
local. At stain creation send the selected liquid's canonical ID through the existing transient event. Peers may
use only an installed liquid's own appearance and embedded wall sprite. Check source exclusion, guest relay,
ordinary blood and missing definitions.

On the changes based on `b47d8b834`, 74 focused cases passed. The native API test exposed a read that could
bypass an adapter's absent registration. Both reads now check registration. The active medical focus identifies
its disabled display copy until close. The owner lookup never relies on names. The stain hook observes the two
native renderer calls directly and leaves particle counting, sound and placement to the game. A simulated host
and two guests received one stain per observer with no echo to the sender. Invalid references reverted to
ordinary blood. A real game-table test also checked that replacing the injected liquid invalidates its
appearance. The Release build had no warnings or errors. All 8,599 functional cases and 950 repository checks
passed. The solution format check passed with a workspace load warning. Reproduce with the root commands and the
`WorldBlood`, `CasualtiesCraft`, `CraftingQualityLabel` and native API tests. Live patient switching, air and
underwater color, stain placement, and the effect of leaving the scene still need in-game checks.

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
`RestoredWorldItem` and `WorldItemCondition`. Native equipment, medical effects, handoffs and restores await
live checks.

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

Release `ae9228a89`, two isolated offline IP clients with the CasualtiesCraft add-on. Each deployment matched
61 files. Both endpoints reported verified patches, an active mod and all three building templates. The
`crafting` case passed. On the guest, use `item-provide` to create the pack, then `item-use` with aim (6, 3).
Use `craft-structures` with type `plasticexplosive` and mode `read` on both peers. Both had one identical solid
1 × 1 charge at 20 health. The pack went from 1 to 0.9. Equip a wrench, then use modes `use` and `wrench-10`.
At 7 INT the charge remained as expected, but the 10 INT request also left it in place. Mode `contact` on the
host triggered one blast mark on each peer and both copies disappeared. The release run recorded six errors
and twelve warnings on the host, four errors and eleven warnings on the guest. Both had two offline Steam
errors. Other errors were unreadable textures used by break particles. Warnings included unfinished actions,
example content and the refused request. Preserve the distinction between this result and later checks.

The hand value in a character snapshot is one-based while item slots are zero-based. `HeldItem` now resolves
the selection in the framework and excludes nested and worn items. Refuse invalid packets during validation.
Keep pixel data for item, building and block break particles. Other UI textures can discard CPU copies.
Recheck disarming on both peers and repeat the collision once with fresh clients.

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

## First archery check

Release `efd8c8e79` passed 82 add-on tests, 950 repository checks and format verification. Both offline
IP clients matched 61 files and passed `crafting`. With empty hands, give the guest a metal bow and an
arrow. Aim with `aim-at-world`, then press and release attack using `stage-bind`. Read `craft-archery`
on each peer before and after release. The archer saw the trajectory and final draw sprite. The observer
saw the resting bow. The guest's arrow departed at (121.5, -64.4) but reached the host at zero velocity.
The host's titanium bow also released a plastic arrow into the ground at the archer's feet. Both logs had
two offline Steam errors. Host and guest logged seven and nine warnings respectively.

A three-peer test reproduced motion loss for throws from either side. The guest command and the committed
relocation had both dropped velocity, angle and spin. Carry these through the existing protocol fields for
all throws. Use the display proxy's read-only item ID without registering another world item. Set the arm
pose in the native visuals pass, before the animator runs. Retest both directions with physical shots.

## Moving shots

Release `816cc22fb` passed 8,680 functional and 950 repository tests and format verification. Both isolated
offline IP clients verified 61 files, loaded the add-on and passed `crafting`. Repeat the draw above after a
short step on each archer. Both saw the final draw sprite, with a guide only on the shooter. The host's
plastic arrow left at (121.8, -79.2) and stuck at (24.75, 423.44) with 0.721 condition on both sides.
Breaking the supporting block with `block-break-at` freed both copies. A guest's metal bow sent one arrow
at (-109.6, 74.7). Both peers saw the same shaft at (-13.37, 429.22), with 0.881 condition. Pickup retained
its ID and condition. The two velocity pairs matched the receiving spawn logs.

After twelve seconds at rest the native seated animation put the bow at floor level. An idle guest shot
at (137.9, -32.0) now arrived with the correct velocity but fell at the archer's feet. The plastic arrow also
pointed away from its support after the collision spun it. Both endpoints logged two offline errors. Seven
host and twenty guest warnings included twelve guest writes to a static body. Leave the seated animation
when drawing, align the tip with the struck cell and skip static velocity writes on every incoming path.
Retest from rest, including recovery and persistence.

## Idle draw and restore

Release `73a3d9423`, verified 61 files per offline IP client. The 246 focused and 950 normative checks,
format and `crafting` passed. A guest resting for 51 seconds drew directly from the seated animation.
Both peers saw the full draw and the release. No static velocity warnings recurred. Run `/save`,
`leave-world`, then `continue-run` and confirm the returning guest's character. Each endpoint recovered
the same arrow at 0.92747 and the same physics pose (4.098, 500.306), -127.26 degrees. Both renderers
showed (1.331, 503.507) at zero degrees. This exposed a static body whose transform had not followed it.
The host and guest had two offline errors each, with fifteen and thirteen warnings including incomplete
actions, transient custody and a delayed entry gate when the driver missed character confirmation.
Set both poses, then compare the visible tip, support and physics again before and after Continue.

## Catalog checkpoint

The standalone project embeds 62 referenced sprites and paired English and Chinese catalogs. Its own license
covers the contribution. No local build output, original loader, multiplayer dependency or unrelated library is
included. The active source contains 943 ingredient slots, 26 repairs, 19 liquid outputs and 25 previously
crafted flags. Preserve the six per-character surgery gates independently from the ten outputs excluded from
random blueprints. The plushie recipe starts off.

The old configuration also names five inactive recipes. No active definitions exist for cereal from foliage,
salvaged circuit boards, opened stone fruit or either wood scrap conversion. The two syringe declarations and
both main translations specify 200 ml. An obsolete translation fragment specified 100 ml.

The assembly tests exercise data loading, content IDs, artwork, text, alternate recipes, ingredient retention
and references between mod items and recipes. The checks above extend this initial catalog inventory. In-game
behavior and shared saves remain open.

## Design

Apply `docs/design/mechanics/crafting.md` to the new content. The crafter spends materials once and both peers
see the same result through the ordinary game controls.

## Scope and acceptance

- Inventory the original features, content, configuration, resources, commands and
  dependencies. Map each to a CUO implementation and a check. Identify any unresolved
  feature explicitly. Keep reusable framework changes separate from mod-specific behavior.
- Keep the root copyright unchanged. Give the imported project its own MIT license
  with the approved author credit. Check source, asset and dependency rights before
  publication. Carry notices into distributions. Exclude IDE data, binaries from local
  builds, local paths and unrelated files.
- Use the public mod surfaces for registration, discovery and local configuration.
  Keep shared outcomes authoritative and reconcile late joins, reconnects and restores.
  Verify that the base game and other mods still work without this mod.
- Keep this content out of the base distribution. The proposed layout is one base
  package and independent add-ons for Pinyin Search and CasualtiesCraft. Check that
  installing or updating one never overwrites another or the player's startup choices.
  Pinyin is local. Peers need the same active gameplay content to share a world.
- Build the project, exercise representative recipes and interactions on both peers,
  check persistence, activation and compatibility, and document installation and limits.
