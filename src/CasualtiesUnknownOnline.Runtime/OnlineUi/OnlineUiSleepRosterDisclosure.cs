using System;

namespace CasualtiesUnknownOnline.Runtime.OnlineUi;

/// <summary>Local expansion state for the sleep status surface.</summary>
internal sealed class OnlineUiSleepRosterDisclosure
{
	internal bool IsExpanded { get; private set; }

	private string? _rosterState;

	internal void ObserveRoster(string rosterState)
	{
		if (string.Equals(_rosterState, rosterState, StringComparison.Ordinal))
		{
			return;
		}

		_rosterState = rosterState;
		IsExpanded = false;
	}

	internal void Toggle() => IsExpanded = !IsExpanded;

	internal void Collapse() => IsExpanded = false;

	internal void Reset()
	{
		_rosterState = null;
		IsExpanded = false;
	}
}
