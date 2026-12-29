using System;

namespace CasualtiesCraft;

/// <summary>Use the same equipment ratings for the checklist, admission and the operation.</summary>
internal readonly struct SurgeryReadiness(int intelligence, float? kit, float? table, float? pump,
	float bloodFraction, float? feeder, float? jammer)
{
	internal const float PumpCapacity = 300;
	internal const float FeederCapacity = 50;
	internal const float JammerCapacity = 100;

	internal float Skill => intelligence >= 21 ? 1 : intelligence >= 18 ? intelligence * (0.4f / 21f) : 0;
	internal float? Kit => kit;
	internal float? Table => table;
	internal float? Pump => pump / PumpCapacity;
	internal float? Feeder => feeder / FeederCapacity;
	internal float? Jammer => jammer / JammerCapacity;
	internal float Blood => Fraction(bloodFraction);
	internal float Sterility => Fraction(table / 0.8f);
	internal float Circulation => Fraction(Pump / 0.9f);
	internal float Nutrition => Fraction(Feeder / 0.9f);
	internal float Interference => Fraction(Jammer / 0.9f);
	internal float Chance => !pump.HasValue || !jammer.HasValue || !table.HasValue ? 0 :
		Skill * Fraction(kit) * (Sterility + Blood + Circulation + Nutrition + Interference) / 5f;
	internal bool CanStart => Chance >= 0.2f;

	internal SurgeryComplication Roll(float draw)
	{
		if (!jammer.HasValue)
		{
			return SurgeryComplication.Detected;
		}
		if (!pump.HasValue)
		{
			return SurgeryComplication.Fibrillation;
		}
		var risk = 1 - Sterility;
		draw *= 5;
		if (draw < risk)
		{
			return SurgeryComplication.Infection;
		}
		risk += 1 - Blood;
		if (draw < risk)
		{
			return SurgeryComplication.Embolism;
		}
		risk += 1 - Circulation;
		if (draw < risk)
		{
			return SurgeryComplication.Fibrillation;
		}
		risk += 1 - Nutrition;
		if (draw < risk)
		{
			return SurgeryComplication.Starvation;
		}
		return draw < risk + (1 - Interference) ? SurgeryComplication.Detected : SurgeryComplication.None;
	}

	private static float Fraction(float? value) => value is { } n && float.IsFinite(n) ? Math.Clamp(n, 0, 1) : 0;
}
