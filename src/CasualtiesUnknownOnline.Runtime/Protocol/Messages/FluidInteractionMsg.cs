using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>
/// The drinking player has already consumed the named liquid locally. The host
/// relays the operation to other members only after clearing a matching cell.
/// CharacterData carries the player's body effects separately.
/// </summary>
[ProtoContract]
public sealed class FluidInteractionMsg
{
	/// <summary>Drinking — the cell at <see cref="X"/>,<see cref="Y"/> is consumed.</summary>
	public const byte KindDrink = 1;

	[ProtoMember(1)]
	public byte Kind { get; set; }

	/// <summary>The consumed grid cell (block coordinates).</summary>
	[ProtoMember(2)]
	public int X { get; set; }

	[ProtoMember(3)]
	public int Y { get; set; }

	/// <summary>World-fluid byte observed immediately before consumption.</summary>
	[ProtoMember(4)]
	public byte Liquid { get; set; }
}
