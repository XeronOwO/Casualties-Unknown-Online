using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter;

internal interface ILaserDronePatchPort
{
	Vector3? SelectLaserDroneTarget(Vector3 dronePosition, Vector3 localPosition, float range);
}
