using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session.Commands;

namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>Local world and pointer, sampled on the game thread at the time of an action.</summary>
internal interface IWorldCommandView
{
	/// <summary>The physical map depth. A generation's LayerIndex counts visits, including skips and returns.</summary>
	int BiomeDepth { get; }
	bool DebugKeyAvailable { get; }
	bool TryRead(out WorldCoordinates grid, out NetVector2 player, out NetVector2? cursor);
}
