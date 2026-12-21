using System;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Networking;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Runtime.Session.Persistence;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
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
	private readonly ConfigEntry<string> _quickPanelKey;
	private readonly ConfigEntry<string> _freeFlyKey;
	private readonly ConfigEntry<bool> _mirrorEffects;
	private readonly OnlineUiOverlay _onlineUi;
	private readonly IpDirectActions _ipActions;
	private readonly LocationPingInputHandler _locationPingInput;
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
	private readonly HostRulesService _hostRules;
	private readonly AnnouncedHostRules _announcedRules;
	private readonly ICommandControl _commands;
	private readonly ILocationPingControl _locationPings;
	private readonly ITimeSource _time;
	private readonly ModUiDrawing _modUi;
	private readonly IModUiControl _modUiControl;
	private readonly ILocalizationService _localization;
	private readonly ISessionNotices _notices;
	private readonly HostRulesConfigEditor _rulesEditor;
	private readonly LoggingConfigEditor _loggingEditor;
	private readonly LocalizationConfigEditor _languageEditor;
	private readonly ConfigurationProfileStore _profiles;
	private readonly INativeInputBlocker? _inputBlocker;
	private readonly IPlayerAnchorQuery? _anchorQuery;
	private readonly IWorldPresenceQuery? _worldPresence;
	private readonly IWorldItemPointer? _worldItemPointer;
	private readonly IWorldLibrary? _worldLibrary;
	private readonly IAdapterCapabilityQuery? _capabilityQuery;
	private readonly IStartGateState? _gateState;
	private readonly CuoEscCloseSuppression _escCloseSuppression = new();
	// The one-shot read-only probe of the game's own UI (S1 of the Online UI overhaul) — the adapter
	// reads, this class only decides nothing and the Runtime's policy decides when to stop.
	private readonly OnlineUiNativeFactsProbe _nativeFacts;
	// The LIVE native surface (S2a): the game's own launcher control, which this class drives with a
	// frame per update and reads back as intents. Optional like every adapter port — without one the
	// Online UI is simply unreachable from the game's UI.
	private readonly IOnlineUiSurface? _surface;

	/// <summary>The spectator camera, when an adapter is attached: its absence is the same no-game-to-point-at answer the other optional ports give.</summary>
	private readonly ISpectatorControl? _spectator;
	private readonly OnlineUiLauncherFade _launcherFade = new();

	// This frame's context, assembled once in Update and read again by the IMGUI pass (OnGUI runs after
	// Update in the same frame), so the window's model and the surfaces drawn here see one set of facts.
	private OnlineUiContext? _context;

	private bool _launcherHovered;
	private string _launcherCaption = "";
	private bool _launcherLabelOpen;
	private string? _launcherLabel;

	/// <summary>
	/// The display name for a player, as the member list shows it: the frame's own resolution (IP-direct name,
	/// Steam persona, then the stable player-id fallback). The drag cue asks here rather than resolving a second
	/// time, so the label and the roster cannot disagree.
	/// </summary>
	internal string DisplayName(ulong steamId) =>
		_context is { } context ? context.DisplayName(steamId) : $"player-{steamId:X}";

	/// <summary>
	/// Whether a CUO surface that takes over the game's own input is up this frame: the Online UI window and the
	/// command console set the native input modal, and under it the game's while-dragging frame that would clear
	/// the cue does not run. The quick panel is deliberately NOT here — it is non-modal, the game's drag keeps
	/// running under it, and hiding the label there would drop a cue the release still honours.
	/// </summary>
	internal bool IsModalSurfaceOpen => _onlineUi.IsWindowVisible || _onlineUi.IsCommandConsoleOpen;

	internal OnlineUiHost(IServiceProvider services, ConfigEntry<string> quickPanelKey, ConfigEntry<string> freeFlyKey, ConfigEntry<bool> mirrorEffects, LobbySwitchActions lobby)
	{
		_lobby = lobby;
		_quickPanelKey = quickPanelKey;
		_freeFlyKey = freeFlyKey;
		_mirrorEffects = mirrorEffects;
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
		_hostRules = services.GetRequiredService<HostRulesService>();
		_announcedRules = services.GetRequiredService<AnnouncedHostRules>();
		_commands = services.GetRequiredService<ICommandControl>();
		_locationPings = services.GetRequiredService<ILocationPingControl>();
		_time = services.GetRequiredService<ITimeSource>();
		_modUiControl = services.GetRequiredService<IModUiControl>();
		_modUi = new ModUiDrawing(_modUiControl, e => _log.LogError(e, "Mod UI window threw while drawing."));
		_localization = services.GetRequiredService<ILocalizationService>();
		_notices = services.GetRequiredService<ISessionNotices>();
		_rulesEditor = services.GetRequiredService<HostRulesConfigEditor>();
		_loggingEditor = services.GetRequiredService<LoggingConfigEditor>();
		_languageEditor = services.GetRequiredService<LocalizationConfigEditor>();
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
				// The chosen colour (null = automatic) is stored, then handed to the identity adapters so
				// the handshake and every later roster announcement carry it — the same three steps a
				// palette choice used to make.
				colorConfig.SetColor(color);
				_router.SetLocalPlayerColor(color);
				_session.ReportLocalPlayerColor(color);
			},
			Profiles = _profiles,
			DrainSessionNotices = DrainSessionNotices,
			TakeItem = uiActions.TakeItemFromRemote,
			OpenRemoteBackpack = (id, name) => OpenNativeSurface(uiActions.OpenRemoteBackpackFromUi(id, name)),
			OpenRemoteMedical = (id, name) => OpenNativeSurface(uiActions.OpenRemoteMedicalFromUi(id, name)),
			CarryRemote = uiActions.CarryRemoteFromUi,
			PiggybackRemote = uiActions.PiggybackRemoteFromUi,
			CarryOnBackRemote = uiActions.CarryOnBackRemoteFromUi,
			DropCarried = uiActions.DropCarryFromUi,
			WatchMember = uiActions.WatchMemberFromUi,
			StopWatching = uiActions.StopWatchingFromUi,
			CycleWatch = uiActions.CycleWatchFromUi,
			ToggleFreeFly = uiActions.ToggleFreeFlyFromUi,

			PushRemote = uiActions.PushRemoteFromUi,
			RecruitPlayer = uiActions.RecruitPlayerFromUi,
			KickMember = uiActions.KickMemberFromUi,
			BanMember = uiActions.BanMemberFromUi,
			UnbanMember = uiActions.UnbanMemberFromUi,
		};

		_locationPingInput = new LocationPingInputHandler(
			_session,
			_locationPings,
			_worldItemPointer,
			_onlineUi,
			services.GetRequiredService<ILogger<LocationPingInputHandler>>());
	}

	/// <summary>Routes CUO hotkeys and keeps the game's input guard in sync with the active surface.</summary>
	internal void Update()
	{
		// Only an editing mod field owns the keyboard. A read-only mod window must not disable chat.
		if (!_onlineUi.IsCommandConsoleOpen
			&& !_onlineUi.IsWindowVisible
			&& !_onlineUi.IsQuickPanelVisible
			&& !_modUi.HasTextFocus
			&& _inputBlocker?.IsTheGamesOwnTextInputFocused != true)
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

		if (!_modUi.PointerOverWindow)
		{
			_locationPingInput.TryHandle();
		}

		// An ESC consumed by OnGUI can still reach PlayerCamera.HandleInput in Update on the same frame.
		// Keep the modal guard through that one closing frame regardless of callback order.
		var consoleOpen = _onlineUi.IsCommandConsoleOpen;
		var windowVisible = _onlineUi.IsWindowVisible;
		var quickPanelVisible = _onlineUi.IsQuickPanelVisible;
		var escCloseFrame = _escCloseSuppression.Update(consoleOpen, windowVisible, quickPanelVisible);
		if (escCloseFrame)
		{
			_log.LogInformation("CUO ESC-closing surface closed this frame — keeping native input modal for one frame to swallow the closing ESC.");
		}

		// Keep the game's background UI input suppressed while the Online UI modal window or the standalone command console is open
		// (IMGUI does not participate in UGUI input). A non-modal quick panel is not in the modal guard while open, but its pause-toggle
		// suppression is set below and its close frame is covered by escCloseFrame; the console is an ESC-closing surface of its own, so
		// Escape closes it without also toggling the game's pause.
		if (_inputBlocker is { } inputBlocker)
		{
			inputBlocker.SetOnlineUiModal(windowVisible || consoleOpen || escCloseFrame || _modUi.HasTextFocus);
			// The console is an ESC-closing surface too: Escape closes it, so the game's TogglePause must not also run on that press.
			inputBlocker.SetOnlineUiEscapeSurfaceVisible(quickPanelVisible || consoleOpen);
		}

		if (!IsModalSurfaceOpen && !_modUi.HasTextFocus && HotkeyPressed(_quickPanelKey))
		{
			_onlineUi.ToggleQuickPanel();
		}

		// The free camera's key entry, beside the card's toggle: the mode owns the capability, this only asks.
		// Ignored while the console or the modal window owns the keyboard, so typing a command never moves the view.
		if (!_onlineUi.IsCommandConsoleOpen && !_onlineUi.IsWindowVisible && !_modUi.HasTextFocus && HotkeyPressed(_freeFlyKey))
		{
			if (_spectator is { IsSpectator: true, IsWatching: true } spectator)
			{
				spectator.TrySetFreeFly(!spectator.IsFreeFly);
			}
		}

		// S1's read-only probe of the game's own UI: it needs no surface of its own, asks at most once
		// per interval, and stops for good once it has a complete reading (see the Runtime policy).
		_nativeFacts.Update(_time.NowMs);

		// The switch is a client-local config, read every frame so a change takes effect without a restart: the camera
		// decides what to mirror, this only says whether it may.
		if (_spectator is { } spectatorControl)
		{
			spectatorControl.MirrorEffects = _mirrorEffects.Value;
		}
		// The watched member is the CAMERA's answer, refreshed every frame like the IP-direct fact above: the
		// camera gives a watch up by itself, and a copy taken once would keep offering a stop that stops nothing.
		_onlineUi.WatchingSteamId = _spectator?.WatchingSteamId ?? 0;
		_onlineUi.IsSpectator = _spectator?.IsSpectator ?? false;
		_onlineUi.IsFreeFly = _spectator?.IsFreeFly ?? false;
		if (_ipActions.LastError is not null)
		{
			_lobby.LastError = _ipActions.LastError;
		}

		// Joining can switch transport and role together. Sample both after applying the click so the
		// first status line and the window describe the same session.
		DrainSurfaceIntents();
		var ctx = _context = BuildContext();
		PushSurfaceFrame(ctx);
	}

	internal void TickSurface() => _surface?.Tick();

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
		HostRules = _hostRules,
		AnnouncedRules = _announcedRules,
		Commands = _commands,
		ModUi = _modUiControl,
		LocationPings = _locationPings,
		Time = _time,
		Localization = _localization,
		RulesEditor = _rulesEditor,
		Logging = _loggingEditor,
		Language = _languageEditor,
		Profiles = _profiles,
		AnchorQuery = _anchorQuery,
		WorldPresence = _worldPresence,
		LowerLeftHudHeight = _surface?.LowerLeftHudHeight ?? 0f,
		CapabilityQuery = _capabilityQuery,
		WorldItemPointer = _worldItemPointer,
		WorldLibrary = _worldLibrary,
		LastJoinError = _lobby.LastError,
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
		TakeItem = _onlineUi.TakeItem,
		OpenRemoteBackpack = _onlineUi.OpenRemoteBackpack,
		OpenRemoteMedical = _onlineUi.OpenRemoteMedical,
		CarryRemote = _onlineUi.CarryRemote,
		PiggybackRemote = _onlineUi.PiggybackRemote,
		CarryOnBackRemote = _onlineUi.CarryOnBackRemote,
		DropCarried = _onlineUi.DropCarried,
		WatchMember = _onlineUi.WatchMember,
		StopWatching = _onlineUi.StopWatching,
		Notify = _onlineUi.Notify,
		WatchingSteamId = _onlineUi.WatchingSteamId,
		IsSpectator = _onlineUi.IsSpectator,
		SpectatorEffects = _mirrorEffects.Value,
		SetSpectatorEffects = value => _mirrorEffects.Value = value,
		IsFreeFly = _onlineUi.IsFreeFly,
		CycleWatch = _onlineUi.CycleWatch,
		ToggleFreeFly = _onlineUi.ToggleFreeFly,
		PushRemote = _onlineUi.PushRemote,
		RecruitPlayer = _onlineUi.RecruitPlayer,
		KickMember = _onlineUi.KickMember,
		BanMember = _onlineUi.BanMember,
		UnbanMember = _onlineUi.UnbanMember,
	};

	/// <summary>
	/// Drains what the player did on the native surface and turns it into the same calls the IMGUI
	/// controls made before they moved onto the game's own controls: a launcher click toggles the window,
	/// a hover flips the idle fade's only other input or the pointer census's fact for the surface it
	/// belongs to, the window's own close control closes it, and every page or panel control's interaction
	/// lands on the action registered under its id.
	/// </summary>
	private void DrainSurfaceIntents()
	{
		if (_surface is null)
		{
			return;
		}

		while (_surface.TryDequeueIntent(out var intent))
		{
			switch (intent.Kind)
			{
				case OnlineUiIntentKind.LauncherToggled:
					_onlineUi.ToggleWindow(_session.Role);
					break;
				case OnlineUiIntentKind.LauncherHoverEntered:
					_launcherHovered = true;
					// The same polled fact answers "is the pointer on CUO's UI?" for the two world input
					// paths (S4): one fact, two readers.
					_onlineUi.SetPointerOverLauncher(true);
					break;
				case OnlineUiIntentKind.LauncherHoverLeft:
					_launcherHovered = false;
					_onlineUi.SetPointerOverLauncher(false);
					break;
				case OnlineUiIntentKind.WindowHoverEntered:
					_onlineUi.SetPointerOverWindow(true);
					break;
				case OnlineUiIntentKind.WindowHoverLeft:
					_onlineUi.SetPointerOverWindow(false);
					break;
				// Panels report their own pointer flips the same way — one fact each, and both
				// world input paths read them off the one census.
				case OnlineUiIntentKind.QuickPanelHoverEntered:
					_onlineUi.SetPointerOverQuickPanel(true);
					break;
				case OnlineUiIntentKind.QuickPanelHoverLeft:
					_onlineUi.SetPointerOverQuickPanel(false);
					break;
				case OnlineUiIntentKind.ContextMenuHoverEntered:
					_onlineUi.SetPointerOverContextMenu(true);
					break;
				case OnlineUiIntentKind.ContextMenuHoverLeft:
					_onlineUi.SetPointerOverContextMenu(false);
					break;
				case OnlineUiIntentKind.SleepHudHoverEntered:
					_onlineUi.SetPointerOverSleepHud(true);
					break;
				case OnlineUiIntentKind.SleepHudHoverLeft:
					_onlineUi.SetPointerOverSleepHud(false);
					break;
				case OnlineUiIntentKind.RidingHudHoverEntered:
					_onlineUi.SetPointerOverRidingHud(true);
					break;
				case OnlineUiIntentKind.RidingHudHoverLeft:
					_onlineUi.SetPointerOverRidingHud(false);
					break;
				case OnlineUiIntentKind.ControlInvoked:
				case OnlineUiIntentKind.ControlToggled:
				case OnlineUiIntentKind.ControlSelected:
				case OnlineUiIntentKind.ControlChanged:
				case OnlineUiIntentKind.ControlEdited:
				case OnlineUiIntentKind.ControlCommitted:
					ApplyControlIntent(intent);
					break;
			}
		}
	}

	/// <summary>
	/// Runs the action the intent's control id was registered under. An id the current frame's table does
	/// not carry means the control is gone (the page changed, the member left between the click and this
	/// frame, the panel closed): the intent is dropped and logged rather than applied to whatever took its
	/// place. Information, not Debug: a swallowed click is the player's, and the plugin's own default log
	/// level is Information, so a line nobody can see would not make the drop observable (the same reason
	/// the console's launcher refusal logs at Information).
	/// </summary>
	private void ApplyControlIntent(OnlineUiIntent intent)
	{
		if (!_onlineUi.Apply(intent))
		{
			_log.LogInformation(
				"Online UI: an intent for the control `{Control}` arrived after its surface stopped offering it — dropped.",
				intent.ControlId);
		}
	}

	/// <summary>
	/// The surface's frame: the launcher's caption and the opacity the idle rule derives from the pointer
	/// fact it reported, plus every surface that is open this frame — the window, and since S5 the quick
	/// panel and the in-world player context menu. All three models are built together from ONE action
	/// table (so an intent always meets the registration that produced its control), and the caption is
	/// rebuilt only when its inputs change — the launcher holds one caption for seconds at a time, and
	/// concatenating it on every update would allocate for nothing (the same discipline the IMGUI
	/// launcher's cached label had).
	/// </summary>
	private void PushSurfaceFrame(OnlineUiContext ctx)
	{
		if (_surface is null)
		{
			return;
		}

		var caption = _localization.T("launcher");
		var open = _onlineUi.IsWindowVisible;
		var label = _launcherLabel;
		if (label is null || _launcherCaption != caption || _launcherLabelOpen != open)
		{
			_launcherCaption = caption;
			_launcherLabelOpen = open;
			label = _launcherLabel = OnlineUiLauncherText.Label(caption, open);
		}

		var surfaces = _onlineUi.BuildSurfaces(ctx);
		// The world-space overlays (S6) ride the same frame. They are suppressed in the two states the IMGUI
		// pass returned before drawing them in: while the start gate owns the screen (its overlay covers the
		// HUD), and while the command console is open (a modal surface of its own). The models must not
		// outlive those rules just because they are now pushed from Update.
		var world = _gateState is { IsWaitingForReady: true } || _onlineUi.IsCommandConsoleOpen
			? OnlineUiWorldOverlay.None
			: _onlineUi.BuildWorldOverlay(ctx);
		_surface.Push(new OnlineUiFrame(
			label,
			_launcherFade.Evaluate(_time.NowMs, _launcherHovered),
			surfaces.Window,
			surfaces.QuickPanel,
			surfaces.ContextMenu,
			world,
			surfaces.SleepHud,
			surfaces.RidingHud));
	}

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

		_modUi.DrawAll(IsModalSurfaceOpen || _onlineUi.IsQuickPanelVisible);
		_onlineUi.Draw(_context ??= BuildContext());
	}

	/// <summary>Gets the IMGUI window out of the way when a native remote surface opened.</summary>
	private bool OpenNativeSurface(bool opened)
	{
		if (opened)
		{
			_onlineUi.CloseWindow();
			_onlineUi.CloseQuickPanel();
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
