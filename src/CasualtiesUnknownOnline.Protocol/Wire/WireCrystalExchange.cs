using ProtoBuf;

namespace CasualtiesUnknownOnline.Protocol.Wire;

[ProtoContract]
public sealed class WireCrystalExchange
{
	[ProtoMember(1)] public WireEntityPosition Other { get; set; } = new();
	[ProtoMember(2)] public float X { get; set; }
	[ProtoMember(3)] public float Y { get; set; }
	[ProtoMember(4)] public float Angle { get; set; }
	[ProtoMember(5)] public float OtherX { get; set; }
	[ProtoMember(6)] public float OtherY { get; set; }
	[ProtoMember(7)] public float OtherAngle { get; set; }
}
