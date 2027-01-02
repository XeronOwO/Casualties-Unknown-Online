using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Item lifecycle hooks — the unified entry for every item that exists
/// (drops, creature loot, use-spawned items all go through Item.Start). The
/// adapter decides generation-time (skipped — world-gen determinism) vs
/// runtime (allocates an instance id and reports). OnDestroy reports the
/// runtime destroy (decay to zero, consumed).
/// </summary>
internal static class ItemPatches
{
	// These two expiry branches create new world facts. During Continue the generated
	// object may be discarded as soon as the saved ground inventory is applied.
	[HarmonyPatch(typeof(CustomItemBehaviour), nameof(CustomItemBehaviour.Update))]
	internal static class CustomItemExpiryPatch
	{
		private static readonly AccessTools.FieldRef<CustomItemBehaviour, Item> NativeItem =
			AccessTools.FieldRefAccess<CustomItemBehaviour, Item>("item");

		private static bool Prefix(CustomItemBehaviour __instance)
		{
			var item = NativeItem(__instance);
			if (item != null && item.id == "cryogeniccore" && PatchBridge.Impl?.IsSessionActive == true)
			{
				return PatchBridge.WorldItemSimulation?.UpdateCore(item, __instance) ?? true;
			}

			if (item != null && item.id == DrillMotor.Definition && PatchBridge.Impl?.IsSessionActive == true)
			{
				return DrillMotor.AllowNative(item);
			}

			if (item == null || !NonAuthoritativeItemImpactPolicy.CanExpire(item.id, item.condition)
				|| (item.id == "gravbag" && !item.battery.hasBattery)
				|| PatchBridge.Impl is not { } session)
			{
				return true;
			}

			if (!HarmonyTraverse.HasLiveWorld || session.IsWaitingForReady || ItemWorldSync.IsDisplayProxy(item) || StandingItems.Is(item))
			{
				return false;
			}

			if (!ItemWorldSync.IsWorldItem(item))
			{
				return true;
			}
			// A discarded generated copy can still receive Update before Unity's deferred Destroy.
			return (!session.IsSessionActive || session.IsHostMode) && item.GetComponentInParent<ItemInstanceId>() is { Id: > 0 };
		}
	}

	// Observe the actual explosion call, including the stock biome, battery
	// and code checks. A failed use never produces a remote pulse.
	[HarmonyPatch(typeof(CustomItemBehaviour), nameof(CustomItemBehaviour.Update))]
	internal static class BagBlastPatch
	{
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var code = instructions.ToList();
			var blast = AccessTools.Method(typeof(WorldGeneration), nameof(WorldGeneration.CreateExplosion));
			var call = code.Single(op => op.Calls(blast));
			code.Insert(code.IndexOf(call), new CodeInstruction(OpCodes.Ldarg_0));
			call.operand = AccessTools.Method(typeof(BagBlastPatch), nameof(Bag));
			return code;
		}

		private static void Bag(ExplosionParams blast, CustomItemBehaviour behavior)
		{
			if (behavior.TryGetComponent<Item>(out var item) && item.id == "gravbag")
			{
				PatchBridge.WorldItemSimulation?.ReportNativeBlast(item, blast.position);
			}
			WorldGeneration.CreateExplosion(blast);
		}
	}

	[HarmonyPatch(typeof(KeypadMinigame), nameof(KeypadMinigame.CheckForMegalovania))]
	internal static class KeypadBlastPatch
	{
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var code = instructions.ToList();
			var blast = AccessTools.Method(typeof(WorldGeneration), nameof(WorldGeneration.CreateExplosion));
			code.Single(op => op.Calls(blast)).operand = AccessTools.Method(typeof(KeypadBlastPatch), nameof(Keypad));
			return code;
		}

		private static void Keypad(ExplosionParams blast)
		{
			PatchBridge.WorldItemSimulation?.ReportNativeBlast(null, blast.position);
			WorldGeneration.CreateExplosion(blast);
		}
	}

	// Both body heat and lava enter the same native one-shot method.
	[HarmonyPatch(typeof(CustomItemBehaviour), nameof(CustomItemBehaviour.CryoActivate))]
	internal static class CorePulsePatch
	{
		private static void Prefix(Item ___item, out bool __state) =>
			__state = ___item != null && ___item.condition > 0f && PatchBridge.Impl?.IsSessionActive == true;

		private static void Postfix(Item ___item, bool __state)
		{
			if (__state && ___item != null && ___item.condition <= 0f)
			{
				PatchBridge.WorldItemSimulation?.ReportCorePulse(___item);
			}
		}
	}

	[HarmonyPatch(typeof(Item), "Update")]
	internal static class ItemUpdateVisibilityPatch
	{
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var code = instructions.ToList();
			var enabled = AccessTools.PropertyGetter(typeof(Renderer), nameof(Renderer.enabled));
			var visibility = code.Single(instruction => instruction.Calls(enabled));
			var loadItem = new CodeInstruction(OpCodes.Ldarg_0);
			loadItem.labels.AddRange(visibility.labels);
			loadItem.blocks.AddRange(visibility.blocks);
			visibility.labels.Clear();
			visibility.blocks.Clear();
			code.Insert(code.IndexOf(visibility), loadItem);
			visibility.opcode = OpCodes.Call;
			visibility.operand = AccessTools.Method(typeof(ItemUpdateVisibilityPatch), nameof(ChunkAllowsItemUpdate));
			return code;
		}

		private static bool ChunkAllowsItemUpdate(Renderer chunk, Item item) => chunk.enabled
			|| (PatchBridge.Impl is { IsHostMode: true, IsWaitingForReady: false }
				&& PatchBridge.WorldItemSimulation?.ShouldSimulate(item) == true);
	}

	[HarmonyPatch(typeof(Item), "Start")]
	internal static class ItemStartPatch
	{
		private static void Postfix(Item __instance) => PatchBridge.Impl?.OnItemInstantiated(__instance);
	}

	[HarmonyPatch(typeof(Item), "Awake")]
	internal static class ItemAwakePatch
	{
		private static void Postfix(Item __instance)
		{
			WorldGen.SeededObjectStarts.ItemCreated(__instance);
			ModItemAssembly.Current?.Created(__instance);
			// A limb component's own TakeOff instantiates the item it revives, and that object
			// must wear the instance id the APPLIED ROW carries. Awake is the hook because it
			// runs synchronously inside that Object.Instantiate — the one moment the object
			// exists while the native call is still on the stack, and therefore the only place
			// the id can be stamped before Item.Start would allocate a fresh one.
			PatchBridge.Impl?.TryAdoptLimbRemovalItem(__instance);

			// Awake runs synchronously inside Object.Instantiate, so the
			// BuildingEntity.CheckDamage death-branch scope is still active here and
			// carries the dying building's own support cell. The marker is
			// consumed at Item.Start (next frame) by
			// ItemWorldSync.OnItemInstantiated. No scope, no marker: a drop with
			// no provenance must report standalone rather than wear a cell
			// nothing named.
			if (!CallContext.TryGetBuildingDeathSupportCell(out var supportCell))
			{
				return;
			}

			var origin = __instance.gameObject.AddComponent<BuildingDeathDropOrigin>();
			origin.SpawnPosition = __instance.transform.position;
			origin.SupportCell = supportCell;
			OpenablePatches.ObserveDrop(__instance);
		}
	}

	[HarmonyPatch(typeof(Item), "OnDestroy")]
	internal static class ItemOnDestroyPatch
	{
		private static void Postfix(Item __instance)
		{
			// A crafting material's destroy is part of the craft: the in-scope
			// destroy is silenced by the scope, and the END-OF-FRAME destroy
			// (Unity defers Object.Destroy past the scope) is silenced by the
			// coordinator's destroy-claim set — the fact rode the craft report.
			//
			// A LIMB APPLY's destroy is the same shape for the same reason: the item's own
			// useLimbAction destroyed the object it was handed, but the item did not end — it
			// is installed on that limb and keeps its id, and the apply seam has already
			// reported the relocation. The marker is attached there, before this deferred
			// destroy lands, so this hook stays silent without a claim to consume.
			//
			// An UNPLACED GIVE's destroy is the third: the receiving client found nowhere on its
			// body for the handed-over item, reports that placement outcome, and the host returns
			// the row to the giver — the object is discarded but the item did NOT end, so the
			// deferred destroy must not report its id dead while the host is putting it back.
			// Only the give's own arm attaches that marker (a returned item that finds no place
			// has no return behind it and keeps its honest end report).
			if (CallContext.Current == CallContext.Origin.Craft
				|| PatchBridge.Impl?.ShouldSuppressDestroy(__instance) == true
				|| __instance.GetComponent<LimbAppliedItemOrigin>() != null // Unity object — ==
				|| __instance.GetComponent<UnplacedGiveItemOrigin>() != null) // Unity object — ==
			{
				return;
			}

			PatchBridge.Impl?.OnItemDestroyed(__instance);
		}
	}

	/// <summary>
	/// Decay must not advance while the world is still generating: decay is
	/// Time.deltaTime-driven (Item.cs:205) and each side's generation finishes
	/// at its own pace — a guest's items would start decaying seconds before the
	/// start gate releases both sides together, leaving a permanent condition
	/// offset between the peers ("same items, different rot"). With the gate
	/// freezing timeScale 0 while waiting (StartGateCoordinator), skipping decay
	/// during generation makes every side's items decay from the SAME moment.
	/// </summary>
	[HarmonyPatch(typeof(Item), "HandleDecay")]
	internal static class ItemHandleDecayPatch
	{
		private static bool Prefix() => !HarmonyTraverse.IsGenerating();
	}
}
