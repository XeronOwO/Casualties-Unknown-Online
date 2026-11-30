using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>A host-fired ray. Each receiving client tests it against its own body.</summary>
[ProtoContract]
public sealed class CeilingTurretShotMsg
{
	[ProtoMember(1)]
	public NetVector2Msg Muzzle { get; set; } = new();

	[ProtoMember(2)]
	public NetVector2Msg Direction { get; set; } = new();

	[ProtoMember(3)]
	public NetVector2Msg TurretPosition { get; set; } = new();

	[ProtoMember(4)]
	public WorldGenerationMsg? Generation { get; set; }

	[ProtoMember(5)]
	public RuntimeEntityKeyMsg? Source { get; set; }
}
