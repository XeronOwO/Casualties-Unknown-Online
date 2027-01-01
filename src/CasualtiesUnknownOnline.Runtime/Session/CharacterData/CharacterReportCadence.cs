namespace CasualtiesUnknownOnline.Runtime.Session.CharacterData;

/// <summary>Queue a fresh capture, never the stale inventory that was waiting for its item event.</summary>
internal sealed class CharacterReportCadence
{
	internal enum Kind
	{
		None,
		Immediate,
		Periodic
	}

	private int? _lastPeriodicMs;
	private bool _immediatePending;

	/// <summary>Coalesce changes made during one delivery pass into the next frame capture.</summary>
	internal void RequestInventoryReport() => _immediatePending = true;

	internal Kind Take(int nowMs, bool immediate, bool inventoryPending)
	{
		_immediatePending |= immediate;
		if (inventoryPending)
		{
			return Kind.None;
		}

		// Only the frame pump can spend the periodic deadline. It also retries pending
		// prosthetic fits. Unsigned elapsed time survives the signed TickCount boundary.
		if (!immediate && (_lastPeriodicMs is not { } last || unchecked((uint)(nowMs - last)) >= 1000))
		{
			_lastPeriodicMs = nowMs;
			_immediatePending = false;
			return Kind.Periodic;
		}

		if (!_immediatePending)
		{
			return Kind.None;
		}

		_immediatePending = false;
		return Kind.Immediate;
	}

	internal void Reset()
	{
		_lastPeriodicMs = null;
		_immediatePending = false;
	}
}
