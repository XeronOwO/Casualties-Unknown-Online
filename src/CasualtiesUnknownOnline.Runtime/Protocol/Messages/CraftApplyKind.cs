namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>
/// The host classifies each entry before relaying the craft. Guests apply carried
/// retirements to the crafter's clone and project world changes from kernel batches.
/// </summary>
public enum CraftApplyKind
{
	/// <summary>No action on the receivers: a Changed entry belongs to the reporting side's own carried record (the host adopts it), and a Destroyed entry the host could not attribute to the sender is skipped by both halves.</summary>
	None = 0,

	/// <summary>A world item retained with updated data.</summary>
	WorldCorrection = 1,

	/// <summary>A consumed world item.</summary>
	WorldDestroy = 2,

	/// <summary>A Destroyed carried row the host attributed to the report's sender (its transfer table, or its kernel row when the registration was lost) — the receivers retire THAT owner's clone fact-table row.</summary>
	CarriedRetire = 3,
}
