namespace CasualtiesUnknownOnline.GameState.Domains.World;

/// <summary>A completed native roll. Index -1 is a miss. Both outcomes have an RNG continuation.</summary>
public sealed record LayerModifierDraw(int Index, byte[] InitializationState)
{
	public static bool RollsOn(byte biomeOverride, int depth) => biomeOverride == 0 && depth is not (9 or 11);
	internal bool Fits(RunState run) => RollsOn(run.BiomeOverride, run.BiomeDepth) && Index >= -1
		&& InitializationState is { Length: > 0 } && InitializationState.Length == run.RandomState?.Length;
}
