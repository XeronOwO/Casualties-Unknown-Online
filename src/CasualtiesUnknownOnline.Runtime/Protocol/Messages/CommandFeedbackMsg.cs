using System.Collections.Generic;
using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>The host chooses the audience. Only a private result may report failure.</summary>
[ProtoContract]
public sealed class CommandFeedbackMsg
{
	[ProtoMember(1)]
	public ulong Actor { get; set; }

	[ProtoMember(2)]
	public string Text { get; set; } = string.Empty;

	[ProtoMember(3)]
	public List<ConsoleAnswerPartMsg> Parts { get; set; } = [];

	[ProtoMember(4)]
	public bool Refused { get; set; }
}
