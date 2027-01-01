using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Time;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline;

/// <summary>
/// Owns the adapter-backed Online UI surface loop. The presentation host builds the
/// shared context and handles game hotkeys, while this coordinator drains surface
/// intents and publishes the frame that belongs to the same context.
/// </summary>
internal sealed class OnlineUiSurfaceCoordinator
{
	private readonly ILogger<OnlineUiSurfaceCoordinator> _log;
	private readonly IOnlineUiSurface? _surface;
	private readonly OnlineUiOverlay _onlineUi;
	private readonly SessionService _session;
	private readonly ILocalizationService _localization;
	private readonly INativeInputBlocker? _inputBlocker;
	private readonly IStartGateState? _gateState;
	private readonly ITimeSource _time;
	private readonly OnlineUiLauncherFade _launcherFade = new();

	private bool _launcherHovered;
	private string _launcherCaption = "";
	private bool _launcherLabelOpen;
	private string? _launcherLabel;

	internal OnlineUiSurfaceCoordinator(
		ILogger<OnlineUiSurfaceCoordinator> log,
		IOnlineUiSurface? surface,
		OnlineUiOverlay onlineUi,
		SessionService session,
		ILocalizationService localization,
		INativeInputBlocker? inputBlocker,
		IStartGateState? gateState,
		ITimeSource time)
	{
		_log = log;
		_surface = surface;
		_onlineUi = onlineUi;
		_session = session;
		_localization = localization;
		_inputBlocker = inputBlocker;
		_gateState = gateState;
		_time = time;
	}

	internal void TickSurface() => _surface?.Tick();

	/// <summary>
	/// Drains what the player did on the native surface and turns it into the same
	/// calls the IMGUI controls made before they moved onto the game's own controls.
	/// </summary>
	internal void DrainSurfaceIntents(ProfileSettings profiles)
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
				case OnlineUiIntentKind.SpectatorHudHoverEntered:
					_onlineUi.SetPointerOverSpectatorHud(true);
					break;
				case OnlineUiIntentKind.SpectatorHudHoverLeft:
					_onlineUi.SetPointerOverSpectatorHud(false);
					break;
				case OnlineUiIntentKind.ControlInvoked when intent.ControlId == OnlineUiFrame.ProfileStopId:
					if (profiles.Recorder.Active is { } segment && segment.Name == intent.Text)
					{
						profiles.Recorder.Stop(segment);
					}
					break;
				case OnlineUiIntentKind.ControlInvoked:
				case OnlineUiIntentKind.ControlToggled:
				case OnlineUiIntentKind.ControlSelected:
				case OnlineUiIntentKind.ControlChanged:
				case OnlineUiIntentKind.ControlEdited:
				case OnlineUiIntentKind.PreviewRequested:
				case OnlineUiIntentKind.ControlCommitted:
					ApplyControlIntent(intent);
					break;
			}
		}
	}

	/// <summary>Publishes the native surface frame from the context assembled by the host.</summary>
	internal void PushSurfaceFrame(OnlineUiContext ctx)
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

		var nativeKeyboardOwned = _inputBlocker?.IsTheGamesOwnTextInputFocused == true;
		ctx.NativeTaskVisible = nativeKeyboardOwned || _surface.NativeTaskVisible;
		var surfaces = _onlineUi.BuildSurfaces(ctx, nativeKeyboardOwned);
		var world = _gateState is { IsWaitingForReady: true } || _onlineUi.IsCommandConsoleOpen || nativeKeyboardOwned
			? OnlineUiWorldOverlay.None
			: _onlineUi.BuildWorldOverlay(ctx);
		_surface.Push(new OnlineUiFrame(
			label,
			_launcherFade.Evaluate(_time.NowMs, _launcherHovered),
			surfaces.Window,
			surfaces.ContextMenu,
			world,
			surfaces.SleepHud,
			surfaces.RidingHud,
			surfaces.SpectatorHud)
		{
			ProfileStop = !open && !ctx.NativeTaskVisible && ctx.Profiling?.Recorder.Active is { } segment
				? (_localization.T("profile.stop_short"), segment.Name) : null,
		});
	}

	private void ApplyControlIntent(OnlineUiIntent intent)
	{
		if (_onlineUi.Apply(intent))
		{
			return;
		}

		_log.LogInformation(
			"Online UI: an intent for the control `{Control}` arrived after its surface stopped offering it — dropped.",
			intent.ControlId);
	}
}
