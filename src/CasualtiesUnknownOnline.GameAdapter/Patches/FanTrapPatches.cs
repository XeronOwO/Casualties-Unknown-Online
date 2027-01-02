using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.Items;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// FanTrap's render callback advances the shared blade latch and performs hits.
/// The host resolves shared hits for nearby members outside its own view.
/// A guest retains native ray occlusion and its local-body judgement.
/// </summary>
internal static class FanTrapPatches
{
	private static readonly Lazy<Action<FanTrap>> Render = new(() => AccessTools.MethodDelegate<Action<FanTrap>>(
		AccessTools.Method(typeof(FanTrap), "OnWillRenderObject")));
	private static FanTrap? _offscreenSweep;

	[HarmonyPatch(typeof(FanTrap), "Start")]
	internal static class StartPatch
	{
		private static void Postfix(FanTrap __instance) => PatchBridge.MovingHazards?.OnFanStarted(__instance);
	}

	[HarmonyPatch(typeof(FanTrap), nameof(FanTrap.BreakFan))]
	internal static class BreakPatch
	{
		private static bool Prefix(FanTrap __instance, int index) => PatchBridge.MovingHazards?.HandleFanBladeBreak(__instance, index) != true;
	}

	[HarmonyPatch(typeof(FanTrap), "Update")]
	internal static class UpdatePatch
	{
		private static readonly AccessTools.FieldRef<FanTrap, SpriteRenderer> Sprite = AccessTools.FieldRefAccess<FanTrap, SpriteRenderer>("spr");
		private static readonly AccessTools.FieldRef<FanTrap, float> SpeedMultiplier = AccessTools.FieldRefAccess<FanTrap, float>("speedMult");
		private static readonly AccessTools.FieldRef<FanTrap, bool[]> Front = AccessTools.FieldRefAccess<FanTrap, bool[]>("front");
		private static readonly AccessTools.FieldRef<FanTrap, float> Phase = AccessTools.FieldRefAccess<FanTrap, float>("fanProgress");

		private static void Postfix(FanTrap __instance)
		{
			PatchBridge.MovingHazards?.OnFanUpdate(__instance);
			if (PatchBridge.Impl is not { IsHostMode: true, IsWaitingForReady: false }
				|| PatchBridge.WorldItemSimulation is not { } simulation || Time.deltaTime <= 0f || SpeedMultiplier(__instance) <= 0f
				|| Sprite(__instance) == null || Sprite(__instance).isVisible || Front(__instance) is not { Length: 2 } front
				|| WorldGeneration.world == null || WorldGeneration.world.generatingWorld)
			{
				return;
			}

			var phase = Phase(__instance);
			if ((!__instance.fan1.gameObject.activeSelf || front[0] == (__instance.DepthForSpin(phase) > 0f))
				&& (!__instance.fan2.gameObject.activeSelf || front[1] == (__instance.DepthForSpin(phase + 0.5f) > 0f)))
			{
				return;
			}

			if (!simulation.HasRemoteViewer(__instance.transform.position))
			{
				return;
			}

			var previous = _offscreenSweep;
			_offscreenSweep = __instance;
			try
			{
				// Use the native latch so a later camera render cannot repeat the crossing.
				Render.Value(__instance);
			}
			finally
			{
				_offscreenSweep = previous;
			}
		}
	}

	private static bool Guest => PatchBridge.Impl is { IsSessionActive: true, IsHostMode: false };

	[HarmonyPatch(typeof(FanTrap), "FixedUpdate")]
	internal static class FlightPatch
	{
		private static bool Prefix(bool ___dislodged, Rigidbody2D ___rb)
		{
			if (!Guest)
			{
				return true;
			}

			if (___dislodged)
			{
				// A local blade impact can kick the housing during rendering.
				___rb.velocity = Vector2.zero;
				___rb.angularVelocity = 0f;
			}

			return false;
		}
	}

	// A guest waits for the host's lift-off. Leave the other block read
	// inside the attack ray intact so local cover still works.
	private static ushort ReadSupport(WorldGeneration world, Vector2Int seat) => Guest ? (ushort)1 : world.GetBlock(seat);

	[HarmonyPatch(typeof(FanTrap), "OnWillRenderObject")]
	internal static class RenderPatch
	{
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var code = instructions.ToList();
			var support = AccessTools.Method(typeof(WorldGeneration), nameof(WorldGeneration.GetBlock), [typeof(Vector2Int)]);
			Redirect(code.Single(instruction => instruction.Calls(support)), nameof(ReadSupport));
			var condition = AccessTools.Method(typeof(Item), nameof(Item.SetCondition));
			var itemBody = AccessTools.Field(typeof(Item), nameof(Item.rb));
			var velocity = AccessTools.PropertySetter(typeof(Rigidbody2D), nameof(Rigidbody2D.velocity));
			var buildingHealth = AccessTools.PropertySetter(typeof(BuildingEntity), nameof(BuildingEntity.health));
			var raycast = AccessTools.Method(typeof(Physics2D), nameof(Physics2D.RaycastAll),
				[typeof(Vector2), typeof(Vector2), typeof(float), typeof(int)]);
			var conditionCall = code.IndexOf(code.Single(instruction => instruction.Calls(condition)));
			var velocityCall = code.FindIndex(conditionCall + 1, instruction => instruction.Calls(velocity));
			if (velocityCall <= conditionCall + 2 || !code[conditionCall + 2].LoadsField(itemBody))
			{
				throw new InvalidOperationException("The native fan item branch no longer sets condition followed by the item's velocity.");
			}

			var itemBodyLoad = code[conditionCall + 2];
			itemBodyLoad.opcode = OpCodes.Nop; // keep Item on the stack as the velocity wrapper's receiver
			itemBodyLoad.operand = null;
			Redirect(code[conditionCall], nameof(SetItemCondition));
			Redirect(code[velocityCall], nameof(SetItemVelocity));
			Redirect(code.Single(instruction => instruction.Calls(buildingHealth)), nameof(SetBuildingHealth));

			var raycastCall = code.Single(instruction => instruction.Calls(raycast));
			var loadFan = new CodeInstruction(OpCodes.Ldarg_0);
			loadFan.labels.AddRange(raycastCall.labels);
			loadFan.blocks.AddRange(raycastCall.blocks);
			raycastCall.labels.Clear();
			raycastCall.blocks.Clear();
			code.Insert(code.IndexOf(raycastCall), loadFan);
			Redirect(raycastCall, nameof(Raycast));
			return code;
		}
	}

	private static void Redirect(CodeInstruction instruction, string method)
	{
		instruction.opcode = OpCodes.Call;
		instruction.operand = AccessTools.Method(typeof(FanTrapPatches), method);
	}

	private static void SetBuildingHealth(BuildingEntity building, float health)
	{
		var before = building.health;
		building.health = health;
		if (PatchBridge.Impl is { IsHostMode: true } bridge && before > building.health)
		{
			bridge.OnBuildingEntityDamaged(building, before - building.health);
		}
	}

	private static void SetItemCondition(Item item, float condition)
	{
		if (!NonAuthoritativeItemImpactGuard.ShouldSuppress(item))
		{
			item.SetCondition(condition);
		}
	}

	private static void SetItemVelocity(Item item, Vector2 velocity)
	{
		if (NonAuthoritativeItemImpactGuard.ShouldSuppress(item))
		{
			return;
		}

		item.rb.velocity = velocity;
		if (PatchBridge.Impl is { IsHostMode: true })
		{
			PatchBridge.WorldItemSimulation?.ReportWorldItemHit(item);
		}
	}

	private static RaycastHit2D[] Raycast(Vector2 origin, Vector2 direction, float distance, int layerMask, FanTrap fan)
	{
		var hits = Physics2D.RaycastAll(origin, direction, distance, layerMask);
		var offscreen = ReferenceEquals(_offscreenSweep, fan);
		var guest = Guest;
		if (!offscreen && !guest)
		{
			return hits;
		}

		// Follow the native first-hit ordering. A collider still occludes hits
		// behind it when this client cannot apply its effect.
		foreach (var hit in hits)
		{
			if (hit.collider.TryGetComponent<BuildingEntity>(out var building) && building.gameObject != fan.gameObject)
			{
				return guest ? [] : hits;
			}

			if (hit.collider.TryGetComponent<Item>(out var item))
			{
				return offscreen && !ItemWorldSync.IsStandaloneWorldItem(item) ? [] : hits;
			}

			if (WorldGeneration.world.GetBlock(hit.point - hit.normal * 0.5f) > 0)
			{
				return guest ? [] : hits;
			}

			if (Utils.GetBody(hit.collider.gameObject, out _))
			{
				return offscreen ? [] : hits;
			}
		}

		return [];
	}
}
