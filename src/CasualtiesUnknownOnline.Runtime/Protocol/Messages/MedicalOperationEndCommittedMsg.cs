using System.Collections.Generic;
using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>
/// Host → relevant clients: the single terminal result for a medical
/// operation. It carries the exact committed ml and the final authoritative
/// item/target snapshot after that commit. No update or other terminal message
/// supersedes this result.
/// </summary>
[ProtoContract]
public sealed class MedicalOperationEndCommittedMsg
{
	[ProtoMember(1)]
	public ulong OperationId { get; set; }

	[ProtoMember(2)]
	public ulong OperatorSteamId { get; set; }

	[ProtoMember(3)]
	public ulong TargetSteamId { get; set; }

	[ProtoMember(4)]
	public ulong ItemInstanceId { get; set; }

	/// <summary>The limb the session ran on; -1 when the operation carries none. Stored through
	/// <see cref="MedicalLimbWire"/> so limb 0 is not omitted by protobuf's default-zero rule.</summary>
	public int LimbIndex
	{
		get => MedicalLimbWire.Decode(_limbIndexWire);
		set => _limbIndexWire = MedicalLimbWire.Encode(value);
	}

	[ProtoMember(5)]
	private int _limbIndexWire;

	[ProtoMember(6)]
	public float CommittedMl { get; set; }

	[ProtoMember(7)]
	public MedicalOperationTerminalReason TerminalReason { get; set; }

	[ProtoMember(8)]
	public CharacterItemMsg? ItemAfter { get; set; }

	[ProtoMember(9)]
	public CharacterHealthMsg? TargetHealth { get; set; }

	[ProtoMember(10)]
	public List<CharacterLimbMsg> TargetLimbs { get; set; } = [];

	/// <summary>
	/// The drained amounts of the last unreported delta, for the TARGET's own
	/// client to apply to its own body through the game's native injection path.
	/// Earlier deltas travelled on their own non-terminal state messages, so a
	/// terminal without a final delta carries this empty.
	/// </summary>
	[ProtoMember(11)]
	public List<LiquidStackMsg> AppliedDose { get; set; } = [];

	/// <summary>
	/// The operation category. The receiving client ROUTES on it — the target's own body write and
	/// the display/fact-table update are two separate branches — so every builder names its own kind
	/// and the default is <see cref="MedicalOperationKind.None"/> rather than a plausible injection.
	/// </summary>
	[ProtoMember(13)]
	public MedicalOperationKind Kind { get; set; }

	/// <summary>Generic final action progress for Stage 3 actions (bandage consumed fraction, amputation cut).</summary>
	[ProtoMember(14)]
	public float ActionProgress { get; set; }

	/// <summary>A newly-created item awarded to the operator by a removal action (splint/tourniquet). Null for all other actions.</summary>
	[ProtoMember(15)]
	public CharacterItemMsg? AwardedItem { get; set; }

	/// <summary>Final shared shrapnel piece state (empty for injection).</summary>
	[ProtoMember(12)]
	public List<ShrapnelPieceMsg> ShrapnelPieces { get; set; } = [];

	/// <summary>The patient's body already ran this operation; the snapshot is for observers only.</summary>
	[ProtoMember(16)]
	public bool ImmediateProstheticRemoval { get; set; }

	/// <summary>Holder of the selected supply. Zero denotes the operator's own item.</summary>
	[ProtoMember(17)]
	public ulong ItemOwnerSteamId { get; set; }
}
