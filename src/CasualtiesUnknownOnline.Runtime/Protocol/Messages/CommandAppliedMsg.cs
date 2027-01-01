using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>Only the result bit crosses back. The host retains the issuer, action and recipients.</summary>
[ProtoContract]
public sealed class CommandAppliedMsg
{
	[ProtoMember(1)]
	public ulong ReceiptId { get; set; }

	[ProtoMember(2)]
	public bool Applied { get; set; }
}
