using System;

namespace CasualtiesUnknownOnline.Runtime.OnlineUi;

/// <summary>Local expansion and dismissal state for the sleep status surface.</summary>
internal sealed class OnlineUiSleepRosterDisclosure
{
	internal bool IsExpanded { get; private set; }
	internal bool IsDismissed { get; private set; }

	private string? _rosterState;

	internal void ObserveRoster(string rosterState)
	{
		if (string.Equals(_rosterState, rosterState, StringComparison.Ordinal))
		{
			return;
		}

		_rosterState = rosterState;
		IsExpanded = false;
		IsDismissed = false;
	}

	internal void Toggle()
	{
		if (!IsDismissed)
		{
			IsExpanded = !IsExpanded;
		}
	}

	internal void Dismiss()
	{
		IsExpanded = false;
		IsDismissed = true;
	}

	internal void Collapse() => IsExpanded = false;

	internal void Reset()
	{
		_rosterState = null;
		IsExpanded = false;
		IsDismissed = false;
	}
}
