using System;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesCraft;

internal static class EquipmentRules
{
	private const float BeltEnergy = 500f;
	internal const float TankMl = 100f;
	internal const float EmptyBag = 0.0005f;

	internal static bool UnstableBag(bool inserted, float condition) => inserted && condition <= EmptyBag;

	internal static bool CanSimulate(bool host, ModItemLocation location, ulong owner, ulong local, bool onLocalBody) =>
		location switch
		{
			ModItemLocation.World => host && owner == 0 && !onLocalBody,
			ModItemLocation.Carried or ModItemLocation.Contained or ModItemLocation.Applied =>
				onLocalBody && local != 0 && owner == local,
			_ => false
		};

	internal static void Charge(ref float fuel, ref float charge, float capacity, float seconds)
	{
		if (!(fuel is > 0f and <= 1f && charge is >= 0f and < 1f &&
			capacity is > 0f and < float.PositiveInfinity && seconds > 0f))
		{
			return;
		}

		var available = fuel * BeltEnergy;
		var accepted = Math.Min(available, Math.Min(seconds, (1f - charge) * capacity));
		charge = Math.Min(1f, charge + accepted / capacity);
		fuel = accepted >= available ? 0f : fuel - accepted / BeltEnergy;
	}

	internal static float Refill(float fuelMl, float condition) =>
		fuelMl is > 0f and < float.PositiveInfinity && condition is >= 0f and < 1f
			? Math.Min(fuelMl, (1f - condition) * TankMl) : 0f;
}
