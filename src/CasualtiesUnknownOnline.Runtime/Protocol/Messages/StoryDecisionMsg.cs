using System.Collections.Generic;
using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

[ProtoContract]
public sealed class StoryDecisionMsg
{
	[ProtoMember(1)]
	public WorldGenerationMsg? Generation { get; set; }

	[ProtoMember(2)]
	public bool InLab { get; set; }

	[ProtoMember(3)]
	public bool Mixed { get; set; }

	[ProtoMember(4)]
	public bool Escaping { get; set; }

	[ProtoMember(5)]
	public bool PartyReady { get; set; }

	[ProtoMember(6)]
	public bool EveryoneFinished { get; set; }

	[ProtoMember(7)]
	public bool RosterKnown { get; set; }

	[ProtoMember(8)]
	public bool AttacksOpen { get; set; }

	[ProtoMember(9)]
	public List<ulong> Departed { get; set; } = [];

	[ProtoMember(10)]
	public List<ulong> Readers { get; set; } = [];

	[ProtoMember(11)]
	public List<ulong> Pending { get; set; } = [];
}
