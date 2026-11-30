using ProtoBuf;
using CasualtiesUnknownOnline.Protocol.Wire;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>
/// The host's current health for one building, identified by a stable target
/// when supplied. X and Y retain the legacy position-keyed path.
/// </summary>
[ProtoContract]
public sealed class BuildingEntityHealthEntryMsg
{
	[ProtoMember(1)]
	public float X { get; set; }

	[ProtoMember(2)]
	public float Y { get; set; }

	[ProtoMember(3)]
	public float Health { get; set; }

	[ProtoMember(4)]
	public WireEntityPosition? Target { get; set; }
}
