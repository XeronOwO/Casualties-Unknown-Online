namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>Headless composition answer: no live game body is available.</summary>
public sealed class UnavailableLocalVoluntaryWake : ILocalVoluntaryWake
{
	public LocalVoluntaryWakeResult Readiness() => LocalVoluntaryWakeResult.NoBody;

	public LocalVoluntaryWakeResult TryWake() => LocalVoluntaryWakeResult.NoBody;
}
