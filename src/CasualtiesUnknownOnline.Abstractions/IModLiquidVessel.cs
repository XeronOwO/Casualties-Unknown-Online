namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>
/// Optional item properties for a vessel that can hold the game's liquid stacks.
/// A capacity of zero leaves the item unchanged. The initial contents apply only
/// to a freshly created item, never on top of restored stacks.
/// </summary>
[ApiStability(ApiStabilityLevel.Experimental)]
public interface IModLiquidVessel
{
	/// <summary>Maximum volume in millilitres.</summary>
	float LiquidCapacity { get; }

	/// <summary>Declare what the registered use and limb delegates do when treating another player.</summary>
	ModVesselActions VesselActions { get; }

	/// <summary>Allow immersion in a liquid to fill the item.</summary>
	bool AutoFill { get; }

	/// <summary>The canonical <c>namespace:path</c> of the initial liquid. Leave empty for an empty vessel.</summary>
	string InitialLiquidId { get; }

	/// <summary>The initial volume in millilitres, at most the capacity.</summary>
	float InitialLiquidAmount { get; }
}
