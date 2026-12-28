using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>A single native read or first craft. Retries retain the original scope and operation ID.</summary>
[ProtoContract]
public sealed class RecipeUnlockMsg
{
	[ProtoMember(1)]
	public int RecipeIndex { get; set; }

	[ProtoMember(2)]
	public ulong RunEpoch { get; set; }

	[ProtoMember(3)]
	public bool Personal { get; set; }

	[ProtoMember(4)]
	public bool FirstCraft { get; set; }

	[ProtoMember(5)]
	public string ReadId { get; set; } = "";
}
