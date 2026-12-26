using System.Collections.Generic;
using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>The host and the invited players, including those still choosing a character.</summary>
[ProtoContract]
public sealed class LoadingPartyMsg
{
	[ProtoMember(1)]
	public List<ulong> Participants { get; set; } = [];
}
