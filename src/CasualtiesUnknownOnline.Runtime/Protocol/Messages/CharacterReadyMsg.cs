using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

[ProtoContract]
public sealed class CharacterReadyMsg
{
	[ProtoMember(1)]
	public uint Menu { get; set; }

	[ProtoMember(2)]
	public int Character { get; set; }
}
