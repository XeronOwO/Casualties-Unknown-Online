using System.Collections.Generic;
using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>
/// Host → relevant clients: authoritative in-progress state for one medical
/// operation. This is NOT terminal; <see cref="MedicalOperationEndCommittedMsg"/>
/// is the only final result.
/// </summary>
[ProtoContract]
public sealed class MedicalOperationStateMsg
{
	[ProtoMember(1)]
	public ulong OperationId { get; set; }

	[ProtoMember(2)]
	public ulong OperatorSteamId { get; set; }

	[ProtoMember(3)]
	public ulong TargetSteamId { get; set; }

	[ProtoMember(4)]
	public ulong ItemInstanceId { get; set; }

	/// <summary>The limb the session runs on; -1 when the operation carries none. Stored through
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
	public int Sequence { get; set; }

	[ProtoMember(8)]
	public CharacterItemMsg? ItemAfter { get; set; }

	[ProtoMember(9)]
	public CharacterHealthMsg? TargetHealth { get; set; }

	[ProtoMember(10)]
	public List<CharacterLimbMsg> TargetLimbs { get; set; } = [];

	/// <summary>
	/// The operation category. The receiving client ROUTES on it — the target's own body write and
	/// the display/fact-table update are two separate branches — so every builder names its own kind
	/// and the default is <see cref="MedicalOperationKind.None"/> rather than a plausible injection.
	/// </summary>
	[ProtoMember(12)]
	public MedicalOperationKind Kind { get; set; }

	/// <summary>Generic action progress for Stage 3 actions (bandage consumed fraction, amputation cut, defibrillator stage).</summary>
	[ProtoMember(13)]
	public float ActionProgress { get; set; }

	/// <summary>
	/// The drained amounts this delta committed, for the TARGET's own client to
	/// apply to its own body through the game's native injection path. Every
	/// other recipient ignores it: the effect belongs to the affected side.
	/// </summary>
	[ProtoMember(14)]
	public List<LiquidStackMsg> AppliedDose { get; set; } = [];

	/// <summary>Shared shrapnel session piece state (empty for injection).</summary>
	[ProtoMember(11)]
	public List<ShrapnelPieceMsg> ShrapnelPieces { get; set; } = [];

	/// <summary>
	/// True when this delta consumed the operator's item. <see cref="ItemAfter"/> is then null, and
	/// without this flag the operator cannot tell "no item change" from "the item is gone": its local
	/// Item object would survive, holding the open minigame on screen after the last wrap.
	/// </summary>
	[ProtoMember(15)]
	public bool ItemDestroyed { get; set; }

	/// <summary>True for a committed prosthesis patch on a broken limb.</summary>
	[ProtoMember(16)]
	public bool RepairsBone { get; set; }

	/// <summary>Type and fraction of the roll charged for this step, even when the roll is now gone.</summary>
	[ProtoMember(17)]
	public string? DressingId { get; set; }

	[ProtoMember(18)]
	public float DressingFraction { get; set; }

	/// <summary>Holder of the selected supply. Zero denotes the operator's own item.</summary>
	[ProtoMember(19)]
	public ulong ItemOwnerSteamId { get; set; }
}
