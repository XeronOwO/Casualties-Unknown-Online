using System;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Networking;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Runtime.Session.Permissions;
using CasualtiesUnknownOnline.Runtime.Session.Persistence;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using CasualtiesUnknownOnline.Runtime.Session.Voice;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Runtime.Steam;
using CasualtiesUnknownOnline.Runtime.Time;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline;

/// <summary>
/// The Online UI's presentation host: the IMGUI overlay, its action delegates and
/// the frame-time input/modal rules that keep the overlay and the game's own input
/// from fighting, assembled once from the container. <see cref="Plugin"/> forwards
/// the Unity callbacks into <see cref="Update"/> and <see cref="Draw"/>; the shell
/// itself holds no widget, delegate or modal state.
/// </summary>
internal sealed class OnlineUiHost
{
	private readonly ILogger<OnlineUiHost> _log;
	private readonly LobbySwitchActions _lobby;
	private readonly ConfigEntry<string> _freeFlyKey;
	private readonly OnlineUiOverlay _onlineUi;
	private readonly IpDirectActions _ipActions;
	private readonly LocationPingInputHandler _locationPingInput;
	private readonly WorldDebugReadout _worldDebug;
	private readonly CuoNetworkRouter _router;
	private readonly SteamService _steam;
	private readonly SessionService _session;
	private readonly EntitySyncService _entities;
	private readonly ILocalVoluntaryWake _localVoluntaryWake;
	private readonly RemoteVitalsService _remoteVitals;
	private readonly RemoteInventoryService _remoteInventory;
	private readonly PlayerInteractionService _playerInteraction;
	private readonly IPlayerInteractionVisibility _interactionVisibility;
	private readonly IHostBanService _hostBan;
	private readonly IHostCheatPermissionService _hostCheat;
	private readonly HostRulesService _hostRules;
	private readonly AnnouncedHostRules _announcedRules;
	private readonly AnnouncedCheatPermissions _announcedCheats;
	private readonly ICommandControl _commands;
	private readonly ILocationPingControl _locationPings;
	private readonly ITimeSource _time;
	private readonly ModUiDrawing _modUi;
	private readonly IModUiControl _modUiControl;
	private readonly ModConfigurationStore _modConfiguration;
	private readonly IModSettingsSurface _nativeSettings;
	private readonly IModInput _modInput;
	private readonly ModKeybind _talk;
	private readonly IRoomAudio _roomAudio;
	private readonly VoiceChannel _voice;
	private readonly ModSettingsPage _settingsPage;
	private readonly ILocalizationService _localization;
	private readonly ISessionNotices _notices;
	private readonly HostRulesConfigEditor _rulesEditor;
	private readonly LoggingConfigEditor _loggingEditor;
	internal ProfileSettings Profiling { get; }
	private readonly LocalizationConfigEditor _languageEditor;
	private readonly WorldPalettePreference _worldPalette;
	private readonly ConfigurationProfileStore _profiles;
	private readonly INativeInputBlocker? _inputBlocker;
	private readonly IPlayerAnchorQuery? _anchorQuery;
	private readonly IWorldPresenceQuery? _worldPresence;
	private readonly IWorldItemPointer? _worldItemPointer;
	private readonly IWorldLibrary? _worldLibrary;
	private readonly IAdapterCapabilityQuery? _capabilityQuery;
	private readonly IStartGateState? _gateState;
	private readonly CuoEscCloseSuppression _escCloseSuppression = new();
	private readonly OnlineUiSurfaceCoordinator _surfaceCoordinator;
	// The one-shot read-only probe of the game's own UI (S1 of the Online UI overhaul) — the adapter
	// reads, this class only decides nothing and the Runtime's policy decides when to stop.
	private readonly OnlineUiNativeFactsProbe _nativeFacts;
	// The LIVE native surface (S2a): the game's own launcher control, which this class drives with a
	// frame per update and reads back as intents. Optional like every adapter port — without one the
	// Online UI is simply unreachable from the game's UI.
	private readonly IOnlineUiSurface? _surface;

	/// <summary>The spectator camera, when an adapter is attached: its absence is the same no-game-to-point-at answer the other optional ports give.</summary>
	private readonly ISpectatorControl? _spectator;

	// This frame's context, assembled once in Update and read again by the IMGUI pass (OnGUI runs after
	// Update in the same frame), so the window's model and the surfaces drawn here see one set of facts.
	private OnlineUiContext? _context;

	private bool _guestEntryPending;

	/// <summary>
	/// The display name for a player, as the member list shows it: the frame's own resolution (IP-direct name,
	/// Steam persona, then the stable player-id fallback). The drag cue asks here rather than resolving a second
	/// time, so the label and the roster cannot disagree.
	/// </summary>
	internal string DisplayName(ulong steamId) =>
		_context is { } context ? context.PlayerLabel(steamId) : $"player-{steamId:X}";

	/// <summary>
	/// Whether a CUO surface that takes over the game's own input is up this frame: the Online UI window and the
	/// command console set the native input modal, and under it the game's while-dragging frame that would clear
	/// the cue does not run.
	/// </summary>
	internal bool IsModalSurfaceOpen => _onlineUi.IsWindowVisible || _onlineUi.IsCommandConsoleOpen;

	internal OnlineUiHost(IServiceProvider services, ConfigEntry<string> freeFlyKey, LobbySwitchActions lobby)
	{
		_lobby = lobby;
		_freeFlyKey = freeFlyKey;
		_log = services.GetRequiredService<ILogger<OnlineUiHost>>();
		// One construction per plugin is the assumption the notice line violated: two hosts would share the notice
		// slot and only the one that draws would show what its own drain consumes. This prints the identity once, so
		// a launch answers how many hosts exist instead of leaving it to inference.
		_log.LogInformation("[OnlineUi] host built: {Hash}", RuntimeHelpers.GetHashCode(this));
		_router = services.GetRequiredService<CuoNetworkRouter>();
		_steam = services.GetRequiredService<SteamService>();
		_session = services.GetRequiredService<SessionService>();
		_entities = services.GetRequiredService<EntitySyncService>();
		_localVoluntaryWake = services.GetRequiredService<ILocalVoluntaryWake>();
		_remoteVitals = services.GetRequiredService<RemoteVitalsService>();
		_remoteInventory = services.GetRequiredService<RemoteInventoryService>();
		// Ensure the registry-backed remote-presentation domain is alive and
		// subscribed to the character-data stream even before any UI opens.
		_ = services.GetRequiredService<RemoteCharacterPresentationStore>();
		_playerInteraction = services.GetRequiredService<PlayerInteractionService>();
		_interactionVisibility = services.GetRequiredService<IPlayerInteractionVisibility>();
		_hostBan = services.GetRequiredService<IHostBanService>();
		_hostCheat = services.GetRequiredService<IHostCheatPermissionService>();
		_hostRules = services.GetRequiredService<HostRulesService>();
		_announcedRules = services.GetRequiredService<AnnouncedHostRules>();
		_announcedCheats = services.GetRequiredService<AnnouncedCheatPermissions>();
		_commands = services.GetRequiredService<ICommandControl>();
		_locationPings = services.GetRequiredService<ILocationPingControl>();
		_time = services.GetRequiredService<ITimeSource>();
		_modUiControl = services.GetRequiredService<IModUiControl>();
		_modConfiguration = services.GetRequiredService<ModConfigurationStore>();
		_nativeSettings = services.GetRequiredService<IModSettingsSurface>();
		_settingsPage = new ModSettingsPage(services.GetRequiredService<ModRegistry>(), freeFlyKey.ConfigFile);
		_modUi = new ModUiDrawing(_modUiControl, e => _log.LogError(e, "Mod UI window threw while drawing."));
		_localization = services.GetRequiredService<ILocalizationService>();
		_modInput = services.GetRequiredService<IModInput>();
		_voice = services.GetRequiredService<VoiceChannel>();
		_roomAudio = services.GetRequiredService<IRoomAudio>();
		_talk = _modConfiguration.AddBinding("@room", freeFlyKey.ConfigFile.Bind("Input", "PushToTalk", "V",
			"Hold this key to speak to room members. Change it on the game's Input tab."), () => _localization.T("voice.bind"));
		_modConfiguration.AddBinding("@room", freeFlyKey, () => _localization.T("voice.fly_bind"));
		_worldDebug = new WorldDebugReadout(services.GetRequiredService<IWorldCommandView>(), _localization);
		_notices = services.GetRequiredService<ISessionNotices>();
		_rulesEditor = services.GetRequiredService<HostRulesConfigEditor>();
		_loggingEditor = services.GetRequiredService<LoggingConfigEditor>();
		Profiling = services.GetRequiredService<ProfileSettings>();
		_languageEditor = services.GetRequiredService<LocalizationConfigEditor>();
		_worldPalette = services.GetRequiredService<WorldPalettePreference>();
		_profiles = services.GetRequiredService<ConfigurationProfileStore>();
		// The capability ports are optional here exactly as they are in the
		// container: a composition without an adapter draws the UI without them.
		_inputBlocker = services.GetService<INativeInputBlocker>();
		_anchorQuery = services.GetService<IPlayerAnchorQuery>();
		_worldPresence = services.GetService<IWorldPresenceQuery>();
		_worldItemPointer = services.GetService<IWorldItemPointer>();
		// The world library the Worlds page drives (decision 198): optional, exactly like the
		// adapter — a composition without a world repository has nothing to manage, and the
		// page says so instead of throwing.
		_worldLibrary = services.GetService<IWorldLibrary>();
		_capabilityQuery = services.GetService<IAdapterCapabilityQuery>();
		_gateState = services.GetService<IStartGateState>();
		_surface = services.GetService<IOnlineUiSurface>();
		_spectator = services.GetService<ISpectatorControl>();
		_nativeFacts = new OnlineUiNativeFactsProbe(
			services.GetRequiredService<ILogger<OnlineUiNativeFactsProbe>>(),
			services.GetService<IOnlineUiNativeFactsQuery>());

		var ipConfig = services.GetRequiredService<IpDirectConfigEditor>();
		var colorConfig = services.GetRequiredService<PlayerColorConfigEditor>();
		var ipSteam = _router.IpDirectSteam;
		ipSteam.SetDisplayName(ipConfig.DisplayName);
		_router.SetLocalPlayerColor(colorConfig.CurrentColor);
		if (!colorConfig.IsStoredValueReadable)
		{
			// The one unreadable-but-present shape there is: a hand-edited value, or one written by a build
			// whose form changed. It reads as automatic from here on, which the player must be able to see.
			_log.LogWarning(
				"Online UI: the stored player colour `{Stored}` is not a colour — expected #RRGGBB or #RRGGBBAA; the marker colour is automatic until a new one is picked.",
				colorConfig.StoredHex);
		}

		var uiActions = new OnlineUiActions(
			_session,
			_hostBan,
			_hostCheat,
			services.GetRequiredService<ICheatPermissionAnnouncement>(),
			_playerInteraction,
			services.GetService<IRemoteInventoryPresentation>(),
			services.GetService<IRemoteMedicalPresentation>(),
			services.GetService<ITraderRecruitRequest>(),
			_spectator);
		_ipActions = new IpDirectActions(
			_router,
			ipSteam,
			ipConfig,
			_session,
			_worldPresence,
			_localization,
			services.GetRequiredService<ILogger<IpDirectActions>>());
		var roomClose = services.GetService<IHostRoomClose>();
		Func<bool> LeaveWithSave(Func<bool> disconnect) => () => roomClose?.TryDeferRoomClose(disconnect) == true || disconnect();
		_onlineUi = new OnlineUiOverlay(
			services.GetRequiredService<ConsoleInputSession>(),
			services.GetRequiredService<ILoggerFactory>())
		{
			// The UI delegates are the same guarded paths the Steam callbacks use
			// — one lobby-switch policy (_lobby), two entry points.
			JoinLobby = _lobby.TryJoin,
			CreateLobby = _lobby.TryCreate,
			LeaveLobby = LeaveWithSave(_lobby.TryLeave),
			CreateIpHost = _ipActions.CreateHost,
			JoinIp = _ipActions.Join,
			LeaveIp = LeaveWithSave(_ipActions.Leave),
			IpConfig = ipConfig,
			ColorConfig = colorConfig,
			TryDismissOpenDropdown = () => _surface?.TryDismissOpenDropdown() == true,
			ChangePlayerColor = color =>
			{
				// A preset can sit on a half-byte boundary. Send the exact channels
				// that the local hex field and a later handshake will read.
				colorConfig.SetColor(color);
				var selected = colorConfig.CurrentColor;
				_router.SetLocalPlayerColor(selected);
				_session.ReportLocalPlayerColor(selected);
			},
			DrainSessionNotices = DrainSessionNotices,
			OpenRemoteBackpack = (id, name) => OpenNativeSurface(uiActions.OpenRemoteBackpackFromUi(id, name)),
			OpenRemoteMedical = (id, name) => OpenNativeSurface(uiActions.OpenRemoteMedicalFromUi(id, name)),
			CarryRemote = uiActions.CarryRemoteFromUi,
			PiggybackRemote = uiActions.PiggybackRemoteFromUi,
			CarryOnBackRemote = uiActions.CarryOnBackRemoteFromUi,
			DropCarried = uiActions.DropCarryFromUi,
			StopWatching = uiActions.StopWatchingFromUi,
			CycleWatch = uiActions.CycleWatchFromUi,
			ToggleFreeFly = uiActions.ToggleFreeFlyFromUi,

			PushRemote = uiActions.PushRemoteFromUi,
			RecruitPlayer = uiActions.RecruitPlayerFromUi,
			KickMember = uiActions.KickMemberFromUi,
			BanMember = uiActions.BanMemberFromUi,
			UnbanMember = uiActions.UnbanMemberFromUi,
			GrantCheat = uiActions.GrantCheatFromUi,
			AddCheatWhitelist = uiActions.AddCheatWhitelistFromUi,
			RevokeCheat = uiActions.RevokeCheatFromUi,
			RemoveCheatWhitelist = uiActions.RemoveCheatWhitelistFromUi,
		};

		services.GetService<NativeConsoleInput>()?.Bind(_commands);
		_locationPingInput = new LocationPingInputHandler(
			_session,
			_locationPings,
			_worldItemPointer,
			_onlineUi,
			services.GetRequiredService<ILogger<LocationPingInputHandler>>());
		_surfaceCoordinator = new OnlineUiSurfaceCoordinator(
			services.GetRequiredService<ILogger<OnlineUiSurfaceCoordinator>>(),
			_surface,
			_onlineUi,
			_session,
			_localization,
			_inputBlocker,
			_gateState,
			_time);
	}

	internal void ProfileHeartbeat() => Profiling.Heartbeat(_session.Role,
		!_session.LocalInWorld && _worldPresence?.IsInWorldOrGenerating == true, _session.LocalInWorld);

	private bool CanOpenConsole => !_nativeSettings.IsActive && !_onlineUi.IsCommandConsoleOpen && !_onlineUi.IsWindowVisible
		&& !_modUi.HasTextFocus && _inputBlocker?.IsTheGamesOwnTextInputFocused != true;

	/// <summary>Routes CUO hotkeys and keeps the game's input guard in sync with the active surface.</summary>
	internal void Update()
	{
		var pending = _gateState?.GuestEntryPending == true;
		if (pending && !_guestEntryPending)
		{
			OpenNativeSurface(true);
		}
		_guestEntryPending = pending;

		if (CanOpenConsole)
		{
			if (Input.GetKeyDown(KeyCode.Slash))
			{
				_onlineUi.OpenCommandConsole();
			}
			else if ((Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) && _onlineUi.TryClaimChatEnter())
			{
				_log.LogInformation("CUO console opened as plain chat: the player pressed Enter with no CUO surface up.");
				_onlineUi.OpenCommandConsole(plainChat: true);
			}
		}
		// A native field can consume the IMGUI event. The empty-line fallback shares the same key claim.
		else if (_onlineUi.IsCommandConsoleOpen)
		{
			_onlineUi.UpdateCommandConsoleIme(Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter));
		}

		if (!_nativeSettings.IsActive && !IsModalSurfaceOpen && !_modUi.PointerOverWindow && !_modUi.HasTextFocus && _gateState?.IsWaitingForReady != true)
		{
			_locationPingInput.TryHandle();
		}

		// An ESC consumed by OnGUI can still reach PlayerCamera.HandleInput in Update on the same frame.
		// Keep the modal guard through that one closing frame regardless of callback order.
		var consoleOpen = _onlineUi.IsCommandConsoleOpen;
		var windowVisible = _onlineUi.IsWindowVisible;
		_ipActions.Update(windowVisible && _onlineUi.Window.State is
		{ Page: OnlineUiPage.Home, TransportMode: OnlineUiTransportMode.IpDirect });
		var escCloseFrame = _escCloseSuppression.Update(consoleOpen, windowVisible);
		_worldDebug.Update(_session.SessionActive, _session.LocalInWorld, CanOpenConsole,
			!windowVisible && _gateState?.IsWaitingForReady != true && !pending,
			_freeFlyKey.Value.Equals("F3", StringComparison.OrdinalIgnoreCase));
		if (_inputBlocker is { } inputBlocker)
		{
			inputBlocker.SetOnlineUiModal(windowVisible || consoleOpen || escCloseFrame || _modUi.HasTextFocus);
			inputBlocker.SetOnlineUiEscapeSurfaceVisible(consoleOpen);
		}

		// Only the camera service can grant free movement.
		// Ignored while the console or the modal window owns the keyboard, so typing a command never moves the view.
		if (!_nativeSettings.IsActive && !_onlineUi.IsCommandConsoleOpen && !_onlineUi.IsWindowVisible && !_modUi.HasTextFocus && HotkeyPressed(_freeFlyKey))
		{
			if (_spectator is { IsSpectator: true, IsWatching: true, CanFreeFly: true } spectator)
			{
				spectator.TrySetFreeFly(!spectator.IsFreeFly);
			}
		}

		// S1's read-only probe of the game's own UI: it needs no surface of its own, asks at most once
		// per interval, and stops for good once it has a complete reading (see the Runtime policy).
		_nativeFacts.Update(_time.NowMs);

		// The watched member is the CAMERA's answer, refreshed every frame like the IP-direct fact above: the
		// camera gives a watch up by itself, and a copy taken once would keep offering a stop that stops nothing.
		_onlineUi.WatchingSteamId = _spectator?.WatchingSteamId ?? 0;
		_onlineUi.IsSpectator = _spectator?.IsSpectator ?? false;
		_onlineUi.IsFreeFly = _spectator?.IsFreeFly ?? false;
		// Joining can switch transport and role together. Sample both after applying the click so the
		// first status line and the window describe the same session.
		Profiling.Publish((IConsoleLineSink)_commands, _log);
		_surfaceCoordinator.DrainSurfaceIntents(Profiling);
		var ctx = _context = BuildContext();
		_surfaceCoordinator.PushSurfaceFrame(ctx);
		_settingsPage.Context = ctx;
		_nativeSettings.Tick(_settingsPage);
		_roomAudio.Tick(_talk, _onlineUi.IsCommandConsoleOpen || _modUi.HasTextFocus);
	}

	internal void TickSurface()
	{
		_surfaceCoordinator.TickSurface();
		_modInput.Sample(_onlineUi.IsCommandConsoleOpen || _modUi.HasTextFocus);
		if (!_session.SessionActive)
		{
			_talk.Clear();
		}
	}

	/// <summary>
	/// Drains the runtime's pending session-liveness notice into the delayed status line:
	/// a member the host dropped because Steam kept refusing every send to it, or a guest
	/// ending its own session because the host stopped sending. The runtime resolves the
	/// line through its own catalogue; this class only shows it.
	/// </summary>
	private void DrainSessionNotices()
	{
		while (_notices.TryTake(out var notice))
		{
			_log.LogInformation("[OnlineUi] status line: {Text}", notice.Text);
			_onlineUi.Notify(notice.Text);
		}
	}

	/// <summary>
	/// The frame's context: the runtime facts and the action delegates the Online UI reads. It is
	/// assembled in one place because both consumers need the same one — the window's model build (here
	/// in Update) and the IMGUI pass (in Draw) — and because the delegates are the same guarded paths the
	/// Steam callbacks use: one lobby-switch policy, two entry points.
	/// </summary>
	private OnlineUiContext BuildContext() => new()
	{
		Steam = _steam,
		Session = _session,
		Entities = _entities,
		LocalVoluntaryWake = _localVoluntaryWake,
		Vitals = _remoteVitals,
		Inventory = _remoteInventory,
		PlayerInteraction = _playerInteraction,
		Visibility = _interactionVisibility,
		HostBan = _hostBan,
		HostCheat = _hostCheat,
		HostRules = _hostRules,
		AnnouncedRules = _announcedRules,
		AnnouncedCheats = _announcedCheats,
		Commands = _commands,
		ModUi = _modUiControl,
		ModConfiguration = _modConfiguration,
		Voice = _voice,
		TalkKey = _talk.KeyName,
		LocationPings = _locationPings,
		Time = _time,
		Localization = _localization,
		RulesEditor = _rulesEditor,
		Logging = _loggingEditor,
		Profiling = Profiling,
		Language = _languageEditor,
		Profiles = _profiles,
		AnchorQuery = _anchorQuery,
		WorldPresence = _worldPresence,
		LowerLeftHudHeight = _surface?.LowerLeftHudHeight ?? 0f,
		CapabilityQuery = _capabilityQuery,
		WorldItemPointer = _worldItemPointer,
		WorldLibrary = _worldLibrary,
		LastJoinError = _lobby.LastError,
		LastIpError = _ipActions.LastError,
		CancelIpJoin = _ipActions.Joining ? _ipActions.CancelJoin : null,
		State = _onlineUi.Window.State,
		JoinLobby = _onlineUi.JoinLobby,
		CreateLobby = _onlineUi.CreateLobby,
		LeaveLobby = _onlineUi.LeaveLobby,
		CreateIpHost = _onlineUi.CreateIpHost,
		JoinIp = _onlineUi.JoinIp,
		LeaveIp = _onlineUi.LeaveIp,
		IpConfig = _onlineUi.IpConfig,
		ColorConfig = _onlineUi.ColorConfig,
		ChangePlayerColor = _onlineUi.ChangePlayerColor,
		Network = _router,
		OpenRemoteBackpack = _onlineUi.OpenRemoteBackpack,
		OpenRemoteMedical = _onlineUi.OpenRemoteMedical,
		CarryRemote = _onlineUi.CarryRemote,
		PiggybackRemote = _onlineUi.PiggybackRemote,
		CarryOnBackRemote = _onlineUi.CarryOnBackRemote,
		DropCarried = _onlineUi.DropCarried,
		StopWatching = _onlineUi.StopWatching,
		Notify = _onlineUi.Notify,
		WatchingSteamId = _onlineUi.WatchingSteamId,
		IsSpectator = _onlineUi.IsSpectator,
		CanWatch = _spectator is { CanWatch: true, OffersWatchFromReceipt: false },
		CanCycleWatch = _spectator?.CanCycleWatch == true,
		CanFreeFly = _spectator?.CanFreeFly == true,
		WorldPalette = _worldPalette,
		IsFreeFly = _onlineUi.IsFreeFly,
		CycleWatch = _onlineUi.CycleWatch,
		ToggleFreeFly = _onlineUi.ToggleFreeFly,
		PushRemote = _onlineUi.PushRemote,
		RecruitPlayer = _onlineUi.RecruitPlayer,
		KickMember = _onlineUi.KickMember,
		BanMember = _onlineUi.BanMember,
		UnbanMember = _onlineUi.UnbanMember,
		GrantCheat = _onlineUi.GrantCheat,
		AddCheatWhitelist = _onlineUi.AddCheatWhitelist,
		RevokeCheat = _onlineUi.RevokeCheat,
		RemoveCheatWhitelist = _onlineUi.RemoveCheatWhitelist,
	};

	/// <summary>The gate and CUO's own input surfaces take priority over mod windows.</summary>
	internal void Draw()
	{
		if (_gateState is { IsWaitingForReady: true } gate)
		{
			_modUi.Hide();
			// The wait line goes on the game's OWN loading text when that surface exists (the line the player is
			// already looking at); the overlay is the fallback for a screen without it, so the two never draw the
			// same sentence twice.
			if (!gate.WaitingTextIsOnTheNativeScreen)
			{
				StartGateOverlay.Draw(gate.WaitingText);
			}

			return; // the HUD is hidden behind the gate
		}

		StartGateOverlay.DrawStoryHint(_gateState?.StoryHint, IsModalSurfaceOpen);
		_worldDebug.Draw();
		_modUi.DrawAll(IsModalSurfaceOpen);
		_onlineUi.Draw(_context ??= BuildContext());
	}

	/// <summary>Gets the IMGUI window out of the way when a native remote surface opened.</summary>
	private bool OpenNativeSurface(bool opened)
	{
		if (opened)
		{
			_onlineUi.CloseWindow();
		}

		return opened;
	}

	/// <summary>Returns true when the configured hotkey string maps to a valid Unity KeyCode and that key was pressed this frame.</summary>
	private static bool HotkeyPressed(ConfigEntry<string> entry)
	{
		return Enum.TryParse<KeyCode>(entry.Value, ignoreCase: true, out var key)
			&& Enum.IsDefined(typeof(KeyCode), key)
			&& Input.GetKeyDown(key);
	}
}
