namespace CasualtiesUnknownOnline.GameState.Domains.World;

/// <summary>
/// The surface branch committed for the whole run before native playback.
/// </summary>
public enum RunEnding : byte
{
	/// <summary>No ending yet — the run is still descending.</summary>
	None = 0,

	/// <summary>The surface breach cutscene (the ordinary exit).</summary>
	SurfaceBreach = 1,

	/// <summary>The mercenary ending (a living member carries the scarf).</summary>
	Merc = 2,
}
