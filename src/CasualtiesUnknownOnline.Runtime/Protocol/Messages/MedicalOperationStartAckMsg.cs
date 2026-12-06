using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>
/// Host → operator: the authoritative verdict for a medical operation start and
/// the operation id that all subsequent updates/end/cancel messages use. A
/// rejected start carries no operation id.
/// </summary>
[ProtoContract]
public sealed class MedicalOperationStartAckMsg
{
	[ProtoMember(1)]
	public ulong OperationId { get; set; }

	[ProtoMember(2)]
	public bool Accepted { get; set; }

	[ProtoMember(3)]
	public string? RejectReason { get; set; }

	[ProtoMember(4)]
	public ulong OperatorSteamId { get; set; }

	[ProtoMember(5)]
	public ulong TargetSteamId { get; set; }

	[ProtoMember(6)]
	public ulong ItemInstanceId { get; set; }

	/// <summary>The limb the session runs on; -1 when the operation carries none. Stored through
	/// <see cref="MedicalLimbWire"/> so limb 0 is not omitted by protobuf's default-zero rule.</summary>
	public int LimbIndex
	{
		get => MedicalLimbWire.Decode(_limbIndexWire);
		set => _limbIndexWire = MedicalLimbWire.Encode(value);
	}

	[ProtoMember(7)]
	private int _limbIndexWire;

	/// <summary>The operation category; the builder always names it (the default is <see cref="MedicalOperationKind.None"/>).</summary>
	[ProtoMember(8)]
	public MedicalOperationKind Kind { get; set; }

	/// <summary>The patient is executing an immediate removal, not an operator saw minigame.</summary>
	[ProtoMember(9)]
	public bool ImmediateProstheticRemoval { get; set; }

	[ProtoMember(10)]
	public bool OrganicAmputationChecked { get; set; }
}
