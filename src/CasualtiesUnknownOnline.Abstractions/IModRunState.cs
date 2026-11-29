namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>A snapshot of the committed run baseline held by the local client.</summary>
[ApiStability(ApiStabilityLevel.Experimental)]
public interface IModRunState
{
	/// <summary>The current run's identity. It persists across layer changes.</summary>
	ulong RunId { get; }

	/// <summary>The zero-based generation index within this run.</summary>
	int LayerIndex { get; }

	/// <summary>The game's biome depth. A single generation can skip a biome.</summary>
	int BiomeDepth { get; }

	/// <summary>The number of completed endless resets in the committed baseline.</summary>
	int EndlessLoops { get; }

	/// <summary>Whether the run uses the tutorial world.</summary>
	bool IsTutorial { get; }
}
