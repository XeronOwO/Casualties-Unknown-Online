using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using UnityApp = UnityEngine.Application;

namespace CasualtiesUnknownOnline.GameAdapter.Acceptance;

/// <summary>Run the production capture loop against a synthetic tone. Never open an audio device in a test client.</summary>
internal static class VoiceFixture
{
	private const int Rate = 24000;
	private static double _start;
	internal static bool Installed { get; private set; }
	internal static int Opened { get; private set; }
	internal static int Closed { get; private set; }
	internal static bool Fault { get; set; }
	internal static bool Focused { get; set; }
	internal static volatile Meter? Current;
	internal static void Measure() => Current = new Meter();

	// Measure a fixed stretch on the audio thread without compiling any probes during playback.
	internal sealed class Meter
	{
		internal int Blocks;
		internal int Channels;
		internal int Quiet;
		internal float Left;
		internal float Right;
		internal int Warmup;
	}

	private static void Observe(float[] data, int channels)
	{
		var meter = Current;
		if (meter == null || meter.Blocks >= 120 || channels <= 0)
		{
			return;
		}
		var left = 0f;
		var right = 0f;
		for (var i = 0; i < data.Length; i += channels)
		{
			left = Math.Max(left, Math.Abs(data[i]));
			right = Math.Max(right, Math.Abs(data[i + (channels > 1 ? 1 : 0)]));
		}
		var quiet = Math.Max(left, right) < 0.001f;
		if (meter.Warmup == 0 && quiet)
		{
			return;
		}
		if (meter.Warmup++ < 20)
		{
			return;
		}
		if (quiet)
		{
			meter.Quiet++;
		}
		meter.Left = Math.Max(meter.Left, left);
		meter.Right = Math.Max(meter.Right, right);
		meter.Channels = channels;
		meter.Blocks++;
	}

	internal static void Install(Harmony harmony)
	{
		if (Array.IndexOf(Environment.GetCommandLineArgs(), "-cuo-acceptance") < 0)
		{
			return;
		}
		var capture = AccessTools.TypeByName("CasualtiesUnknownOnline.GameAdapter.Voice.VoiceCapture");
		var keys = AccessTools.TypeByName("CasualtiesUnknownOnline.GameAdapter.OnlineUi.NativeKeybinds");
		harmony.Patch(AccessTools.Method(capture, "Open"), prefix: new HarmonyMethod(typeof(VoiceFixture), nameof(Tone)));
		harmony.Patch(AccessTools.Method(capture, "Position"), prefix: new HarmonyMethod(typeof(VoiceFixture), nameof(Position)));
		harmony.Patch(AccessTools.Method(capture, "CloseDevice"), prefix: new HarmonyMethod(typeof(VoiceFixture), nameof(Close)));
		harmony.Patch(AccessTools.Method(keys, "CanRead"), transpiler: new HarmonyMethod(typeof(VoiceFixture), nameof(Focus)));
		var output = AccessTools.TypeByName("CasualtiesUnknownOnline.GameAdapter.Voice.VoiceOutput");
		harmony.Patch(AccessTools.Method(output, "OnAudioFilterRead"), postfix: new HarmonyMethod(typeof(VoiceFixture), nameof(Observe)));
		Installed = true;
	}

	private static bool Tone(ref AudioClip? __result)
	{
		if (Fault)
		{
			__result = null;
			return false;
		}
		var clip = AudioClip.Create("Speech test", Rate, 1, Rate, false);
		var samples = new float[Rate];
		for (var i = 0; i < samples.Length; i++)
		{
			samples[i] = 0.35f * Mathf.Sin(2 * Mathf.PI * 440 * i / Rate);
		}
		if (!clip.SetData(samples, 0))
		{
			throw new InvalidOperationException("Test signal unavailable.");
		}
		_start = Time.realtimeSinceStartupAsDouble;
		Opened++;
		__result = clip;
		return false;
	}

	private static bool Position(ref int __result)
	{
		__result = (int)((Time.realtimeSinceStartupAsDouble - _start) * Rate) % Rate;
		return false;
	}

	private static bool Close()
	{
		Closed++;
		return false;
	}

	private static IEnumerable<CodeInstruction> Focus(IEnumerable<CodeInstruction> code)
	{
		var actual = AccessTools.PropertyGetter(typeof(UnityApp), nameof(UnityApp.isFocused));
		foreach (var op in code)
		{
			if (op.Calls(actual))
			{
				op.opcode = OpCodes.Call;
				op.operand = AccessTools.PropertyGetter(typeof(VoiceFixture), nameof(Focused));
			}
			yield return op;
		}
	}
}
