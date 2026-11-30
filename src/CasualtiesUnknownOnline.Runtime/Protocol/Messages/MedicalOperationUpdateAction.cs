namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>
/// The semantic action carried by one generic medical operation update.
/// Meaning depends on <see cref="MedicalOperationKind"/>: wraps are bandage
/// progress, hits are dislocation hits, cuts are amputation cut-progress,
/// stages/Shock are defibrillator transitions.
/// </summary>
public enum MedicalOperationUpdateAction : int
{
	None = 0,
	Wrap = 1,
	Hit = 2,
	Cut = 3,
	Stage = 4,
	Shock = 5,

	/// <summary>One chest compression (`MedicalOperationKind.Cpr`); the message's value is the operator's interval between presses, in seconds.</summary>
	Compress = 6,

	/// <summary>One ventilation (`MedicalOperationKind.Cpr`); the value is the interval since the previous breath, in seconds.</summary>
	Ventilate = 7,

	/// <summary>A completed native repair patch. Value1 is its sequence and Flag1 selects bone repair.</summary>
	RepairPatch = 8,
}
