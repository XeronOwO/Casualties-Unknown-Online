using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesCraft;

/// <summary>Lock input only for the local patient. Both views use the table pose while it is occupied.</summary>
internal sealed class SurgeryPose
{
	private readonly Body _body;
	private readonly Vector3 _point;
	private readonly bool _input;
	private readonly bool _movement;
	private readonly bool _simulated;
	private readonly bool _collider;
	private readonly bool _arms;
	private readonly bool _torso;
	private static Body? _patient;

	internal SurgeryPose(Body body, OperatingTable table)
	{
		_body = body;
		_point = table.PatientPosition;
		var camera = PlayerCamera.main;
		_input = camera.blockItemUsage;
		_movement = body.forceNoMovement;
		_simulated = body.rb.simulated;
		_collider = body.col.enabled;
		_arms = body.armsAnimator.enabled;
		_torso = body.bodyAnimator.enabled;
		camera.dragItem = null;
		if (camera.craftingPanel != null && camera.craftingPanel.activeSelf)
		{
			camera.OpenCraftScreen();
		}
		if (camera.woundView != null && camera.woundView.activeSelf)
		{
			camera.ToggleWoundView(false);
		}
		LieDown(body, table);
		_patient = body;
		Hold();
	}

	internal static void LieDown(Body body, OperatingTable table)
	{
		if (body.isRight == table.State.Right)
		{
			body.SwitchDir();
		}
		body.transform.position = table.PatientPosition;
		body.bodyAnimator.Play("ExperimentLayDown", 0, 0.999f);
		body.armsAnimator.Play("ArmsLayDown", 0, 0.999f);
		body.bodyAnimator.Update(0.001f);
		body.armsAnimator.Update(0.001f);
		foreach (var limb in body.limbs)
		{
			if (limb == null || limb.animLimb == null)
			{
				continue;
			}
			var source = limb.animLimb.transform;
			limb.transform.localPosition = (Vector2)body.bodyAnimator.transform.InverseTransformPoint(source.position) * body.heightMultiplier;
			limb.transform.eulerAngles = new Vector3(0, 0, source.eulerAngles.z * (body.isRight ? 1 : -1));
		}
	}

	internal static bool Bound(Body body) => _patient != null && body == _patient;

	internal void Hold()
	{
		var body = _body;
		PlayerCamera.main.blockItemUsage = true;
		body.forceNoMovement = true;
		body.standing = true;
		body.grounded = true;
		body.crouching = false;
		body.crouchAmount = 0;
		body.armsAnimator.enabled = false;
		body.bodyAnimator.enabled = false;
		body.rb.simulated = false;
		body.col.enabled = false;
		body.transform.position = _point;
		foreach (var limb in body.limbs)
		{
			if (limb != null && limb.rb != null && limb.rb.simulated)
			{
				limb.rb.simulated = false;
			}
		}
	}

	internal void Release()
	{
		_patient = null;
		if (PlayerCamera.main != null && PlayerCamera.main.body == _body)
		{
			PlayerCamera.main.blockItemUsage = _input;
		}
		if (_body == null)
		{
			return;
		}
		_body.forceNoMovement = _movement;
		_body.bodyAnimator.enabled = _torso;
		_body.armsAnimator.enabled = _arms;
		_body.col.enabled = _collider;
		_body.rb.simulated = _simulated;
		if (_body.alive && _body.conscious)
		{
			_body.Stand(force: true);
		}
		else
		{
			_body.Ragdoll();
		}
	}

	[HarmonyPatch]
	private static class HoldPatient
	{
		private static IEnumerable<MethodBase> TargetMethods()
		{
			foreach (var name in new[] { nameof(Body.UseItem), nameof(Body.UseItemInHand),
				nameof(Body.Ragdoll), nameof(Body.Stand) })
			{
				yield return AccessTools.Method(typeof(Body), name);
			}
		}

		private static bool Prefix(Body __instance) => !Bound(__instance);
	}

	[HarmonyPatch(typeof(Body), "HandleVisuals")]
	private static class TableVisuals
	{
		private static bool Prefix(Body __instance)
		{
			if (Bound(__instance))
			{
				return false;
			}
			if (GameBindings.Active is { Game: { } game } mod && mod.Context.Session.SessionActive)
			{
				foreach (var table in game.Tables)
				{
					if (table != null && table.ShowPatient(mod, __instance))
					{
						return false;
					}
				}
			}
			return true;
		}
	}

	[HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.HandleInput))]
	private static class InventoryBinding
	{
		// Native input checks woundview before forceNoMovement, but reaches
		// toggleinventory only after that early return. Leave locomotion locked.
		private static void Postfix(PlayerCamera __instance, bool __runOriginal)
		{
			if (__runOriginal && Bound(__instance.body) && __instance.body.forceNoMovement
				&& !PauseHandler.paused && !(ConsoleScript.instance && ConsoleScript.instance.active)
				&& !__instance.itemCustomizer.activeSelf && !__instance.craftingPanel.activeSelf
				&& !__instance.tradeMenu.activeSelf && !MinigameBase.main.currentMinigame
				&& Input.GetKeyDown(KeyBinds.GetBind("toggleinventory")))
			{
				__instance.radialOpen = !__instance.radialOpen;
			}
		}
	}

	[HarmonyPatch]
	private static class HoldControls
	{
		private static IEnumerable<MethodBase> TargetMethods()
		{
			foreach (var name in new[] { "TryPickupFromWorld", nameof(PlayerCamera.OpenCraftScreen) })
			{
				yield return AccessTools.Method(typeof(PlayerCamera), name);
			}
		}

		private static bool Prefix(PlayerCamera __instance) => !Bound(__instance.body);
	}
}
