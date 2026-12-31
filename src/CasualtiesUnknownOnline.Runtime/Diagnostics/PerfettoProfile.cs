using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using CasualtiesUnknownOnline.Runtime.Session;
using ProtoBuf;
using static CasualtiesUnknownOnline.Runtime.Diagnostics.ProfilePacket;

namespace CasualtiesUnknownOnline.Runtime.Diagnostics;

/// <summary>One append-only Perfetto trace. Every sample depends only on earlier packets.</summary>
internal sealed class PerfettoProfile : IDisposable
{
	private const int ProcessTrack = 1;
	private const int ThreadBase = 1000;
	private const int InstantEvent = 3;
	private const int CounterEvent = 4;
	private const int UnitCount = 9;
	private const int ClearIncrementalState = 1;
	private readonly Stream _output;
	private readonly long _origin;
	private readonly int _main;
	private readonly HashSet<int> _threads = [];
	private readonly Dictionary<MethodBase, int> _methods = [];
	private readonly Dictionary<string, int> _images = [];
	private readonly Dictionary<int[], int> _stacks = new(new StackComparer());

	private enum Meter
	{
		MainCpu = 10,
		ProcessCpu,
		Resident,
		Private,
		Managed,
		Collections,
		HeartbeatAge,
		SampleCost,
		UpdateRate,
		TypicalRate,
	}

	internal PerfettoProfile(Stream output, long origin, int main, string build, SessionRole role, int threshold)
	{
		_output = output;
		_origin = origin;
		_main = main;
		// A synthetic process ID and CLR thread numbers keep OS identities out of reports.
		Write(origin, new ProfilePacket
		{
			Flags = ClearIncrementalState,
			Settings = new Defaults
			{
				Profile = new StackDefaults
				{
					Source = "mono.wall",
					Primary = new SampleCounter { Name = "Observations", Unit = UnitCount },
				},
			},
			Track = new Descriptor { Id = ProcessTrack, Process = new ProcessInfo { Pid = 1, Name = $"CUO {role} {build}" } },
		});
		DescribeThread(origin, main);
		Describe(Meter.MainCpu, "Main thread CPU", "%");
		Describe(Meter.ProcessCpu, "Process CPU (100% per core)", "%");
		Describe(Meter.Resident, "Working set", "bytes");
		Describe(Meter.Private, "Private bytes", "bytes");
		Describe(Meter.Managed, "Managed heap", "bytes");
		Describe(Meter.Collections, "GC collections", "count");
		Describe(Meter.HeartbeatAge, "Time since Update", "ms");
		Describe(Meter.SampleCost, "Stack capture", "ms");
		Describe(Meter.UpdateRate, "Update rate", "FPS");
		Describe(Meter.TypicalRate, "Typical update rate", "FPS");
		Mark(origin, threshold == 0 ? "Manual recording" : $"Watchdog armed at {threshold} ms");
	}

	internal void Mark(long time, string name)
	{
		Write(time, new ProfilePacket { Event = new TrackEvent { Track = ProcessTrack, Kind = InstantEvent, Name = name } });
		_output.Flush();
	}

	internal void Observe(ProfileMetrics reading, Dictionary<Thread, StackTrace>? stacks = null, double cost = 0)
	{
		var time = reading.Time;
		Count(time, Meter.MainCpu, reading.MainCpu);
		Count(time, Meter.ProcessCpu, reading.ProcessCpu);
		Count(time, Meter.Resident, reading.WorkingSet);
		Count(time, Meter.Private, reading.Private);
		Count(time, Meter.Managed, reading.Managed);
		Count(time, Meter.Collections, reading.Collections);
		Count(time, Meter.HeartbeatAge, reading.Gap);
		if (reading.Fps >= 0)
		{
			Count(time, Meter.UpdateRate, reading.Fps);
		}
		if (reading.TypicalFps > 0)
		{
			Count(time, Meter.TypicalRate, reading.TypicalFps);
		}
		if (stacks is null)
		{
			return;
		}

		Count(time, Meter.SampleCost, cost);
		foreach (var pair in stacks)
		{
			var id = pair.Key.ManagedThreadId;
			if (id != _main && id == Thread.CurrentThread.ManagedThreadId)
			{
				continue;
			}
			DescribeThread(time, id);
			var callstack = Intern(time, pair.Value);
			if (callstack != 0)
			{
				Write(time, new ProfilePacket
				{
					Stack = new StackSample { Task = new TaskInfo { Pid = 1, Tid = id }, Callstack = callstack, Weight = 1 },
				});
			}
			else if (id == _main)
			{
				Mark(time, "No managed frames on main thread");
			}
		}
		_output.Flush();
	}

	private void DescribeThread(long time, int id)
	{
		if (_threads.Add(id))
		{
			Write(time, new ProfilePacket
			{
				Track = new Descriptor
				{
					Id = ThreadBase + (long)id,
					Thread = new ThreadInfo { Pid = 1, Tid = id, Name = id == _main ? "Main" : $"Managed {id}" },
				},
			});
		}
	}

	private void Describe(Meter meter, string name, string unit) =>
		Write(_origin, new ProfilePacket
		{
			Track = new Descriptor { Id = (int)meter, Parent = ProcessTrack, Name = name, Counter = new CounterInfo { Unit = unit } },
		});

	private void Count(long time, Meter meter, double value) =>
		Write(time, new ProfilePacket { Event = new TrackEvent { Track = (int)meter, Kind = CounterEvent, Value = value } });

	private int Intern(long time, StackTrace stack)
	{
		var ids = new int[stack.FrameCount];
		var size = 0;
		for (var i = stack.FrameCount - 1; i >= 0; i--)
		{
			if (stack.GetFrame(i)?.GetMethod() is { } method)
			{
				ids[size++] = Intern(time, method);
			}
		}
		if (size == 0)
		{
			return 0;
		}
		Array.Resize(ref ids, size);
		if (!_stacks.TryGetValue(ids, out var id))
		{
			id = _stacks.Count + 1;
			_stacks.Add(ids, id);
			Write(time, new ProfilePacket { Interned = new Symbols { Stacks = [new Callstack { Id = id, Frames = ids }] } });
		}
		return id;
	}

	private int Intern(long time, MethodBase method)
	{
		if (_methods.TryGetValue(method, out var id))
		{
			return id;
		}

		var image = method.Module.Assembly.GetName().Name ?? "Managed";
		var symbols = new Symbols();
		if (!_images.TryGetValue(image, out var mapping))
		{
			mapping = _images.Count + 1;
			_images.Add(image, mapping);
			symbols.Paths = [new Symbol { Id = mapping, Text = image }];
			symbols.Mappings = [new Mapping { Id = mapping, Path = [mapping] }];
		}
		id = _methods.Count + 1;
		_methods.Add(method, id);
		// Never resolve parameter metadata on sampled frames. Mono can abort the
		// process inside get_parameter_info for runtime-generated wrappers.
		// Distinguish overloads by their separate method IDs in the trace.
		var name = $"{image}!{method.DeclaringType?.FullName ?? "<dynamic>"}.{method.Name}";
		symbols.Names = [new Symbol { Id = id, Text = name }];
		// A stable, synthetic address distinguishes managed methods in the same image.
		symbols.Frames = [new Frame { Id = id, Function = id, Mapping = mapping, RelativePc = id }];
		Write(time, new ProfilePacket { Interned = symbols });
		return id;
	}

	private void Write(long time, ProfilePacket packet)
	{
		packet.Timestamp = 1_000_000_000 + (long)((time - _origin) * (1_000_000_000d / Stopwatch.Frequency));
		packet.Sequence = 1;
		Serializer.SerializeWithLengthPrefix(_output, packet, PrefixStyle.Base128, 1);
	}

	public void Dispose() => _output.Dispose();

	private sealed class StackComparer : IEqualityComparer<int[]>
	{
		public bool Equals(int[]? x, int[]? y) => x.AsSpan().SequenceEqual(y);

		public int GetHashCode(int[] values)
		{
			var hash = 17;
			foreach (var id in values)
			{
				hash = unchecked(hash * 31 + id);
			}
			return hash;
		}
	}
}
