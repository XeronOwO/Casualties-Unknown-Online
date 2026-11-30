using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter;

internal interface ICeilingTurretPatchPort
{
	(Vector2 Position, Vector2 Velocity, bool CanFire)? ResolveCeilingTurretAim(CeilingTurret turret);

	void BroadcastCeilingTurretShot(FireInfo shot);
}
