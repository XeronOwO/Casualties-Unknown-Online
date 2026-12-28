using System;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesCraft;

internal static class LiquidEffects
{
	private const string Nutrients = "concentratednutrientsolution";

	internal static void Register(CasualtiesCraftMod mod)
	{
		var effects = mod.Context.LiquidEffects;
		if (!effects.TryRegisterDrink("fuel", DrinkFuel)
			|| !effects.TryRegisterDrink("blueblood", DrinkBlood)
			|| !effects.TryRegisterDrink(Nutrients, DrinkNutrients)
			|| !effects.TryRegisterLimbUse("blueblood", Transfuse)
			|| !effects.TryRegisterLimbUse(Nutrients, InjectNutrients))
		{
			throw new InvalidOperationException("Cannot register CasualtiesCraft liquid effects.");
		}

		void DrinkFuel(IModLiquidEffectContext dose)
		{
			var litres = dose.AmountMl / 1000f;
			dose.Body.Drink(10f * litres);
			dose.Body.Eat(20f * litres, 30f * litres);
			Unpleasant(dose, 300f * litres, 3f);
		}

		void DrinkBlood(IModLiquidEffectContext dose)
		{
			var units = dose.AmountMl / 750f;
			dose.Body.AddVital(ModBodyVital.Thirst, 20f * units);
			Unpleasant(dose, 60f * units, 7f * units);
		}

		void DrinkNutrients(IModLiquidEffectContext dose)
		{
			var units = dose.AmountMl / 10f;
			dose.Body.Drink(100f * units);
			if (mod.Game is { } game)
			{
				game.EatNeutral(dose, 80f * units, 4f * units);
			}
			else
			{
				dose.Body.Eat(80f * units, 4f * units);
			}
			Unpleasant(dose, 50f * units, 10f * units);
		}

		void Unpleasant(IModLiquidEffectContext dose, float sickness, float penalty)
		{
			dose.Body.AddVital(ModBodyVital.Sickness, sickness);
			dose.Body.AddVital(ModBodyVital.Happiness, -penalty);
			mod.Game?.Taste(dose);
		}

		void Transfuse(IModLiquidEffectContext dose)
		{
			if (dose.AmountMl > 0f && float.IsFinite(dose.AmountMl))
			{
				dose.Body.AddVital(ModBodyVital.BloodVolume, 30f * (dose.AmountMl / 750f));
				mod.BloodSync.Infuse(dose.AmountMl);
			}
		}
	}

	private static void InjectNutrients(IModLiquidEffectContext dose)
	{
		var units = dose.AmountMl / 10f;
		dose.Body.Drink(80f * units);
		dose.Body.Eat(80f * units, 0f);
		dose.Body.StartTimedEffect(Nutrients, 30f * units, body => body.AddVital(ModBodyVital.BloodViscosity, 2f));
	}
}
