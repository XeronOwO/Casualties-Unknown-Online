using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>Reliable guest identity for listeners who have no world roster yet. Zero floor means departure.</summary>
[ProtoContract]
public sealed class VoiceMemberMsg
{
	[ProtoMember(1)]
	public ulong Link { get; set; }

	[ProtoMember(2)]
	public ulong Member { get; set; }

	[ProtoMember(3)]
	public string Name { get; set; } = "";

	[ProtoMember(4)]
	public ulong FirstStream { get; set; }
}
