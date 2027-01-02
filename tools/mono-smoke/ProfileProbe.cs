using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using CasualtiesUnknownOnline.Runtime.Session;

namespace CasualtiesUnknownOnline.Tools.MonoSmoke;

internal static class ProfileProbe
{
	private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;

	internal static void Run()
	{
		var type = Assembly.Load("CasualtiesUnknownOnline.Runtime").GetType("CasualtiesUnknownOnline.Runtime.Diagnostics.PlayProfiler", true);
		var windowType = type.Assembly.GetType("CasualtiesUnknownOnline.Runtime.Diagnostics.ProfileStackWindow", true);
		var window = Activator.CreateInstance(windowType, nonPublic: true);
		using var recorder = (IDisposable)Activator.CreateInstance(type, Instance, null, new object[] { ".", "mono-smoke", null, window }, null);

		// The game opens managed sampling after two consecutive stable frames.
		var observeFrame = windowType.GetMethod("ObserveFrame", Instance);
		observeFrame.Invoke(window, new object[] { true });
		observeFrame.Invoke(window, new object[] { true });

		object Active() => type.GetProperty("Active", Instance).GetValue(recorder);
		void Set(string method, object value) => type.GetMethod(method, Instance).Invoke(recorder, new[] { value });
		void Exercise(bool manual)
		{
			using var ready = new ManualResetEvent(false);
			var observer = new Thread(() =>
			{
				if (SpinWait.SpinUntil(() =>
				{
					var segment = Active();
					return segment != null && (int)segment.GetType().GetField("Samples", Instance).GetValue(segment) >= 5;
				}, 5000))
				{
					ready.Set();
				}
			}) { IsBackground = true };
			observer.Start();
			if (manual)
			{
				Set("Manual", true);
				BusyMod(ready);
			}
			else
			{
				Set("Arm", 100);
				BlockedMod(ready);
			}

			if (!observer.Join(5500) || !ready.WaitOne(0))
			{
				var args = new object[] { null };
				while ((bool)type.GetMethod("TryRead", Instance).Invoke(recorder, args))
				{
					Console.WriteLine(args[0]);
				}
				throw new InvalidOperationException("Missing off-thread samples.");
			}
			if (manual)
			{
				Set("Manual", false);
			}
			else
			{
				Set("Heartbeat", SessionRole.Guest);
			}
			if (!SpinWait.SpinUntil(() => Active() == null, 2000))
			{
				throw new InvalidOperationException("Segment did not close.");
			}
			Set("Arm", 0);
			var name = Directory.GetFiles(".", manual ? "cuo-*-manual-*.pftrace" : "cuo-*-stall-*.pftrace");
			if (name.Length != 1)
			{
				throw new InvalidOperationException("Expected one segment.");
			}
			var text = Encoding.UTF8.GetString(File.ReadAllBytes(name[0]));
			var caller = manual ? nameof(BusyMod) : nameof(BlockedMod);
			if (!text.Contains(caller) || text.Contains(caller + "(") || !text.Contains(manual ? "stopped" : "recovered"))
			{
				throw new InvalidOperationException("Missing sampled caller or end marker.");
			}
			Console.WriteLine("Profile: " + Path.GetFileName(name[0]));
		}
		Exercise(false);
		Exercise(true);
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static void BlockedMod(ManualResetEvent ready) => ready.WaitOne(5500);

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static void BusyMod(ManualResetEvent ready)
	{
		var timer = Stopwatch.StartNew();
		while (!ready.WaitOne(0) && timer.ElapsedMilliseconds < 5500)
		{
			Thread.SpinWait(500);
		}
	}
}
