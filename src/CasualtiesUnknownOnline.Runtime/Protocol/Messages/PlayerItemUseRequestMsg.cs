using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>
/// Guest → host request for the "use a carried item on another player" direct
/// interaction: the local player wants to drink/feed/wear/apply a carried item to
/// an in-world target. The host is the cross-player authority — it validates both
/// participants against its authoritative character snapshots, chooses the item
/// (or the caller's exact instance), commits what the use spends (the measured
/// drain, the wearable placement or nothing for a family whose whole effect runs
/// on the affected side) and sends the two participants an authoritative result.
/// An item instance id of 0 means "let the host choose the first usable
/// consumable" (the Online UI auto button) and is always the inventory use.
/// Injectable/IV medicine is NOT a direct one-shot request in the new
/// architecture: it must go through the medical operation session so delivered
/// ml is progressive and the host retains reservation/terminal semantics.
/// </summary>
[ProtoContract]
public sealed class PlayerItemUseRequestMsg
{
	/// <summary>The SteamId of the player receiving the item use.</summary>
	[ProtoMember(1)]
	public ulong TargetSteamId { get; set; }

	/// <summary>The acting player's item instance to consume, or 0 for host auto-select.</summary>
	[ProtoMember(2)]
	public ulong ItemInstanceId { get; set; }

	private int _limbSelection;

	/// <summary>
	/// Wire representation of the selected limb. Zero means "no explicit
	/// selection" (host auto-pick). A positive value is stored as
	/// <c>limbIndex + 1</c> so limb 0 is not omitted by protobuf's default-zero
	/// rule.
	/// </summary>
	[ProtoMember(3)]
	public int LimbSelection
	{
		get => _limbSelection;
		set => _limbSelection = value;
	}

	/// <summary>
	/// The limb the WOUND VIEW's release named, or -1 when the request came through
	/// the inventory use (the world drag, the one-shot UI use). The limb is what
	/// identifies the entry: the wound view's gesture always names the limb it landed
	/// on — that limb IS its native call site (decision 246) — while the inventory
	/// use cannot name one. The host therefore dispatches a request with a limb as
	/// the limb entry and one with -1 as the inventory entry; a limb family that
	/// arrives with no limb is refused.
	/// </summary>
	public int LimbIndex
	{
		get => _limbSelection <= 0 ? -1 : _limbSelection - 1;
		set => _limbSelection = value >= 0 ? value + 1 : 0;
	}

	/// <summary>
	/// The ml the ACTING player's own client measured for one use of this item:
	/// it ran the item's own native action and the container call that delegate
	/// made reported the amount it computed — <c>ApplyToLimb</c> for a topical
	/// application, <c>Drink</c> for a drink. Both need it because that amount is
	/// an <c>ldc.r4</c> literal inside the delegate and no table can hold it; the
	/// host treats it as a request, capping it at what the authoritative item
	/// really carries. Zero for every family whose effect the host still computes
	/// itself (solid food, limb tool, wear), for a family this path refuses, and
	/// for a request the acting client could not measure.
	/// </summary>
	[ProtoMember(4)]
	public float DoseMl { get; set; }

	/// <summary>Holder of the selected supply. Zero denotes the operator's own item.</summary>
	[ProtoMember(5)]
	public ulong ItemOwnerSteamId { get; set; }
}
