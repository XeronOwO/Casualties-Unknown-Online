using CasualtiesUnknownOnline.Protocol.Wire;
using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>
/// The opener rolls the native drops. Peers remove only this creation or generated mount in this layer.
/// </summary>
[ProtoContract]
public sealed class BuildingEntityOpenedMsg
{
	[ProtoMember(1)]
	public WireEntityPosition? Target { get; set; }

	[ProtoMember(2)]
	public WorldGenerationMsg? Generation { get; set; }
}
