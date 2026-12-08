namespace CasualtiesUnknownOnline.GameState.Domains.Players;

/// <summary>The narrow patient-side replay of a paid stock treatment. The outer item-use result
/// identifies the tool, payer, patient and selected limb; stock consumption travels as item events.</summary>
public sealed record CommittedFleshRebuilderUse(
	ulong TreatmentId,
	int LayerIndex,
	int PatientDeaths,
	FleshRebuilderEffect Effect,
	int HeadIndex,
	ulong RunEpoch);
