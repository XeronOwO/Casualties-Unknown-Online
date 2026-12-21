namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>
/// The one game-owned action behind the sleep overlay's wake button. The adapter owns the body and
/// distinguishes a voluntary nap from effect-driven sleep; the UI only presents the outcome.
/// </summary>
public interface ILocalVoluntaryWake
{
	LocalVoluntaryWakeResult Readiness();

	LocalVoluntaryWakeResult TryWake();
}
