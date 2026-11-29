using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Persistence;

/// <summary>The host's placement of an enemy at a consistent save cut.</summary>
public sealed record SaveEnemyPlacement(NetVector2Msg Spawn, NetVector2Msg Position, float Rotation)
{
	internal bool IsUsable => IsFinite(Spawn) && IsFinite(Position) && IsFinite(Rotation);

	private static bool IsFinite(NetVector2Msg? point) => point is not null && IsFinite(point.X) && IsFinite(point.Y);

	private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}
