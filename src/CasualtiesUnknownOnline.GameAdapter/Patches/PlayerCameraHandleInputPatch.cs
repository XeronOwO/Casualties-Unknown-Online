using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.World;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// During the start gate or while the CUO Online UI modal window is open, the game's native
///    <c>PlayerCamera.HandleInput</c> must not process keyboard input — most
///    importantly the pause/ESC key would otherwise toggle the pause menu behind
///    the Online UI. The modal is left active for one frame after an ESC-closing
///    CUO surface closes (see <c>CuoEscCloseSuppression</c>), so even when OnGUI
///    is observed before Update the same ESC cannot reach the game's pause path.
/// The ragdoll-key input branch (PlayerCamera.cs:958-961) is the only
///    <c>Body.Ragdoll</c> call in HandleInput that belongs to a player-triggered
///    collapse. The prefix records the local body's standing flag; the postfix
///    observes the standing → collapsing transition and reports the one-shot
///    presentation event for the peers' clones. External ragdoll sources (traps,
///    enemy attacks, cross-player push, timed medicine) are deliberately not
///    reported here — those ride their own dedicated event/state chains.
/// </summary>
[HarmonyPatch(typeof(PlayerCamera), "HandleInput")]
internal static class PlayerCameraHandleInputPatch
{
	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		var code = PlayerCameraAutoTimeScaleSetPatch.MarkSpeedControls(instructions, expectedCalls: 5).ToList();
		var binding = AccessTools.Method(typeof(KeyBinds), nameof(KeyBinds.GetBind));
		var down = AccessTools.Method(typeof(Input), nameof(Input.GetKeyDown), [typeof(KeyCode)]);
		var index = code.FindIndex(op => op.opcode == OpCodes.Ldstr && Equals(op.operand, "craft"));
		if (index < 0 || index + 2 >= code.Count || !code[index + 1].Calls(binding) || !code[index + 2].Calls(down))
		{
			throw new InvalidOperationException("The native craft key check changed.");
		}

		// Leave the native input read intact. Only filter its result at the craft call site.
		code.Insert(index + 3, new CodeInstruction(OpCodes.Call,
			AccessTools.Method(typeof(PlayerCameraHandleInputPatch), nameof(AllowCraft))));
		return code;
	}

	private static bool AllowCraft(bool pressed) =>
		pressed && !(KeyBinds.GetBind("craft") == KeyCode.C && Input.GetKey(KeyCode.F3)
			&& PatchBridge.Impl is { IsSessionActive: true } && WorldCommandView.IsDebugKeyAvailable());

	private sealed class RagdollObservation
	{
		internal Body? Body;
		internal bool WasStanding;
	}

	private static bool Prefix(PlayerCamera __instance, out RagdollObservation __state)
	{
		var body = __instance.body; // Unity object — ==
		if (SpectatorPresentationGate.IsActive || PatchBridge.Impl is { IsWaitingForReady: true }
			|| PatchBridge.SessionSurface is { IsOnlineUiModalOpen: true })
		{
			// Skipping HandleInput also skips its direction reset. Body keeps applying the last
			// direction in physics even if the player released the key inside the window.
			if (body != null)
			{
				body.moveDir = Vector2.zero;
			}

			__state = null!;
			return false;
		}

		__state = new RagdollObservation
		{
			Body = body,
			WasStanding = body != null && body.standing,
		};
		return true;
	}

	private static void Postfix(PlayerCamera __instance, RagdollObservation __state)
	{
		if (__state == null)
		{
			return;
		}

		var body = __state.Body;
		if (body == null || !__state.WasStanding || body.standing) // Unity object — ==
		{
			return;
		}

		PatchBridge.Impl?.OnCharacterRagdoll((Vector2)body.transform.position);
	}
}
