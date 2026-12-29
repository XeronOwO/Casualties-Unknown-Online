using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>One mono Opus packet. The relay rewrites the link and stream for the receiving side.</summary>
[ProtoContract]
public sealed class VoiceFrameMsg
{
	[ProtoMember(1)]
	public ulong Speaker { get; set; }

	[ProtoMember(2)]
	public ulong Link { get; set; }

	[ProtoMember(3)]
	public ulong Stream { get; set; }

	[ProtoMember(4)]
	public uint Number { get; set; }

	[ProtoMember(5)]
	public byte[] Audio { get; set; } = [];
}
