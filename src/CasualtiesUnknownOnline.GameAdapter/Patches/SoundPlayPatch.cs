using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Three duties on the string <c>Sound.Play</c> overload:
/// Preserve music priority for the elder victory cue, plus the two capture paths below.
/// 1. Spawn landing sound (WorldGeneration.cs:3673, the "lifePodHit" impact —
/// played at the very end of generation, right before the start gate freezes
/// the world). The AudioSource itself is unaffected by timeScale (Sound.cs
/// uses PlayOneShot), but the sound rolls into the frozen wait — the user
/// heard it as a slowed, lowered groan. Defer it: the gate release plays it,
/// together with everyone else's release.
/// 2. Character action-sound capture: inside the Body.Attack / ThrowItem /
/// TryExertSound / FootStep / PantSound.Update / PantSound.TryGrowl /
/// LockpingMinigame.Update / local item use / Body.HandleVisuals /
/// PlayerCamera.ApplyWoundItem / FluidManager.DrinkLiquid / Body.CombineLiquids /
/// local body coroutine call-identity scopes, report the exact clip for shared
/// sounds. Personal hit confirmation stays local. The innermost
/// DamageBlockOrigin scope excludes block hits. RemoteApply excludes replay. The
/// patch is a thin adapter, the classification is the pure
/// CharacterSoundPolicy.
/// The string overload internally calls the AudioClip overload, so after a
/// successful string report the AudioClip patch must skip the same physical
/// call (SoundCaptureContext flag, cleared in the postfix).
/// 3. Host-clone vitals suppression: inside <see cref="HostVitalsPass"/> a
/// clone's native stages play the OWNER's sounds on the host's machine; the
/// prefix refuses them there (before the play and before the capture).
/// </summary>
[HarmonyPatch(typeof(Sound), "Play",
	[typeof(string), typeof(Vector2), typeof(bool), typeof(bool), typeof(Transform),
		typeof(float), typeof(float), typeof(bool), typeof(bool)])]
internal static class SoundPlayPatch
{
	private static bool Prefix(string clip, Vector2 pos, bool twoDimensional, Transform follow, float volume)
	{
		// The host's simulated clone of a remote player runs the game's own vital stages; their
		// heart thump, growl, speech and vomit warnings are the OWNER's sounds, not the host's.
		// Refuse before the play and before the character-sound capture: a capture here would even
		// report another player's sound as the host's own event.
		if (HostVitalsPass.IsActive)
		{
			return false;
		}

		// A spectator watches: the LOCAL body's player-state presentation is off, and that family is the biggest half
		// of it (footsteps, swings, pain, the local vital-crisis heartbeat all come through this call). The ruling of
		// 2026-10-24 keeps the world audible, so a REPLAYED sound from another member passes: those arrive inside the
		// RemoteApply scope, and they are the observed players' own footsteps, speech and action noises - the watcher
		// is looking at them. The one other exception is the crisis sound THIS client plays on the watched body's
		// behalf, which opens the gate's depth window around its own play.
		if (SpectatorPresentationGate.IsActive
			&& !SpectatorPresentationGate.AllowsWatchedSound
			&& !CallContext.IsWithin(CallContext.Origin.RemoteApply))
		{
			return false;
		}

		if (SpectatorPresentationGate.IsActive)
		{
			SpectatorPresentationGate.NoteWorldSound();
		}

		// In a live session the spawn landing sound is deferred until the
		// start-gate release: it plays at the very end of generation, before
		// the gate freezes — WaitingForReady is not yet true there, so the
		// session-wide check is the reliable window (solo play is untouched).
		if (clip == "lifePodHit" && PatchBridge.Impl is { IsSessionActive: true, IsReplayingLifePodSound: false })
		{
			PatchBridge.Impl?.DeferLifePodSound();
			return false; // deferred until the start gate releases
		}

		if (!CallContext.IsWithin(CallContext.Origin.RemoteApply) || IsOwnerPairSound(clip))
		{
			var origin = CallContext.Current switch
			{
				CallContext.Origin.CharacterAttack => CharacterSoundPolicy.Origin.Attack,
				CallContext.Origin.CharacterThrow => CharacterSoundPolicy.Origin.Throw,
				CallContext.Origin.CharacterItemPlacement => CharacterSoundPolicy.Origin.ItemPlacement,
				CallContext.Origin.CharacterExert => CharacterSoundPolicy.Origin.Exert,
				CallContext.Origin.CharacterFootstep => CharacterSoundPolicy.Origin.Footstep,
				CallContext.Origin.CharacterLandingImpact => CharacterSoundPolicy.Origin.LandingImpact,
				CallContext.Origin.CharacterVocalization => CharacterSoundPolicy.Origin.Yawn,
				CallContext.Origin.CharacterGrowl => CharacterSoundPolicy.Origin.Growl,
				CallContext.Origin.CharacterLockpickPain => CharacterSoundPolicy.Origin.LockpickPain,
				CallContext.Origin.CharacterItemUse => CharacterSoundPolicy.Origin.ItemUse,
				// The hand-feed scope wraps the eater's own use of the giver's item (NativeSolidFoodEat): it is
				// entered INSIDE CharacterItemUse, so it is the innermost origin and the eat clip would otherwise
				// classify as None — the giver heard only the meal-end burp (2026-11-07).
				CallContext.Origin.HandFeed => CharacterSoundPolicy.Origin.ItemUse,
				// The game's own eat runs under the replacement-creation scope (read 2026-11-07: the hand-fed pancake's
				// eatFlesh played with origin=ItemReplacementCreation and was dropped as None, so the giver never heard it).
				CallContext.Origin.ItemReplacementCreation => CharacterSoundPolicy.Origin.ItemUse,
				CallContext.Origin.CharacterBurp => CharacterSoundPolicy.Origin.Burp,
				CallContext.Origin.CharacterMedicalUse => CharacterSoundPolicy.Origin.Medical,
				CallContext.Origin.CharacterWorldDrink => CharacterSoundPolicy.Origin.WorldDrink,
				CallContext.Origin.CharacterInventoryGesture => CharacterSoundPolicy.Origin.InventoryGesture,
				CallContext.Origin.RemoteIntentApply => CharacterSoundPolicy.Origin.InventoryGesture,
				CallContext.Origin.CharacterBodySound => CharacterSoundPolicy.Origin.BodySound,
				CallContext.Origin.InternalReorder => CharacterSoundPolicy.Origin.InventoryGesture,
				CallContext.Origin.Craft => CharacterSoundPolicy.Origin.InventoryGesture,
				_ => CharacterSoundPolicy.Origin.None,
			};
			if (CharacterSoundPolicy.Classify(origin, clip) is { } kind)
			{
				PatchBridge.Impl?.OnCharacterSound(kind, clip, pos, volume, follow != null, twoDimensional, 0f);
				SoundCaptureContext.SetSkipAudioClipCapture();
			}
		}

		return true;
	}

	// The receiving body plays the original cue when it commits the pair. A sound replay
	// enters RemoteApply alone, and nested placement and reorder sounds keep their own scope.
	internal static bool IsOwnerPairSound(string clip) =>
		CallContext.Current == CallContext.Origin.RemoteIntentApply && clip is "waterpour" or "combine" or "batteryinsert";

	private static void Postfix(string clip, AudioSource? __result)
	{
		SoundCaptureContext.ClearSkipAudioClipCapture();
		// The elder's victory cue bypasses MusicManager.
		if (clip == "music/thornbackDefeat" && __result != null)
		{
			EncounterMusicPatches.Prioritize(__result);
		}
	}
}
