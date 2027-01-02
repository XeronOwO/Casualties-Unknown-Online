using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter;

internal interface IWorldItemSimulationPatchPort
{
	bool UpdateCore(Item item, CustomItemBehaviour behavior);
	void ReportCorePulse(Item item);
	void ReportNativeBlast(Item? bag, Vector2 position);
	bool HasRemoteViewer(Vector2 position);
	bool ShouldSimulate(Item item);
	void ReportWorldItemHit(Item item);
}
