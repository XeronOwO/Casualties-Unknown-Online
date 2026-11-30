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
/// The host runs its item branch for nearby members outside its own view. A
/// guest keeps the same hit ordering and local-body branch while shared item
/// condition and motion come from the host.
/// </summary>
internal static class FanTrapItemPatches
{
	private const float SweepReach = 6.5f;
	private static readonly Lazy<Action<FanTrap>> Render = new(() => AccessTools.MethodDelegate<Action<FanTrap>>(
		AccessTools.Method(typeof(FanTrap), "OnWillRenderObject")));
	private static FanTrap? _offscreenSweep;

	[HarmonyPatch(typeof(FanTrap), "Update")]
	internal static class UpdatePatch
	{
		private static readonly AccessTools.FieldRef<FanTrap, SpriteRenderer> Sprite = AccessTools.FieldRefAccess<FanTrap, SpriteRenderer>("spr");
		private static readonly AccessTools.FieldRef<FanTrap, float> SpeedMultiplier = AccessTools.FieldRefAccess<FanTrap, float>("speedMult");
		private static readonly AccessTools.FieldRef<FanTrap, bool[]> Front = AccessTools.FieldRefAccess<FanTrap, bool[]>("front");
		private static readonly AccessTools.FieldRef<FanTrap, float> Phase = AccessTools.FieldRefAccess<FanTrap, float>("fanProgress");

		private static void Postfix(FanTrap __instance)
		{
			if (PatchBridge.Impl is not { IsHostMode: true, IsWaitingForReady: false }
				|| PatchBridge.Fan is not { } fan || Time.deltaTime <= 0f || SpeedMultiplier(__instance) <= 0f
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

			var camera = Camera.main;
			if (camera == null) // Unity object — ==
			{
				return;
			}

			var extent = new Vector2(camera.orthographicSize * camera.aspect, camera.orthographicSize) + Vector2.one * SweepReach;
			if (!fan.HasRemoteViewer(__instance.transform.position, extent))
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

	[HarmonyPatch(typeof(FanTrap), "OnWillRenderObject")]
	internal static class RenderPatch
	{
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var code = instructions.ToList();
			var condition = AccessTools.Method(typeof(Item), nameof(Item.SetCondition));
			var itemBody = AccessTools.Field(typeof(Item), nameof(Item.rb));
			var velocity = AccessTools.PropertySetter(typeof(Rigidbody2D), nameof(Rigidbody2D.velocity));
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
			Redirect(code.Single(instruction => instruction.Calls(raycast)), nameof(Raycast));
			return code;
		}
	}

	private static void Redirect(CodeInstruction instruction, string method)
	{
		instruction.opcode = OpCodes.Call;
		instruction.operand = AccessTools.Method(typeof(FanTrapItemPatches), method);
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
			PatchBridge.Fan?.ReportWorldItemHit(item);
		}
	}

	private static RaycastHit2D[] Raycast(Vector2 origin, Vector2 direction, float distance, int layerMask)
	{
		var hits = Physics2D.RaycastAll(origin, direction, distance, layerMask);
		if (_offscreenSweep == null) // Unity object — ==
		{
			return hits;
		}

		foreach (var hit in hits)
		{
			if (hit.collider.TryGetComponent<BuildingEntity>(out var building) && building.gameObject != _offscreenSweep.gameObject)
			{
				break;
			}

			if (hit.collider.TryGetComponent<Item>(out var item))
			{
				if (ItemWorldSync.IsStandaloneWorldItem(item))
				{
					return hits; // native processing first reaches this item, then stops
				}

				break;
			}

			if (WorldGeneration.world.GetBlock(hit.point - hit.normal * 0.5f) > 0
				|| Utils.GetBody(hit.collider.gameObject, out _))
			{
				break;
			}
		}

		return [];
	}
}
