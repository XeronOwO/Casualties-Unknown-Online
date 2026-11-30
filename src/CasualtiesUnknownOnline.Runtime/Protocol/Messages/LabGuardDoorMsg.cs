using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>
/// Guest readiness for one lab guard door, or the host's absolute state of that door.
/// The revision is the number of committed spawns at the door in this generation.
/// </summary>
[ProtoContract]
public sealed class LabGuardDoorMsg
{
	[ProtoMember(1)]
	public NetVector2Msg Position { get; set; } = new();

	[ProtoMember(2)]
	public int Revision { get; set; }

	[ProtoMember(3)]
	public bool Reinforced { get; set; }

	[ProtoMember(4)]
	public int Remaining { get; set; }

	[ProtoMember(5)]
	public float OpenProgress { get; set; }

	[ProtoMember(6)]
	public WorldGenerationMsg? Generation { get; set; }
}
