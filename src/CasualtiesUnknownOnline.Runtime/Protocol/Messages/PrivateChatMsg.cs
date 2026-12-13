using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>A single addressee. Only the host can return a rejection, without the message body.</summary>
[ProtoContract]
public sealed class PrivateChatMsg
{
	[ProtoMember(1)]
	public ulong SenderSteamId { get; set; }

	[ProtoMember(2)]
	public ulong RecipientSteamId { get; set; }

	[ProtoMember(3)]
	public string Text { get; set; } = "";

	[ProtoMember(4)]
	public bool Rejected { get; set; }
}
