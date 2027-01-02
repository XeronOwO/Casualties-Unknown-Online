using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>Only the local body and presentation replay. Item removal and terrain use their own channels.</summary>
[ProtoContract]
public sealed class HazardPulseMsg
{
	[ProtoMember(1)]
	public WorldGenerationMsg? Generation { get; set; }

	[ProtoMember(2)]
	public ulong ItemInstanceId { get; set; }

	[ProtoMember(3)]
	public NetVector2Msg Position { get; set; } = new();

	[ProtoMember(4)]
	public HazardPulseKind Kind { get; set; }
}
