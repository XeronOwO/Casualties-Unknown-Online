using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.Character;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Native medical (WoundView) focus for a remote player. The game's own
/// health panel is hard-wired to the local body; while
/// <see cref="RemoteMedicalView"/> is open these patches point it at the
/// display-only body copy and block every interactive/native mutation action
/// (nap, limb-use, radial use/wear) so the remote view is strictly read-only.
/// </summary>
internal static class RemoteMedicalPatches
{
	// Fibrillation may amplify the heartbeat beyond the graph. Bound only the sample
	// used for pixel coordinates, leaving both the original signal and body untouched.
	[HarmonyPatch(typeof(ECGVisualizer), "Update")]
	internal static class EcgGraphPatch
	{
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var code = instructions.ToList();
			var sample = AccessTools.Field(typeof(ECGVisualizer), nameof(ECGVisualizer.writeHeight));
			var read = code.Single(op => op.LoadsField(sample));
			code.Insert(code.IndexOf(read) + 1, new CodeInstruction(OpCodes.Call,
				AccessTools.Method(typeof(EcgGraphPatch), nameof(DisplaySample))));
			return code;
		}

		private static float DisplaySample(float value) => float.IsNaN(value) ? 0f : Math.Clamp(value, -1f, 1f);
	}

	[HarmonyPatch(typeof(WoundView), "Update")]
	internal static class RemoteMedicalWoundViewBodyPatch
	{
		private static void Prefix(WoundView __instance)
		{
			if (!RemoteMedicalView.IsOpen || RemoteMedicalView.DisplayBody is not { } display)
			{
				return;
			}

			__instance.body = display;
		}

		private static void Postfix(WoundView __instance)
		{
			if (!RemoteMedicalView.IsOpen)
			{
				// The focus can end while the panel itself stays open (the target
				// left the world). Hand the surfaces back here too, so a local
				// panel never keeps a control this class hid.
				RemoteMedicalLocalControls.Restore();
				return;
			}

			// The nap action is blocked by the TakeANap prefix below; the nap
			// control, the workout list and the HUD main/off-hand switch must not
			// be PRESENTED in a read-only remote view at all (user ruling
			// 2026-09-21) — a disabled control still invites the viewer. The call
			// is idempotent and re-asserted every frame: the native UpdateView
			// keeps writing napbutton.interactable from the display body's
			// canTakeNap.
			RemoteMedicalLocalControls.Hide(__instance);

			// The CPR control rides the same frame: it is the one control this side ADDS to the panel, and it must follow
			// the focus and the patient's arrest rather than a once-opened layout.
			RemoteMedicalLocalControls.CprControl?.Invoke(__instance);
		}
	}

	[HarmonyPatch(typeof(ECGVisualizer), "get_body")]
	internal static class RemoteMedicalEcgBodyPatch
	{
		// Postfix, not Prefix: the native getter's own return value must be
		// replaced AFTER it runs. A Prefix that sets ref __result without
		// returning false is overwritten by the original getter.
		private static void Postfix(ECGVisualizer __instance, ref Body __result)
		{
			if (!RemoteMedicalView.IsOpen || RemoteMedicalView.DisplayBody is not { } display)
			{
				return;
			}

			// The consciousness overlay's ECG belongs to the viewer's own body
			// even while a remote WoundView is open; keep it on the local body.
			var camera = PlayerCamera.main;
			if (camera != null // Unity object — ==
				&& camera.consciousnessECG != null // Unity object — ==
				&& ReferenceEquals(camera.consciousnessECG, __instance))
			{
				return;
			}

			// The native ECG waveform is hard-wired to PlayerCamera.main.body
			// (ECGVisualizer.cs:10-16). While a remote medical view or a
			// remote medical minigame is open, every other ECG visualizer (the
			// WoundView readout and the manual-defibrillator minigame) must
			// draw the display body, not the viewer's own heart. The earlier
			// WoundView.child-of check missed the panel/minigame layout and
			// left the viewer's own ECG on the remote panel.
			__result = display;
		}
	}

	/// <summary>
	/// The game's heartbeat sound. <c>Body.HandleCirculation</c> plays one of the three <c>heartthump*</c>
	/// clips through the STRING <c>Sound.Play</c> overload whenever the local WoundView is open or the body
	/// is critically dying, and the clip is chosen from the LOCAL body's critical state (Body.cs:907-924).
	/// While a remote medical focus is open every such call belongs to a body the panel is not sounding: the
	/// viewer's own body, or a host-simulated clone (already refused by the host vitals pass, and when that
	/// clone is the displayed player it would only duplicate the panel's own alarm). This prefix refuses
	/// them; <see cref="RemoteMedicalHeartbeat"/> plays the DISPLAYED body's alarm through the AudioClip
	/// overload, which this prefix deliberately does not bind.
	/// </summary>
	[HarmonyPatch(typeof(Sound), "Play",
		[typeof(string), typeof(Vector2), typeof(bool), typeof(bool), typeof(Transform),
			typeof(float), typeof(float), typeof(bool), typeof(bool)])]
	internal static class RemoteMedicalNativeHeartbeatPatch
	{
		private static bool Prefix(string clip)
		{
			if (!RemoteMedicalView.IsOpen || !RemoteMedicalHeartbeat.IsNativeHeartbeatClip(clip))
			{
				return true;
			}

			PatchBridge.Impl?.ReportRemoteMedicalHeartbeatSuppressed(clip);
			return false;
		}
	}

	/// <summary>
	/// The game's own save reads the identity header and assumes it describes the LOCAL character:
	/// <c>SaveSystem.SaveGame</c> copies <c>cInfo[0..3]</c> into the save's
	/// <c>cHeight</c>/<c>cAge</c>/<c>cId</c>/<c>cVer</c> (<c>SaveSystem.cs:172-175</c>). While a remote
	/// medical focus holds that header it describes the VIEWED player, so the save would persist one
	/// character's identity as another's. The capture window shows the viewer's own values for the
	/// duration of the native call and re-asserts the focus's display afterwards
	/// (<see cref="RemoteMedicalHeader.EnterOwnIdentityCapture"/>); a save that throws leaves the
	/// window open, and the next frame's refresh re-borrows the panel — self-healing, never a stuck
	/// header.
	/// </summary>
	[HarmonyPatch(typeof(SaveSystem), "SaveGame")]
	internal static class RemoteMedicalNativeSaveIdentityPatch
	{
		private static void Prefix(out IDisposable? __state) =>
			__state = RemoteMedicalHeader.EnterOwnIdentityCapture();

		private static void Postfix(IDisposable? __state) => __state?.Dispose();
	}

	[HarmonyPatch(typeof(MoodleManager), "UpdateMoodles")]
	internal static class RemoteMedicalMoodleBodyPatch
	{
		private static void Prefix(MoodleManager __instance, out Body? __state)
		{
			__state = null;
			if (!RemoteMedicalView.IsOpen || RemoteMedicalView.DisplayBody is not { } display)
			{
				return;
			}

			var traverse = Traverse.Create(__instance);
			__state = traverse.Field("body").GetValue<Body>();
			traverse.Field("body").SetValue(display);
		}

		private static void Postfix(MoodleManager __instance, Body? __state)
		{
			if (__state == null)
			{
				return;
			}

			Traverse.Create(__instance).Field("body").SetValue(__state);
		}
	}

	[HarmonyPatch(typeof(WoundView), "TakeANap")]
	internal static class RemoteMedicalWoundViewNoNapPatch
	{
		private static bool Prefix() => !RemoteMedicalView.IsOpen;
	}

	[HarmonyPatch(typeof(PlayerCamera), "SwitchHands")]
	internal static class RemoteMedicalBlockHandSwitchPatch
	{
		// The HUD main/off-hand switch is a local-only action surface: in a remote
		// medical focus it is hidden (RemoteMedicalLocalControls) and both of its
		// entry points are blocked. This is the HUD control's own method; the
		// keyboard path lands in Body.SwitchHands, whose patch must report nothing
		// for a swap that never ran (BodyItemPatches.SwitchHandsPatch).
		private static bool Prefix() => !RemoteMedicalView.IsOpen;
	}

	[HarmonyPatch(typeof(WoundViewLimb), "OnPointerEnter")]
	internal static class RemoteMedicalWoundViewLimbHoverPatch
	{
		private static bool Prefix(WoundViewLimb __instance)
		{
			if (!RemoteMedicalView.IsOpen)
			{
				return true;
			}

			if (RemoteMedicalView.DisplayBody is { } display
				&& display.limbs.Length > __instance.limb
				&& display.limbs[__instance.limb] != null // Unity object — ==
				&& !display.limbs[__instance.limb].dismembered)
			{
				__instance.woundview.limbLookingAt = __instance.limb;
				__instance.woundview.limbImageFlash[__instance.limb] = 1f;
			}

			return false;
		}
	}

	[HarmonyPatch(typeof(PlayerCamera), "TryPerformRadialAction")]
	internal static class RemoteMedicalBlockRadialActionPatch
	{
		private static bool Prefix(ref bool __result)
		{
			if (RemoteMedicalView.IsOpen)
			{
				__result = false;
				return false;
			}

			return true;
		}
	}

	[HarmonyPatch(typeof(PlayerCamera), "WoundSpecialAction")]
	internal static class RemoteMedicalBlockWoundSpecialActionPatch
	{
		private static bool Prefix(PlayerCamera __instance)
		{
			if (!RemoteMedicalView.IsOpen)
			{
				return true;
			}

			// The allowed remote special actions: tourniquet removal, shrapnel
			// removal, splint removal and dislocation fix. They are routed
			// through the host-authoritative medical operation session and
			// started on the display body; every other special stays read-only.
			if (__instance.selectedLimb != null // Unity object — ==
				&& PatchBridge.Impl?.TryStartRemoteWoundSpecial(__instance.selectedLimb) == true)
			{
				return false;
			}

			return false;
		}
	}

	[HarmonyPatch(typeof(PlayerCamera), "ApplyWoundItem")]
	internal static class RemoteMedicalBlockApplyWoundItemPatch
	{
		private static bool Prefix() => !RemoteMedicalView.IsOpen;
	}

	[HarmonyPatch(typeof(PlayerCamera), "TryPerformSpecialUIAction")]
	internal static class RemoteMedicalBlockSpecialActionPatch
	{
		private static bool Prefix(PlayerCamera __instance, RaycastResult hit, ref bool __result)
		{
			if (!RemoteMedicalView.IsOpen)
			{
				return true;
			}

			// The one allowed remote-medical treatment gesture: the acting
			// player drops a local medical item onto the displayed body's limb.
			// It is routed through the host-authoritative heal/use request path;
			// the native display-only body is never mutated.
			var woundView = __instance.woundView != null // Unity object — ==
				? __instance.woundView.GetComponent<WoundView>()
				: null; // Unity object — ==
			if (hit.gameObject.GetComponent<WoundViewLimb>() != null // Unity object — ==
				&& __instance.dragItem != null // Unity object — ==
				&& PatchBridge.Impl?.TryHandleRemoteMedicalLimbUse(
					__instance.dragItem,
					woundView != null ? woundView.limbLookingAt : -1) == true)
			{
				__result = true;
				return false;
			}

			// Every other native special/limb action stays read-only while the
			// remote focus is open.
			__result = false;
			return false;
		}
	}

	[HarmonyPatch(typeof(PlayerCamera), "ToggleWoundView")]
	internal static class RemoteMedicalToggleWoundViewCleanupPatch
	{
		private static void Postfix(PlayerCamera __instance)
		{
			if (!RemoteMedicalView.IsOpen)
			{
				return;
			}

			if (__instance.woundView == null || !__instance.woundView.activeSelf) // Unity object — ==
			{
				RemoteMedicalView.Close();
			}
		}
	}

	[HarmonyPatch(typeof(MinigameBase), "EndMinigame")]
	internal static class RemoteMedicalSyringeEndPatch
	{
		private static void Postfix()
		{
			RemoteOtherUseSessions.CompleteActiveUse();
			RemoteMedicalOperationHandler.CompleteActiveShrapnelUse();
			RemoteMedicalOperationHandler.CompleteActiveSyringeUse();
		}
	}

	/// <summary>
	/// The native on-screen speech line (`PlayerCamera.charTalkText`) is enabled while the wound view or
	/// the trade menu is open, and its text is copied from the LOCAL body's talker
	/// (`PlayerCamera.HandleOnscreenCharacterTalkText`). While a REMOTE medical focus is open that shows
	/// the VIEWER's own line on the panel of the player being viewed; re-point it at the displayed
	/// player's replayed bubble (the world clone `SpeechSync` writes), and clear it when that player is
	/// silent. When the focus ends the next frame restores the LOCAL body's line, because the native
	/// method only fades a silent local line and never clears the text — without the restore the peer's
	/// last line would sit on the viewer's next local panel or trade menu.
	/// </summary>
	[HarmonyPatch(typeof(PlayerCamera), "HandleOnscreenCharacterTalkText")]
	internal static class RemoteMedicalTalkTextPatch
	{
		private static ulong _targetSteamId;
		private static Body? _worldCloneBody;

		private static void Postfix(PlayerCamera __instance)
		{
			if (__instance.charTalkText == null) // Unity object — ==
			{
				return;
			}

			if (RemoteMedicalTalkTextState.ShouldRestoreLocalLine(RemoteMedicalView.IsOpen))
			{
				RestoreLocalLine(__instance);
				return;
			}

			if (!RemoteMedicalView.IsOpen)
			{
				return;
			}

			var body = WorldCloneBody(RemoteMedicalView.TargetSteamId);
			var talker = body == null ? null : body.talker; // Unity object — ==
			var bubble = talker == null ? null : talker.text; // Unity object — ==
			if (bubble == null) // Unity object — ==
			{
				__instance.charTalkText.text = "";
				return;
			}

			__instance.charTalkText.text = bubble.text;
			__instance.charTalkText.color = bubble.color;
		}

		/// <summary>The LOCAL line the native method would have left: the local body's own bubble text, empty when it is silent.</summary>
		private static void RestoreLocalLine(PlayerCamera camera)
		{
			var talker = camera.body == null ? null : camera.body.talker; // Unity object — ==
			var bubble = talker == null ? null : talker.text; // Unity object — ==
			camera.charTalkText.text = bubble == null ? "" : bubble.text; // Unity object — ==
		}

		/// <summary>
		/// The displayed player's own body: the world clone `SpeechSync` writes the replayed line into (the
		/// `MedicalDisplay_` copy is inactive and never receives the replay). The lookup is cached per
		/// target; a clone destroyed and recreated (a re-entry) is caught by the Unity null check and found
		/// again, so the frame path does not run <c>GameObject.Find</c> while a body is cached.
		/// </summary>
		private static Body? WorldCloneBody(ulong steamId)
		{
			if (_targetSteamId == steamId && _worldCloneBody != null) // Unity object — ==
			{
				return _worldCloneBody;
			}

			_targetSteamId = steamId;
			var clone = GameObject.Find($"Character_{steamId:X}");
			_worldCloneBody = clone == null ? null : clone.GetComponentInChildren<Body>(); // Unity object — ==
			return _worldCloneBody;
		}
	}

	/// <summary>
	/// The subtitle's ownership state, Unity-free so the takeover/restore rule is unit-testable: the first
	/// frame of a remote focus marks the label as taken over, and the first frame after the focus ends
	/// asks the patch to write the local line back. A second closed frame asks for nothing.
	/// </summary>
	internal static class RemoteMedicalTalkTextState
	{
		private static bool _tookOver;

		internal static bool ShouldRestoreLocalLine(bool remoteOpen)
		{
			if (remoteOpen)
			{
				_tookOver = true;
				return false;
			}

			if (!_tookOver)
			{
				return false;
			}

			_tookOver = false;
			return true;
		}
	}
}
