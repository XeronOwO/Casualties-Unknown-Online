using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

[ProtoContract]
public sealed class PartyChoiceMsg
{
	[ProtoMember(1)]
	public ulong Player { get; set; }

	[ProtoMember(2)]
	public string Name { get; set; } = "";

	[ProtoMember(3)]
	public int Character { get; set; }
}
