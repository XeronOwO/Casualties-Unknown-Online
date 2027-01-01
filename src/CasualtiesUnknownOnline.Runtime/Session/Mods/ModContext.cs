using System;
using System.Collections.Generic;
using System.Reflection;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Mods;

/// <summary>
/// One mod's framework surface. Mods bind once and may span several rooms.
/// Each session read captures the current room. Network routes through the mod's own id.
///
/// Every per-mod adapter is a type of its own (<see cref="ModNetworkAdapter"/>,
/// <see cref="ModPacketsAdapter"/>, <see cref="ModContentAdapter"/>, …): this
/// class is the wiring point that gives each of them the mod's manifest and
/// hands them to the mod, not the place their logic lives.
/// </summary>
internal sealed class ModContext(
	ModManifest manifest,
	ILogger logger,
	ILogger frameworkLog,
	SessionService sessionService,
	ModChannel channel,
	ModStateStore stateStore,
	ModWorldStateStore worldStateStore,
	ModDataStore dataStore,
	ModStatusStore statusStore,
	ModBuildingRuntimeStore buildingRuntime,
	ModCommandService commands,
	ConsoleCommandRegistry consoleCommands,
	CommandReceipts receipts,
	IEntitySyncControl entities,
	RemoteVitalsService remoteVitals,
	RemoteInventoryService remoteInventory,
	IKernelItemFacts itemFacts,
	ItemKernelAuthority runFacts,
	ILocalizationService localisation,
	IModEntitySpawner entitySpawner,
	IModItemSpawner itemSpawner,
	IModTilePlacer tilePlacer,
	IModStructurePlacer structurePlacer,
	IModLiquidPlacer liquidPlacer,
	IModNativeApiProvider nativeApiProvider,
	IModContentControl contentControl,
	ModContentStore contentStore,
	ModLiquidEffectStore liquidEffectStore,
	ModItemEffectStore itemEffectStore,
	ModResourceCompletionStore resourceCompletionStore,
	IModConfiguration configuration,
	Assembly ownerAssembly,
	HostRules.PlayerCombatRules combat) : IModContext
{
	private readonly ModManifest _manifest = manifest;
	private readonly SessionService _sessionService = sessionService;
	private readonly ILogger _frameworkLog = frameworkLog;
	private readonly ModNetworkAdapter _network = new(channel, manifest, frameworkLog);
	private readonly ModPacketsAdapter _packets = new(channel, manifest, sessionService, frameworkLog);
	private readonly ModCommandService.ModCommandAdapter _commands = commands.CreateAdapter(manifest);
	private readonly ModConsoleCommandAdapter _consoleCommands = new(consoleCommands, manifest, sessionService, entities, frameworkLog, receipts, runFacts, localisation);
	private readonly IModState _state = stateStore.CreateStateAdapter(manifest, sessionService);
	private readonly IModWorldState _worldState = worldStateStore.CreateAdapter(manifest, sessionService, itemFacts);
	private readonly IModData _data = dataStore.CreateDataAdapter(manifest, sessionService);
	private readonly IModStatusRuntime _statusRuntime = statusStore.CreateStatusAdapter(manifest, sessionService);
	private readonly IModMoodleRuntime _moodleRuntime = new ModStatusMoodleRuntimeAdapter(statusStore, manifest, frameworkLog);
	private readonly ModBuildingRuntimeAdapter _buildingRuntime = new(buildingRuntime, sessionService, runFacts, manifest, frameworkLog);
	private ModStatusTransport? _statusTransport;
	private readonly ModUiAdapter _ui = new(manifest, frameworkLog);
	private readonly ModContentAdapter _content = new(manifest, contentStore, frameworkLog, ownerAssembly);
	private readonly IModLiquidEffects _liquidEffects = new ModLiquidEffectsAdapter(manifest, contentStore, liquidEffectStore, frameworkLog);
	private readonly IModItemActions _itemActions = new ModItemActionsAdapter(manifest, contentStore, itemEffectStore, frameworkLog);
	private readonly ModGameStateAdapter _gameState = new(manifest, sessionService, entities, remoteVitals, remoteInventory, itemFacts, runFacts, frameworkLog, combat);
	private readonly ModEntitySpawnAdapter _entitySpawn = new(manifest, sessionService, entitySpawner, frameworkLog);
	private readonly ModItemSpawnAdapter _itemSpawn = new(manifest, sessionService, itemSpawner, frameworkLog);
	private readonly ModTilePlacementAdapter _tilePlacement = new(manifest, sessionService, tilePlacer, frameworkLog);
	private readonly ModStructurePlacementAdapter _structurePlacement = new(manifest, sessionService, structurePlacer, frameworkLog);
	private readonly ModLiquidPlacementAdapter _liquidPlacement = new(manifest, sessionService, liquidPlacer, frameworkLog);
	private readonly ModNativeApiAdapter _nativeApi = new(manifest, nativeApiProvider, frameworkLog);
	private readonly IModContentOwnerQuery _contentOwners = new ModContentOwnerQueryAdapter(contentControl);
	private readonly IModResourceCompletion _resourceCompletion = new ModResourceCompletionAdapter(resourceCompletionStore, manifest, frameworkLog);
	private readonly IModLocalisation _localisation = new ModLocalisationAdapter(manifest, localisation, frameworkLog);

	public ILogger Logger { get; } = logger;

	public IModNetwork Network => _network;

	public IModPackets Packets => _packets;

	public IModCommands Commands => _commands;

	public IModConsoleCommands ConsoleCommands => _consoleCommands;

	public IModLocalisation Localisation => _localisation;

	public IModState State => _state;

	public IModWorldState WorldState => _worldState;

	public IModData Data => _data;

	public IModStatusRuntime StatusRuntime => _statusRuntime;

	public IModStatusTransport StatusTransport =>
		_statusTransport ??= new(_statusRuntime, _network, _manifest, _sessionService, _frameworkLog);

	public IModMoodleRuntime MoodleRuntime => _moodleRuntime;

	public IModBuildingRuntime BuildingRuntime => _buildingRuntime;

	public IModConfiguration Configuration { get; } = configuration;

	public IModUi Ui => _ui;

	public IModContent Content => _content;

	public IModLiquidEffects LiquidEffects => _liquidEffects;

	public IModItemActions ItemActions => _itemActions;

	public IModContentOwnerQuery ContentOwners => _contentOwners;

	public IModResourceCompletion ResourceCompletion => _resourceCompletion;

	public IModGameState GameState => _gameState;

	public IModEntitySpawn EntitySpawn => _entitySpawn;

	public IModExplosions Explosions { get; } = new ModExplosionsAdapter(manifest, sessionService, nativeApiProvider, frameworkLog);
	public IModTreatments Treatments { get; } = new ModTreatmentsAdapter(manifest, sessionService, nativeApiProvider, frameworkLog);

	public IModItemSpawn ItemSpawn => _itemSpawn;
	public IModTilePlacement TilePlacement => _tilePlacement;
	public IModStructurePlacement StructurePlacement => _structurePlacement;
	public IModLiquidPlacement LiquidPlacement => _liquidPlacement;

	public IModNativeApi NativeApi => _nativeApi;

	public ISessionInfo Session => ModSessionSnapshot.Capture(_sessionService);

	public event Action? SessionActivated;

	public event Action<ulong>? PlayerJoined;

	public event Action<ulong>? PlayerLeft;

	public event Action? SessionEnded;

	internal ModCommandService.ModCommandAdapter CommandAdapter => _commands;

	internal IReadOnlyList<ModUiWindow> UiWindows => _ui.Windows;

	internal IReadOnlyList<ModUiSection> UiLayouts => _ui.Layouts;

	// Events are only +=/-=-able from outside the declaring type — the
	// lifecycle fires through these.
	internal void FireSessionActivated() => SessionActivated?.Invoke();

	internal void FireSessionEnded()
	{
		_buildingRuntime.Release();
		SessionEnded?.Invoke();
	}

	internal void FirePlayerJoined(ulong steamId) => PlayerJoined?.Invoke(steamId);

	internal void FirePlayerLeft(ulong steamId)
	{
		_buildingRuntime.Release(steamId);
		PlayerLeft?.Invoke(steamId);
	}

	internal void FireMessageReceived(ulong sender, ModValue value) => _network.FireMessageReceived(sender, value);

	/// <summary>Route one received declared-packet frame on this copy (the mod domain's receive path calls this).</summary>
	internal ModPacketRoute RoutePacket(ulong sender, string packetId, ModValue value) =>
		_packets.Route(sender, packetId, value);

	internal void FailPendingCommands(string reason) => _commands.FailPending(reason);

	/// <summary>Settle every pending command request at or past its deadline (the per-frame pump).</summary>
	internal void PumpPendingCommands(long nowMs) => _commands.PumpPending(nowMs);

	internal void ReceiveCosmetic(ulong origin, ModValue value) => _network.ReceiveCosmetic(origin, value);
}
