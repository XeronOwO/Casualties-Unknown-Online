using System;

namespace CasualtiesUnknownOnline.GameState.Domains.WorldEntities;

/// <summary>
/// Integer world-cell identity for deterministically generated world entities.
/// Floating point positions are rounded to the cell, matching the position-keyed
/// registries used by the live world (sub-unit drift is noise).
/// </summary>
public readonly record struct EntityPosition(int X, int Y)
{
	// Trap states can address a runtime creation even if it moved or shares its creation cell.
	public ulong CreatorId { get; init; }
	public uint CreationSequence { get; init; }
	public (float X, float Y)? Placement { get; init; }
	public string? PrefabId { get; init; }

	public static EntityPosition FromWorld(float x, float y) =>
		new((int)Math.Floor(x), (int)Math.Floor(y));

	public static EntityPosition FromPlacement(float x, float y) =>
		FromWorld(x, y) with { Placement = (x, y) };

	/// <summary>A generated mount and a runtime creation are mutually exclusive identities.</summary>
	public bool IsExact() => Placement is { } point
		? float.IsFinite(point.X) && float.IsFinite(point.Y) && this == FromPlacement(point.X, point.Y)
		: CreatorId != 0 && CreationSequence != 0 && !string.IsNullOrEmpty(PrefabId);
	/// <summary>Generated buildings include the prefab at their original mount. Runtime copies carry a creation key.</summary>
	public bool IsBuildingAddress() => !string.IsNullOrEmpty(PrefabId) &&
		(Placement is null ? IsExact() : (this with { PrefabId = null }).IsExact());

	public float CenterX => X + 0.5f;

	public float CenterY => Y + 0.5f;
}
