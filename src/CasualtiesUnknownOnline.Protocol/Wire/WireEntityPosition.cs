using ProtoBuf;

namespace CasualtiesUnknownOnline.Protocol.Wire;

/// <summary>
/// Integer world-cell position used to identify deterministic world entities on
/// the wire.
/// </summary>
[ProtoContract]
public sealed class WireEntityPosition
{
	[ProtoMember(1)]
	public int X { get; set; }

	[ProtoMember(2)]
	public int Y { get; set; }

	[ProtoMember(3)]
	public ulong CreatorId { get; set; }

	[ProtoMember(4)]
	public uint CreationSequence { get; set; }

	[ProtoMember(5)]
	public WireVector2? Placement { get; set; }

	[ProtoMember(6)]
	public string? PrefabId { get; set; }
}
