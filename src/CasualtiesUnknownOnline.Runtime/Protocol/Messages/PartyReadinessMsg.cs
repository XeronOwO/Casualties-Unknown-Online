using System.Collections.Generic;
using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

[ProtoContract]
public sealed class PartyReadinessMsg
{
	[ProtoMember(1)]
	public uint Menu { get; set; }

	[ProtoMember(2)]
	public bool Waiting { get; set; }

	[ProtoMember(3)]
	public bool Committed { get; set; }

	[ProtoMember(4)]
	public List<PartyChoiceMsg> Members { get; set; } = [];
}
