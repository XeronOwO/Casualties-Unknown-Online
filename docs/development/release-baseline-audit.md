# Casualties Unknown 1.0.2 adaptation audit

Use this audit to pick the next development slice and qualify release claims. It covers the formal game's systems, their CUO ownership boundaries, and the current evidence on each boundary.

## Baseline

- Audited CUO revision `d1ffb3e80` on 2026-11-29. The installed game reports Steam build `26666273`. Both its `Assembly-CSharp.dll` and the build reference have SHA-256 `48c7f2296fc4a659faae3b1822884ca5b7ff73d6767ef159e6a6c2bc0b2d38f1`. Assembly version `0.0.0.0` is shared by different builds.
- A fresh dnSpy decompile from the installed Managed directory matched all 302 C# files in `reversing/release-1.0.2/Assembly-CSharp/` byte for byte. Removing decompiler location comments, blank lines and indentation leaves 37 added files and 148 changed common files from Demo to 1.0, and 18 changed files with no additions or removals from 1.0 to 1.0.2. The comparison excludes `AssemblyInfo.cs`. These are file-level deltas. Each gameplay finding below follows a native entry point.
- The current adapter snapshot inventories 295 attributed targets. `SceneManager.LoadScene` is in a Unity assembly outside that snapshot. The 21 focused patch-contract and assembly-snapshot tests passed against the references. That validates registration and shape. Behaviour needs tests or live evidence at the relevant entry point.
- The core run passed 9/9 in 193.8 s through cleanup. The latest milestone covered all 69 cases across a boxed session and a separate desktop crash run, with 67 passes and two failures in 1,142.7 s of combined wall time. The [milestone verdicts](#latest-full-milestone) explain both failures. The natural boxed-host stall still needs a capture.

## System coverage

| Area | Current implementation and evidence | Open work |
| --- | --- | --- |
| Lobby, transport and roles | Steam and IP-direct share the session lifecycle. `SessionDriver` creates an IP-direct host and the live `net-conditions` and role cases use that path. IP reconnect and changed peer IDs have live inventory evidence. | Test Steam creation, invitation, reconnect and Steam-to-IP character retention with a second owning account on the shipping build. `WorldCharacterBinder.Plan` supports a unique display-name adoption. A guest whose Steam and IP names differ has no stable cross-transport link in that resolver. Confirm the identity rule before extending it. |
| World generation and run settings | `WorldParamsService` captures and reapplies the native settings table. World fingerprints, late join, late-layer switches and radiation have live cases. Both guests adopted the new epoch before its first batch in the milestone, with zero mismatch drops. | Test the 1.0.2 layer-end movement setting specifically. The layer-panel row samples the initial inactive state, floor formula and member choices. |
| Layer transitions and endings | Ordinary descent, the drill pod and the cargo pod use the host's generation path. Cargo survives depth-10 Continue and IP reconnect. Both clients followed the endless reset and recovered its loop counter. Boxed clients exercised both Biopod variants, the normal scientist route and the completed escape. | Verify the surface arrival after cargo in a combined run. Drive the laboratory movement and surgery through ordinary player input in a repeatable fixture. |
| Save, continue and inventory identity | `WorldCutTrigger`, `WorldRestoreApplier` and `LocalCharacterRestore` cover archive write, binding and native application. Crash restart now checks the original item in the returning guest's live slot. Interrupted write, core Continue and focused three-player Continue have live evidence. | Keep evidence for incomplete native world-fact application and the intermittent boxed-host stall. |
| Items, containers and custody | Carried and world items, customisation, give, crafting and container ownership have kernel paths and live cases. `CraftingSync` handles 1.0.2's surviving magazine and direct liquid combine, and `SoundPlayPatch` maps `Craft` to inventory gesture audio. | Exercise the new `Body.WearWearable` thigh-container branch, native favourite auto-colour from both entry points, and `RecipeResult` ejecting an overweight container child. A plain customisation or craft pass does not exercise these paths. Verify the item ID and final location on both sides. |
| Medical, death and respawn | Wound chart, injection, shrapnel, splint, bandage and dose have fresh targeted evidence. The suite also covers local prosthetics, CPR, death count and spectator presentation. | Check the exact 1.0.2 prosthetic-repair condition threshold, new liquid health effects, and blood-draw or cargo-specific actions when they affect a teammate. The four-client medical slice establishes those six exercised cases. |
| Enemies, traps and world objects | Body and entity reports, enemy pairing, mine blast and world blocks have dedicated paths and live cases. A same-frame pair of rock breaks each played its native sound on the receiver. | Guard, laser drone, fan, ceiling turret and piston need their own coverage. Check shared world writes and a victim's local damage against the game's mechanisms. |
| Fluids, climate and trading | The host fluid projection, world drinking, radiation and trader paths exist with recorded live checks. Native trader menu and stock/offer handling are distinct. | Check closed or distant trade interactions after the 1.0.2 native dialogue changes, and verify liquid effect routing on the patient. One trader or drink case represents its own interaction. |
| UI, input and player presentation | Settings, console completion, real drag, overlays, character selection, solo unlock isolation and body projections have registered cases. The formal Dune mode changes scene materials and remains local. | Cover changed trade overlay, auto-colour, and layer-end movement explicitly. Treat portrait, sound and UI-frame assertions as evidence separate from the underlying model. |
| Plugin and distribution | The adapter targets the formal game DLL. A clean install loaded the release ZIP and verified 297 native patch targets on game build `26666273`. The archive includes both Steam libraries and three bundled plugins. | Exercise Steam play from the packaged install. Before the first CUO release, decide when the protocol baseline takes effect. `ProtocolVersion.Current` still names the unreleased baseline and the wire-surface drift comparison is inactive under that value. |

## Progression paths to investigate first

1. **The host owns the surface choice.** The guest-first race came from native `WorldGeneration.Update` resolving the branch from each local body's scarf. CUO now commits the host's choice before native playback. The focused regression passed both endings, the drill pod and in-world follow into the lab on `4d63d04b8`. Consecutive solo runs verified independent choices. See the [surface ending evidence](../backlog/done/1.0-the-guest-can-start-the-wrong-ending.md).
2. **Cargo pod travel and the endless Heart reset are shared.** The [cargo regression](../backlog/done/1.0-cargo-pod-advances-a-guest-alone.md) verified both carrier roles and guest cargo after Continue and an IP reconnect. Both clients followed the host's endless reset and recovered its loop counter on Continue. New mid-run cuts [restore the stock geyser placements](../backlog/done/1.0-the-restore-cancels-its-own-wait.md#placement-recovery) before applying the saved liquid types. The critical patient's lab outcome has its own evidence below.
3. **The living group controls ordinary layer progression.** `LayerPanelGate` drives host visibility and supplies the host's Continue decision. The [layer panel regression](#layer-panel-and-continue) covers the host above the floor. A live check with the host dead and the changed layer-end movement setting remains open.
4. **The world entity matrix has a scope hole.** Its 67 rows have 48 `covered` and 19 `excluded` verdicts. It checks listed rows and their narrative alignment. The formal types named above are outside those rows. Native `GuardSpawner` creates guards, `LaserDroneScript` can damage buildings and blocks, and `FanTrap` can damage blocks and spawn scrap. First establish whether generic dispatch covers each write or the local simulation can repeat it. Record each owner and a short host/guest scenario before adding a new wire event.

The native read distinguishes three paths that need separate multiplayer witnesses.
The lab spawner uses each client's body distance and escape clock, while its guard
has a `BuildingEntity` and can reach generic runtime-creation handling. Stage one
guest's escape and count the guard on each side before and after the spawn.
The fan performs building, item and terrain writes on a blade crossing from
`OnWillRenderObject`. The laser drone aims at the local body and writes building
health directly alongside terrain and target damage. Both terrain writers reach
the generic `DamageBlock` hook, whose report does not identify the source as a
fan or a drone; the building health relay has explicit melee, explosion and cactus
callers. A useful fixture compares the same object or cell with one observer and
with two observers, including its loot if a native break occurs.

## Version delta routing

The 37 added Demo-to-1.0 files are accounted for in the following review groups. Presence in a group identifies the native surface to examine. It carries no acceptance verdict.

| Scope | Additional native files |
| --- | --- |
| Progression | `BlueHeart`, `CargoDrillPod`, `CargoMinigame`, `EndLabScript` |
| Threats, motion and entities | `BloodSuckerScript`, `CeilingTurret`, `ColdPuffScript`, `FanTrap`, `GuardScript`, `GuardSpawner`, `LaserDroneCryoLine`, `LaserDroneScript`, `PistonScript`, `PusSackScript` |
| Generation, modifiers and environment | `BeautifulModifier`, `DestroyWithChance`, `OxygenatedModifier`, `RichModifier`, `SeasonalManager`, `ShinyModifier`, `StableModifier`, `SterileModifier`, `TurbulentModifier`, `UnsightlyModifier` |
| Items and native devices | `LiquidFiller`, `NanoTechScanner`, `ProsthesisRepairMinigame`, `SurgicalDeviceBehavior`, `TechballScript`, `WearableSpriteSwap` |
| Platform, units and tutorial | `DelayedAchievement`, `MovementCourse`, `SteamManager`, `Units` |
| Presentation | `CosmeticDoor`, `DuneMode`, `WWMRLight` |

The 18 changed files from 1.0 to 1.0.2 route to four slices. Progression and generation cover `BlueHeart`, `CrystalTeleport`, `RunSettings` and `WorldGeneration`. Combat and population cover `GuardScript`, `GuardSpawner` and `TurretScript`. Item and medical edges cover `Body`, `GunScript`, `Item`, `LiquidAffect`, `Liquids`, `ProsthesisRepairMinigame` and `RecipeResult`. Presentation and interaction cover `NanoTechScanner`, `PlayerCamera`, `Settings` and `TraderScript`. The gun and direct-pour state fixes already exist. Read the remaining entry points against 1.0.2 when their slice is worked.

## Persistence follow-up

`1871bd4f2` fixes a deferred `/save` that was written into a different world after Continue.
`WorldSaveCutSeamTests` reproduced the extra archive write and now checks the saved world stays intact,
the next request gets a fresh deferral, and a refused Continue preserves the previous request.
The build, format check, 6,768 main tests and 836 normative tests passed.

The two-client run `persistence-continue-cut-20261129-01` used game build `26666273` and
CUO `0.1.0+1871bd4f2efb22499d49b42959c974cd768879b8`. It took 189.5 s through cleanup.
Both clients exited and the desktop settings matched the pre-run snapshot.

| Case | Time | Host/member warnings and errors | Evidence |
| --- | ---: | --- | --- |
| `save-continue` | 49.9 s | 30/0, 14/0 | Restored 91/91 geyser types and all reported world facts after a mine blast. Each client saw the other's item marker. All geysers had already run `Start` when the probe checked. |
| `save-write-interrupted` | 25.1 s | 14/2, 17/0 | The staged archive corruption triggered the expected reader errors. Continue selected the second command backup and recovered the member's swatch 7. |
| `save-continue-reentry` | 75.9 s | 58/0, 29/0 | Both entries restored 91/91 geyser types with zero refused rows. Host and member kept their own item markers. |

### Enemy identity across Continue

On `1871bd4f2`, layer 0 held 42 live enemy rows while successive entries added 0, 42, 84 and 126 removals. The host
assigned regenerated bodies fresh IDs and marked the saved live IDs removed on its next capture. A separate fault
appeared on `30c777037`: the command cut carried both marked live enemies, then the menu entry destroyed the
runtime-created one before the menu cut. Two consecutive focused runs read that disappearance directly in `enemies.json`.

In-layer cuts now record placement beside the saved enemy facts. `EnemyRosterRestore` reuses generated bodies or
recreates missing ones before publication, and the menu seam defers runtime-entity cleanup until the scene load proceeds.
Archives without a complete placement roster regenerate native enemies and retain the old removal IDs. A missing prefab
is reported by the live restore and its saved row is retained for a future Continue.

The two-client run `enemy-roster-continue-20261129-03` used game build `26666273` and
CUO `0.1.0+9cd70d9a842a0f7ed888b080852f5807e27bf46d`. It took 188.1 s including cleanup. Both clients exited and
the desktop settings matched the pre-run snapshot.

| Case | Time | Host/member warnings and errors | Evidence |
| --- | ---: | --- | --- |
| `save-continue` | 44.5 s | 34/0, 18/0 | Both item markers survived the restore and the host's live world accepted its recorded facts. |
| `enemy-pairing` | 3.3 s | 0/0, 0/0 | The member's native enemy copies matched the restored host roster. |
| `save-write-interrupted` | 23.9 s | 13/2, 15/0 | Expected reader errors after deliberately corrupting the test archive. The second command backup restored the member's marker. |
| `save-continue-reentry` | 79.3 s | 57/0, 26/0 | Each menu cut had 52 live enemies and one removal. Both entries restored 52/52 bodies and both clients read the same saved IDs, health 41.25 for the wounded enemy and 37.125 for the runtime spawn. The killed ID was absent from each live roster. |

The new code tests cover an empty roster, a partial roster, old archives, unplaced native bodies and repeated cuts.
The follow-up on game build `26666273` and CUO `0.1.0+9cd70d9a842a0f7ed888b080852f5807e27bf46d` filled two coverage gaps.

| Case | Reading |
| --- | --- |
| Solo menu save and Continue | Role `None` throughout, 43 live rows before and after, and 43 native bodies after entry. Both saved IDs returned at health 41.25 and 37.125. The saved kill stayed absent. 34.2 s through cleanup. |
| Two clients on depth 1 | Native descent from depth 0, then menu save and Continue. The manifest carried layer and depth 1. Both sides read 42 roster rows and 42 bodies, the same two saved IDs and health values, and the genuine kill stayed absent. The 82.6 s run also staged the ending baseline. |

Candidate qualification still depends on the full milestone, including preservation of the long-batch save and restore results.

## Latest full milestone

`release-milestone-20261130-03` used game `26666273` and CUO
`0.1.0+df335d356db06741280baade05acf68e732c3425`. Three boxed clients covered
68 cases in 1,055.6 s through cleanup. The desktop crash run on the same
artifact added one pass in 87.1 s. The combined milestone recorded 67/69.
All owned clients exited and the desktop display settings matched.

| Case | Time | Milestone result |
| --- | ---: | --- |
| `world-census`, `medical-dose` | 3.5 s, 9.8 s | Passed, with matching building counts and the patient's dose measured. |
| `save-continue-reentry`, `cargo-pod` | 89.1 s, 42.6 s | Passed, including repeated world-fact restore and cargo retention after IP reconnect. |
| `two-member-continue` | 51.2 s | Passed, with zero epoch-mismatch drops on either guest. |
| `ending` | 43.1 s | Both clients started the host's Merc branch at depth 10. The fixture counted an earlier scripted Merc start from the solo-lock case at depth 11. |
| `endless-heart` | 20.5 s | The case inherited the open Merc cutscene. Both bodies reached depth 1, loop 1. The guest's movement lock was still set at the first settled read. |
| `host-crash-restart` | 53.3 s | Passed independently on desktop with the archive-only marker check and zero errors in both clients' case windows. |

The same deployed artifact passed the seven-case `milestone-ending-followup-20261130-01`
after the fixture limited the ending-start count to the current action and waited
for the playable state after the Heart reset. The prefix included character choice,
the last-layer gate, the scripted Merc start from solo-lock and cargo travel.
`ending` passed in 47.0 s. `endless-heart` passed in 56.1 s with both original
bodies movable at depth 1 and both clients reading loop 1 again after Continue.
This supplies passing evidence for the two milestone failures on the same
product artifact. It was a focused fixture rerun in a separate session.

`crash-live-marker-20261130-01` added a guest body read to the same build's
desktop crash case. Both archives held the guest's `CrashGuest` item, swatch 5,
with instance ID `10625495533`. After a solo Continue and IP-direct rejoin, the
guest's body reported zero matching items. The rejoining peer had a new transport
ID. The host logged an unclaimed `name-guest` file at Continue and sent no
character hand-over during the new handshake. The earlier milestone pass covered
archive durability only for this marker.

`crash-live-marker-20261130-02` on CUO
`0.1.0+8b3c2815f27ad95f49b9065f0ddc2628034d5631` and game `26666273` passed in
91.8 s through cleanup, with 40.3 s in the case and zero client errors. The
archive and the returning guest's native body both held one `CrashGuest` lantern
with instance ID `10097688604`. The host claimed `name-guest` under the new
transport ID before sending the world entry. The guest skipped starting supplies
and the host registered 4/4 recovered carried items with no refusals. Both clients
were closed and the desktop display settings matched the pre-run snapshot.

The same artifact passed `host-after-continue`, `two-member-continue` and
`save-continue-reentry` in `late-claim-regression-20261130-01`. The three-client
run took 240.7 s through cleanup. The cases took 46.7, 56.9 and 95.0 s including
their setup, with zero client errors. All three test clients exited.

### Earlier full milestone

`release-milestone-20261130-02` ran on game build `26666273` and CUO
`0.1.0+588f1a8eb4805caba700afee5f91e8a170ff160a`. A desktop host and two boxed guests
completed all 69 cases with 64 passes and five failures. The suite took 1,168.1 s
and cleanup finished at 1,180.6 s. All managed games exited and desktop preferences
matched the pre-run snapshot. The separate core measurement in the baseline used
an earlier artifact.

| Failed case | Direct reading |
| --- | --- |
| `world-census` | Host/member counts differed for `containercrate` 42/43, `lifepodbuttonshower` 38/37, and `lifepodpump` 30/29. |
| `medical-dose` | The native pour measured 10 ml and the patient's limb read 0. The interaction visibility check hit ground at (0.0, 497.0). |
| `ending` | After cargo and IP reconnect, both sides reached depth 10. The host had no scarf. After staging its exit arrival, a later read put the body below the threshold with no native cutscene or committed ending. |
| `endless-heart` | Both original bodies reached depth 1, loop 1, with movement unlocked and the Heart gone. The guest carried the same cargo at both depths. The fixture had asserted an empty cargo slot. |
| `host-crash-restart` | The host reported one refused geyser row and two errors while restoring. The guest reported zero errors. |

Both terrain fingerprints, the cargo owner across both re-entries, the three-client
Continue, the interrupted-write recovery and both ordinary re-entries passed. The
longest rows were `save-continue-reentry` (94.6 s), `host-crash-restart` (79.1 s)
and `host-after-continue` (70.3 s). In the latter, the guest waited about 15 s
twice for the watchdog after the host TCP connection had closed.

### Progression and IP recovery

`release-progression-regression-20261130-03` ran game build `26666273` and CUO
`0.1.0+99a9207ec459c2665ac0c705a942023967aa680e`. All nine focused cases passed in
305.7 s, with zero errors in both clients' case windows. Cleanup finished at
315.4 s and desktop preferences matched.

| Verification | Direct reading |
| --- | --- |
| Census and topical dose | The building counts agreed in 2.7 s. With a clear view, the patient received the measured 10 ml and the limb marker moved from 0 to 299.453. The dose case took 8.2 s. |
| IP exit and re-entry | `role-clearing` took 14.3 s and `host-after-continue` took 54.1 s. The latter exercised both host session closes and the guest re-entry. The crash case took 53.7 s. Its guest consumed the TCP close about 0.04 s after the host process was killed and the driver read the cleared role after 0.76 s. The silence watchdog still covers a link that never signals a close. |
| Cargo and endings | The guest's cargo survived Continue and reconnect in 40.4 s. The following `ending` case passed in 45.5 s, including both native surface endings, following the host's breach without replacing the guest body, the guest's local Biopod outcome, and all four fresh opening items. |
| Endless reset and restore | The reset kept both bodies, released movement, and advanced to depth 1, loop 1. Continue restored 191/191 geysers and both clients read loop 1. The case took 55.3 s. |

The different run and client counts limit timing comparisons with the full milestone.
The surface and census failures remain intermittent. Unity warned repeatedly about the
native sprite's tiling mesh during deeper layers. The geyser and enemy diagnostics also
reported mismatches on the guest, so zero errors does not establish that every native object agreed.

The same artifact passed `cargo-pod` (34.7 s), `endless-heart` (39.1 s) and
`host-crash-restart` (56.0 s) in 165.4 s through cleanup, with zero client errors.
The guest kept its existing cargo on the same body during the reset and recovered it again
on Continue alongside loop 1. The host's Continue applied all 213 saved geyser types.

### Geyser placements and co-op Continue

`geyser-and-continue-regression-20261130-01` ran game `26666273` and CUO
`0.1.0+f66a7851fb1a4ad52a4bbf09f000b493fba76b3b`. Seven cases passed in
294.4 s including startup and cleanup, with zero client errors. Both clients exited
and the desktop settings matched the pre-run values.

| Case | Time | Reading |
| --- | ---: | --- |
| `world-census` | 3.7 s | Both native building populations agreed by prefab ID. |
| `late-layer-switches`, `last-layer-gate` | 16.1 s, 20.5 s | The focused run selected the host's switches and entered the native lab gate. |
| `save-continue-reentry` | 88.2 s | The host waited for native generation after leaving the lab. Both successive entries restored 105/105 geyser types with zero refused facts and kept the member's item identity. |
| `cargo-pod`, `endless-heart` | 35.5 s, 37.0 s | The member retained its cargo, and both clients read depth 1 and loop 1 with movement available after the reset. |
| `host-crash-restart` | 54.7 s | The guest cleared its session and recovered its saved character on reconnection. |

The cases for deep layers still recorded native sprite and guest world diagnostics.
The [isolated placement test](../backlog/done/1.0-the-restore-cancels-its-own-wait.md#placement-recovery)
also restored the previously absent stock geyser and its support cell across a restart.

In the boxed-host repeat on CUO `0.1.0+edb0eb8b8f8f371095f31de9032e1087144bc3cf`,
`save-continue-reentry` passed in 74.2 s with its archive in the sandbox drive view.
The crash case restored the same three terrain cells, opened a new IP session
over the restored world and brought the guest with its original saved marker back
into that session. Its two host errors were the replacement process's two Steam
initialization messages during offline startup. The fixture now follows the
available IP controls and acknowledges the offline notice when the game offers it.

### Spent spike traps across Continue

`candidate-core-enemies-20261130-01` on CUO `0.1.0+ed56b2b7532fd1a5b6f19ad98f10f11f6d0f858b`
restored all 111 geyser types and all four building-health rows, but twice refused
the spent spikes at (84.5, 358.5) and (−399.5, 0.5). Both generations entered
native placement with the same random state. The original pass scanned 264 trap
entries. The later Continue passes scanned 240 before rewriting the archive's facts.

`generated-spike-proof-20261130-01` on CUO `0.1.0+b727ac7dc6e803755ac19fde6f2a0bc96aa083ec`
used game build `26666273` in a disposable single-client world. The fixture moved a
stock spike to (−14.44025, −29.82938), set its support to (497, 481), and triggered
the native stab. A normal menu save recorded its position, support, 30° rotation
and spent flag. Each of two Continues restored 33 stock spikes, with two recreated
and two surplus roots removed. Each read found exactly one spent root at the new
seat, zero at the old seat and zero refused world facts. The run took 40.7 s through
cleanup. Older cuts without the placement row still depend on their regenerated
trap positions.

`candidate-core-enemies-20261130-02` on the same artifact passed all nine core
cases and `enemy-kill`. Two more Continues restored 97/97 geyser types and all
entity rows. Host and guest recovered the generated and runtime enemy markers
under their original IDs, and the killed enemy stayed absent. The guest's native
slot and host custody agreed on the carried marker after both rejoins. The
12-case run took 245.5 s through cleanup with 11 passes. Its failed `enemy-pairing`
read compared moving objects sampled 302 ms apart. Both sides held 47 enemies.
The near shadecrawler's two coordinates were 3.18 units apart. The revised
fixture reads both native scenes concurrently and requires one matching prefab
and body per host ID within the original three-unit tolerance.
`enemy-pairing-identity-20261130-01` passed `world-census`, `enemy-pairing` and
`enemy-kill` in 44.5 s through cleanup on the same product build.

### Layer panel and Continue

On game `26666273` and CUO `0.1.0+a4fdce957e8dea90750e6d2a6758d52ede685cd3`, the host saw
one of two living bodies at the floor and reopened the panel 286 times in about 5.3 seconds.
The host's body was above the floor. The game closed the panel in `WorldGeneration.Update`
and CUO reopened it in the late-frame pass.

On `0.1.0+a4d77a26b47693db9b49cfea47b6b22d7b73c62e`, the host remained at Y 491.615 and read
the guest at Y -509.385. At a threshold of 1, the panel stayed closed. At 0.5 it opened once
and held for the 45 observed frames. The guest was at the floor with its own panel hidden.
The host's native Continue button took both clients to depth 1 with generation finished and
both panels closed. The rule was restored to 1 and the owned clients exited.

## Milestone after frame-time work

`release-milestone-20261130-01` used game `26666273` and CUO
`0.1.0+c073404bcae7ca5528f9c0459aa72be008fe6ca8`. A desktop host and two boxed members
covered all 68 registered cases in 1,078.1 s (1,089.7 s through cleanup). There were 64 passes
and four failures. All managed games exited and desktop preferences matched.

| Case | Observed failure |
| --- | --- |
| `world-census` | Host 1,862 buildings and member 1,863. The visible difference was one additional `climbingropeextended` on the member. |
| `sample-mod` | The sample dressing stopped a 0.423 bleed and reduced condition to 0.9. The case wrongly demanded a 0.5 change or rapid skin restoration. |
| `ending` | The host started lab generation at depth 11. A retry checkpoint projected the departing generation into the guest while it waited, and the guest started generation at depth 10. |
| `host-rule-toggles` | The local carry visibility gate refused the gesture before the host's rule could be tested. |

The same batch passed the command and menu cuts after earlier cases had aged the session,
the depth-10 cargo Continue, three-player Continue, late join, crash recovery and the six core
medical interactions. `player-deaths` took 35.6 s, `save-continue-reentry` 94.3 s, and
`two-member-continue` 42.9 s. Each recorded zero client errors in its case window.
The interrupted-write case deliberately corrupts a test archive. The run is above the routine
eight-minute target and leaves a candidate qualification open.

The shared-descent regression on game `26666273` and CUO
`0.1.0+1f1b0b260213a3888d66dd794c8e6ebde6df0584` passed all five selected cases in 180.8 s
(189.9 s through cleanup). In `ending`, the guest waited for the next generation and both
clients read `endLab=true` at depth 11. The guest kept its body and scarf. The host's cut
and normal, drill-pod and cargo-pod travel also passed. The ending case took 45.3 s with
14/12 warnings and zero errors on both sides.

`lab-local-outcome-20261130-01` ran on game `26666273`, CUO
`0.1.0+2e98966f87b27ea9f84bb16bbed7822c8604cf62` and fixture `9c4f47760`.
After both clients entered the lab, the guest's native lab update saw a critically ill local
patient. The guest displayed the Biopod artwork on the same body while the host's frame still
showed the lab and gameplay HUD. The host remained in its session on the same body. The
`ending` case passed in 48.1 s with 14/15 warnings and 0/0 errors.

On game `26666273` and CUO `0.1.0+19bc9ebca6385a379dde1f4569084a71e2212741`,
`local-lab-outcomes-20261130-02` used a boxed host and guest and passed
`late-layer-switches` and `last-layer-gate`. A native ray hit the guest's scientist
and started escape. A critical guest then showed the `biopodnotealt2` text and
Biopod art on the same body. The host still had its original body and no escape
or ending active. The healthy host then approached the native scientist exit at
(37, -9.5), showed `biopodnote` and ended on the Biopod art on its original body.
The fixture moved the body to the exit and advanced dialogue timing. The native
coroutines chose each branch. Both boxed clients exited after 87.8 s with the
desktop display settings intact.

`local-lab-complete-escape-20261130-03` used game `26666273` and CUO
`0.1.0+edb0eb8b8f8f371095f31de9032e1087144bc3cf` in two separate boxes.
The guest's native shot started escape. After the lab announcement, the door
moved the guest to the surgery room. The fixture staged movement, local
anesthetic and minigame hand targets. The native surgery opened all four
clamps, removed cargo, accepted both hoses and unlocked the door. The final
ascent opened `escapenote1`. The artwork prompt took the staged attack edge
and opened `escapenote2`. The guest reached its own Escape screen on the
same body while the host remained in the lab. The run finished in 89.1 s
through cleanup. Both clients exited and the desktop display settings matched.

## Clean release install

`clean-package-smoke-20261130-01` exposed a loader failure when BepInEx tried
to load CUO from the release ZIP in a fresh game copy. `Steamworks.NET.dll`
was missing from the ZIP and the loader could not resolve `SteamService`.
`5438f83b5` packages and checks both the managed and native Steam libraries.

`clean-package-smoke-20261130-02` extracted the Release ZIP beside BepInEx
5.4.23.4 in a second clean game copy and started it in the Steam3 sandbox.
CUO reported build `0.1.0+5438f83b511e606a596c1be000b0993cffc757b6` and verified
297 patch targets. BepInEx also loaded Music Share, Pinyin Search and Recursive
Crafting. The ZIP held 41 entries and SHA-256
`38F9A133BC178E011753504A671F5D12AFAC64B83930E89C0C070D47950D29A4`.
The sandbox had no Steam client IPC, so this check covers offline startup.

## Runtime frame baseline

Game build `26666273` and Unity `2022.3.62f3` ran as a single focused client in a fresh
surface run with an isolated save root. The process used borderless fullscreen at the
display's 2560 × 1600 native resolution. VSync and the frame cap were disabled for the
sample. A HotRepl PlayerLoop callback discarded 240 warm-up frames and read Unity's
unscaled frame delta through the next 1,500 frames.

`perf-native-20261130-02` measured a 7.680 ms mean, 9.290 ms p95 and 11.618 ms p99 on
`0.1.0+4fbc1905e99c30877adf6bd5d15ef5ccae51d545`. CUO latency instrumentation on the same
session placed the adapter frame pump at roughly 2.6 ms per frame, about 1.3 ms in enemy sync.
HotRepl method scopes in `perf-native-20261130-04` measured 1.176 ms in the enemy scene search
and 1.332 ms in the guest menu guard per call. There were 1,873 active buildings, 46 bound
animals and zero run-entry buttons in the loaded world. In 28 interleaved comparisons, sorting
only the animal subset preserved the full result order and reduced the native search from
1.099 ms to 0.586 ms.

`c073404bc` sorts the animal subset by instance ID after an unsorted scene search and
scans run-entry buttons only while the menu can exist. `perf-native-20261130-05` used
`0.1.0+c073404bcae7ca5528f9c0459aa72be008fe6ca8`. The same process compared the candidate
with temporary Harmony shims that restored the former scans. The body stayed at the same
position for all samples and the device mode remained focused fullscreen.

| Window | Mean (ms) | p95 (ms) | p99 (ms) | Frames ≥ 33.3 ms |
| --- | ---: | ---: | ---: | ---: |
| Candidate 1 | 6.096 | 7.097 | 9.517 | 0 |
| Former scans 1 | 7.602 | 8.574 | 11.354 | 3 |
| Former scans 2 | 7.622 | 8.777 | 10.388 | 6 |
| Candidate 2 | 6.210 | 7.703 | 10.605 | 1 |

The mean improved from 7.612 ms to 6.153 ms, equivalent to about 131 to 163 FPS in this
stationary single-client scene. Tail delays still appeared and the p99 ranges overlapped.
The benchmark client exited and the game's display and audio settings matched the
pre-launch snapshot. The benchmark did not compare a multiplayer host or trace GPU stalls.

`perf-roster-tracked-20261130-04` used `0.1.0+8b3c2815f27ad95f49b9065f0ddc2628034d5631`
to compare the per-frame scene union with the tracked set, in one 2560 × 1600
session using the same sampling procedure. Both paths were measured through a
temporary Harmony shim. All eight roster reads found 36 active animals and zero
missing from tracking. The body held the same position in all four windows.

| Window | Mean (ms) | p95 (ms) | p99 (ms) | Frames ≥ 33.3 ms |
| --- | ---: | ---: | ---: | ---: |
| Scene union 1 | 6.381 | 7.680 | 10.754 | 2 |
| Tracked set 1 | 5.060 | 5.937 | 8.774 | 1 |
| Tracked set 2 | 5.013 | 6.015 | 9.205 | 2 |
| Scene union 2 | 6.108 | 6.918 | 12.393 | 3 |

The scene-union mean was 6.245 ms (about 160 FPS). The tracked-set mean was
5.037 ms (about 199 FPS), a frame-time reduction of 19.3% in this scene.
Generation, archive restore and guest adoption still scan the scene. The
sampling client exited and restored desktop settings.

## Development order

1. **Protect player progress.** The [save cut](../backlog/done/1.0-the-save-cut-that-never-commits.md), [rejoined item identity](../backlog/done/1.0-the-rejoined-member-keeps-its-own-id-for-a-seated-item.md) and [stock geyser placement recovery](../backlog/done/1.0-the-restore-cancels-its-own-wait.md) have real-client evidence. Retain those checks in the release regression.
2. **Finish shared progression.** Close the alternative descent and layer-panel branches with explicit host/guest roles and native input where practical. A registered case should check the result on both clients.
3. **Review formal-version content and changed native semantics.** Take the direct world writers first, followed by the item and medical branches with custody or patient effects. Carry the verified coverage back into the entity and item records. Keep cosmetic changes local when their reads and writes establish that scope.
4. **Qualify a candidate release.** Repeat the full milestone on the candidate and verify real Steam and cross-transport handover. Routine development can use the recent core profile. Capture a natural boxed-host stall when it recurs.

The systematic scan covers the system boundaries, all native source filenames and the patch-level delta. Live verdicts come from the named scenarios. Individual prefab and asset variants, unregistered routes, and the Steam account-dependent work still need their own evidence.
