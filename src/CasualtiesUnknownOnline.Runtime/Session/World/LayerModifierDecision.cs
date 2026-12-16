using System;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.Runtime.Time;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>One native generation, including the time spent in the final fade.</summary>
internal sealed class LayerModifierDecision(RunDecisionService decisions, bool guest, ITimeSource time)
{
	private readonly WorldReportGeneration? _generation = decisions.Generation;
	private long? _waitStart;
	private bool _requested;

	internal enum Status { Ready, Waiting, Cancelled, Aborted }
	internal LayerModifierDraw? Recorded { get; private set; }

	internal Status Poll()
	{
		if (guest && !decisions.SessionActive)
		{
			return Status.Cancelled;
		}
		if (_generation is null || _generation != decisions.Generation || decisions.Run is not { } run)
		{
			return Status.Aborted;
		}
		Recorded = run.Modifier;
		if (!guest || Recorded is not null || !LayerModifierDraw.RollsOn(run.BiomeOverride, run.BiomeDepth))
		{
			return Status.Ready;
		}

		var elapsed = time.NowMs - (_waitStart ??= time.NowMs);
		if (elapsed >= 60_000)
		{
			return Status.Aborted;
		}
		if (!_requested && elapsed >= 5_000)
		{
			_requested = true;
			decisions.RequestMissingDecision();
		}
		return Status.Waiting;
	}

	internal LayerModifierDraw Resolve(LayerModifierDraw native)
	{
		if (_generation is { } generation && generation == decisions.Generation)
		{
			Recorded ??= decisions.CommitDraw(generation, native);
			if (Recorded is not null)
			{
				return Recorded;
			}
		}
		throw new InvalidOperationException("Layer modifier used without a committed draw for this generation.");
	}
}
