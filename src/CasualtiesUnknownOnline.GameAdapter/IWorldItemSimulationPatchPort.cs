using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter;

internal interface IWorldItemSimulationPatchPort
{
	bool HasRemoteViewer(Vector2 position);
	bool ShouldSimulate(Item item);
	void ReportWorldItemHit(Item item);
}
