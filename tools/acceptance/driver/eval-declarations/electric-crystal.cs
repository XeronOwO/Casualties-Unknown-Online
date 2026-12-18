// eval declaration: electric-crystal
// declares: AcceptanceElectricCrystal
// serves: electric-crystal-contact
using System;
using System.Collections.Generic;
using HarmonyLib;

public static class AcceptanceElectricCrystal
{
	static Harmony hooks;
	static bool armed;

	public static void Arm(bool enable) {
		armed = false;
		if (hooks != null) hooks.UnpatchSelf();
		hooks = null;
		if (!enable) return;
		hooks = new Harmony("cuo.acceptance.electric-crystal");
		hooks.Patch(AccessTools.Method(typeof(CrystalBehaviour), "Awake"),
			postfix: new HarmonyMethod(typeof(AcceptanceElectricCrystal).GetMethod("Initialize")));
		armed = true;
	}

	// Both copies are runtime creations. They miss GenerationFinished, and a collision can
	// enumerate effects before the driver's first read. Leave native collision dispatch intact.
	public static void Initialize(CrystalBehaviour __instance, ref List<CrystalEffect> ___effects) {
		if (!armed || WorldGeneration.world.generatingWorld || __instance.build.id != "crystalsmall") return;
		armed = false;
		var type = typeof(CrystalEffect).Assembly.GetType("CrystalElectric", true);
		var electric = (CrystalEffect)Activator.CreateInstance(type, true);
		electric.crystal = __instance;
		___effects = new List<CrystalEffect> { electric };
		electric.Start();
	}
}
