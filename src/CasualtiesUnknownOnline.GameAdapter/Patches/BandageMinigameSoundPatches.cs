using System;
using CasualtiesUnknownOnline.GameAdapter.Character;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Bandage-minigame sound capture. The bandage family's clip is not played by
/// the limb action the treatment enters: that action only STARTS the native
/// <c>BandageMinigame</c>, and the wrap that plays <c>"bandage"</c> (3D, at the
/// carried item — <c>BandageMinigame.cs:112</c>) happens frames later, after
/// <c>PlayerCamera.ApplyWoundItem</c> returned and its capture scope closed.
/// Only the acting client heard it, on BOTH paths: the local limb treatment and
/// the remote one, which CUO drives through this same native minigame
/// (<c>RemoteOtherMedicalOperationHandler</c>).
/// <para>
/// The scope is therefore entered per PHYSICS STEP — the shape the body one-shot
/// coroutines already use for their own delayed clips — and never kept open
/// across frames. It opens only for a plain local action on this client, the
/// same guard every other capture scope in the family carries.
/// </para>
/// </summary>
internal static class BandageMinigameSoundPatches
{
	[HarmonyPatch(typeof(BandageMinigame), "PhysicsUpdate")]
	internal static class PhysicsUpdateSoundPatch
	{
		private readonly record struct Step(IDisposable? Sound, float Before);

		private static void Prefix(BandageMinigame __instance, out Step __state)
		{
			var sound = CaptureScopeGuard.IsLocalAction()
				? CallContext.Enter(CallContext.Origin.CharacterMedicalUse)
				: null;
			__state = new Step(sound, __instance.limb.bandageSlowAmount);
		}

		private static void Postfix(BandageMinigame __instance, Step __state)
		{
			__state.Sound?.Dispose();
			var limb = __instance.limb;
			var gained = limb.bandageSlowAmount - __state.Before;
			if (gained > 0f && PatchBridge.Impl?.IsSessionActive == true
				&& PlayerCamera.main != null && limb.body == PlayerCamera.main.body) // Unity objects — ==
			{
				// A caregiver works on a display body. Those portions already go through medical operations.
				LocalDressingProgress.Set(limb, LocalDressingProgress.Read(limb) + gained);
			}
		}
	}
}
