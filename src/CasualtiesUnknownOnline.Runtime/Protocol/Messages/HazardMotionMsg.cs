using CasualtiesUnknownOnline.Protocol.Wire;
using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>A replaceable host sample. Positions do not replay damage or drops.</summary>
[ProtoContract]
public sealed class HazardMotionMsg
{
	[ProtoMember(1)]
	public WorldGenerationMsg? Generation { get; set; }

	[ProtoMember(2)]
	public WireEntityPosition? Target { get; set; }

	[ProtoMember(3)]
	public uint Sequence { get; set; }

	[ProtoMember(4)]
	public bool Detached { get; set; }

	[ProtoMember(5)]
	public NetVector2Msg Position { get; set; } = new();

	[ProtoMember(6)]
	public NetVector2Msg Velocity { get; set; } = new();

	[ProtoMember(7)]
	public float Angle { get; set; }

	[ProtoMember(8)]
	public float AngularVelocity { get; set; }

	[ProtoMember(9)]
	public float Phase { get; set; }

	[ProtoMember(10)]
	public float Speed { get; set; }

	/// <summary>Only the sample at the jump contains its positional sound. Never replay an old bounce on entry.</summary>
	[ProtoMember(11)]
	public float BounceVolume { get; set; }
}
