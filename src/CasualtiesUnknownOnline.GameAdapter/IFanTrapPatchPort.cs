using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter;

internal interface IFanTrapPatchPort
{
	bool HasRemoteViewer(Vector2 position, Vector2 halfExtent);
	void ReportWorldItemHit(Item item);
}
