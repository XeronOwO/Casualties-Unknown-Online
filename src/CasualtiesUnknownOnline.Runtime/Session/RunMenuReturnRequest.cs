using System;

namespace CasualtiesUnknownOnline.Runtime.Session;

/// <summary>
/// One-shot pending menu-return request: the mode (does this return cut?) and the
/// origin (who asked?). Session teardown events and the game's own scene-load
/// interception both run outside the pump — Unity scene loads must happen on the
/// normal Update pump — so the intent is recorded here and the seam consumes it on
/// the next frame.
/// </summary>
internal sealed class RunMenuReturnRequest
{
	private bool _pending;
	private RunMenuReturnMode _mode;
	private RunMenuReturnOrigin _origin;
	private Func<bool>? _disconnect;

	internal bool IsPending => _pending;

	/// <summary>The requested mode without consuming it — the pump decides whether the world can be left yet (a deferred cut keeps the request pending).</summary>
	internal RunMenuReturnMode Pending => _pending ? _mode : RunMenuReturnMode.None;

	/// <summary>Who asked for the pending return (meaningless while nothing is pending).</summary>
	internal RunMenuReturnOrigin Origin => _origin;

	internal bool TryDeferRoomClose(SessionRole role, bool inWorld, Func<bool> disconnect)
	{
		if (role != SessionRole.Host || !inWorld)
		{
			return false;
		}

		Request(RunMenuReturnMode.SaveAndMenu, RunMenuReturnOrigin.PlayerLeave);
		_disconnect ??= disconnect;
		return true;
	}

	internal bool Complete()
	{
		var disconnect = _disconnect;
		_disconnect = null;
		try
		{
			return disconnect?.Invoke() ?? true;
		}
		finally
		{
			// LobbyLeft synchronously reports teardown of the very world we just left.
			Clear();
		}
	}

	/// <summary>The request is done with: the world was left, or a new session made it stale.</summary>
	internal void Clear()
	{
		_pending = false;
		_mode = RunMenuReturnMode.None;
		_disconnect = null;
	}

	internal void Request(RunMenuReturnMode mode, RunMenuReturnOrigin origin)
	{
		if (_disconnect is not null && (origin == RunMenuReturnOrigin.SessionTeardown || mode == RunMenuReturnMode.MenuOnly))
		{
			// An external teardown supersedes the entire room close, even when the world is already gone.
			Clear();
		}

		if (mode == RunMenuReturnMode.None)
		{
			return;
		}

		_pending = true;
		_mode = mode;
		_origin = origin;
	}
}
