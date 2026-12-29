namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>
/// Read the CUO identity component on an item a native binding already holds.
/// Use the id with <see cref="IModGameState.TryGetItem"/> to follow the same
/// item after the scene object changes. A remote inventory display also
/// identifies the item it depicts. Zero means it has no assigned id.
/// </summary>
[ApiStability(ApiStabilityLevel.Experimental)]
public interface IModItemIdentity
{
	/// <summary>The item's live instance id, or zero when unbound.</summary>
	ulong Id { get; }
}
