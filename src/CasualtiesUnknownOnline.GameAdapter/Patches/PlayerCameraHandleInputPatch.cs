using System.Collections.Generic;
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
	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
		PlayerCameraAutoTimeScaleSetPatch.MarkSpeedControls(instructions, expectedCalls: 5);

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
