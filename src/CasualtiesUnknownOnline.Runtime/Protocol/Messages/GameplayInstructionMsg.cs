using System.Collections.Generic;
using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>The host selects the recipient. Only the owner and layer operations in NativeGameplayPolicy can cross this boundary.</summary>
[ProtoContract]
public sealed class GameplayInstructionMsg
{
	[ProtoMember(1)]
	public WorldGenerationMsg? Generation { get; set; }

	[ProtoMember(2)]
	public string Name { get; set; } = "";

	[ProtoMember(3)]
	public List<string> Arguments { get; set; } = [];

	[ProtoMember(4)]
	public ulong Issuer { get; set; }

	[ProtoMember(5)]
	public ulong ReceiptId { get; set; }
}
