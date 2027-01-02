# Native code and multiplayer behavior

- Status: In progress
- Priority: High

## What players should experience

A player can start, leave and resume a shared run, use the ordinary controls,
explore separately and rejoin the party. An action should take effect once.
A player nearby sees and hears the result without opening another menu. Someone
returning later finds the resulting state without replaying the original event.
One person's inputs, injuries, menus or view must not silently control another's.
Keep established multiplayer decisions, local options and solo play intact.

## Scope and method

Start at CUO `5b0d409d7`, retail 1.1.0, Steam build `27388784`.
Assembly-CSharp SHA-256 `5F6C7BB747CD1F7D65756CAF41ECA3AC9162F8CF956DDF8DCB59A09464911773`.
Both the installation and the build reference match. The shipped managed game code
has 305 root types including the module and compiler data. Include every nested
type, field, initializer, generated method, callback and body. The matching export
has 303 top-level scripts plus assembly attributes. Engine and third-party libraries
are dependencies. Inspect their calls where game behavior depends on them.

Work down the run sheet. For each group follow native inputs, writes, callers and
side effects through the adapter, shared model and receiving clients. Account for
local-only and generated code, indirect hooks, coroutines, independent cameras,
mid-run entry, resets and persistence. Use the [previous evidence](../../development/release-baseline-audit.md)
where the path still matches. For defects record the player case, native route,
remote route, correction and regression. Distinguish static review, tested behavior
and live findings. Do not add features or reopen deferred personal permissions.

Run `pwsh -NoProfile -File tools/review-native.ps1` after a Release build.
Use `-Area 09` for per-method details including writes and calls, or
`-RequireComplete` to reject unfinished areas. Each entry owns all descendants
of its named roots. The partition is checked against the assembly, independently
of CUO references. A checked area needs a review finding below. Inventory counts
alone cannot establish multiplayer behavior. Keep raw listings local.

## Run sheet

- [x] 01 Metadata — `<Module> <PrivateImplementationDetails> UnitySourceGeneratedAssemblyMonoScriptTypes_v1 FastNoiseLite RangeF RangeI Units`
- [x] 02 Entry — `SteamManager RPCManager DelayedAchievement PreRunScript PauseHandler RunSettings RunSettingsPreset RunSetting RunSettingBool RunSettingDropdown RunSettingFloat RunSettingDisplay SeasonalManager`
- [x] 03 Persistence — `SaveSystem SaveInfo Saveable WorldSaveData SavedItem SavedRecipeData SettingSaveData`
- [x] 04 Terrain — `WorldGeneration LayerModifier BeautifulModifier ColdModifier DryModifier FloodedModifier FoggyModifier FreezingModifier HotModifier InfestedModifier IonizedModifier OxygenatedModifier RainyModifier RichModifier ShinyModifier StableModifier SterileModifier TurbulentModifier UnchippedModifier UnsightlyModifier WarmModifier BlockInfo BlockDamage ChunkScript ISimEntity ItemLootPool ItemDrop DestroyWithChance ExplosionParams`
- [x] 05 Travel — `BlueHeart DrillPod CargoDrillPod LifepodController LifepodPump LifepodShower LifepodButton ShuttleStartOpen EndLabScript CosmeticDoor SurgicalDeviceBehavior CargoMinigame`
- [x] 06 Environment — `FluidManager LiquidAffect LiquidFiller LiquidStack LiquidItemInfo WaterPusher OilPipeScript AutoPump GeyserScript RadiationLine FireInfo RadioactiveObject ColdPuffScript`
- [x] 07 Buildings — `BuildingEntity UsableObject Damageable Openable MedStationScript BioTerminalScript TerminalScript ScrapEaterScript BatteryRecharger CampfireAnimation Heater LookTarget WatchScript TechballScript`
- [x] 08 Crystals — `CrystalBehaviour CrystalEffect CrystalBlinding CrystalBurning CrystalDripping CrystalElectric CrystalEMP CrystalFragile CrystalGravity CrystalHealing CrystalIrradiated CrystalKinetic CrystalMetamorphic CrystalMimic CrystalSeptic CrystalShy CrystalTeleport CrystalTemperature CrystalUnstable CrystalDeathAnimation`
- [x] 09 Traps — `BananaPlantSlip BarbedFence BearTrap BounceShroom CactusScript CaveTickSpawner CaveTicks CoilScript DamagingCrate FanTrap GrabberPlant GroundGlass GunmineScript JumpPadScript MineScript PistonScript SawbladeScript SoundCannon SpikeStabberScript StalactiteDropper BushCol LeadbushScript`
- [x] 10 Enemies — `BloodSuckerScript CeilingTurret CrystalEnemy DroneScript DroneTrack ElderThornbackBehaviour GuardScript GuardSpawner LaserDroneCryoLine LaserDroneScript Observer PusSackScript SpiderHandler SpiderHandlerTBE TurretScript XalorisScript AttackInfo CorpseScript`
- [x] 11 Trading — `TraderScript TraderItem Talker BoughtItem SurvivorNote`
- [x] 12 Body — `Body Limb Skills SelfHarmer Vomiter ChilledLimb Eye AnimBody FacialExpression IKHandle IKSegment ScarfPhysics TailScript Climbable ClimbableGrabInfo HookPoint GrapplingHook BleedParticle GroundBlood SleepingBagUse`
- [x] 13 Items — `Item ItemInfo InventorySlot ItemLock Container ContainerUnloader CustomItemBehaviour FreshItemDrop BatteryInfo BatteryItem GunScript AmmoScript Wearable WearableExtension WearableSpriteSwap UnWearer NonDescriptCan PlushScript FlareScript LightItem LampScript NanoTechScanner ScannerScript EPdaScript MindwipeScript GeigeFruitScript`
- [x] 14 Fluids — `LiquidType Liquids WaterContainerItem LiquidTransfer Painkillers SleepingPills Antidepressants`
- [x] 15 Medicine — `Minigame MinigameBase WoundView WoundViewLimb OnLimbWound BandageMinigame AmputationMinigame AEDMinigame ManualDefibMinigame DislocationMinigame HandCrankMinigame LockpingMinigame KeypadMinigame ProsthesisRepairMinigame SelfHarmMinigame ShrapnelMinigame SyringeMinigame TourniquetScript SplintLimb ECGVisualizer`
- [ ] 16 Recipes — `Recipes Recipe RecipeItem RecipeItemButton RecipeBoxScript RecipeResult CraftingQuality BlueprintScript`
- [ ] 17 Controls — `PlayerCamera InvButton AdaptiveButton AltHoverScript ScrollableText ItemLabel UIUtil UIHoverDescription UITooltip Recognition Shaker Utils CoUtils`
- [ ] 18 Status — `GlobalDark VisionMask WWMRLight HitFlash DamageNumberScript FilledImagePP ImageCycle DuneMode MoodleManager Moodle BonusMoodleShowScript MoodChangeSounds`
- [ ] 19 Sound — `MusicManager SongList MP3Menu Sound PlayedSound PantSound HearDamageSound GeigerCounterAudio`
- [ ] 20 Console — `ConsoleScript ConsoleSettings Command`
- [ ] 21 Preferences — `Settings SettingsMenu Setting SettingBool SettingDropdown SettingFloat SettingInt SettingKeybind KeyBinds Locale UILocalizer UnifontForce Language LanguageSelect MiniLang MenuExperimentBlink MenuParallax ExperimentOscillate`
- [ ] 22 Tutorials — `TutorialHandler TutorialCourse BasicCourse CraftingCourse EscapeCourse MovementCourse FirstAidCourse SandboxCourse ArrowGuide TutorialCraftButtonBehaviour`

## Findings

### 01 Metadata

Assembly metadata, the script lookup, static arrays and compiler string dispatch
have no gameplay side effects. The 81 noise methods call only arithmetic, array
initialization and constructors outside the type. Terrain and plant callers own
their inputs. The range samplers consume the caller's random stream. The suspect
range-to-range addition has no native call site. Units convert values for display.
The inventory enumerated 562 types, 3,684 fields and 3,864 distinct method tokens,
including 49 declarations without bodies. The 3,815 bodies contain 202,484 IL
instructions. These totals include generated code.

### 02 Entry

Entry follows PreRunScript through the warning, selection, preset and load paths.
The host offers the run, members confirm through the [party gate](../done/party-character-readiness.md)
and WorldParamsService carries the selected dictionary, including the 52 stock keys,
and the season. The native menu retains clipboard, credits, local completion and
directory actions. Tutorial launch follows the host. PauseHandler cannot undo
the ready freeze. Session time, quit and individual menus have separate owners.
SteamCallbackPumpPatch arbitrates callback consumption. Presence, achievements
and delayed awards use the local account. The missing load flag is covered below.

### 03 Persistence

Players who continue a run, take a previously dropped can or feed a teammate
should get the original ingredients in their original doses. Continuing should
preserve the body's symptoms and a previously disabled achievement state.

The stock SaveSystem records body, limb and component properties alongside run
values. NonDescriptCan.Start skips the roll when IDs exist. Eat consumes
`liquidWeights[i]` for every ID. The serializer discarded float lists, leaving
a mismatched or absent dose array. Body.heartRatePressureOffset feeds circulation
and Body.venomFake affects the displayed symptoms. Neither was in the snapshot.
SaveSystem also reapplies `SteamManager.disableAchievements = true` on a marked
save. CUO replaces that load entirely.

Carry matching lists through item capture, transactions, checkpoints and restore.
Keep the native eating action. Carry both body values through health updates.
Restore the native restriction on the owning client only, never clear an active
restriction or infer one from permission to run commands. A teammate's character
display must not change the viewer's achievements.

The transfer and checkpoint test lost all three doses before the change. The
field comparison found exactly the two missing body values. Both now pass.
The owner restoration tests cover the achievement latch offline. No online
Steam award was exercised.

On 2027-01-03 the Release build based on 5b0d409d7 with these changes ran
the retail-food case over direct IP in two staged boxes. Both verified 68 files
and 413 patch targets. GameAdapter SHA-256 was
03639C133B3094FF878488DEFED08888198018BCFA2B03029794E84EC258DF84.
The host offered a can with two hot doses around a cold one. The member alone
gained two heating effects totaling 40.84375 seconds and one cooling effect
of 10.5 seconds. Both saw the host retain the can at 0.799 condition. The
earlier drinks, meat and fruit checks passed too. Both clients exited and
restored their configurations. The runner now resolves scratch saves when
the staged host is also the plugin source.

### 04 Terrain

A mixed party should enter the same caves with the same liquid pools, including
before the first viewport update and on re-entry. The native Dry modifier skips
clearing the grid for Dune. The generation hook shared the roll and random
continuation but ran that character check independently. Host fluid streaming
starts only after generation and covers viewports. Preserve the host's original
outcome in the layer draw, including a Dry roll with no clearing. Keep the
stock banner, unrelated rolls and single-player behavior.

The 19 initializers and resets cover world flags, fog, placements, temperature,
gravity and character effects. Live commands already arbitrate the Dry check.
The native comparison now runs all three characters. Decision tests exercise
both host outcomes, contrary local choices, invalid payloads, replay and save
restore. Check random streams at each generator yield, including delayed starts.
Chunk tile variants stay local. Generation alone uses the unreported block writer.
In play SetBlock covers lava cooling, quakes, blast holes and edits. Partial
damage and loot have separate authority and recovery.

Release based on 3bc699238, GameAdapter SHA-256
7AB34ED74D9A636DB8AAD76B0E8064794210E5AEEA0BE0CD45DC6F1D2229C173.
Both IP clients verified 413 targets on 2027-01-03. Run layer-modifiers before
seed-replay. The first trial missed the item table on both clients and sampled
moved buildings after an earlier world. Install placement probes before the
first world and record only while armed, starting at the generator reset.
With the same order both passed. All four seed and depth combinations reproduced
the [reference tables](../done/seeded-world-generation.md) on both clients.
Seed 42 at entry covered 1,884 buildings, 44 animals and 370 ground items.
Live commands exercised both water modifiers and rejoining. The random draws
were a miss or Beautiful. Mixed-character Dry was checked in code tests.

### 05 Travel

The pod and Blue Heart gates coordinate travel, the story barrier holds the
last step and each ending plays for its participant. Cargo surgery runs the
local minigame and publishes the resulting body. Check lab doors, alarm,
guards and item grants against [the story review](../done/laboratory-story-visuals.md)
and [layer lifetime](../done/cargo-layer-lifetime.md). The cosmetic door
uses local collision. Heat and shower buttons publish device state. The remote
shower deliberately disables its local treatment loop before playing the
activation, so a distant teammate does not receive disinfectant.

### 06 Environment

LiquidFiller writes initial geometry. After the fade the host simulates
the union of active views, pumps, oil and geysers. Region overwrites repair
missed changes. Owners apply swimming, currents and exposure to their bodies.
A guest cannot destroy a world item in lava. Drinking and scripted fills use
the host grid. The radiation front uses the host clock, while individual
emitters and the wearable pump test local distance and ownership. Confirmed
the [liquid movement comparison](../done/liquid-movement.md) still matches
the drag and buoyancy paths.

A later cross-check with PusSackScript found a shared restoration gap.
Damaged cold puffs and pus sacks should stay open without striking returning
players. Live hits should still affect nearby bodies once, including when the
host cannot see the sack. Both clients replayed the restored hit in the first
building-rupture check. Temperature fell by 8 and dirt rose by 10. Both wrote
liquid 7 on the next render. Inspect the synchronous health setter before the
two native callbacks, including a deferred start in an inactive chunk.

### 07 Buildings

Each eligible explorer can still trigger a scanner capsule. Anyone near that
capsule should wake it, including a member outside the host's view. The party
should see the same jumps and hear the bounce at that object. Preserve the
native collision response and the single destruction and drop path.

WorldGeneration.Update creates the capsule at the player's depth trigger.
TechballScript.Start freezes it, then Update tests the local body within 12
units and rolls independent jumps. The creation and health channels identify
the same object, but the movement receiver only accepts a fan. Check a member
approaching alone, motion correction and re-entry against the creation key.

The first techball-motion trial left the host's copy frozen at zero displacement
with the host 91.55 units away. With the change the host runs the original timer,
impulse and positional sound. Members follow its keyed samples and retain local
contact physics. A movement sample cannot recreate a dropped scanner. Reliable
creation, damage and removal still use the original key. A cold save records the
creation and health, without an in-flight velocity.

On 2027-01-03 both staged IP clients verified 414 targets on Release based on
d727bca03, GameAdapter SHA-256
034C2047947D9B70A52D657331C087449797BCC9AE7A0F24DFB17F5A4A91CB66.
With only the guest approaching, displacement was 2.23 on the host and 2.32
on the guest 46 ms later. Both agreed at (85, 456.615) after deliberate
displacement and after rejoining. One capsule remained. The spent-hazards
case also passed. No listening test or public network was involved.

CheckDamage, creation tokens and the openable events cover damage, seating,
drops, locks and keypad recovery. Check the dedicated station, terminal, scrap
and charger paths before applying general health. Heating a body and watch
feedback read the local body. Cooking crosses the item boundary. The sandbox
terminal uses the ordinary console. Campfire frames and gaze stay local.

### 08 Crystals

Generation owns the roll and mount. The layout repair carries the effects.
Follow contact latches for healing, shy, mimic, EMP, fragile and metamorphic
crystals, the unstable timer and blast, the kinetic and teleport cues, electric
shock and the host drip writer. Gravity acts on simulated bodies. Local light,
heat, exposure and death particles follow the native effect and the owner.

CrystalBurning.Touched reduced health twice in one contact. Unlike Hit inside
Body.Attack it never reported the resulting loss. The guest read 40 while the
host retained 100. Report the total change after local contact only. The
native cooldown still protects repeated touches. Leave unarmed hits on the
ordinary attack path.

Release based on e69de14a0, GameAdapter SHA-256
3F73B01D8ABD29F3C5C1DCBB3400DB71E0E9F63385BE158E9EF2CC6319EAF97F.
On 2027-01-03 both staged IP clients verified 415 targets. In crystal-burn
the guest then host made two contacts each on a staged stock crystal. Both
read 100, 40, 10 in order. Crystal-shatter passed. For building-rupture
use distinct mounts because Unity retains deactivated objects until frame end.
Both peers kept the threshold intact at 150 and 140. Projecting 149 and 139
twice restored the open sprites and description with no exposure or liquid.
A live hit still gave −8 and +10 once and only the host wrote liquid 7.
These checks invoke the native callbacks and projection in a live world.

### 09 Traps

The owner resolves limb contact with plants, rebound surfaces, blades,
crates, debris and spikes. Trace the one-shot latches for clamps, tick nests,
mines and shards through layout and restore. Timed effects include coil,
piston, cannon and turret clocks. Leaf motion and rustle stay local.

The game distributes gun mines on generation. Their sensor fired a ray but
the other client could immediately fire again. Share the live shot, particles
and reload at the exact site. Keep damage on the firing side and report
building losses from both mine and ordinary turret shots. The original
gun-mine case showed six seconds on the member and zero on the host.
On 2027-01-03 the staged member alone invoked the native sensor. Both clients
read six seconds and a cleared reload latch. Release based on 3b7bd86e3
verified 416 targets on each IP client, GameAdapter SHA-256
C068E2259C00B8795117B20F0DF210D8A5D05DCADF441C73E62A8EDE424DC63D.

### 10 Enemies

Trace the host roster and attacks through spiders, drones, turrets,
crystal enemies and the elder. Limb parasites and the pursuit challenge
follow the affected body. Death, spawners and projectiles have separate
lifetimes. Guard AI previously ran per camera. Expiring only the member's
timer spent a bullet and a shared death produced two guns there.

The host now aims, fires, swings, takes stun and rolls drops. Clients check
shot geometry and delayed contact on their own bodies. On 2027-01-03
guard-combat passed on both IP clients. The member timer left 17 rounds,
the host shot left 16 and two fragments, and the swing cost five skin.
A member hit left the host guard at 150 health and three stun. Both kept
the same single pistol by instance ID and the defeated guard on rejoin.
The fixture invokes native fire and submits a staged damage delta.
Release based on 2a67a42a8 verified 417 targets per client, GameAdapter
SHA-256 2A0D06EDAEAEDA5EE181B7D3A147DE06130CDAE45433524BD3558F3023D914BE.
All 351 selected tests and 1,012 contract checks passed.

### 11 Trading

Trader actions resolve against the addressed host shop. Follow purchases,
credit failures, threats, lamp damage, hostility and trade refresh through
TradeExecutor and TradeStateSync. Its snapshots repair reputation and stock
on entry and during play. BoughtItem passes the product to item ownership.
Notes, speech layout and reading speed stay local. Reuse the trader session
and shop layout cases for the unchanged paths.

### 12 Body

Follow movement, contact, climbing, sleep, skills, bleeding, dismemberment
and recovery from Body and Limb through owner input, host vitals, character
restore and the remote body factory. Cosmetic rigs follow pose. The clone
does not independently run vomiting, self-harm or sleeping bag logic.
Grappling acts on the user. Impact damage to terrain passes through the
shared block hook. Bleed particles and persistent ground blood have
different lifetimes.

### 13 Items

Trace item delegates through use, pickup, wear, locks, decay, containers,
batteries, magazines, tools, scanners, flares and personal reading. Held
state goes through ItemStateCodec. The host owns loose item destruction.

A hot host consumed a core two units from a member whose temperature stayed
above 37. The ground host or carrier now tests nearby heat. A remote heat
sample can spend only one core. Replay cooling, clear the fluid disk and
freeze lava on the host. A powered gravity bag breaking also lacked remote
blast contact. The shared pulse validates generation, source and item.

On 2027-01-03 cryogenic-core passed for host heat, member heat, subsequent
pickup and use by the member, and direct activation in staged lava. Near
bodies dropped about ten degrees each. In native-blasts the host expired
a powered bag and the member gained 29.84 hearing loss. Both IP clients
verified 420 targets on Release based on 1032125dd, GameAdapter SHA-256
7C70127C64F940028AA38853E9CC34BF98CCC3432A72EEDCE2C9AD2436EF01E5.

### 14 Fluids

Follow liquid definitions and their effects on ingestion, injection and
wound use. The transfer panel finishes through CombineLiquids. Owner and
remote drag routes settle container contents. FluidAutoFillPatch waits for
the map. PainkillersSync and MedicationComponentsSync handle active doses
and component removal separately from persistent liquid stacks.

### 15 Medicine

Review wound selection, hand input, operation results, splints, tourniquets,
ECG, self-treatment and the remote treatment paths including cancellation.
Lock picking and keypad outcomes go through Openable. The hidden keypad
explosion changed structures without reaching nearby bodies. Hook the actual
native explosion. In native-blasts on the build above, ordinary input was
quiet and a member trigger gave the host 33.89 hearing loss. Both blast
checks measure body state in muted clients.
