using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;

namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>Game-adapter port for recreating placed native structure contents after world regeneration.</summary>
public interface INativeStructureContentsRestorer
{
	(int Applied, int Refused) RestoreContents(IReadOnlyList<PlacedNativeStructureFact> structures);
}
