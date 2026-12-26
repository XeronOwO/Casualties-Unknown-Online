# Casualties Unknown adaptation audit

## Baseline

The installed game and reference on 2026-12-15 are Steam build `27388784`, `Assembly-CSharp.dll` SHA-256 `5f6c7bb747cd1f7d65756caf41eca3ac9162f8cf956ddf8dcb59a09464911773`. See [layer generation and recovery](../backlog/done/layer-generation-and-arrival.md#arrival-and-recovery-evidence) and the [84 IP cases](../backlog/done/1.0-regression-sweep.md#steam-build-27388784) for builds, repeats and per-client evidence. Earlier package qualifications apply to their recorded builds.

## 1.0.2 baseline

- Audited CUO revision `d1ffb3e80` on 2026-11-29. The installed game reports Steam build `26666273`. Both its `Assembly-CSharp.dll` and the build reference have SHA-256 `48c7f2296fc4a659faae3b1822884ca5b7ff73d6767ef159e6a6c2bc0b2d38f1`. Assembly version `0.0.0.0` is shared by different builds.
- A fresh dnSpy decompile from the installed Managed directory matched all 302 C# files in `reversing/release-1.0.2/Assembly-CSharp/` byte for byte. Removing decompiler location comments, blank lines and indentation leaves 37 added files and 148 changed common files from Demo to 1.0, and 18 changed files with no additions or removals from 1.0 to 1.0.2. The comparison excludes `AssemblyInfo.cs`. These are file-level deltas. Each gameplay finding below follows a native entry point.
- The audited adapter snapshot inventories 295 attributed targets; `SceneManager.LoadScene` is outside that snapshot. All 21 patch-contract and snapshot tests passed on that baseline. The latest package's own checks are recorded separately.
- Release candidate `30db1de64` passed [core and five focused IP-direct cases](../design/game/medical.md#registered-release-regression), 14/14 in 335.7 s through cleanup. The same ZIP passed Steam lobby creation and joining by lobby ID, plus recovery after abruptly stopping the owned guest: departure observed in 11.4 s; the new process returned to the existing lobby and run with the same account, one copy of the same marked lantern and position delta 0.001. Both clients had 318 registered patch targets. `steam-guest-crash-01` took 112.6 s through cleanup. True invitation cold launch was not exercised: the Steam app still resolves to the personal install, not the isolated copy.
- `milestone-01` on `30db1de64` passed 63/70 boxed IP cases in 1,447.0 s through cleanup. Copied fixture identities invalidated several claims; with distinct identities and a shared name the old host still adopted a different member's live character. [Identity repair and recovery](../design/cross-cutting/saves-and-recovery.md#records) use `f633fdfd7`; [the death-count record](../design/cross-cutting/observability.md#records) covers the subsequent product fix.
- `a371e7f68` qualifies on the tested game build: one immutable ZIP passed the full 70-case IP sweep (including all nine core cases), host-crash recovery, real Steam invitation from a closed game to the host's world, and a separate Steam reconnect with character and item continuity. Recommend this ZIP as the release candidate; qualification is not publication. The older intermittent host loss and guest menu return did not recur in the passing full sweep, so they are not ruled out. See the [candidate evidence and limits](../evidence/verification.md#december-5-release-candidate).

## System coverage

| Area | Current implementation and evidence | Open work |
| --- | --- | --- |
| Lobby, transport and roles | The boxed `net-conditions` and role cases use IP direct. Two owning Steam accounts verified [lobby creation, join by ID, reconnect and both transport switches](../backlog/done/1.0-transport-handover-identity.md), the running-client shortcut, and [Steam's cold-start argument via a shortcut](../backlog/done/1.0-transport-handover-identity.md#cold-start-evidence) on earlier builds. | On `a371e7f68`, a real invite reached the recipient but produced no observed retail guest launch before the Steam1 repair. The tested boxed context also failed the same `SteamAPI_InitFlat` probe that succeeded on desktop Steam, without CUO or Unity loaded. Steam1 was on client manifest `1792618285`; its pending update to `1794536281` rolled back after access-denied renames of inherited files. Materializing only the two observed rename sources inside Steam1 let Steam finish the pending update after a scoped restart; the unchanged native probe then returned 0. That intervention does not separate the effects of the update and restart or explain the earlier missing invite launch. On the same candidate, isolated Steam reconnect by lobby ID preserved identity, avatar position and one exact item. The first real cold launch after repair reached the lobby but correctly refused a mismatched synchronized example mod. With the boxed plugin tree aligned to the host, `normal-04` passed the normal Steam cold invite through to the same CUO world. Coverage is two owning accounts and one retail game build. See the [candidate evidence](../evidence/verification.md#december-5-release-candidate). |
| World generation and run settings | `WorldParamsService` captures and reapplies the native settings table. World fingerprints, late join, late-layer switches and radiation have live cases. Native Continue, the guest's jump and the stock-building census passed the same descent. [Stock building placement](../backlog/done/1.0-stock-buildings-diverge-after-descent.md). | Capture the intermittent boxed-host generation stall with per-client phase timing. |
| Layer transitions and endings | Ordinary descent, drill-pod and cargo-pod travel use the host's generation path. Cargo survived depth-10 Continue and IP reconnect. Boxed clients exercised endless reset, both Biopod variants, the scientist route and the completed escape. The last-layer gate drives movement, surgery and door unlock with game input. The [entrance movement fix](../backlog/done/1.0-lab-entrance-movement-stalls.md) passed an early-release fixture and two registered cases. | The surgery fixture stages escape entry, cargo and anesthesia. |
| Save, continue and inventory identity | `WorldCutTrigger`, `WorldRestoreApplier` and `LocalCharacterRestore` cover archive write, binding and native application. Live cases cover interrupted writes, crash restart with inventory identity, three-player Continue, and [repairing a restored prosthesis](../design/game/medical.md#prosthesis-after-continue). | Keep evidence for incomplete native world-fact application and the intermittent boxed-host stall. |
| Items, containers and custody | Carried and world items, customisation, give, crafting and container ownership have kernel paths and live cases. Two clients exercised native thigh-pouch auto-pickup, creation and loading in one frame, recipe ejection of an overweight bottle, and favourite auto-colour. [Nested bags](../design/items/container.md#nested-bags-in-102) kept their custody through a world drop. [Both remote viewers](../design/items/container.md#viewing-a-teammates-nested-bag) opened the supported nested bag; the member also verified view-only and live deny. [Top-edge reachability](../design/items/container.md#top-edge-reachability) now passes for both roles while the ring stays with the teammate. | Other viewport edges and extreme UI sizes have not been checked live. |
| Medical, death and respawn | Wound chart, injection, shrapnel, splint, bandage and dose have live evidence. The [radwater injection](../design/game/medical.md#102-radwater-injection) verified patient-side timing. [Remote prosthetic repair](../backlog/done/1.0-remote-prosthetic-repair.md) verified both roles, the native material cutoff and either participant leaving. [Teammate blood draw](../design/game/medical.md#teammate-blood-draw-in-102) passed both roles, a living unconscious donor, a full-bag refusal, native self-use and a separate injection control. `bloodbaghuman` and ejection at a container's per-item limit also passed. | [Player consent](../backlog/future/1.0-cross-player-item-use-has-no-consent.md) is separate deferred work. [The cargo indicator](../design/game/medical.md#embedded-cargo-on-the-wound-chart) now follows the teammate in both viewing directions; the native lab device operates on the local body only. |
| Enemies, traps and world objects | [Guard doors](../backlog/done/1.0-lab-guard-door-spawns-twice.md) share spawn charges. [Laser drones](../backlog/done/1.0-laser-drone-damage-diverges.md) and [ceiling turrets](../backlog/done/1.0-ceiling-turret-world-damage.md) have live evidence for host world damage, local wounds and offscreen targeting. [Moving buildings](../backlog/done/1.0-moving-building-damage.md) retain their own health through hits and reconnect. [Horizontal pistons](../design/game/world-objects.md#horizontal-pistons-in-102) passed staged local-body contact and host-driven item movement on both clients. | The piston probe staged its placement and phase. |
| Fluids, climate and trading | World drinking, radiation and [lava item custody](../design/game/world-objects.md#ground-items-touching-lava-in-102) have live evidence. Three clients exercised distinct offers, stale stock and a full inventory. Boxed clients verified purchases [across reconnect](../design/game/world-objects.md#purchase-delivery-across-reconnect) and [after host Continue](../design/game/world-objects.md#trader-stock-across-continue). | The lava fixture measured host contact and item custody on both clients. |
| UI, input and player presentation | Settings, console completion, real drag, overlays, character selection, solo unlock isolation and body projections have registered cases. The native Dune mode changes scene materials. Its command is unavailable in multiplayer. Native [favourite auto-colour](../design/model/item-custody.md#a-players-own-marks-on-an-item) and [trade panel close and reopen](../design/game/world-objects.md#release-102-trade-verification) have two-client evidence. | Treat portrait, sound and UI-frame assertions as evidence separate from the underlying model. |
| Plugin and distribution | Two installs from the release ZIP verified 312 native patch targets and entered the same Steam world on game build `26666273`. The archive includes both Steam libraries and three bundled plugins. | [Decision 241](../decisions/active.md) freezes only `ProtocolVersion.Current` at `UnreleasedBaseline` until the first official release. The [wire snapshot](../contracts/README.md) is checked on every run. |

## Progression paths to investigate first

1. **The party shares the surface ending.** The host commits one branch from the [living party's inventory](../design/game/worldgen-and-layers.md#the-exit-the-top-edge) before playback. A living guest can trigger the exit if the host is dead. The [earlier surface race](../backlog/done/1.0-the-guest-can-start-the-wrong-ending.md) explains the playback gate.
2. **Cargo pod travel and the endless Heart reset are shared.** The [cargo regression](../backlog/done/1.0-cargo-pod-advances-a-guest-alone.md) verified both carrier roles and guest cargo after Continue and an IP reconnect. Both clients followed the host's endless reset and recovered its loop counter on Continue. New mid-run cuts [restore the stock geyser placements](../backlog/done/1.0-the-restore-cancels-its-own-wait.md#placement-recovery) before applying the saved liquid types. The critical patient's lab outcome has its own evidence below.
3. **The living group controls ordinary layer progression.** `LayerPanelGate` drives host visibility and supplies the host's Continue decision. The [layer panel regression](#layer-panel-and-continue) covers the host above the floor, a dead host pressing Continue, and the guest's movement across the layer boundary.
4. **A piston judges its body's contact locally and the host moves shared items.** The [two-client probe](../design/game/world-objects.md#horizontal-pistons-in-102) verified both paths after excluding guest-side item collisions on the moving piston. Fan tests verified [ground items and local wounds](../backlog/done/1.0-fan-repeats-world-item-damage.md), [building health and terrain](../backlog/done/1.0-fan-world-damage-is-decided-twice.md) and [shared blade state and scrap through late join and Continue](../backlog/done/1.0-fan-blade-break-is-local.md).

5. **Lab guard:** The native lab spawner checks each client's body distance and escape clock. The host spends the matching door revision and reports the native guard through runtime entity creation. The live test verified a guest-first spawn and duplicate readiness.
6. **Fan:** The host owns building, item and terrain writes on a blade crossing from `OnWillRenderObject`. The [moved building regression](../backlog/done/1.0-moving-building-damage.md) verified distinct same-cell health and a stock fan retaining 37 health after Continue.
7. **Laser drone:** The host uses the nearest player for aim and activation. The native beam passes through buildings and stops at bodies or terrain. The host commits world damage while each client retains local body contact.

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

The 18 changed files from 1.0 to 1.0.2 route to four slices. Progression and generation cover `BlueHeart`, `CrystalTeleport`, `RunSettings` and `WorldGeneration`. Combat and population cover `GuardScript`, `GuardSpawner` and `TurretScript`. Item and medical edges cover `Body`, `GunScript`, `Item`, `LiquidAffect`, `Liquids`, `ProsthesisRepairMinigame` and `RecipeResult`. Presentation and interaction cover `NanoTechScanner`, `PlayerCamera`, `Settings` and `TraderScript`. The gun and direct-pour state fixes already exist.

Two-client coverage

- [Layer floor](../backlog/done/layer-generation-and-arrival.md) passed both arrival orders, 50% and 100% thresholds, departure, re-entry and native movement under both settings.
- [Inventory](../backlog/done/remote-inventory-actions.md) passed edge centering, a single click per action, a carried bag, crafting exclusion, middle-entry removal, nested opening, teammate focus during trade, a Shift transfer with no space and [liquid rounding on hover](../backlog/done/remote-inventory-actions.md#liquid-amounts-on-hover).
- [PEO repair](../design/game/medical.md#prosthesis-repair-in-102) passed with titanium sheets on both sides of the 2% cutoff. The host consumed the 1.9% remainder and the guest retained 2.15%.
- **Generation:** `pod-team-wait` checks both cactus layouts and standing boxes when it reaches depth 2 or 3. [Layer generation and arrival](../backlog/done/layer-generation-and-arrival.md) also covers modifiers and a mid-layer mercenary save.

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

## November 30 follow-up milestone

`release-milestone-20261130-04` used game `26666273` and CUO
`0.1.0+3e220f20c0e11063122b63ac78c73081c393030e`. Three boxed clients
passed 67 of 68 cases in 1,152.9 s, or 1,165.2 s through cleanup. The
host and guests logged no kernel epoch-mismatch drops. The test processes
exited and desktop display settings matched the pre-run snapshot.

`host-crash-milestone-20261130-04` added a pass on the same artifact in
99.3 s through cleanup. The restarted host's archive and the returning
guest's native inventory both held the one `CrashGuest` lantern with
instance ID `11710818222` and swatch 5. The combined result was 68/69.

The complete terrain fingerprint passed before and after mining. Cargo
descent passed in 46.1 s, the Merc ending in 57.9 s and the endless reset
in 64.2 s. The reset retained both bodies and returned both clients to
depth 1, loop 1 after Continue. The case window also contained hundreds
of native sprite-tiling warnings on both clients, with zero reported errors.

The three-player Continue failed after 63.0 s. The first guest's swatch 5
was on a lantern before saving while the case expected a bandage.
The host began restoring its saved bandage about 1.6 s after the case's
empty-bag reading. Both guests received their own archive snapshots.
Separately, the trap layout removed two geysers on each guest even
though the host's archive and both local generations still held them.
One guest then applied 97 of 99 host liquid types. The candidate now
includes inactive geysers in layout scans and verifies actual dyed
bandages on the bodies and host clones.

`continue-marker-geyser-20261130-01` on `0.1.0+2dcd3e3e4a89e3ac3e6027d9c5e126092c1ae72d`
passed two- and three-player Continue in 49.7 s and 41.3 s, with zero
client errors. The host restored all 108 geyser types. In the two-player
rejoin the guest initially applied 107 of 108 types. Its missing spout was
placed about one second later when the layout arrived. The next change
puts the liquid-type send after the trap layout in the same entry group.
The [retake](../backlog/done/1.0-the-restore-cancels-its-own-wait.md#guest-layout-and-liquid-types-on-re-entry)
passed both cases, with every guest applying the full type table.

## November 30 full milestone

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

Game `26666273` reopened the host panel 286 times in 5.3 s. With one visibility owner on `a4d77a26b`,
it stayed closed at a living share of 1 and opened once at 0.5 for the 45 observed frames.

The `81fbe742f` guest cleared forced walking at descent. Native Update reapplied it at Y −509.385
on frame 2453 while generation awaited the host. On `2ba25b53a` the generation flag guarded the
wait and walking stayed unrestricted after arrival. A dead host used native Continue and both
clients entered depth 1. With next-layer respawn enabled the host revived and the receipt closed.
The fixture staged the floor position, guest setting and host injury.

On `2ba25b53a`, seven cases passed in 180.8 s through cleanup with zero client errors.
`layer-panel` took 16.9 s and checked both floor settings, native Continue and the guest's new-layer jump.

## Milestone after frame-time work

`release-milestone-20261130-01` used game `26666273` and CUO
`0.1.0+c073404bcae7ca5528f9c0459aa72be008fe6ca8`. A desktop host and two boxed members
covered all 68 registered cases in 1,078.1 s (1,089.7 s through cleanup). There were 64 passes
and four failures. All managed games exited and desktop preferences matched.

| Case | Observed failure |
| --- | --- |
| `world-census` | Host 1,862 buildings and member 1,863. The visible difference was one additional `climbingropeextended` on the member. |
| `sample-mod` | `coop-parity-20261214-d` on game `26666273`, CUO `0.1.0+1f7390742476c80ec89b49fd044abe4837ba9d4c` passed in 9.2 s including 1.0 s setup after 41.3 s shared setup. Warnings/errors were 0/0 on host and 2/0 on guest. Both verified 39 files and showed one Chinese room label in Mods with no floating example window. `guest-039` shows one local row in world, localized vitals and item count. `host-040` shows the host label. The sample dressing stopped a 10.811 bleed and reduced condition to 0.9. |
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

`clean-package-smoke-20261130-01` found `Steamworks.NET.dll` absent from
the ZIP. `5438f83b5` packages both Steam libraries. The second smoke test
verified 297 patch targets in a clean, offline copy with BepInEx 5.4.23.4.

Music Share failed to load `CasualtiesUnknownOnline.BulkTransfer.Core.dll`. `1dae6011f` uses one inventory for the release ZIP and developer deployment.
On that build, `package-music-steam-repeat-20261201-01` verified 316 targets and a shared Steam world with Music Share in 43.6 s.
Its 42-entry ZIP had SHA-256 `538D43449D2EEA5CF2188B2623F52690038BD07E808189776A92D77FD16069EA`.

`candidate-package-steam-20261201-02` installed the 42-entry `df7dd2aeb` ZIP into both isolated game copies. SHA-256 `D6D58020563F203F5DD9900EC044FAECE3D4666F9667CED090BB0BF4C6CB90E7`.
With a separate acceptance helper, two owning accounts created and joined the same Steam world, loaded Music Share and verified 317 targets.
Both logs recorded zero errors. The opt-in test took 39.6 s and preserved native saves, settings and desktop preferences.

## Runtime frame baseline

The [runtime frame baseline](runtime-frame-baseline.md) records fullscreen measurements, enemy-scan comparisons and shared IP costs.

## Goal and development order

1. [Scanner activation and layer modifiers](../backlog/done/layer-generation-and-arrival.md) resolve before native effects run. Mid-layer saves preserve the generation inputs.
2. Trace the outstanding 1.0.2 routes above. Check every entry point for each confirmed defect, especially shared world writes, item custody and patient effects.
3. Group [live checks](../backlog/README.md#review) by client count and roles. Retain [save continuity](../backlog/done/1.0-the-rejoined-member-keeps-its-own-id-for-a-seated-item.md) and [placement recovery](../backlog/done/1.0-the-restore-cancels-its-own-wait.md) in regression. Capture client phase timings if generation stalls.
4. Audit Mod API ownership, command localisation and completion, native UI alignment and input. Fix reproducible defects and record any remaining verification gaps.
5. List [feature candidates](../backlog/README.md#future) and their tradeoffs for the owner's review. Implementation requires the owner's explicit choice.
