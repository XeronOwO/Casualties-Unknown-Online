namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>Keep a choice across refused invitations until this run actually starts loading.</summary>
internal sealed class FreshRunChoiceIntent
{
	private ulong? _pending;
	private ulong? _started;

	internal bool RequiredFor(ulong runEpoch) => _pending == runEpoch;

	internal void Observe(ulong runEpoch, bool freshRun)
	{
		if (_started == runEpoch)
		{
			// The host retries while waiting for our InWorld report. Loading already consumed this choice.
			return;
		}

		if (freshRun || _pending != runEpoch)
		{
			_pending = freshRun ? runEpoch : null;
		}
	}

	internal void Started(ulong runEpoch)
	{
		_started = runEpoch;
		if (_pending == runEpoch)
		{
			_pending = null;
		}
	}

	internal void Reset()
	{
		_pending = null;
		_started = null;
	}
}
