using System;
using System.Diagnostics;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;

namespace CasualtiesUnknownOnline.Acceptance;

/// <summary>Measure nested work on the game thread only during a requested movement sample.</summary>
internal static class FrameWorkRecorder
{
	private static readonly ManualLogSource Log = Logger.CreateLogSource("CUO Acceptance Frames");
	// Packet totals end at 9. The recipe reads each following pair as elapsed ticks and call count.
	private static readonly long[] Ticks = new long[22];
	private static readonly MethodBase[] Methods = new MethodBase[Ticks.Length];
	private static Harmony? _hooks;
	private static int _thread;

	internal static long[] Start()
	{
		if (_hooks == null)
		{
			_hooks = new Harmony("CasualtiesUnknownOnline.Acceptance.FrameWork");
			Attach(0, "CasualtiesUnknownOnline.PluginHost", "Update");
			Attach(1, "CasualtiesUnknownOnline.GameAdapter.FrameTick", "Run");
			Attach(2, "CasualtiesUnknownOnline.GameAdapter.Items.ItemReconcile", "OnRemoteItemSnapshot");
			Attach(3, "CasualtiesUnknownOnline.Application.Kernel.GuestCheckpointReceiver", "Restore");
			Attach(4, "WorldGeneration", "UpdateChunkVisibility");
			Attach(5, "CasualtiesUnknownOnline.Runtime.Session.PacketReceiver", "OnTransportMessage");
			Attach(6, "CasualtiesUnknownOnline.GameAdapter.World.TrapEntityScan", "Scan");
			Attach(7, "CasualtiesUnknownOnline.GameAdapter.World.EntitySpawnSync", "ApplyRemoteSpawn");
			Attach(10, "WorldGeneration", "UpdateChunk");
			Attach(12, "WorldGeneration", "GenerateBlockCircle");
			Attach(14, "CasualtiesUnknownOnline.GameAdapter.World.WorldEventSync", "OnBlockSet");
			Attach(16, "CasualtiesUnknownOnline.GameAdapter.World.WorldBuildingEntitySync", "MarkSupportLossRemote");
			Attach(18, "CasualtiesUnknownOnline.Runtime.Session.World.BlockReportChannel", "SendBlockPlacedReport");
			Attach(20, "WorldGeneration", "Update");
		}

		_thread = Environment.CurrentManagedThreadId;
		Array.Clear(Ticks, 0, Ticks.Length);
		return Ticks;
	}

	internal static void Stop()
	{
		_thread = 0;
		_hooks?.UnpatchSelf();
		_hooks = null;
		// BepInEx can exclude UnityEngine.Debug.Log from its disk log. The suite waits
		// outside the client so it cannot stall a recorded frame with a second eval.
		Log.LogInfo("CUO density sample finished");
	}

	private static void Attach(int index, string type, string name)
	{
		var method = AccessTools.Method(AccessTools.TypeByName(type), name) ?? throw new MissingMethodException(type, name);
		Methods[index] = method;
		// Start before an adapter prefix can complete a chunk refresh and skip the original.
		var begin = new HarmonyMethod(typeof(FrameWorkRecorder), nameof(Begin)) { priority = Priority.First };
		_hooks!.Patch(method, begin,
			new HarmonyMethod(typeof(FrameWorkRecorder), index == 5 ? nameof(EndPacket) : nameof(End)));
	}

	private static void Begin(out long __state)
	{
		__state = _thread == Environment.CurrentManagedThreadId ? Stopwatch.GetTimestamp() : 0;
	}

	private static void EndPacket(byte[] frame, long __state)
	{
		if (__state == 0 || frame.Length == 0)
		{
			return;
		}

		var elapsed = Stopwatch.GetTimestamp() - __state;
		Ticks[5] += elapsed;
		if (elapsed > Ticks[8])
		{
			Ticks[8] = elapsed;
			Ticks[9] = frame[0];
		}
	}

	private static void End(MethodBase __originalMethod, long __state)
	{
		if (__state != 0)
		{
			var index = Array.IndexOf(Methods, __originalMethod);
			Ticks[index] += Stopwatch.GetTimestamp() - __state;
			if (index >= 10)
			{
				Ticks[index + 1]++;
			}
		}
	}
}
