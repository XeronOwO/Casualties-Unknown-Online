using System.Collections.Generic;
using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>The named patient's affected rows, captured after the whole native cut. Empty means it did not run.</summary>
[ProtoContract]
public sealed class ProstheticRemovalResultMsg
{
	[ProtoMember(1)] public ulong OperationId { get; set; }
	[ProtoMember(2)] public ulong BodyCheckId { get; set; }
	[ProtoMember(3)] public List<CharacterLimbMsg> Limbs { get; set; } = [];
	[ProtoMember(4)] public int Sequence { get; set; }
}
