namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>
/// Mod-owned values attached to a CUO item instance id. The id is available
/// from <see cref="IModItemState.InstanceId"/> and survives a CUO world
/// archive/continue. It does not identify arbitrary buildings or native game
/// objects.
/// </summary>
[ApiStability(ApiStabilityLevel.Experimental)]
public interface IModWorldItemData
{
	/// <summary>Read one value for an item in the active world.</summary>
	bool TryGet(ulong itemInstanceId, string key, out ModValue? value);

	/// <summary>Write one value for an item in the active world; it is captured by the next successful world cut.</summary>
	bool TrySet(ulong itemInstanceId, string key, ModValue value);

	/// <summary>Remove one value for an item.</summary>
	bool TryRemove(ulong itemInstanceId, string key);

	/// <summary>Remove every value this Mod stored for one item.</summary>
	bool TryClear(ulong itemInstanceId);
}
