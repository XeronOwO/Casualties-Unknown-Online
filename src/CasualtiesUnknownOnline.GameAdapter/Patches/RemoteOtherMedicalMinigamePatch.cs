using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Native minigame patches for the Stage 3 remote-medical actions. They do not
/// block the native minigame presentation; they only report semantic events to
/// the host-authoritative <see cref="RemoteOtherMedicalOperationHandler"/>.
/// </summary>
internal static class RemoteOtherMedicalMinigamePatch
{
	internal static void Reset()
	{
		AmputationPhysicsUpdatePatch.LastCut = -1f;
		AedUpdatePatch.LastState = -1;
	}

	[HarmonyPatch(typeof(ProsthesisRepairMinigame), nameof(ProsthesisRepairMinigame.Update))]
	internal static class ProstheticRepairUpdatePatch
	{
		private static readonly AccessTools.FieldRef<ProsthesisRepairMinigame, List<RectTransform>> Patches =
			AccessTools.FieldRefAccess<ProsthesisRepairMinigame, List<RectTransform>>("patches");
		private static readonly AccessTools.FieldRef<ProsthesisRepairMinigame, Limb> Limb =
			AccessTools.FieldRefAccess<ProsthesisRepairMinigame, Limb>("limb");

		private readonly record struct RepairStep(RemoteOtherUseSession Session, int PatchCount, float Condition, bool RepairBone);

		private static bool Prefix(ProsthesisRepairMinigame __instance, out RepairStep? __state)
		{
			__state = null;
			if (RemoteOtherUseSessions.RepairSession(__instance) is not { } session)
			{
				return true;
			}

			if (session.OperationId == 0 || session.RepairPatchAcknowledged < session.RepairPatchSent)
			{
				return false;
			}

			if (session.Item == null) // Unity object — ==
			{
				return true;
			}

			session.UpdatingRepair = true;
			__state = new(session, Patches(__instance).Count, session.Item.condition, Limb(__instance).broken);
			return true;
		}

		private static void Postfix(ProsthesisRepairMinigame __instance, RepairStep? __state)
		{
			if (__state is not { } step)
			{
				return;
			}

			var remaining = Patches(__instance).Count;
			var patched = remaining < step.PatchCount;
			if (patched && step.Session.Item != null) // Unity object — !=
			{
				// Keep the real item alive until the host commits its cost.
				step.Session.Item.condition = step.Condition;
			}

			RemoteOtherUseSessions.FinishRepairUpdate(step.Session, patched, step.RepairBone);
			var game = MinigameBase.main;
			if (patched && remaining == 0 && game != null && game.currentMinigame == __instance) // Unity object — !=
			{
				game.EndMinigame();
			}
		}
	}

	[HarmonyPatch(typeof(DislocationMinigame), "CheckForHit")]
	internal static class DislocationCheckForHitPatch
	{
		private static void Prefix(DislocationMinigame __instance, List<RaycastResult> uiCasts)
		{
			if (!RemoteOtherUseSessions.IsActiveDislocation(__instance))
			{
				return;
			}

			var limb = Traverse.Create(__instance).Field("limb").GetValue<Limb>();
			if (limb == null)
			{
				return;
			}

			if (limb.body.averagePain > 75f
				|| !Minigame.game.handClicking
				|| Minigame.game.handVelocity.magnitude < 4f)
			{
				return;
			}

			var bone = Traverse.Create(__instance).Field("bone").GetValue<RectTransform>();
			if (bone == null)
			{
				return;
			}

			foreach (var raycastResult in uiCasts)
			{
				if (raycastResult.gameObject == bone.gameObject)
				{
					RemoteOtherUseSessions.ReportDislocationHit(__instance.hasWrench);
					break;
				}
			}
		}
	}

	[HarmonyPatch(typeof(AmputationMinigame), "PhysicsUpdate")]
	internal static class AmputationPhysicsUpdatePatch
	{
		internal static float LastCut = -1f;

		private static void Prefix(AmputationMinigame __instance)
		{
			if (RemoteOtherUseSessions.IsActiveAmputation(__instance) && LastCut < 0f)
			{
				LastCut = __instance.cutProgress;
			}
		}

		private static void Postfix(AmputationMinigame __instance)
		{
			if (!RemoteOtherUseSessions.IsActiveAmputation(__instance) || LastCut < 0f)
			{
				return;
			}

			var delta = __instance.cutProgress - LastCut;
			if (delta > 0.001f)
			{
				RemoteOtherUseSessions.ReportAmputationCut(delta);
				LastCut = __instance.cutProgress;
			}
		}
	}

	[HarmonyPatch(typeof(AEDMinigame), "Update")]
	internal static class AedUpdatePatch
	{
		internal static int LastState = -1;

		private static void Postfix(AEDMinigame __instance)
		{
			if (!RemoteOtherUseSessions.IsActiveAed(__instance))
			{
				return;
			}

			var state = Traverse.Create(__instance).Field("state").GetValue<int>();
			if (LastState < 0)
			{
				LastState = state;
				return;
			}

			if (state == 2 && LastState != 2)
			{
				RemoteOtherUseSessions.ReportAedAnalyze();
			}
			else if (state == 4 && LastState != 4)
			{
				RemoteOtherUseSessions.ReportAedShock();
			}

			LastState = state;
		}
	}

	[HarmonyPatch(typeof(Item), "Defibrillate")]
	internal static class ManualDefibShockPatch
	{
		private static void Prefix(Item __instance, Item.DefibInfo info)
		{
			if (!RemoteOtherUseSessions.IsActiveManualDefib()
				|| MinigameBase.main == null // Unity object — ==
				|| MinigameBase.main.currentMinigame is not ManualDefibMinigame manual)
			{
				return;
			}

			var charge = Traverse.Create(manual).Field("currentCharge").GetValue<float>();
			RemoteOtherUseSessions.ReportManualShock(charge);
		}
	}
}
