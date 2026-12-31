using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using UnityApp = UnityEngine.Application;

namespace CasualtiesUnknownOnline.Acceptance;

/// <summary>
/// Use Unity's frame limiter to drive real Update intervals in a background test client.
/// Only the recorder sees simulated focus and, for the slowdown case, an uncapped player.
/// Leave native preferences and desktop input alone.
/// </summary>
public static class ProfilePacingFixture
{
	private static Harmony? _hooks;
	private static int _originalCap;
	private static int _originalSync;
	private static bool Focused { get; set; }
	private static int PlayerCap { get; set; }

	public static string Set(string mode, int fps)
	{
		if (mode == "clear")
		{
			if (_hooks != null)
			{
				UnityApp.targetFrameRate = _originalCap;
				QualitySettings.vSyncCount = _originalSync;
				_hooks.UnpatchSelf();
				_hooks = null;
			}
		}
		else
		{
			if (mode is not ("slow" or "cap" or "background") || fps is < 5 or > 240)
			{
				throw new ArgumentException("Use slow, cap or background with 5 to 240 FPS, or clear.");
			}
			if (_hooks == null)
			{
				_originalCap = UnityApp.targetFrameRate;
				_originalSync = QualitySettings.vSyncCount;
				var settings = AccessTools.TypeByName("CasualtiesUnknownOnline.ProfileSettings");
				var heartbeat = AccessTools.Method(settings, "Heartbeat") ?? throw new MissingMethodException("ProfileSettings.Heartbeat");
				_hooks = new Harmony("CasualtiesUnknownOnline.Acceptance.ProfilePacing");
				_hooks.Patch(heartbeat, transpiler: new HarmonyMethod(typeof(ProfilePacingFixture), nameof(Pacing)));
			}
			Focused = mode != "background";
			PlayerCap = mode == "cap" ? fps : -1;
			QualitySettings.vSyncCount = 0;
			UnityApp.targetFrameRate = fps;
		}
		return "{\"ok\":true,\"target\":" + UnityApp.targetFrameRate + ",\"vsync\":" + QualitySettings.vSyncCount + "}";
	}

	private static IEnumerable<CodeInstruction> Pacing(IEnumerable<CodeInstruction> body)
	{
		var focus = AccessTools.PropertyGetter(typeof(UnityApp), nameof(UnityApp.isFocused));
		var cap = AccessTools.PropertyGetter(typeof(UnityApp), nameof(UnityApp.targetFrameRate));
		foreach (var op in body)
		{
			if (op.Calls(focus) || op.Calls(cap))
			{
				op.opcode = OpCodes.Call;
				op.operand = AccessTools.PropertyGetter(typeof(ProfilePacingFixture), op.Calls(focus) ? nameof(Focused) : nameof(PlayerCap));
			}
			yield return op;
		}
	}
}
