using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>
/// Guest → host: a speed the guest's own client has already applied plus its
/// origin. Manual requests are permission-gated; scripted resets are not player
/// input. The host answers with its authoritative speed.
/// </summary>
[ProtoContract]
public sealed class WorldTimeRequestMsg
{
	[ProtoMember(1)]
	public WorldTimeSpeed Speed { get; set; }

	[ProtoMember(2)]
	public WorldTimeRequestKind Kind { get; set; }
}
