using ProtoBuf;

namespace CasualtiesUnknownOnline.Protocol.Wire;

[ProtoContract]
public sealed class WireLayerModifierChange
{
	[ProtoMember(1)]
	public int Index { get; set; }

	[ProtoMember(2)]
	public bool Enabled { get; set; }

	[ProtoMember(3)]
	public ulong Revision { get; set; }

	[ProtoMember(4)]
	public int Seed { get; set; }

	[ProtoMember(5)]
	public int Width { get; set; }

	[ProtoMember(6)]
	public int Height { get; set; }

	[ProtoMember(7)]
	public byte[]? AddedWater { get; set; }
}
