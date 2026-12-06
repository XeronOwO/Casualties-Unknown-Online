using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>Host grant to the patient that answered the earlier local body check.</summary>
[ProtoContract]
public sealed class ProstheticRemovalInstructionMsg
{
	[ProtoMember(1)] public ulong OperationId { get; set; }
	[ProtoMember(2)] public ulong BodyCheckId { get; set; }
	[ProtoMember(3)] public WorldGenerationMsg? Generation { get; set; }
	[ProtoMember(4)] public float? OrganicExposure { get; set; }
	[ProtoMember(5)] public float? OrganicTerminalExposure { get; set; }
	[ProtoMember(6)] public int Sequence { get; set; }
}
