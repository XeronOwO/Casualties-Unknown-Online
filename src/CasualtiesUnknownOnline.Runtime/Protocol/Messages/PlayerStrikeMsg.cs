using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>An instant contact routed to one body. A miss has no wire event.</summary>
[ProtoContract]
public sealed class PlayerStrikeMsg
{
	[ProtoMember(1)]
	public ulong Target { get; set; }

	[ProtoMember(2)]
	public ulong Attacker { get; set; }

	[ProtoMember(3)]
	public ulong Sequence { get; set; }

	[ProtoMember(4)]
	public ulong Activation { get; set; }

	[ProtoMember(5)]
	public ulong Run { get; set; }

	[ProtoMember(6)]
	public int Layer { get; set; }

	[ProtoMember(7)]
	public int Depth { get; set; }

	[ProtoMember(8)]
	public int Loop { get; set; }

	[ProtoMember(9)]
	public int Kind { get; set; }

	[ProtoMember(10)]
	public float X { get; set; }

	[ProtoMember(11)]
	public float Y { get; set; }

	[ProtoMember(12)]
	public float Dx { get; set; }

	[ProtoMember(13)]
	public float Dy { get; set; }

	[ProtoMember(14)]
	public float Reach { get; set; }

	[ProtoMember(15)]
	public float Power { get; set; }

	[ProtoMember(16)]
	public float Impulse { get; set; }

	[ProtoMember(17)]
	public int Limb { get; set; }

	[ProtoMember(18)]
	public float HitX { get; set; }

	[ProtoMember(19)]
	public float HitY { get; set; }

	[ProtoMember(20)]
	public ulong Body { get; set; }
}
