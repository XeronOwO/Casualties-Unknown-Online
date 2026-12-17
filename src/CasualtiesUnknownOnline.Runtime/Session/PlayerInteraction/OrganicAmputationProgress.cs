using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>One continuation on an existing Stage 3 session. At most one patient write is
/// in flight; the latest cumulative sample replaces any unsent intermediate sample.</summary>
internal sealed class OrganicAmputationProgress(ulong checkId, WorldGenerationMsg generation, AmputationRules rules)
{
	internal AmputationRules Rules { get; } = rules;
	internal ulong CheckId { get; } = checkId;
	internal WorldGenerationMsg Generation { get; } = generation;
	internal int Sequence;
	internal float Progress;
	internal float Exposure;
	internal float AppliedExposure;
	internal float? FinalExposure;
	internal bool Closing;
	internal bool Committed;
	internal ProstheticRemovalInstructionMsg? Outstanding;
	internal bool TerminalSent => Outstanding?.OrganicTerminalExposure.HasValue == true;
}
