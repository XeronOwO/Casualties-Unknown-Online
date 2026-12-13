namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>Presentation resolves the displayed backpack owner's name using the member list's fallback.</summary>
public interface IDragUseCueState
{
	bool Showing { get; }
	DragCueAction Action { get; }
	ulong TargetSteamId { get; }
}
