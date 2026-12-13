namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>
/// Whether the host result waits for the native draw, corrects a settled layer or repeats an applied result.
/// </summary>
internal readonly struct LayerModifierDecision
{
	internal enum Action
	{
		Apply, // apply now (outside a generation, not yet applied)
		Pending, // the world is still generating — defer to the pump
		Drop, // already applied — the snapshot of the layer's own roll or a periodic repeat
	}

	internal Action Next { get; init; }

	internal bool IndexDisagrees { get; init; }

	internal bool BaselineDiverged { get; init; }
}
