using System;
using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>
/// A reliable guest-to-host trader interaction. A nonempty request ID
/// links the shared decision to a private reply for the acting character.
/// The host broadcasts the resulting trader state in <see cref="TraderStateMsg"/>.
/// </summary>
[ProtoContract]
public sealed class TraderActionMsg
{
	[ProtoMember(1)]
	public TraderActionKind Action { get; set; }

	/// <summary>The trader's world position — the host locates its own trader by it (position-keyed).</summary>
	[ProtoMember(2)]
	public NetVector2Msg Position { get; set; } = new();

	/// <summary>Item type for the native interaction. A purchase also names the full offer.</summary>
	[ProtoMember(3)]
	public string ItemId { get; set; } = "";

	/// <summary>
	/// Purchase: the price shown to the buyer. GiveItem: the credit the acting side's own giveaway produced — <c>TraderScript.GiveItem</c>'s
	/// <c>min(item.Stats.GetValue(item), MAX_VALUE_GIVEN - totalValueGiven)</c> read from its own
	/// <c>totalValueGiven</c> delta. The number is a CLAIM about the acting side's live item, so it is
	/// judged against <see cref="ItemInstanceId"/>'s row on the host (the claim is clamped to the host's
	/// own derivation; a disagreement is answered, never refused, because the host's row can be a frame
	/// behind). <c>ItemInfo.GetValue</c> reads the item INSTANCE — its <c>condition</c>, a magazine's
	/// remaining <c>rounds/maxRounds</c> and a container's liquid <c>stack</c> — so
	/// <see cref="ItemId"/> alone could never reproduce it.
	/// </summary>
	[ProtoMember(4)]
	public int ItemValue { get; set; }

	/// <summary>
	/// GiveItem: the instance id of the item the acting side handed over — the item the host judges
	/// <see cref="ItemValue"/> against. The value itself is instance state (see <see cref="ItemValue"/>),
	/// and the instance's own row is the only place the host holds that state, so the give names the item
	/// rather than trusting a type id. 0 = the report names no instance (an item this client never bound);
	/// the host refuses that claim by name because it holds no state to judge it against. Other action
	/// kinds leave it 0.
	/// </summary>
	[ProtoMember(9)]
	public ulong ItemInstanceId { get; set; }

	/// <summary>
	/// MeetPlayer: the acting player's reputation modifier chain (the game reads
	/// the player's body state — INT, dirtiness, the held gun, mindWipe, brain
	/// health, happiness, hearing; TraderScript.cs:113-137). A deterministic
	/// function of the acting player's own body, computed on the acting side —
	/// the host rolls only the random base. The chain contains ONE
	/// multiplicative step (mindWipe's ×0.7 lands mid-chain, on
	/// base + <see cref="ReputationOffset"/>), so the pre-scale additions,
	/// the scale and the post-scale additions travel separately:
	/// reputation = (base + Offset) × Scale + PostOffset.
	/// </summary>
	[ProtoMember(5)]
	public float ReputationOffset { get; set; }

	[ProtoMember(6)]
	public float ReputationScale { get; set; } = 1f;

	[ProtoMember(7)]
	public float ReputationPostOffset { get; set; }

	/// <summary>
	/// Acting-player state bits the trader's methods read from the player's
	/// body: bit0 Bleeding (MeetPlayer's bandage stock entry,
	/// totalBleedSpeed &gt; 0.001), bit1 HasGun (MeetPlayer's hostility bump and
	/// Threaten's success lerp), bit2 Dirty (TryHug's failure gate,
	/// dirtyness &gt; 50), bit3 Dune (character restrictions and threats),
	/// bit4 a present bite site, bit5 a prosthetic at that site.
	/// </summary>
	[ProtoMember(8)]
	public byte PlayerFlags { get; set; }

	/// <summary>One purchase, bargain, hug or request to move, including retries.</summary>
	[ProtoMember(10)]
	public Guid RequestId { get; set; }

	/// <summary>Purchase: the listing the buyer selected. The host matches it against its own stock.</summary>
	[ProtoMember(11)]
	public TraderItemMsg? PurchaseOffer { get; set; }

	/// <summary>Stable spawn position for a trader that may have moved.</summary>
	[ProtoMember(12)]
	public NetVector2Msg? Origin { get; set; }

	public const byte FlagBleeding = 1;

	public const byte FlagHasGun = 2;

	public const byte FlagDirty = 4;

	public const byte FlagDune = 8;

	/// <summary>The acting body selected a present limb before requesting a Dune bite.</summary>
	public const byte FlagBiteSite = 16;

	public const byte FlagProstheticSite = 32;
}
