using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

[ProtoContract]
public sealed class StoryProgressMsg
{
	[ProtoMember(1)]
	public WorldGenerationMsg? Generation { get; set; }

	[ProtoMember(2)]
	public bool InLab { get; set; }

	[ProtoMember(3)]
	public bool Unchipped { get; set; }

	[ProtoMember(4)]
	public bool Escaping { get; set; }

	[ProtoMember(5)]
	public bool BreachRead { get; set; }

	[ProtoMember(6)]
	public int Receipt { get; set; }

	[ProtoMember(7)]
	public bool ThroughDoor { get; set; }
}
