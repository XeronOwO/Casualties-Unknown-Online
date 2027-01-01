using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>The recipient returns the result and the owning mod, if any. The host retains the issuer, action and recipients.</summary>
[ProtoContract]
public sealed class CommandAppliedMsg
{
	[ProtoMember(1)]
	public ulong ReceiptId { get; set; }

	[ProtoMember(2)]
	public bool Applied { get; set; }

	[ProtoMember(3)]
	public string? ModId { get; set; }
}
