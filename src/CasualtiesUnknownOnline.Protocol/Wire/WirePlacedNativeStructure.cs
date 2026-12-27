using ProtoBuf;

namespace CasualtiesUnknownOnline.Protocol.Wire;

/// <summary>A reusable native structure placement and its stable child-identity owner in one generated layer.</summary>
[ProtoContract]
public sealed class WirePlacedNativeStructure
{
	[ProtoMember(1)]
	public string StructureId { get; set; } = string.Empty;

	[ProtoMember(2)]
	public int OriginX { get; set; }

	[ProtoMember(3)]
	public int OriginY { get; set; }

	[ProtoMember(4)]
	public ulong CreatorSteamId { get; set; }
}
