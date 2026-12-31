using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Diagnostics;

// Write-only projection of Perfetto v60.0 protos/perfetto/trace/trace_packet.proto
// and profiling/stack_sample.proto. These are local files, outside the game protocol.
// Serializer.SerializeWithLengthPrefix supplies Trace.packet (field 1).
[ProtoContract]
internal sealed class ProfilePacket
{
	[ProtoMember(8)] public long Timestamp { get; set; }
	[ProtoMember(10)] public int Sequence { get; set; }
	[ProtoMember(13)] public int Flags { get; set; }
	[ProtoMember(59)] public Defaults? Settings { get; set; }
	[ProtoMember(60)] public Descriptor? Track { get; set; }
	[ProtoMember(11)] public TrackEvent? Event { get; set; }
	[ProtoMember(12)] public Symbols? Interned { get; set; }
	[ProtoMember(135)] public StackSample? Stack { get; set; }

	[ProtoContract]
	internal sealed class Defaults
	{
		[ProtoMember(100)] public StackDefaults? Profile { get; set; }
	}

	[ProtoContract]
	internal sealed class StackDefaults
	{
		[ProtoMember(1)] public string? Source { get; set; }
		[ProtoMember(2)] public SampleCounter? Primary { get; set; }
	}

	[ProtoContract]
	internal sealed class SampleCounter
	{
		[ProtoMember(2)] public string? Name { get; set; }
		[ProtoMember(3)] public int Unit { get; set; }
	}

	[ProtoContract]
	internal sealed class Descriptor
	{
		[ProtoMember(1)] public long Id { get; set; }
		[ProtoMember(2)] public string? Name { get; set; }
		[ProtoMember(3)] public ProcessInfo? Process { get; set; }
		[ProtoMember(4)] public ThreadInfo? Thread { get; set; }
		[ProtoMember(5)] public long Parent { get; set; }
		[ProtoMember(8)] public CounterInfo? Counter { get; set; }
	}

	[ProtoContract]
	internal sealed class ProcessInfo
	{
		[ProtoMember(1)] public int Pid { get; set; }
		[ProtoMember(6)] public string? Name { get; set; }
	}

	[ProtoContract]
	internal sealed class ThreadInfo
	{
		[ProtoMember(1)] public int Pid { get; set; }
		[ProtoMember(2)] public int Tid { get; set; }
		[ProtoMember(5)] public string? Name { get; set; }
	}

	[ProtoContract]
	internal sealed class CounterInfo
	{
		[ProtoMember(6)] public string? Unit { get; set; }
	}

	[ProtoContract]
	internal sealed class TrackEvent
	{
		[ProtoMember(9)] public int Kind { get; set; }
		[ProtoMember(11)] public long Track { get; set; }
		[ProtoMember(23)] public string? Name { get; set; }
		[ProtoMember(44)] public double? Value { get; set; }
	}

	[ProtoContract]
	internal sealed class StackSample
	{
		[ProtoMember(1)] public TaskInfo? Task { get; set; }
		[ProtoMember(6)] public int Callstack { get; set; }
		[ProtoMember(11)] public int Weight { get; set; }
	}

	[ProtoContract]
	internal sealed class TaskInfo
	{
		[ProtoMember(2)] public int Pid { get; set; }
		[ProtoMember(3)] public int Tid { get; set; }
	}

	[ProtoContract]
	internal sealed class Symbols
	{
		[ProtoMember(5)] public Symbol[]? Names { get; set; }
		[ProtoMember(6)] public Frame[]? Frames { get; set; }
		[ProtoMember(7)] public Callstack[]? Stacks { get; set; }
		[ProtoMember(17)] public Symbol[]? Paths { get; set; }
		[ProtoMember(19)] public Mapping[]? Mappings { get; set; }
	}

	[ProtoContract]
	internal sealed class Symbol
	{
		[ProtoMember(1)] public int Id { get; set; }
		[ProtoMember(2)] public string? Text { get; set; }
	}

	[ProtoContract]
	internal sealed class Mapping
	{
		[ProtoMember(1)] public int Id { get; set; }
		[ProtoMember(7)] public int[]? Path { get; set; }
	}

	[ProtoContract]
	internal sealed class Frame
	{
		[ProtoMember(1)] public int Id { get; set; }
		[ProtoMember(2)] public int Function { get; set; }
		[ProtoMember(3)] public int Mapping { get; set; }
		[ProtoMember(4)] public int RelativePc { get; set; }
	}

	[ProtoContract]
	internal sealed class Callstack
	{
		[ProtoMember(1)] public int Id { get; set; }
		// Perfetto's streaming reader expects one varint per frame, even though
		// generic protobuf readers can also decode a packed array here.
		[ProtoMember(2, IsPacked = false)] public int[]? Frames { get; set; }
	}
}
