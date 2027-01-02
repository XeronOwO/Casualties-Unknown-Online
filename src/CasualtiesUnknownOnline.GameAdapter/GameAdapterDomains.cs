using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.GameAdapter.Content;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameAdapter.ModStatus;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using CasualtiesUnknownOnline.GameAdapter.Run;
using CasualtiesUnknownOnline.GameAdapter.Tutorial;
using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.GameAdapter.WorldGen;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.Diagnostics;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.AdaptiveSync;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Runtime.Session.Persistence;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using CasualtiesUnknownOnline.Runtime.Session.Tutorial;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Runtime.Time;
using MapsterMapper;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CasualtiesUnknownOnline.GameAdapter;

/// <summary>
/// The Game Adapter's owned domain set. This type is a composition container
/// for the deep sync modules; it holds the fields and constructor wiring that
/// used to live in the <c>GameAdapter.Construction.cs</c> partial so the
/// adapter facade, the patch bridge and the interaction applier can share one
/// state-owner without one god class. It is internal owned state, not a DI
/// service.
/// </summary>
internal sealed class GameAdapterDomains
{
	internal readonly ProfileStackWindow ProfileStacks = new();
	internal readonly ISessionControl Session;
	internal readonly IWorldControl World;
	internal readonly RunEndingPlayback EndingPlayback;
	internal readonly StoryPlayback Story;
	internal readonly MercenaryRunSync MercenaryRun;
	internal readonly IItemControl Items;
	internal readonly GameAdapterItemContentProvider ItemContent;
	internal readonly GameAdapterBuildingContentProvider BuildingContent;
	internal readonly GameAdapterTileContentProvider TileContent;
	internal readonly GameAdapterLiquidContentProvider LiquidContent;
	internal readonly GameAdapterLiquidTileContentProvider LiquidTileContent;
	internal readonly GameAdapterStructureContentProvider StructureContent;
	internal readonly StructureWorldGenDistribution StructureWorldGen;
	internal readonly TileWorldGenDistribution TileWorldGen;
	internal readonly LiquidTileWorldGenDistribution LiquidTileWorldGen;
	internal readonly ItemWorldGenDistribution ItemWorldGen;
	internal readonly BuildingWorldGenDistribution BuildingWorldGen;
	internal readonly LiquidTileRender LiquidTileRender;
	internal readonly LiquidTileBodyTouch LiquidTileBodyTouch;
	internal readonly LiquidTileDrink LiquidTileDrink;
	internal readonly LiquidTilePlacement LiquidTilePlacement;
	internal readonly ModStatusVanillaProjection StatusProjection;
	internal readonly ModStatusMoodleProjection MoodleProjection;
	internal readonly IEntitySyncControl Entities;
	internal readonly IHostRules HostRules;
	internal readonly IPlayerInteractionVisibility InteractionVisibility;

	/// <summary>The game's own content facts behind the limb-use chains (the DI-registered <c>ILimbUseSemantics</c>), shared by the gesture routing instead of a second stateless instance.</summary>
	internal readonly ILimbUseSemantics LimbUseSemantics;

	/// <summary>The game's own content facts behind the consume (drink) chain (the DI-registered <c>IConsumeSemantics</c>), shared by the gesture routing for the same reason.</summary>
	internal readonly IConsumeSemantics ConsumeSemantics;

	/// <summary>The game's own content facts behind the wearable (wear) chain (the DI-registered <c>IWearSemantics</c>), shared by the gesture routing for the same reason.</summary>
	internal readonly IWearSemantics WearSemantics;

	/// <summary>The game's own content facts behind the SOLID-FOOD chain (the DI-registered <c>ISolidFoodSemantics</c>), shared by the gesture routing for the same reason.</summary>
	internal readonly ISolidFoodSemantics SolidFoodSemantics;

	/// <summary>The engine random stream a shrapnel grip slip's derived window is taken from (the DI-registered <c>IShrapnelGripSlipRandom</c>), reached by the minigame patch so the operator's own screen draws the values the authority derives.</summary>
	internal readonly IShrapnelGripSlipRandom GripSlipRandom;

	internal readonly ILogger<GameAdapter> Log;

	internal readonly CloneFactTable FactTable;
	internal readonly CharacterDataSync CharacterDataSync;

	/// <summary>The body preserved by the descent follow, shared with character restore.</summary>
	internal readonly DescentBodyPreservation DescentBody;
	internal readonly LocalBodyReset LocalBodyReset;
	internal readonly LocalBodyKill LocalBodyKill;
	internal readonly LocalVoluntaryWake LocalVoluntaryWake;
	internal readonly StartingSupplyCoordinator StartingSupplies;
	internal readonly RemotePlayerRenderer Renderer;

	/// <summary>The host's per-remote-player simulated bodies (stage 2 of the health-authority ticket) — attached to the render clones that exist anyway.</summary>
	internal readonly HostVitalsBodies HostVitals;
	internal readonly RemoteBackpackCoordinator RemoteBackpack;

	/// <summary>The one red refusal line the remote-backpack family shows (access rule), shared by the coordinator and the drag dispatcher.</summary>
	internal readonly RemoteBackpackNotice BackpackNotice;

	/// <summary>The one localization table the remote-backpack refusals are rendered from (the notice shows the sentence, the callers own the key).</summary>
	internal readonly ILocalizationService Localization;
	internal readonly RemoteMedicalCoordinator RemoteMedical;
	internal readonly DropProtectionGuard DropGuard;
	internal readonly StandingItemMaterializer StandingMaterializer;
	internal readonly ItemApplication ItemApplication;
	internal readonly NativeFleshRebuilderResult FleshRebuilder;
	internal readonly ItemReconcile ItemReconcile;
	internal readonly ItemWorldSync ItemWorldSync;
	internal readonly LimbItemTransform LimbItemTransform;
	internal readonly PickupSync PickupSync;
	internal readonly ContainerItemSync ContainerSync;
	internal readonly ItemUseSync ItemUseSync;
	internal readonly GunStateSync GunStateSync;
	internal readonly ItemSlotSync ItemSlotSync;
	/// <summary>The custody projection (stage 1 of `docs/backlog/todo/item-custody-single-authority.md`): shadow mode, it compares the kernel's
	/// rows with this client's objects once a second and logs the disagreements without changing anything.</summary>
	internal readonly ItemCustodyProjection ItemCustody;
	internal readonly OperationTrace OperationTrace;
	internal readonly ItemPositionAuthority ItemPositionAuthority;
	internal readonly ItemPositionFollow ItemPositionFollow;
	internal readonly BlockBreakSync BlockBreakSync;
	internal readonly NativeWorldFacts NativeWorldFacts;
	internal readonly RestoredWorldFactReplay RestoredWorldFactReplay;
	internal readonly TrapDropPendingState TrapDrops;
	internal readonly WorldEventSync WorldEventSync;
	internal readonly RunClockFactsSync RunClockFacts;
	internal readonly LifePodPresentation LifePod;
	internal readonly RunCoordinator Run;
	// A generated guest still needs the host's item checkpoint before its scene can be audited.
	internal bool WorldItemsPending => Run.IsEnteringWorld || Run.GuestWaitingForReady;
	internal readonly SaveCutSeam SaveCutSeam;
	internal readonly WorldParamsService WorldParams;
	internal readonly StartGateCoordinator Gate;
	internal readonly GuestMenuGuard GuestMenu;
	internal readonly CharacterUnlockView CharacterUnlock;
	internal readonly RunSettingsRangeService RunSettingsRange;
	internal readonly OnlineMenuInputGuard MenuInput;
	internal readonly NativeConsoleInput ConsoleInput = new();
	internal readonly GeneratedItemAuthority GenItemAuthority;
	internal readonly GeneratedItemApplication GenItemApplication;
	internal readonly TrapLayoutScanner TrapLayoutScanner;
	internal readonly TrapLayoutApplication TrapLayoutApplication;
	internal readonly LayerModifierSync LayerModifierSync;
	internal readonly LiveLayerModifiers LiveLayerModifiers;
	internal readonly ItemIdAllocator ItemIds;
	internal readonly CarriedInventoryReporter CarriedInventoryReporter;
	internal readonly ItemKernelAuthority ItemKernel;
	internal readonly EntityEventSync EntityEventSync;
	internal readonly FanBladeSync FanBlades;
	internal readonly HazardMotionSync HazardMotion;
	internal readonly DrillPodRepairSync DrillPodRepair;
	internal readonly ScrapEaterSync ScrapEater;
	internal readonly BatteryChargerSync BatteryCharger;
	internal readonly DynamiteExplosionSync DynamiteExplosionSync;
	internal readonly IModExplosions ModExplosions;
	internal readonly EntitySpawnSync EntitySpawnSync;
	internal readonly LabGuardDoorSync LabGuardDoors;
	internal readonly HazardPulseSync HazardPulse;
	internal readonly WorldItemSimulation WorldItemSimulation;
	internal readonly GeyserStateSync GeyserStateSync;
	internal readonly RadiationLineSync RadiationLineSync;

	/// <summary>This client's own spectator camera: which member a dead player is watching, and the native camera fields that make it follow them.</summary>
	internal readonly SpectatorCameraService Spectator;
	internal readonly FluidWorldSync FluidSync;
	internal readonly TradeStateSync TradeSync;
	internal readonly TraderSwingSync TraderSwingSync;
	internal readonly TraderRecruitCoordinator TraderRecruit;
	internal readonly RespawnCoordinator Respawn;

	/// <summary>The end-of-layer choice's world half: a member's choice reaches the host, and the host drives the game's own layer advance for it.</summary>
	internal readonly LayerAdvanceCoordinator LayerAdvance;
	internal readonly CargoTeamReadiness CargoTeam;
	internal readonly LayerPanelGate LayerPanel;
	internal readonly CprButtonCoordinator CprButton;

	/// <summary>The world-entry instruction's recovery: a member pulled out by the host's own exit asks for the invite again, and the host answers with the ordinary entry instruction.</summary>
	internal readonly ReentryCoordinator Reentry;
	internal readonly SpeechSync SpeechSync;
	internal readonly CraftingSync CraftingSync;
	internal readonly RecipeUnlockApply RecipeUnlockApply;
	internal readonly EnemySyncCoordinator EnemySync;
	internal readonly EnemyCombatDirector EnemyCombat;
	internal readonly EnemyProximitySync EnemyProximity;
	internal readonly TutorialClawSync TutorialClawSync;
	internal readonly IPlayerInteractionControl PlayerInteraction;
	internal readonly CrossPlayerDragUse DragUse;

	internal readonly DragUseCueTracker DragUseCue;

	/// <summary>The deferred menu-return record — read by the scene-load interception (<c>PlayerCamera.ToMainMenu</c>) and by the bridge's deferral decision.</summary>
	internal readonly RunMenuReturnCoordinator MenuReturn;

	/// <summary>The CUO world archive's control surface — the host's save authority (decision 164).</summary>
	internal readonly IWorldSaveControl WorldSaves;
	internal readonly CharacterSoundSync CharacterSoundSync;
	internal readonly CharacterAttackAnimSync CharacterAttackAnimSync;
	internal readonly PlayerCombatSync PlayerCombatSync;
	internal readonly CharacterLandingVisualSync CharacterLandingVisualSync;
	internal readonly CharacterRagdollSync CharacterRagdollSync;
	internal readonly WorldBloodSync WorldBloodSync;
	internal readonly WorldItemImpactSync WorldItemImpactSync;
	internal readonly HeaterCookSync HeaterCookSync;
	internal readonly WorldTimeSync WorldTimeSync;

	public GameAdapterDomains(
		ISessionControl session,
		AdaptiveStreamRateService adaptiveRates,
		IEntitySyncControl entities,
		ICharacterDataControl characterData,
		IWorldControl world,
		IWorldFactSource worldFacts,
		NativeWorldFacts nativeWorldFacts,
		IItemControl items,
		ICraftControl craft,
		ItemArbitration arbitration,
		EnemySyncService enemies,
		IWorldTimeControl worldTime,
		ILayerAdvanceControl layerAdvance,
		IReentryControl reentry,
		IPlayerInteractionControl playerInteraction,
		ITutorialClawControl tutorialClaw,
		IWorldSaveControl worldSaves,
		WorldRestoreAudit restoreAudit,
		IStartingSupplyPublisher startingSupplies,
		IOptionsMonitor<RespawnOptions> respawnOptions,
		HostRulesService hostRules,
		AnnouncedHostRules announced,
		RemoteVitalsService remoteVitals,
		ILocalizationService localization,
		WorldEntityKernelProjection worldEntityKernel,
		INativeStructureContentsRestorer nativeStructures,
		WorldEntryFanout worldBackfill,
		ILogger<GameAdapter> log,
		IMapper mapper,
		ILimbUseSemantics limbUseSemantics,
		IConsumeSemantics consumeSemantics,
		IWearSemantics wearSemantics,
		ISolidFoodSemantics solidFoodSemantics,
		IShrapnelGripSlipRandom gripSlipRandom,
		ILoggerFactory loggerFactory,
		GameAdapterItemContentProvider itemContent,
		GameAdapterLiquidContentProvider liquidContent,
		GameAdapterBuildingContentProvider buildingContent,
		GameAdapterTileContentProvider tileContent,
		GameAdapterLiquidTileContentProvider liquidTileContent,
		GameAdapterStructureContentProvider structureContent,
		GameAdapterStatusContentProvider statusContent,
		GameAdapterMoodleContentProvider moodleContent,
		ModStatusStore modStatusStore,
		ModStatusProjectionReadModel modStatusProjectionReadModel,
		ITimeSource time,
		ItemIdAllocator itemIds,
		PlayerDeathCounter playerDeaths,
		TrapStateRegistry trapState,
		GuestCommandReconciliation guestCommands,
		ItemKernelAuthority itemKernel,
		PlayerCombat playerCombat)
	{
		Session = session;
		World = world;
		Items = items;
		ItemKernel = itemKernel;
		LimbUseSemantics = limbUseSemantics;
		ConsumeSemantics = consumeSemantics;
		WearSemantics = wearSemantics;
		SolidFoodSemantics = solidFoodSemantics;
		GripSlipRandom = gripSlipRandom;
		ItemContent = itemContent;
		BuildingContent = buildingContent;
		TileContent = tileContent;
		LiquidContent = liquidContent;
		LiquidTileContent = liquidTileContent;
		StructureContent = structureContent;
		StructureWorldGen = new StructureWorldGenDistribution(
			structureContent, tileContent, loggerFactory.CreateLogger<StructureWorldGenDistribution>());
		TileWorldGen = new TileWorldGenDistribution(
			tileContent, loggerFactory.CreateLogger<TileWorldGenDistribution>());
		LiquidTileWorldGen = new LiquidTileWorldGenDistribution(
			liquidTileContent, loggerFactory.CreateLogger<LiquidTileWorldGenDistribution>());
		ItemWorldGen = new ItemWorldGenDistribution(
			itemContent, loggerFactory.CreateLogger<ItemWorldGenDistribution>());
		BuildingWorldGen = new BuildingWorldGenDistribution(
			buildingContent, loggerFactory.CreateLogger<BuildingWorldGenDistribution>());
		LiquidTileRender = new LiquidTileRender(
			liquidTileContent, loggerFactory.CreateLogger<LiquidTileRender>());
		LiquidTileBodyTouch = new LiquidTileBodyTouch(
			liquidTileContent, loggerFactory.CreateLogger<LiquidTileBodyTouch>());
		LiquidTileDrink = new LiquidTileDrink(
			liquidTileContent, loggerFactory.CreateLogger<LiquidTileDrink>());
		LiquidTilePlacement = new LiquidTilePlacement(
			liquidTileContent, session, loggerFactory.CreateLogger<LiquidTilePlacement>());
		StatusProjection = new ModStatusVanillaProjection(
			modStatusStore, modStatusProjectionReadModel, loggerFactory.CreateLogger<ModStatusVanillaProjection>());
		MoodleProjection = new ModStatusMoodleProjection(
			modStatusStore, modStatusProjectionReadModel, session, statusContent, moodleContent,
			loggerFactory.CreateLogger<ModStatusMoodleProjection>());
		Entities = entities;
		HostRules = hostRules;
		Localization = localization;
		BackpackNotice = new RemoteBackpackNotice(loggerFactory.CreateLogger<RemoteBackpackNotice>());
		PlayerInteraction = playerInteraction;
		WorldSaves = worldSaves;
		InteractionVisibility = new PlayerInteractionVisibility(session, entities, world, loggerFactory.CreateLogger<PlayerInteractionVisibility>());
		Log = log;
		// Domains (state belongs to its owner; the coordinator forwards, never holds).
		// Construction order follows the dependencies: item domains (guard → world →
		// application → authority/follow, one-way), run → gate (the gate reads the
		// run's phase machine).
		ItemStateCodec.BindLog(log);
		// A refused restore child falls to the ground (user ruling 2026-10-23): the codec reports it through the same
		// world-item creation the give ladder's drop rung uses, instead of destroying an id-carrying object.
		ItemStateCodec.BindRefusedContentDrop(new WorldItemCreation(Items, log).DropAsWorldItem);
		WorldGenRandomIsolation.Log = msg => Log.LogInformation(msg); // generation-stream segment fingerprints (peer log comparison)
		FactTable = new CloneFactTable(loggerFactory.CreateLogger<CloneFactTable>());
		// The restore's write half and the wearable write are constructed FIRST and
		// injected: the coordinator owns when a restore runs, they own what it does.
		var wearables = new WearableRestorer(loggerFactory.CreateLogger<WearableRestorer>());
		var nativeCharacterSystem = CharacterNativeFields.LiveSystem.Instance; // the two game statics (PlayerCamera.main, WoundView.view), behind the port the capture/apply logic is tested through
																			   // One queue, two readers: the character domain owns when a restore is applied, and
																			   // the starting-supplies decision reads the same instance to answer "does this world
																			   // have a character for me?" (S4.3).
		var localRestore = new LocalCharacterRestoreQueue();
		var restoreApplier = new CharacterRestoreApplier(mapper, wearables, nativeCharacterSystem, playerDeaths, loggerFactory.CreateLogger<CharacterRestoreApplier>());
		// The applied reset's authority event retries here because the transport can suppress a send
		// locally; it is the only carrier of the three values the host owns.
		var healResetReports = new HealResetReportRetry(characterData, time, loggerFactory.CreateLogger<HealResetReportRetry>());
		// The run notes the preserved body at the descent edge; character restore checks it on arrival.
		DescentBody = new DescentBodyPreservation();
		StartingSupplies = new StartingSupplyCoordinator(
			session,
			world,
			localRestore,
			startingSupplies,
			new GameStartingSupplyTarget(),
			playerDeaths,
			time,
			loggerFactory.CreateLogger<StartingSupplyCoordinator>());
		ItemIds = itemIds;
		var itemDropState = new ItemDropState();
		CarriedInventoryReporter = new CarriedInventoryReporter(items, ItemIds, session, StartingSupplies);
		CharacterDataSync = new CharacterDataSync(session, world, characterData, mapper, itemDropState, CarriedInventoryReporter,
			new CloneInventoryRenderer(loggerFactory.CreateLogger<CloneInventoryRenderer>(), items),
			FactTable,
			restoreApplier,
			wearables,
			nativeCharacterSystem,
			localRestore,
			StartingSupplies,
			healResetReports,
			DescentBody,
			playerDeaths,
			loggerFactory.CreateLogger<CharacterDataSync>());
		// The console /heal verb's body half: the full reset applied to this client's own body and
		// re-reported. It is the adapter's port because only this side has the live Body and the
		// character-snapshot capture; the Runtime's verb asks for it through ILocalBodyReset.
		LocalBodyReset = new LocalBodyReset(CharacterDataSync, loggerFactory.CreateLogger<LocalBodyReset>());
		// The console /kill verb's body half: zero brain health on this client's own body — the whole
		// of the game's own kill verb — and the re-report that makes the host and the peers agree.
		LocalBodyKill = new LocalBodyKill(CharacterDataSync, loggerFactory.CreateLogger<LocalBodyKill>());
		// The starting-supplies grant (S4.3): a player the world has no character for gets
		// the run's startingsupplies once per body. The shared restore queue above is its
		// input — a queued character restore means this player is NOT new.
		HostVitals = new HostVitalsBodies(session, entities, characterData, restoreApplier, time, loggerFactory.CreateLogger<HostVitalsBodies>());
		Renderer = new RemotePlayerRenderer(session, entities, world.Story, CharacterDataSync, new CloneLimbRenderer(loggerFactory.CreateLogger<CloneLimbRenderer>()), HostVitals, playerInteraction, loggerFactory.CreateLogger<RemotePlayerRenderer>());
		RemoteBackpack = new RemoteBackpackCoordinator(session, Renderer, InteractionVisibility, hostRules, announced, remoteVitals, BackpackNotice, localization, loggerFactory.CreateLogger<RemoteBackpackCoordinator>());
		RemoteMedical = new RemoteMedicalCoordinator(session, CharacterDataSync, mapper, loggerFactory.CreateLogger<RemoteMedicalCoordinator>());
		DropGuard = new DropProtectionGuard(world.BlockReports.IsBreakDropPending);
		// The carried rows' local incarnation (ticket mod-cross-player-solid-food-semantics, §6 step 2):
		// the carried fact table's second consumer beside the clone renderer. Built before the item
		// application and the reconcile, which route their drop / destroy / landing edges into it.
		StandingMaterializer = new StandingItemMaterializer(session, items, FactTable, loggerFactory.CreateLogger<StandingItemMaterializer>());
		ItemApplication = new ItemApplication(items, world, session, guestCommands, StandingMaterializer, () => WorldItemsPending, loggerFactory.CreateLogger<ItemApplication>());
		FleshRebuilder = new NativeFleshRebuilderResult(world, session, playerDeaths);
		var supplySite = new LayerSupplySite();
		ItemReconcile = new ItemReconcile(session, items, ItemApplication, StandingMaterializer, DropGuard, supplySite, loggerFactory.CreateLogger<ItemReconcile>());
		OperationTrace = new OperationTrace(loggerFactory.CreateLogger<OperationTrace>());
		var itemReports = new ItemReportCommitter(items, OperationTrace, loggerFactory.CreateLogger<ItemReportCommitter>());
		var blockBreakState = new BlockBreakPendingState();
		TrapDrops = new TrapDropPendingState();
		var itemDepartures = new ItemDepartureReports(session, items, DropGuard, itemDropState, OperationTrace, itemReports, ItemIds, loggerFactory.CreateLogger<ItemDepartureReports>());
		ItemWorldSync = new ItemWorldSync(items, world, DropGuard, itemDropState, blockBreakState, TrapDrops, OperationTrace, itemReports, ItemIds, itemDepartures, loggerFactory.CreateLogger<ItemWorldSync>());
		LimbItemTransform = new LimbItemTransform(session, items, loggerFactory.CreateLogger<LimbItemTransform>());
		ItemSlotSync = new ItemSlotSync(items, session, itemDropState, ItemIds, OperationTrace, loggerFactory.CreateLogger<ItemSlotSync>());
		ItemCustody = new ItemCustodyProjection(items, localRestore, loggerFactory.CreateLogger<ItemCustodyProjection>());
		PickupSync = new PickupSync(items, session, itemDropState, ItemIds, OperationTrace, itemReports, ItemSlotSync, CarriedInventoryReporter);
		ContainerSync = new ContainerItemSync(items, itemDropState, ItemIds, OperationTrace, itemReports, session, loggerFactory.CreateLogger<ContainerItemSync>());
		ItemUseSync = new ItemUseSync(items, session, ItemIds, playerInteraction, solidFoodSemantics, loggerFactory.CreateLogger<ItemUseSync>());
		GunStateSync = new GunStateSync(ItemUseSync, loggerFactory.CreateLogger<GunStateSync>());
		ItemPositionAuthority = new ItemPositionAuthority(items, session, adaptiveRates);
		ItemPositionFollow = new ItemPositionFollow(items, DropGuard, session, loggerFactory.CreateLogger<ItemPositionFollow>());
		// One bind/materialize/drop algorithm, two authorities: the guest applies the
		// host's generation snapshot with it, the host applies a restored cut's item set
		// to the layer it just regenerated (GeneratedItemAuthority).
		var itemReconcile = new GeneratedItemReconcile(ItemApplication, supplySite, loggerFactory.CreateLogger<GeneratedItemReconcile>());
		GenItemAuthority = new GeneratedItemAuthority(session, items, ItemIds, itemReconcile, supplySite, itemKernel, loggerFactory.CreateLogger<GeneratedItemAuthority>());
		GenItemApplication = new GeneratedItemApplication(items, itemReconcile, loggerFactory.CreateLogger<GeneratedItemApplication>());
		TrapLayoutScanner = new TrapLayoutScanner(session, world, loggerFactory.CreateLogger<TrapLayoutScanner>());
		TrapLayoutApplication = new TrapLayoutApplication(world, itemKernel, loggerFactory.CreateLogger<TrapLayoutApplication>());
		LayerModifierSync = new LayerModifierSync(world.Decisions, loggerFactory.CreateLogger<LayerModifierSync>());
		LiveLayerModifiers = new(session, world.Decisions, localization, loggerFactory.CreateLogger<LiveLayerModifiers>());
		MercenaryRun = new(session, world.Decisions, itemKernel, CarriedInventoryReporter, time);
		MineScriptPatches.ShouldShieldItems = () => Session.Role == SessionRole.Guest; // a locally simulated item must not trip a mine on the guest side (the trigger checks only !isKinematic)
		EnemySync = new EnemySyncCoordinator(session, enemies, mapper, CharacterDataSync, time, loggerFactory.CreateLogger<EnemySyncCoordinator>());
		var buildingEntities = new WorldBuildingEntitySync(session, world, itemKernel, EnemySync, itemIds, ItemApplication, OperationTrace, loggerFactory.CreateLogger<WorldEventSync>());
		var dropBoundJudge = new BlockDropBoundJudge(items, tileContent, loggerFactory.CreateLogger<BlockDropBoundJudge>());
		BlockBreakSync = new BlockBreakSync(session, world, items, blockBreakState, buildingEntities, dropBoundJudge, OperationTrace, loggerFactory.CreateLogger<BlockBreakSync>());
		// The restored-world replay is wired BEFORE the world-event domain: the
		// world-entry seam it hangs off is WorldEventSync's baseline capture, and
		// the values it writes come from the Runtime's world-fact tables plus the
		// adapter's own INativeWorldFacts handover. The replay itself is the
		// Runtime's (it owns the order, the accounting and the pending handover);
		// this adapter only supplies the game-typed sink.
		NativeWorldFacts = nativeWorldFacts;
		// The trap replay is built FIRST because both sides of the world-entity
		// domain share it: the live relay (EntityEventSync) and the restored cut's
		// world-entry write (GameRestoredWorldFactSink) must replay a trap fact the
		// same way, or a restore would present facts the live path never would.
		var trapVisualReplay = new TrapVisualReplay(itemKernel, session, loggerFactory.CreateLogger<TrapVisualReplay>());
		ModExplosions = new ModExplosionEffects(session);
		var trapDropBound = new TrapDropBoundJudge(items, loggerFactory.CreateLogger<TrapDropBoundJudge>());
		FanBlades = new FanBladeSync(world, session, ItemIds, loggerFactory.CreateLogger<FanBladeSync>());
		DrillPodRepair = new DrillPodRepairSync(world, session, trapState, itemKernel, ItemIds, FactTable, ItemApplication, loggerFactory.CreateLogger<DrillPodRepairSync>());
		ScrapEater = new ScrapEaterSync(world, session, trapState, itemKernel, CarriedInventoryReporter, FactTable, ItemApplication, loggerFactory.CreateLogger<ScrapEaterSync>());
		BatteryCharger = new BatteryChargerSync(world, session, itemKernel, new BatteryChargerAuthority(session, itemKernel, time, itemIds.AllocateId), FactTable, CarriedInventoryReporter, guestCommands);
		EntitySpawnSync = new EntitySpawnSync(world, session, loggerFactory.CreateLogger<EntitySpawnSync>());
		EntityEventSync = new EntityEventSync(world, session,
			new TrapEffectApplier(loggerFactory.CreateLogger<TrapEffectApplier>()),
			trapVisualReplay,
			worldEntityKernel,
			TrapDrops,
			new TrapEventRelay(world, trapState, items, TrapDrops, loggerFactory.CreateLogger<TrapEventRelay>()),
			ItemApplication,
			trapDropBound,
			FanBlades,
			DrillPodRepair,
			ScrapEater,
			BatteryCharger,
			new FirstContactSync(world, session, trapState, itemKernel, characterData, Renderer),
			EntitySpawnSync,
			loggerFactory.CreateLogger<EntityEventSync>());
		var restoredWorldFactSink = new GameRestoredWorldFactSink(
			BlockBreakSync,
			buildingEntities,
			EntityEventSync,
		nativeStructures,
			loggerFactory.CreateLogger<GameRestoredWorldFactSink>());
		RestoredWorldFactReplay = new RestoredWorldFactReplay(
			worldFacts, nativeWorldFacts, restoredWorldFactSink, loggerFactory.CreateLogger<RestoredWorldFactReplay>(), restoreAudit, worldEntityKernel, items);
		WorldEventSync = new WorldEventSync(session, world, BlockBreakSync, buildingEntities, RestoredWorldFactReplay, OperationTrace, worldEntityKernel, worldBackfill, loggerFactory.CreateLogger<WorldEventSync>(), enemies.Persistence);
		DynamiteExplosionSync = new DynamiteExplosionSync(world, session,
			loggerFactory.CreateLogger<DynamiteExplosionSync>());
		LabGuardDoors = new LabGuardDoorSync(world, session, loggerFactory.CreateLogger<LabGuardDoorSync>());
		HazardPulse = new HazardPulseSync(world, session, entities, remoteVitals, itemKernel, CarriedInventoryReporter);
		WorldItemSimulation = new WorldItemSimulation(session, entities, ItemUseSync);
		HazardMotion = new HazardMotionSync(world, session, WorldItemSimulation);
		GeyserStateSync = new GeyserStateSync(world, session, loggerFactory.CreateLogger<GeyserStateSync>());
		RadiationLineSync = new RadiationLineSync(world, session, entities, loggerFactory.CreateLogger<RadiationLineSync>());
		// The run clock base and the layer timer are this process's own statics: the domain
		// that owns sending them to members and taking a member's own is one small class.
		RunClockFacts = new RunClockFactsSync(world, NativeWorldFacts, loggerFactory.CreateLogger<RunClockFactsSync>());
		FluidSync = new FluidWorldSync(world, session, entities, adaptiveRates, liquidTileContent, loggerFactory);
		TradeSync = new TradeStateSync(world, session, items, entities, new TradeExecutor(items, ItemWorldSync, loggerFactory.CreateLogger<TradeExecutor>()), adaptiveRates, loggerFactory.CreateLogger<TradeStateSync>());
		TraderSwingSync = new TraderSwingSync(world, session, loggerFactory.CreateLogger<TraderSwingSync>());
		TraderRecruit = new TraderRecruitCoordinator(session, world, characterData, CharacterDataSync, respawnOptions, items, ItemIds, loggerFactory.CreateLogger<TraderRecruitCoordinator>());
		Respawn = new RespawnCoordinator(session, world, characterData, CharacterDataSync, respawnOptions, loggerFactory.CreateLogger<RespawnCoordinator>());
		CargoTeam = new CargoTeamReadiness(session, () => world.CurrentGeneration, characterData,
			() => !CharacterDataSync.RestorePending && PlayerCamera.main != null && PlayerCamera.main.body != null && PlayerCamera.main.body.hasCargo);
		LayerAdvance = new LayerAdvanceCoordinator(session, world, layerAdvance, entities, remoteVitals, CargoTeam, loggerFactory.CreateLogger<LayerAdvanceCoordinator>());
		LayerPanel = new LayerPanelGate(this, remoteVitals, loggerFactory.CreateLogger<LayerPanelGate>());
		CprButton = new CprButtonCoordinator(this);
		Character.RemoteMedicalLocalControls.CprControl = CprButton.Update;
		SpeechSync = new SpeechSync(world, session, Renderer, time, loggerFactory.CreateLogger<SpeechSync>());
		CraftingSync = new CraftingSync(craft, ItemIds, itemReports, OperationTrace, loggerFactory.CreateLogger<CraftingSync>());
		RecipeUnlockApply = new RecipeUnlockApply(craft, loggerFactory.CreateLogger<RecipeUnlockApply>());
		HeaterCookSync = new HeaterCookSync(items, ItemIds, itemReports, OperationTrace, loggerFactory.CreateLogger<HeaterCookSync>());
		EnemyCombat = new EnemyCombatDirector(session, entities, enemies, EnemySync, Renderer, loggerFactory.CreateLogger<EnemyCombatDirector>());
		EnemyProximity = new EnemyProximitySync(session, enemies, CharacterDataSync, loggerFactory.CreateLogger<EnemyProximitySync>());
		TutorialClawSync = new TutorialClawSync(tutorialClaw, session, loggerFactory.CreateLogger<TutorialClawSync>());
		CharacterSoundSync = new CharacterSoundSync(characterData, session, Renderer, loggerFactory.CreateLogger<CharacterSoundSync>());
		PlayerCombatSync = new PlayerCombatSync(playerCombat, entities, Renderer, loggerFactory.CreateLogger<PlayerCombatSync>());
		CharacterAttackAnimSync = new CharacterAttackAnimSync(characterData, session, Renderer, loggerFactory.CreateLogger<CharacterAttackAnimSync>());
		CharacterLandingVisualSync = new CharacterLandingVisualSync(characterData, session, Renderer, loggerFactory.CreateLogger<CharacterLandingVisualSync>());
		CharacterRagdollSync = new CharacterRagdollSync(characterData, session, Renderer, loggerFactory.CreateLogger<CharacterRagdollSync>());
		WorldBloodSync = new WorldBloodSync(world, session, liquidContent, loggerFactory.CreateLogger<WorldBloodSync>());
		WorldItemImpactSync = new WorldItemImpactSync(items, session, loggerFactory.CreateLogger<WorldItemImpactSync>());
		LifePod = new LifePodPresentation(loggerFactory.CreateLogger<LifePodPresentation>());
		GuestMenu = new GuestMenuGuard(session, world.Readiness, localization, loggerFactory.CreateLogger<GuestMenuGuard>());
		CharacterUnlock = new CharacterUnlockView(session, loggerFactory.CreateLogger<CharacterUnlockView>());
		RunSettingsRange = new RunSettingsRangeService(session, hostRules, loggerFactory.CreateLogger<RunSettingsRangeService>());
		MenuInput = new OnlineMenuInputGuard(session, loggerFactory.CreateLogger<OnlineMenuInputGuard>());
		WorldParams = new WorldParamsService(world, NativeWorldFacts, RunClockFacts, loggerFactory.CreateLogger<WorldParamsService>());
		MenuReturn = new RunMenuReturnCoordinator(loggerFactory.CreateLogger<RunMenuReturnCoordinator>());
		Run = new RunCoordinator(session, world, entities, CharacterDataSync, GuestMenu, WorldParams, arbitration, playerInteraction, worldSaves, items, restoreAudit, StartingSupplies, MenuReturn, LayerAdvance, DescentBody, loggerFactory.CreateLogger<RunCoordinator>());
		Story = new StoryPlayback(session, world, entities, playerInteraction, world.Story, localization, loggerFactory.CreateLogger<StoryPlayback>());
		EndingPlayback = new RunEndingPlayback(session, world, Story, new SurfaceExit(session, entities, remoteVitals, itemKernel), loggerFactory.CreateLogger<RunEndingPlayback>());
		// Built after the run: the spectator camera reads the run's own local body, this client's clone
		// renderer and the rule surface, and the run is constructed here.
		Spectator = new SpectatorCameraService(Run, Story, Renderer, session, entities, Localization, world, remoteVitals, hostRules, announced, loggerFactory.CreateLogger<SpectatorCameraService>());
		// The run-follow's recovery half: the member's bounded ask for the entry instruction it may
		// have missed, and the host's answer with the same instruction every other entry uses. Built
		// after the run because the window reads the run's own phase and world facts.
		Reentry = new ReentryCoordinator(session, world, reentry, Run, CharacterDataSync, time, loggerFactory.CreateLogger<ReentryCoordinator>());
		// The frame-end cut seam is the LAST domain of the pump: it is where every
		// cut trigger is taken (the armed /save request and the deliberate menu
		// return of a host or a solo player), after every domain has finished this
		// frame's work.
		SaveCutSeam = new SaveCutSeam(
			session,
			worldSaves,
			Run,
			MenuReturn,
			blockBreakState,
			TrapDrops,
			itemDropState,
			loggerFactory.CreateLogger<SaveCutSeam>());
		Gate = new StartGateCoordinator(session, world, LifePod, Run, new LoadingPartyView(session, world, CharacterDataSync), new NativeLoadingTextSurface(loggerFactory.CreateLogger<NativeLoadingTextSurface>()), localization, loggerFactory.CreateLogger<StartGateCoordinator>());
		WorldTimeSync = new WorldTimeSync(session, entities, characterData, Run, Gate, worldTime, hostRules, announced, localization, loggerFactory.CreateLogger<WorldTimeSync>());
		DragUse = new CrossPlayerDragUse(this);
		DragUseCue = new DragUseCueTracker(this);
		LocalVoluntaryWake = new LocalVoluntaryWake(session, Run, hostRules, announced, localization,
			loggerFactory.CreateLogger<LocalVoluntaryWake>());
	}
}
