using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.Items;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Guest-side world items start kinematic until the first host motion sample. The game
/// assumes every item rigidbody stays Dynamic: LiquidAffect.Start
/// (LiquidAffect.cs:11) destroys the component when bodyType != Dynamic, and
/// Item.Update (Item.cs:151) then throws every frame on the dead reference
/// ("item throws NullReferenceException every frame after the host drops it").
/// A kinematic render keeps its affect alive but inert: Start is skipped (its
/// rb/body/limb fields stay uninitialized), FixedUpdate is skipped too (the
/// liquid logic would run against a kinematic body). Once dynamic, the copy can
/// predict motion but only the host can lose a ground item to lava.
/// The Kinematic check is safe: the game itself never
/// sets Kinematic on an item (every world item spawns Dynamic).
/// </summary>
internal static class LiquidAffectPatches
{
	[HarmonyPatch(typeof(LiquidAffect), "Start")]
	internal static class LiquidAffectStartPatch
	{
		private static bool Prefix(LiquidAffect __instance)
		{
			var rb = __instance.GetComponent<Rigidbody2D>();
			if (rb != null && rb.bodyType == RigidbodyType2D.Kinematic) // Unity object — ==
			{
				return false; // a kinematic render — no liquid behaviour to initialize
			}

			return true;
		}
	}

	[HarmonyPatch(typeof(LiquidAffect), "FixedUpdate")]
	internal static class LiquidAffectFixedUpdatePatch
	{
		// The field Start fills with the component it dereferences. When Start is skipped for a kinematic render,
		// this stays null; a later Rigidbody2D (or a Dynamic bodyType) must not make the vanilla body run against
		// the rest of the also-null fields.
		private static readonly AccessTools.FieldRef<LiquidAffect, Rigidbody2D> RbField =
			AccessTools.FieldRefAccess<LiquidAffect, Rigidbody2D>("rb");

		private static readonly AccessTools.FieldRef<LiquidAffect, Limb> LimbField =
			AccessTools.FieldRefAccess<LiquidAffect, Limb>("limb");

		private static readonly AccessTools.FieldRef<LiquidAffect, Item> ItemField =
			AccessTools.FieldRefAccess<LiquidAffect, Item>("item");

		private static bool Prefix(LiquidAffect __instance)
		{
			// A destroyed item can still receive one last FixedUpdate, and the world/fluid manager can already be
			// gone while that callback runs. The vanilla body dereferences all three; there is nothing to simulate.
			if (__instance == null || WorldGeneration.world == null || FluidManager.main == null) // Unity objects — ==
			{
				return false;
			}

			var rb = RbField(__instance);
			if (rb == null || rb.bodyType != RigidbodyType2D.Dynamic) // Unity object — ==
			{
				return false;
			}

			// Start binds either a limb OR a body on this object, not both.
			var limb = LimbField(__instance);
			if (limb != null && limb.body == null)
			{
				return false;
			}

			// A guest can run several fixed steps before the next pose correction. Native lava
			// contact would activate a cryogenic core and destroy the real item via OnDestroy.
			var item = ItemField(__instance);
			if (item != null && rb.simulated && PatchBridge.Impl is { IsSessionActive: true, IsHostMode: false })
			{
				var cell = WorldGeneration.world.WorldToBlockPos(__instance.transform.position);
				if (FluidManager.main.WaterInfo(cell).Item3 == 6 && !item.Stats.secret && ItemWorldSync.IsStandaloneWorldItem(item))
				{
					return false;
				}
			}

			return true;
		}

		// Only the lava consciousness check dereferences this.body inside the limb branch.
		// Keep the other body reads untouched: they apply wetness once, not once per limb.
		internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var code = instructions.ToList();
			var body = AccessTools.Field(typeof(LiquidAffect), "body");
			var arrest = AccessTools.PropertyGetter(typeof(Body), nameof(Body.inCardiacArrest));
			var index = code.FindIndex(op => op.Calls(arrest));
			if (index < 1 || !code[index - 1].LoadsField(body) || index != code.FindLastIndex(op => op.Calls(arrest)))
			{
				throw new InvalidOperationException("Unexpected liquid limb cardiac check.");
			}

			code[index - 1].operand = AccessTools.Field(typeof(LiquidAffect), "limb");
			code.Insert(index, new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(typeof(Limb), nameof(Limb.body))));
			return code;
		}
	}
}
