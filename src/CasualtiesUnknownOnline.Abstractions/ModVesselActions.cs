using System;

namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>
/// Cross-player actions performed by a vessel's registered item delegates.
/// Choose at most one inventory action and one limb action.
/// </summary>
[Flags]
[ApiStability(ApiStabilityLevel.Experimental)]
public enum ModVesselActions
{
	/// <summary>No cross-player action. The item can still have a local use.</summary>
	None = 0,

	/// <summary>Inventory use drinks the liquid.</summary>
	Drink = 1,

	/// <summary>Inventory use draws blood into the vessel.</summary>
	DrawBlood = 2,

	/// <summary>Limb use injects liquid, with or without a minigame.</summary>
	Inject = 4,

	/// <summary>Limb use applies liquid to the skin.</summary>
	ApplyToLimb = 8
}
