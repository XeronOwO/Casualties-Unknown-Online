using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter;

internal interface IEnemyCombatPatchPort
{
	Vector3? ResolveSpiderTarget(Vector2 origin, float radius, Vector3? nativeHit);
	void OnSpiderChase(SpiderHandler spider);
	float ItemContactDistance(Vector2 origin, float localDistance);
	void OnEnemyBite(Limb limb);
	(Vector2 Position, Vector2 Velocity, bool CanFire)? ResolveGuardAim(GuardScript guard);
	void OnGuardAction(GuardScript guard, FireInfo? shot);
	void OnCrystalEnemyBodyResolved(CrystalEnemy enemy, ref Body body);
	object? OnCrystalLungeBegin(CrystalEnemy enemy);
	void OnCrystalLungeEnd(object? state);
}
