using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.GameAdapter;

namespace CasualtiesUnknownOnline.Runtime.Session.Mods;

internal sealed class UnavailableNativeStructurePlacement : INativeStructurePlacement
{
	public IReadOnlyList<string> StructureIds => [];

	public bool TryPlace(string structureId, int originX, int originY, out NativeStructurePlacementFailure failure)
	{
		failure = NativeStructurePlacementFailure.WorldUnavailable;
		return false;
	}
}
