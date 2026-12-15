namespace CasualtiesUnknownOnline.GameState.Domains.WorldEntities;

/// <summary>The two final poses of a native swap. Either object can later be destroyed independently.</summary>
public sealed record CrystalExchange(EntityPosition Other, float X, float Y, float Angle, float OtherX, float OtherY, float OtherAngle)
{
	public bool IsValid() => Other.Placement is not null && Other.IsExact()
		&& float.IsFinite(X) && float.IsFinite(Y) && float.IsFinite(Angle)
		&& float.IsFinite(OtherX) && float.IsFinite(OtherY) && float.IsFinite(OtherAngle);
}
