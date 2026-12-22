namespace CasualtiesUnknownOnline.GameState.Domains.World;

/// <summary>
/// The aggregate surface branch committed for the run. Merc means at least one
/// stable player identity has a personal Merc route.
/// </summary>
public enum RunEnding : byte
{
	/// <summary>No ending yet — the run is still descending.</summary>
	None = 0,

	/// <summary>The surface breach cutscene (the ordinary exit).</summary>
	SurfaceBreach = 1,

	/// <summary>At least one living member carries the scarf and receives a personal Merc story.</summary>
	Merc = 2,
}
