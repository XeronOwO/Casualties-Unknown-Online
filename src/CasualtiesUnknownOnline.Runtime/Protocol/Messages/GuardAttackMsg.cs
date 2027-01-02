using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>Facing at the start of a swing, or the exact pistol ray and reticle at discharge.</summary>
[ProtoContract]
public sealed class GuardAttackMsg
{
	[ProtoMember(1)]
	public bool FacingLeft { get; set; }

	[ProtoMember(2)]
	public NetVector2Msg? Muzzle { get; set; }

	[ProtoMember(3)]
	public NetVector2Msg? Direction { get; set; }

	[ProtoMember(4)]
	public NetVector2Msg? Reticle { get; set; }
}
