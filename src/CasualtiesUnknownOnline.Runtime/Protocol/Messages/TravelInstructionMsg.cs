using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>One host-authorized operation applied only by the recipient to its own live body.</summary>
[ProtoContract]
public sealed class TravelInstructionMsg
{
	[ProtoMember(1)]
	public WorldGenerationMsg? Generation { get; set; }

	[ProtoMember(2)]
	public TravelAction Action { get; set; }

	[ProtoMember(3)]
	public NetVector2Msg? Position { get; set; }

	[ProtoMember(4)]
	public bool? Enabled { get; set; }

	[ProtoMember(5)]
	public ulong ReceiptId { get; set; }

	public bool IsValid => Action switch
	{
		TravelAction.Teleport => Position is { } p && float.IsFinite(p.X) && float.IsFinite(p.Y) && !Enabled.HasValue,
		TravelAction.NoClip => Position is null,
		TravelAction.Unchipped => Position is null && Enabled.HasValue,
		_ => false,
	};
}
