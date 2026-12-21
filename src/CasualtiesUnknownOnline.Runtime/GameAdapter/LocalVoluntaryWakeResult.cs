namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>The local body's answer to an explicit early-wake attempt.</summary>
public enum LocalVoluntaryWakeResult
{
	Available,
	Woke,
	NoBody,
	NotSleeping,
	ForcedSleep,
	HostDisabled,
	SessionInactive,
}
