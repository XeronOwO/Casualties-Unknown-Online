# Casualties Unknown 1.0.2 adaptation audit

Use this audit to pick the next development slice and qualify release claims. It covers the formal game's systems, their CUO ownership boundaries, and the current evidence on each boundary.

## Baseline

- Audited CUO revision `d1ffb3e80` on 2026-11-29. The installed game reports Steam build `26666273`. Both its `Assembly-CSharp.dll` and the build reference have SHA-256 `48c7f2296fc4a659faae3b1822884ca5b7ff73d6767ef159e6a6c2bc0b2d38f1`. Assembly version `0.0.0.0` is shared by different builds.
- A fresh dnSpy decompile from the installed Managed directory matched all 302 C# files in `reversing/release-1.0.2/Assembly-CSharp/` byte for byte. Removing decompiler location comments, blank lines and indentation leaves 37 added files and 148 changed common files from Demo to 1.0, and 18 changed files with no additions or removals from 1.0 to 1.0.2. The comparison excludes `AssemblyInfo.cs`. These are file-level deltas. Each gameplay finding below follows a native entry point.
- The current adapter snapshot inventories 295 attributed targets. `SceneManager.LoadScene` is in a Unity assembly outside that snapshot. The 21 focused patch-contract and assembly-snapshot tests passed against the references. That validates registration and shape. Behaviour needs tests or live evidence at the relevant entry point.
- The suite currently registers 66 cases. The latest core on this game passed 9/9, with 193.8 s through cleanup. The most recent full coverage read was 61/66 on an earlier CUO build, with a separate interrupted attempt. The five failed cases passed subsequent focused runs, including a three-client save/continue and a four-client medical slice. The full candidate verdict and the natural boxed-host stall remain open. See the [acceptance measurements](../backlog/in-progress/1.0-one-acceptance-run-covers-every-case.md).

## System coverage

| Area | Current implementation and evidence | Open work |
| --- | --- | --- |
| Lobby, transport and roles | Steam and IP-direct share the session lifecycle. `SessionDriver` creates an IP-direct host and the live `net-conditions` and role cases use that path. IP reconnect and changed peer IDs have live inventory evidence. | Test Steam creation, invitation, reconnect and Steam-to-IP character retention with a second owning account on the shipping build. `WorldCharacterBinder.Plan` supports a unique display-name adoption. A guest whose Steam and IP names differ has no stable cross-transport link in that resolver. Confirm the identity rule before extending it. |
| World generation and run settings | `WorldParamsService` captures and reapplies the native settings table. World fingerprints, late join, late-layer switches and radiation have live cases. Epoch re-baseline before a new run's batches is implemented and has focused evidence. | Check the epoch edge on both followers in the milestone batch. Test the 1.0.2 layer-end movement setting specifically. The current layer-panel row samples the initial inactive state, the floor formula and member choices. |
| Layer transitions and endings | Ordinary descent and drill pod go through `WorldGenerationRegenerateWorldPatch`. The ending kind is in the run row and archive, with a host-only live record and code tests. The last-layer case reaches the final lab and checks the local attack gate. | The first-ending race and native alternative entries below need development. `EndingCase` exists but is commented out in `CaseRegistry`. The 66 registered cases cannot verify that both players see the same ending. |
| Save, continue and inventory identity | `WorldCutTrigger`, `WorldRestoreApplier` and `LocalCharacterRestore` cover archive write, bind and native application. Crash restart, interrupted write, core continue and the focused three-player continue have live evidence. The apparent empty host bag in the earlier three-player run was sampled before its own restore started. | Validate long-run save deferrals and incomplete native world-fact application. Keep the first failing archive and the deferral, apply and cancellation sequence. Retain coverage for carried item identity across a rejoin and for the intermittent boxed-host stall. |
| Items, containers and custody | Carried and world items, customisation, give, crafting and container ownership have kernel paths and live cases. `CraftingSync` handles 1.0.2's surviving magazine and direct liquid combine, and `SoundPlayPatch` maps `Craft` to inventory gesture audio. | Exercise the new `Body.WearWearable` thigh-container branch, native favourite auto-colour from both entry points, and `RecipeResult` ejecting an overweight container child. A plain customisation or craft pass does not exercise these paths. Verify the item ID and final location on both sides. |
| Medical, death and respawn | Wound chart, injection, shrapnel, splint, bandage and dose have fresh targeted evidence. The suite also covers local prosthetics, CPR, death count and spectator presentation. | Check the exact 1.0.2 prosthetic-repair condition threshold, new liquid health effects, and blood-draw or cargo-specific actions when they affect a teammate. The four-client medical slice establishes those six exercised cases. |
| Enemies, traps and world objects | Body and entity reports, enemy pairing, mine blast and world blocks have dedicated paths and live cases. Native patches include defensive guards for unloaded scenes. | The formal game's scripted machinery needs a source-to-authority map. Guard, laser drone, fan, ceiling turret and piston have no named row in the current entity matrix. Check host-only shared writes separately from a victim's local damage. Keep relayed block-break presentation as its existing gap. |
| Fluids, climate and trading | The host fluid projection, world drinking, radiation and trader paths exist with recorded live checks. Native trader menu and stock/offer handling are distinct. | Check closed or distant trade interactions after the 1.0.2 native dialogue changes, and verify liquid effect routing on the patient. One trader or drink case represents its own interaction. |
| UI, input and player presentation | Settings, console completion, real drag, overlays, character selection, solo unlock isolation and body projections have registered cases. The formal Dune mode changes scene materials and remains local. | Cover changed trade overlay, auto-colour, and layer-end movement explicitly. Treat portrait, sound and UI-frame assertions as evidence separate from the underlying model. |
| Plugin and distribution | The adapter is built against the formal DLL. The release package built successfully at the audit revision with 40 archive entries. It contains the core, native Steam runtime and three bundled plugins. Game DLLs and the acceptance channel were absent. | Test the release ZIP in a clean game install and run actual Steam play. Before the first CUO release, decide when the protocol baseline takes effect. `ProtocolVersion.Current` still names the unreleased baseline and the wire-surface drift comparison is inactive under that value. |

## Progression paths to investigate first

1. **A guest can reach the ending first.** Native `WorldGeneration.Update` picks `MercEnding` or `SurfaceBreachCutscene` from the local body. `EndingBranch.Redirect` substitutes the host's branch only after `RunEndingTracker.FromAuthority` is true. Without that value, it records the local branch and lets the native coroutine start, with no role check or wait in that branch. The existing [ending evidence](../evidence/acceptance/1.0-run-ending-20261110-a.md) records the host and archive. Reproduce both exit orders and both branches, checking that exactly one host-chosen sequence plays on each client.
2. **The formal game has additional progression entries.** `CargoDrillPod.OnUse` calls `RegenerateWorld(false)` from readiness tied to `Body.hasCargo`. `BlueHeart` has its own endless reset and increments the loop counter. The common regeneration patch classifies panel calls and the ordinary pod's `doPod` path for guest delegation. Neither alternative is classified at its entry, and there is no registered dual-client scenario for either. The guest can statically reach the unowned native branch. Test guest-first activation, shared next layer and what progress persists. The lab's `BiopodEnding` and `EscapeEnding` also need separate live evidence from the surface/merc pair.
3. **The native panel can close between the mod's phases.** In 1.0.2 `WorldGeneration.Update` closes `savePanel` when the local body is above the floor in ordinary layers. The CUO postfix only handles panels that should be closed, and `LayerPanelGate.Update` can reopen a panel if the living group meets the host rule. That admits a close/reopen in one frame when the host is above the floor and the group qualifies. Read transitions over multiple frames with the host alive above the floor and with the host dead, then fix at the single writer if the race is observed.
4. **The world entity matrix has a scope hole.** Its 67 rows have 48 `covered` and 19 `excluded` verdicts. It checks listed rows and their narrative alignment. The formal types named above are outside those rows. Native `GuardSpawner` creates guards, `LaserDroneScript` can damage buildings and blocks, and `FanTrap` can damage blocks and spawn scrap. First establish whether generic dispatch covers each write or the local simulation can repeat it. Record each owner and a short host/guest scenario before adding a new wire event.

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

**Enemy identity across Continue.** Reading `enemies.json` directly across that run's cuts gives
42 live rows throughout, with 0, 42, 84 and 126 removal rows after successive entries on layer 0.
The live ID counters move from 0–41 to 42–83, 84–125 and 126–167 in the same ID epoch.
`WorldRestoreApplier` restores the saved kernel roster. `EnemySyncCoordinator.EnsureMapping` allocates
new IDs for the generated bodies. On the ensuing capture, `EnemyKernelProjection.Sync` issues a
removal for each saved live ID missing from the capture. That explains the growth and invalidates the
saved live identities at entry. Verify the restored health and on-screen counts separately. The next
save slice should specify how the host binds a regenerated body to its saved ID and how older archives
recover without a placement key. Exercise multiple continues, a survivor with damage, a genuine removal
and runtime spawns, then check the member's roster against the host's.

The long-batch save and native fact defects remain open, as does the 66-case verdict for this build.

## Development order

1. **Protect player progress.** Re-establish the save/restore and rejoin evidence in the existing [save-cut](../backlog/todo/1.0-the-save-cut-that-never-commits.md), [restore](../backlog/todo/1.0-the-restore-cancels-its-own-wait.md) and [item-identity](../backlog/todo/1.0-the-rejoined-member-keeps-its-own-id-for-a-seated-item.md) tickets. Begin with a named reproduction for each symptom. Use subject-level tests and the smallest live slice.
2. **Finish shared progression.** Start with the [first-ending race](../backlog/todo/1.0-the-guest-can-start-the-wrong-ending.md). Then close the alternative descent and layer-panel branches with explicit host/guest roles and native input where practical. A registered case should check the result on both clients.
3. **Review formal-version content and changed native semantics.** Take the direct world writers first, followed by the item and medical branches with custody or patient effects. Carry the verified coverage back into the entity and item records. Keep cosmetic changes local when their reads and writes establish that scope.
4. **Qualify a candidate release.** Verify a clean packaged install, real Steam and cross-transport handover, and the full milestone verdict on the recorded build. Routine development can use the recent core profile. Wait for a natural dump of the boxed-host stall while continuing independent work.

The systematic scan covers the system boundaries, all native source filenames and the patch-level delta. Live verdicts come from the named scenarios. Individual prefab and asset variants, unregistered routes, and the Steam account-dependent work still need their own evidence.
