using System.Collections.Generic;

namespace CasualtiesUnknownOnline.GameState.Domains.Items;

/// <summary>The charger's exact placement and the native index into its two targets.</summary>
public readonly record struct BatterySocket(float X, float Y, int Slot)
{
	public bool Valid => float.IsFinite(X) && float.IsFinite(Y) && Slot is 0 or 1;

	internal static bool TryClaim(ItemLocation location, ref HashSet<BatterySocket>? sockets) =>
		location.Socket is not { } socket || (socket.Valid && location.Kind == ItemLocationKind.World
			&& location.ParentItemId == 0 && location.Owner.Value == 0 && location.LimbIndex == ItemLocation.NoLimb
			&& float.IsFinite(location.X) && float.IsFinite(location.Y) && (sockets ??= []).Add(socket));
}
