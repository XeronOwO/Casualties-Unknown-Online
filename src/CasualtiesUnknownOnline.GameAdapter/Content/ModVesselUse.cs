using System.Runtime.CompilerServices;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesUnknownOnline.GameAdapter.Content;

/// <summary>
/// A mod's native delegate is a dispatcher. Its instructions cannot tell us
/// whether the action drinks, draws, injects or sprays. Bind the declared
/// actions to the exact injected definition so a table rebuild cannot leave
/// a stale decision under the same item name.
/// </summary>
internal sealed class ModVesselUse(ModVesselActions actions)
{
	internal const ModVesselActions Inventory = ModVesselActions.Drink | ModVesselActions.DrawBlood;
	internal const ModVesselActions Limb = ModVesselActions.ApplyToLimb | ModVesselActions.Inject;
	private static readonly ConditionalWeakTable<LiquidItemInfo, ModVesselUse> Definitions = new();

	internal static bool IsValid(IModItemDefinition item, IModLiquidVessel vessel)
	{
		var value = vessel.VesselActions;
		return value == ModVesselActions.None || (vessel.LiquidCapacity > 0f
			&& (value & ~(Inventory | Limb)) == 0
			&& (value & Inventory) != Inventory && (value & Limb) != Limb
			&& ((value & Inventory) == 0 || item.Usable)
			&& ((value & Limb) == 0 || item.UsableOnLimb));
	}

	internal static void Bind(LiquidItemInfo info, ModVesselActions actions) =>
		Definitions.Add(info, new ModVesselUse(actions));

	internal static bool? Allows(LiquidItemInfo info, ModVesselActions mask) =>
		Definitions.TryGetValue(info, out var use) ? use.Matches(mask) : null;

	private bool Matches(ModVesselActions mask) => (actions & mask) != 0;
}
