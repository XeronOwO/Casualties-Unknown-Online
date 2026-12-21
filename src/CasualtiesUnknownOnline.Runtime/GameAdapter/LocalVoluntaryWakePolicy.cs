namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>Pure rule for an early-wake request, kept separate from the Unity body read.</summary>
public static class LocalVoluntaryWakePolicy
{
	public static LocalVoluntaryWakeResult Decide(
		bool hasBody,
		bool sleeping,
		bool voluntaryNap,
		bool medicationSleep,
		bool allowVoluntaryWake)
	{
		if (!hasBody)
		{
			return LocalVoluntaryWakeResult.NoBody;
		}

		if (!sleeping)
		{
			return LocalVoluntaryWakeResult.NotSleeping;
		}

		if (!voluntaryNap || medicationSleep)
		{
			return LocalVoluntaryWakeResult.ForcedSleep;
		}

		return allowVoluntaryWake ? LocalVoluntaryWakeResult.Available : LocalVoluntaryWakeResult.HostDisabled;
	}
}
