using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>
/// A native crack at an integer cell, or a guest's cumulative damage report.
/// Only the host supplies the material. An answer without a material or damage
/// clears the crack. A surviving block may have a real zero-damage entry.
/// </summary>
[ProtoContract]
public sealed class BlockDamageEntryMsg
{
	[ProtoMember(1)]
	public int X { get; set; }

	[ProtoMember(2)]
	public int Y { get; set; }

	[ProtoMember(3)]
	public float Damage { get; set; }

	[ProtoMember(4)]
	public ushort Block { get; set; }
}
