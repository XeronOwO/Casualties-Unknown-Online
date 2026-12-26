using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.Diagnostics;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Networking;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Steam;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using UnityEngine;
// The CUO Application layer is a sibling namespace inside CasualtiesUnknownOnline,
// and a namespace member beats any using-alias, so bare `Application` here binds to
// that namespace instead of Unity's type; the alias renames the Unity type.
using UnityApplication = UnityEngine.Application;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace CasualtiesUnknownOnline;

/// <summary>
/// The host component the BepInEx entry creates on CUO's private persistent Unity object: host configuration,
/// Unity lifecycle callbacks forwarded into the container's <c>ICuoService</c> pump, and the Steam callbacks
/// on the launch path. It lives in its own type
/// so the entry (<see cref="Plugin"/>) carries NO field whose signature names a packed assembly — the
/// single-file package's own prerequisite, measured on the real client (a packed assembly loads, but a type
/// whose fields name packed assemblies cannot be instantiated before the resolver exists).
///
/// <para>
/// Registration belongs to <see cref="PluginDependencyRegistrar"/> (which calls the adapter's own
/// composition), the Online UI to <see cref="OnlineUiHost"/>, and the lobby-switch policy to
/// <see cref="LobbySwitchActions"/>; this type names no adapter type, only the capability ports it consumes.
/// </para>
/// </summary>
internal sealed class PluginHost : MonoBehaviour
{
	private ConfigFile _config = null!;
	private ServiceProvider _services = null!;
	private ICuoService[] _cuoServices = [];
	private ILogger<Plugin> _log = null!;
	private SteamService _steam = null!;
	private LobbySwitchActions _lobby = null!;
	private OnlineUiHost _onlineUi = null!;
	// The capability ports (done/adapter-capability-ports.md): the shell resolves
	// the port whose capability it calls and never the concrete adapter.
	private IGameIntegrationLifecycle? _lifecycle;
	private ICarryPresentationPump? _carryPump;
	private ILayerPanelVisibilityPump? _layerPanelPump;
	private IJoinFlowPresentation? _joinFlow;
	private IAdapterCapabilityQuery? _capabilityQuery;
	private IDragUseCueState? _dragUseCue;
	private IDragUseCuePresenter? _dragUseCuePresenter;
	private ISessionControl? _session;
	private SessionFrameTiming _frameTiming = null!;
	private ILocalizationService _localization = null!;
	private ConfigEntry<string> _interactionPanelKey = null!;
	private ConfigEntry<string> _spectatorFreeFlyKey = null!;
	private ConfigEntry<bool> _spectatorMirrorEffects = null!;
	private ConfigEntry<bool> _skipIntroCover = null!;
	private ulong? _pendingJoinLobbyId;
	private bool _startupComplete;
	private string _startupStage = "created";
	private int _startupLifecycleFailures;

	private static ManualLogSource Logger => Plugin.Logger;

	/// <summary>The BepInEx entry hands its logger and config in before anything else runs.</summary>
	internal void Initialize(ManualLogSource logger, ConfigFile config)
	{
		_startupStage = "native-library-preload";
		logger.LogInfo($"CUO startup stage: {_startupStage}.");
		NativeLibraryPreloader.Preload(logger);

		try
		{
			_startupStage = "configuration";
			logger.LogInfo($"CUO startup stage: {_startupStage}.");
			_config = ClientConfiguration.Open(config, Environment.GetEnvironmentVariable("CUO_CONFIG_ROOT"));
			var configRoot = Path.GetDirectoryName(_config.ConfigFilePath)!;
			// DI owns construction; BepInEx/Unity own the lifecycle. The host
			// forwards lifecycle notifications into ICuoService (architecture.md 5.5).
			// The Game Adapter registers itself last so it resolves last (it binds
			// session events on Initialize).
			_startupStage = "service-provider";
			logger.LogInfo($"CUO startup stage: {_startupStage}.");
			_services = CuoBootstrap.BuildServiceProvider(
				Logger,
				Path.Combine(Paths.BepInExRootPath, "logs"),
				legacyLogPath: Path.Combine(Paths.BepInExRootPath, "CUO.log"),
				modStateFile: Path.Combine(configRoot, "CasualtiesUnknownOnline.mod-state.bin"),
				hostBanFile: Path.Combine(configRoot, "CasualtiesUnknownOnline.host-bans.bin"),
				cheatPermissionFile: Path.Combine(configRoot, "CasualtiesUnknownOnline.cheat-whitelist.bin"),
				// The CUO world archive lives under the game's persistent-data root,
				// never in the install folder and never in save.sv (decisions 164/165).
				// An acceptance batch points CUO_SAVE_ROOT at its own directory: test worlds
				// must never be mixed into the player's real save library.
				savesRoot: ResolveSavesRoot(),
				gameBuild: UnityApplication.version,
				extraRegistrations: services => PluginDependencyRegistrar.Apply(_config, services));
			_startupStage = "service-provider-built";
			logger.LogInfo($"CUO startup stage: {_startupStage}.");

			_log = _services.GetRequiredService<ILogger<Plugin>>();
			_log.LogInformation("World archive root: {Root}", ResolveSavesRoot());
			_steam = _services.GetRequiredService<SteamService>();
			_services.GetRequiredService<CuoNetworkRouter>().ConfigureIdentities(configRoot);
			_lifecycle = _services.GetService<IGameIntegrationLifecycle>();
			_carryPump = _services.GetService<ICarryPresentationPump>();
			_layerPanelPump = _services.GetService<ILayerPanelVisibilityPump>();
			_joinFlow = _services.GetService<IJoinFlowPresentation>();
			// The cover's decision: the shell owns the preference, read live so a config edit takes effect on the
			// next launch without a second flag; the adapter owns when the cover is shown.
			_joinFlow?.ConfigureIntroCoverPreference(() => _skipIntroCover.Value);
			_capabilityQuery = _services.GetService<IAdapterCapabilityQuery>();
			_dragUseCue = _services.GetService<IDragUseCueState>();
			_dragUseCuePresenter = _services.GetService<IDragUseCuePresenter>();
			_session = _services.GetService<ISessionControl>();
			_localization = _services.GetRequiredService<ILocalizationService>();

			// Publish the container on the static diagnostics seam (HotRepl etc.).
			CuoBootstrap.Services = _services;

			// Multiplayer games must keep running when the window loses focus.
			UnityApplication.runInBackground = true;

			// The legacy F8/F9/F7 session hotkeys and TargetLobbyId were retired
			// in favor of the visual Online UI. The F6 quick-panel toggle remains
			// configurable.
			_interactionPanelKey = _config.Bind("Session", "InteractionPanelKey", "F6",
				"Hotkey to toggle the standalone player-interaction quick panel. See UnityEngine.KeyCode names.");
			_spectatorFreeFlyKey = _config.Bind("Session", "SpectatorFreeFlyKey", "F7",
				"Hotkey to toggle the spectator camera's free flight while watching a member. See UnityEngine.KeyCode names.");
			_spectatorMirrorEffects = _config.Bind("Session", "SpectatorMirrorEffects", true,
				"Whether the watched player's own screen effects (blackout and the vignette that reddens with their brain health) reach the spectator's camera. Off keeps the screen clear; the bottom strip still shows their vitals and state. A client-local preference, never sent to other players.");
			_skipIntroCover = _config.Bind("Session", "SkipIntroCover", false,
				"Whether an ordinary launch into the main menu skips the game's content-warning/intro cover. Off by default: the warning stays. A launch through Steam's join-a-friend action shows the cover regardless, and nothing here is sent to other players.");

			_startupStage = "host-wiring";
			logger.LogInfo($"CUO startup stage: {_startupStage}.");
			_lobby = new LobbySwitchActions(
				_steam,
				_services.GetRequiredService<CuoNetworkRouter>(),
				_services.GetRequiredService<SessionService>(),
				_services.GetService<IWorldPresenceQuery>(),
				_services.GetRequiredService<ILocalizationService>(),
				_services.GetRequiredService<ILogger<LobbySwitchActions>>());
			_onlineUi = new OnlineUiHost(_services, _interactionPanelKey, _spectatorFreeFlyKey, _spectatorMirrorEffects, _lobby);
			_startupStage = "online-ui-built";
			logger.LogInfo($"CUO startup stage: {_startupStage}.");

			_cuoServices = [.. _services.GetServices<ICuoService>()];
			_frameTiming = _services.GetRequiredService<PacketDispatcher>().FrameTiming;

			// Steam friends "Join Game" with the game not running launches it
			// with "+connect_lobby <id>" on the command line. GameLobbyJoinRequested_t
			// also fires once Steam initializes, but the command line is
			// timing-independent; join from it directly (consumed after Steam
			// init below) and keep the callback as the already-running fallback.
			_pendingJoinLobbyId = ParseConnectLobbyArg();
			if (_pendingJoinLobbyId is not null)
			{
				// Right-click "Join Game": the menu's content-warning/intro screen
				// is skipped (the follow-host pump then starts the run as soon as
				// PreRunScript exists instead of waiting for the player to click
				// through the intro). The shell states the intent; how the intro is
				// presented stays the adapter's business.
				_joinFlow?.PrepareForDirectJoin();
				_log.LogInformation("+connect_lobby {LobbyId} on the command line.", _pendingJoinLobbyId.Value);
			}

			// Wire events BEFORE Initialize; callbacks may fire immediately.
			_steam.LobbyCreated += lobbyId => _log.LogInformation("Lobby created: {LobbyId}", lobbyId);
			_steam.LobbyEntered += lobbyId =>
			{
				_lobby.LastError = null;
				_log.LogInformation("Lobby entered: {LobbyId}", lobbyId);
			};
			// Steam friends "Join Game" (right-click then join) fires
			// GameLobbyJoinRequested_t; auto-join, no TargetLobbyId config needed.
			_steam.JoinRequested += lobbyId =>
			{
				_log.LogInformation("Join requested via Steam friends — joining lobby {LobbyId}.", lobbyId);
				if (_lobby.CanJoin())
				{
					_steam.JoinLobby(lobbyId);
				}
			};
			// Join failures (lobby gone, full, ...) surface on the test HUD;
			// before this they were silent (LobbyEnter_t carries failures only
			// in its response code, which we now surface).
			_steam.LobbyJoinFailed += (lobbyId, reason) =>
			{
				_log.LogWarning("Lobby {LobbyId} join failed: {Reason}", lobbyId, reason);
				_lobby.LastError = $"Join {lobbyId} failed: {reason}";
			};

			// Forward Unity log messages into CUO's own log so runtime errors
			// (which BepInEx's DiskLogListener may not capture) are visible.
			UnityApplication.logMessageReceived += OnUnityLogMessage;

			_startupStage = "services-initialize";
			logger.LogInfo($"CUO startup stage: {_startupStage}; services={_cuoServices.Length}.");
			foreach (var service in _cuoServices)
			{
				RunLifecycle(service, "Initialize", s => s.Initialize());
			}

			// Consume +connect_lobby now that Steam is up. If initialization
			// failed, F8 retries it and joins the pending lobby then (Update).
			if (_pendingJoinLobbyId is not null && _steam.IsInitialized)
			{
				if (_lobby.CanJoin())
				{
					_steam.JoinLobby(_pendingJoinLobbyId.Value);
				}

				_pendingJoinLobbyId = null;
			}

			_startupStage = "services-start";
			logger.LogInfo($"CUO startup stage: {_startupStage}.");
			foreach (var service in _cuoServices)
			{
				RunLifecycle(service, "Start", s => s.Start());
			}

			_startupComplete = true;
			_startupStage = _startupLifecycleFailures == 0 ? "complete" : "complete-with-service-errors";
			_log.LogInformation("CUO startup stage: {Stage}; lifecycleFailures={Count}.", _startupStage, _startupLifecycleFailures);
			if (_startupLifecycleFailures == 0)
			{
				_log.LogInformation("Plugin {PluginGuid} is loaded — build {Build}.", MyPluginInfo.PLUGIN_GUID, BuildIdentity.Of(typeof(Plugin).Assembly));
			}
			else
			{
				_log.LogWarning("Plugin {PluginGuid} loaded with {Count} service lifecycle failure(s) — CUO startup is partial; inspect earlier errors. Build {Build}.", MyPluginInfo.PLUGIN_GUID, _startupLifecycleFailures, BuildIdentity.Of(typeof(Plugin).Assembly));
			}
			if (_capabilityQuery is not null)
			{
				_log.LogInformation("Game Adapter: {Report}", _capabilityQuery.CapabilityReport);
			}

			if (!_steam.IsInitialized)
			{
				_log.LogWarning("CUO: Steam not initialized — lobby features unavailable. Use the Online UI to retry.");
			}
		}
		catch (Exception ex)
		{
			_startupComplete = false;
			Logger.LogError($"CUO startup failed at stage {_startupStage}; the host will remain inert instead of reporting a false healthy load: {ex}");
		}
	}

	// This component lives on CUO's own persistent GameObject, separate from the shared BepInEx manager.
	private void Update()
	{
		if (!_startupComplete || _onlineUi is null)
		{
			return;
		}

		var role = _session is { SessionActive: true, LocalInWorld: true } ? _session.Role : SessionRole.None;
		var start = Stopwatch.GetTimestamp();
		if (_frameTiming.Begin(role, start, GC.CollectionCount(0)) is { } stall)
		{
			var age = (start - stall.ObservedAt) * 1000d / Stopwatch.Frequency;
			_log.LogInformation("[FrameGap] {Role} stalls={Count}. Worst {Gap:F1} ms ended {Age:F0} ms ago. "
				+ "CUO update {Update:F1} ms, dispatch {Messages} in {Packets:F1} ms, peak {Message} {Longest:F1} ms, "
				+ "largest total {Group} {Total:F1} ms, collections {Collections}.",
				role, stall.Count, stall.GapMs, age, stall.UpdateMs, stall.Messages, stall.PacketMs,
				stall.Longest, stall.LongestMs, stall.Heaviest, stall.GroupMs, stall.Collections);
		}

		_onlineUi.TickSurface();
		_lifecycle?.BeginServiceUpdate();
		try
		{
			foreach (var service in _cuoServices)
			{
				RunLifecycle(service, "Update", s => s.Update());
			}
		}
		finally
		{
			_lifecycle?.EndServiceUpdate();
		}

		_onlineUi.Update();
		_frameTiming.End(Stopwatch.GetTimestamp());
	}

	// The carry presentation must be pinned after every frame's Update phase (game
	// Body updates, CUO renderer, Body.Update postfix). The only Unity phase after
	// Update and before render is LateUpdate, so that is where the final
	// local-carrier/rider attach pass belongs.
	private void LateUpdate()
	{
		_carryPump?.PinCarriedPresentation();

		// The end-of-layer panel is written LAST because the game's own WorldGeneration.Update writes the same object
		// every frame: the host rule's decision has to be the final word before the frame renders (read on the machine,
		// 2026-10-24: the panel stayed hidden with both living bodies at the floor when this ran from Update).
		_layerPanelPump?.PumpLayerPanelVisibility();
	}

	// Forwards one lifecycle stage to a service; a failing service is logged
	// and never allowed to break the frame loop or the shutdown sequence.
	private void RunLifecycle(ICuoService service, string stage, Action<ICuoService> call)
	{
		try
		{
			call(service);
		}
		catch (Exception ex)
		{
			if (stage is "Initialize" or "Start")
			{
				_startupLifecycleFailures++;
			}
			_log.LogError(ex, "ICuoService.{Stage} failed for {ServiceType}", stage, service.GetType().Name);
		}
	}

	// Steam launches the game with "+connect_lobby <id>" when the user clicks
	// a friend's "Join Game" while the game is not running. Parse the lobby ID
	// from the command line so the join works without waiting for the
	// GameLobbyJoinRequested_t callback (whose IPC delivery can lag or fail).
	private static ulong? ParseConnectLobbyArg()
	{
		var args = Environment.GetCommandLineArgs();
		for (var i = 0; i < args.Length - 1; i++)
		{
			if (string.Equals(args[i], "+connect_lobby", StringComparison.OrdinalIgnoreCase)
				&& ulong.TryParse(args[i + 1], out var lobbyId))
			{
				return lobbyId;
			}
		}

		return null;
	}

	// The Online UI overlay (IMGUI): lobby create/join panel, member status,
	// nameplates and off-screen arrows; composed and drawn by OnlineUiHost. The drag cue is its own
	// surface beside it: the decision belongs to the adapter (IDragUseCueState), the drawing to this layer.
	private void OnGUI()
	{
		if (!_startupComplete || _onlineUi is null)
		{
			return;
		}

		_onlineUi.Draw();
		DrawDragUseCue();
	}

	/// <summary>
	/// Localizes the adapter's preview of a give, a centre action or a local refusal.
	/// The name is the Online UI's own resolution (the one the member list shows), and the decision is only
	/// trusted inside a live world with no modal CUO surface up: the tracker is cleared on a scene load and a
	/// session end, and these guards mean a stale decision cannot draw over a menu or over the modal that
	/// suspended the game's own drag frame.
	/// </summary>
	private void DrawDragUseCue()
	{
		if (_dragUseCue is not { Showing: true } cue
			|| _session is not { SessionActive: true, LocalInWorld: true }
			|| _onlineUi.IsModalSurfaceOpen
			|| _dragUseCuePresenter == null)
		{
			_dragUseCuePresenter?.Hide();
			return;
		}

		var name = _onlineUi.DisplayName(cue.TargetSteamId).Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
		_dragUseCuePresenter.Show(
			_localization.Format(DragCueKey(cue.Action), name),
			Input.mousePosition.x,
			Input.mousePosition.y);
	}

	private static string DragCueKey(DragCueAction action)
	{
		return action switch
		{
			DragCueAction.Give => "cue.give_to",
			DragCueAction.Store => "cue.store_for",
			DragCueAction.Wear => "cue.wear_on",
			DragCueAction.Feed => "cue.feed",
			DragCueAction.Drink => "cue.drink",
			DragCueAction.DrawBlood => "cue.draw_blood",
			DragCueAction.Medical => "cue.medical",
			DragCueAction.ReadOnly => "cue.read_only",
			DragCueAction.Unbound => "cue.unbound",
			DragCueAction.Unavailable => "cue.unavailable",
			DragCueAction.Unreachable => "cue.unreachable",
			DragCueAction.OutOfSight => "cue.out_of_sight",
			DragCueAction.HandOnly => "cue.hand_only",
			DragCueAction.CannotStore => "cue.cannot_store",
			DragCueAction.CannotHold => "cue.cannot_hold",
			DragCueAction.Replace => "cue.replace",
			DragCueAction.LoadBattery => "cue.load_battery",
			DragCueAction.UnloadBattery => "cue.unload_battery",
			DragCueAction.CombineItems => "cue.combine_items",
			DragCueAction.QuickTransferLiquid => "cue.quick_pour",
			DragCueAction.TransferLiquid => "cue.choose_pour",
			DragCueAction.MoveContainerChildren => "cue.move_contents",
			_ => "cue.use_on",
		};
	}

	private void OnUnityLogMessage(string message, string stackTrace, LogType type)
	{
		switch (type)
		{
			case LogType.Error:
			case LogType.Exception:
			case LogType.Assert:
				_log.LogError("[Unity:{Type}] {Message}\n{StackTrace}", type, message, stackTrace);
				break;
			case LogType.Warning:
				_log.LogWarning("[Unity] {Message}", message);
				break;
		}
	}

	/// <summary>
	/// The world archive root. Production keeps the game's persistent-data root; an
	/// acceptance batch sets <c>CUO_SAVE_ROOT</c> so its throwaway worlds never join the
	/// player's real library.
	/// </summary>
	private static string ResolveSavesRoot()
	{
		var configured = Environment.GetEnvironmentVariable("CUO_SAVE_ROOT");
		return string.IsNullOrWhiteSpace(configured)
			? Path.Combine(UnityApplication.persistentDataPath, "cuo", SaveArchiveFormat.SavesFolderName)
			: Path.GetFullPath(configured);
	}

	// Unity broadcasts OnApplicationQuit BEFORE the scene teardown; the world
	// items' OnDestroy would otherwise report as player-operation destroys
	// while the session still looks alive (the echo wiped the host's world
	// items when a guest quit, #191).
	private void OnApplicationQuit() => _lifecycle?.OnApplicationQuit();

	// SteamManager guidance: never do Steamworks work in OnDestroy (execution
	// order is not guaranteed); OnDisable is the safe teardown point.
	private void OnDisable()
	{
		UnityApplication.logMessageReceived -= OnUnityLogMessage;

		// Stop in reverse registration order, then release the container; it
		// disposes every IDisposable singleton it created (ICuoService :
		// IDisposable), and disposing the LoggerFactory flushes latest.log.
		// NOTE: array.Reverse() would bind to System.MemoryExtensions.Reverse
		// (Span, returns void) instead of LINQ's Enumerable.Reverse; System.Memory
		// hijacks it. An explicit reverse-index loop avoids the ambiguity.
		for (var i = _cuoServices.Length - 1; i >= 0; i--)
		{
			RunLifecycle(_cuoServices[i], "Stop", s => s.Stop());
		}

		_services?.Dispose();
	}
}
