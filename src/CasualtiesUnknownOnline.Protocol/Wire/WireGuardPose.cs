using ProtoBuf;

namespace CasualtiesUnknownOnline.Protocol.Wire;

/// <summary>One host guard's visible state. Attack edges travel separately.</summary>
[ProtoContract]
public sealed record WireGuardPose
{
	[ProtoMember(1)]
	public int Ammo { get; set; }

	[ProtoMember(2)]
	public bool FacingLeft { get; set; }

	[ProtoMember(3)]
	public float ArmAngle { get; set; }

	[ProtoMember(4)]
	public float LaserLength { get; set; }

	[ProtoMember(5)]
	public bool LaserVisible { get; set; }

	[ProtoMember(6)]
	public int Step { get; set; }
}
