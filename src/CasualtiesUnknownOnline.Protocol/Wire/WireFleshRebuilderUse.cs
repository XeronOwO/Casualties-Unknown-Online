using ProtoBuf;

namespace CasualtiesUnknownOnline.Protocol.Wire;

/// <summary>One committed stock treatment, scoped to the outer batch's run and this patient life.</summary>
[ProtoContract]
public sealed class WireFleshRebuilderUse
{
	[ProtoMember(1)]
	public ulong TreatmentId { get; set; }

	[ProtoMember(2)]
	public int LayerIndex { get; set; }

	[ProtoMember(3)]
	public int PatientDeaths { get; set; }

	[ProtoMember(4)]
	public int Effect { get; set; }

	[ProtoMember(5)]
	public int HeadIndex { get; set; }

	[ProtoMember(6)]
	public ulong RunEpoch { get; set; }
}
