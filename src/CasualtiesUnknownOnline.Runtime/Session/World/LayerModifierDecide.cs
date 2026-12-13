using System;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

internal static class LayerModifierDecide
{
	/// <summary>The snapshot-index apply decision: the disagreement/baseline
	/// flags are diagnostics (the host's snapshot wins either way); the action
	/// is the apply flow.</summary>
	internal static LayerModifierDecision OnSnapshot(
		bool localDecided, int localIndex, byte[]? localEntryState,
		int snapshotIndex, byte[]? snapshotRandomState, int applied, bool generating)
	{
		return new LayerModifierDecision
		{
			Next = generating && !localDecided ? LayerModifierDecision.Action.Pending
				: snapshotIndex == applied ? LayerModifierDecision.Action.Drop
				: generating ? LayerModifierDecision.Action.Pending : LayerModifierDecision.Action.Apply,
			IndexDisagrees = localDecided && snapshotIndex != localIndex,
			BaselineDiverged = localEntryState is not null && snapshotRandomState is not null
				&& !localEntryState.AsSpan().SequenceEqual(snapshotRandomState),
		};
	}

	/// <summary>An explicit host miss (-1) also wins over a local draw.</summary>
	internal static int AtNativeDraw(int localIndex, int? pendingIndex) => pendingIndex ?? localIndex;
}
