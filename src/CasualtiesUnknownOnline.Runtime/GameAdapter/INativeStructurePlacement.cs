using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

internal interface INativeStructurePlacement
{
	IReadOnlyList<string> StructureIds { get; }

	bool TryPlace(string structureId, int originX, int originY, out NativeStructurePlacementFailure failure);
}
