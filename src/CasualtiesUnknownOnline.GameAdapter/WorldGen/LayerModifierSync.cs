using System;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.GameAdapter.WorldGen;

/// <summary>Resolve exactly once, after native placement and before Initialize can change the world.</summary>
internal sealed class LayerModifierSync(RunDecisionService decisions, ILogger<LayerModifierSync> log)
{
	private LayerModifierDecision? _decision;

	internal void Begin() => _decision = decisions.BeginGeneration();

	internal LayerModifierDecision.Status Poll()
	{
		var status = _decision?.Poll() ?? LayerModifierDecision.Status.Aborted;
		if (_decision?.Recorded is { } draw && (draw.Index >= LayerModifier.availableModifiers.Length
			|| !RandomStateSerializer.IsValid(draw.InitializationState)))
		{
			status = LayerModifierDecision.Status.Aborted;
		}
		if (status == LayerModifierDecision.Status.Aborted)
		{
			log.LogError("[LayerMod] Cannot finish generation without a matching decision for this layer.");
		}
		return status;
	}

	internal LayerModifierDraw Resolve(LayerModifierDraw native)
	{
		var draw = (_decision ?? throw new InvalidOperationException("No active generation.")).Resolve(native);
		if (native.Index != draw.Index || !native.InitializationState.AsSpan().SequenceEqual(draw.InitializationState))
		{
			log.LogWarning("[LayerMod] Local draw {Local} at {LocalState} differs from committed draw {Host} at {HostState}.",
				native.Index, BitConverter.ToString(native.InitializationState), draw.Index, BitConverter.ToString(draw.InitializationState));
		}
		log.LogInformation("[LayerMod] picked={Index} initialize={State} preserveDryLiquids={PreserveDryLiquids}",
			draw.Index, BitConverter.ToString(draw.InitializationState), draw.PreserveDryLiquids);
		return draw;
	}
}
