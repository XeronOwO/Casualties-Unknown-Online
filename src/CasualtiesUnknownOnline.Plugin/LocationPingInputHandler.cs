using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline;

/// <summary>
/// Only a press not claimed by UI or a ground item may start or upgrade a ping.
/// </summary>
internal sealed class LocationPingInputHandler(
	SessionService session,
	ILocationPingControl locationPings,
	IWorldItemPointer? itemPointer,
	OnlineUiOverlay overlay,
	ILogger<LocationPingInputHandler> log)
{
	private readonly SessionService _session = session;
	private readonly ILocationPingControl _locationPings = locationPings;
	private readonly OnlineUiOverlay _overlay = overlay;
	private readonly ILogger<LocationPingInputHandler> _log = log;

	internal bool TryHandle()
	{
		if (!Input.GetMouseButtonDown(2))
		{
			return false;
		}

		if (!_session.SessionActive || !_session.LocalInWorld)
		{
			return false;
		}

		if (_overlay.IsPointerOverUi())
		{
			return false;
		}

		var camera = Camera.main;
		if (camera == null) // Unity object — ==
		{
			return false;
		}

		var screen = Input.mousePosition;
		if (itemPointer == null || itemPointer.ClaimMiddlePress(screen.x, screen.y))
		{
			return false;
		}

		var world = camera.ScreenToWorldPoint(screen);
		var placed = _locationPings.TryPlace(world.x, world.y);
		if (placed)
		{
			_log.LogDebug("[LocationPing] middle-click captured at ({X:F1},{Y:F1}).", world.x, world.y);
		}

		return placed;
	}
}
