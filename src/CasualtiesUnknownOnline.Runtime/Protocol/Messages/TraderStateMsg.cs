using System;
using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>
/// A trader's authoritative state — host → guest, reliable, a FULL overwrite
/// of the trader's sync fields + stock (the trader's state is host-computed,
/// the guest's local copy rides the broadcast; the game's own deterministic
/// paths — hostility MoveTowards, LightBroken's flat -40 — run on both sides
/// from the broadcasted base). Sent on every interaction, on world entry
/// (snapshot), and every 5 s as the reliable fallback whose cadence the
/// adaptive governor may lower (a new layer's traders, a missed broadcast);
/// the fallback stays reliable so an older full-state frame cannot arrive
/// after a newer interaction result. The generated position stays stable when
/// the trader moves. A nonempty <see cref="RequestId"/> identifies a separate,
/// requester-only receipt carried on the same ordered channel as the full state.
/// </summary>
[ProtoContract]
public sealed class TraderStateMsg
{
	/// <summary>The trader's world position (its own transform).</summary>
	[ProtoMember(1)]
	public NetVector2Msg Position { get; set; } = new();

	[ProtoMember(2)]
	public float Reputation { get; set; }

	[ProtoMember(3)]
	public float Hostility { get; set; }

	[ProtoMember(4)]
	public int ValueGiven { get; set; }

	[ProtoMember(5)]
	public int TotalValueGiven { get; set; }

	[ProtoMember(6)]
	public byte FreeAmount { get; set; }

	[ProtoMember(7)]
	public bool FreeDressing { get; set; }

	[ProtoMember(8)]
	public bool DidHug { get; set; }

	[ProtoMember(9)]
	public bool DidMove { get; set; }

	[ProtoMember(10)]
	public bool StartedConvo { get; set; }

	[ProtoMember(11)]
	public float HaggleAmount { get; set; }

	/// <summary>0 means success. A purchase refusal in a receipt applies only to the purchase it names.</summary>
	[ProtoMember(12)]
	public byte RejectedAction { get; set; }

	[ProtoMember(13)]
	public TraderItemMsg[] Items { get; set; } = [];

	/// <summary>A nonempty ID makes this frame a private receipt with no stock state to apply.</summary>
	[ProtoMember(14)]
	public Guid RequestId { get; set; }

	/// <summary>The already published world item for an accepted purchase.</summary>
	[ProtoMember(15)]
	public ulong PurchasedItemId { get; set; }

	/// <summary>The native buyer gains happiness and trade experience when the sale used regular stock.</summary>
	[ProtoMember(16)]
	public bool RewardBuyer { get; set; }

	/// <summary>Stable spawn position for a trader that may have moved.</summary>
	[ProtoMember(17)]
	public NetVector2Msg? Origin { get; set; }

	/// <summary>Host's current native movement destination.</summary>
	[ProtoMember(18)]
	public NetVector2Msg? MoveTarget { get; set; }

	/// <summary>The actor applies personal effects once, independently of stock snapshots.</summary>
	[ProtoMember(19)]
	public TraderReaction Reaction { get; set; }
}
