using System.Collections.Generic;
using System.Linq;

namespace CasualtiesUnknownOnline.GameState.Domains.World;

/// <summary>
/// The authoritative run identity and world-generation baseline owned by the
/// kernel. The raw <c>RandomState</c> is the game's only seed carrier (the game
/// has no numeric seed); run settings are typed so every domain can replay the
/// same run without reading Unity globals.
///
/// The two rarity multipliers belong here because world generation CONSUMES
/// them: the game accumulates them during generation (<c>WorldGeneration.cs:1061-1062</c>
/// per layer, plus the Start-time trap term at <c>:257</c>) and every loot/trap
/// distribution of a layer is scaled by them, so a side that generates the layer
/// with the game's fresh 1.0 instead of the run's current value produces a
/// different world. They are part of the generation boundary capture — the same
/// instant the RNG state is taken — because the game never changes them while a
/// layer is running.
/// </summary>
public sealed record RunState(
	ulong RunId,
	byte[] RandomState,
	byte BiomeOverride,
	byte BiomeDepth,
	int TotalTraveled,
	bool LoadedRun,
	IReadOnlyList<RunSetting>? RunSettings = null,
	int LayerIndex = 0,
	float LootRarityMultiplier = RunRarityMultipliers.Neutral,
	float TrapRarityMultiplier = RunRarityMultipliers.Neutral,
	RunEnding Ending = RunEnding.None,
	int EndlessLoops = 0,
	bool IsMercRun = false,
	LayerModifierDraw? Modifier = null,
	ulong? MercenaryActivator = null)
{
	/// <summary>Stable identities assigned to the personal Merc story at the surface exit.</summary>
	public IReadOnlyList<ulong> MercenaryEndingPlayers { get; init; } = [];

	/// <summary>One sample from the initial generation state, retained across layer changes.</summary>
	public uint SkySample { get; init; }

	public IReadOnlyList<LayerModifierChange> ModifierChanges { get; init; } = [];

	public ulong ModifierRevision => ModifierChanges.Count == 0 ? 0 : ModifierChanges[^1].Revision;

	public bool IsTutorial => BiomeOverride == 1;

	/// <summary>The scanner can start the route after chip placement. Only a descent promotes it to generation input.</summary>
	public bool MercenaryActive => IsMercRun || MercenaryActivator.HasValue;

	internal bool MayActivateMercenary => !IsMercRun && BiomeOverride == 0 && BiomeDepth == 0
		&& !(RunSettings?.Any(s => (s.Key is "unchipped" or "endless") && s.BoolValue) ?? false);

	internal bool HasValidDecisions => (Modifier is null || Modifier.Fits(this))
		&& ModifierChanges is not null && LayerModifierChange.Valid(ModifierChanges)
		&& (!MercenaryActivator.HasValue || MayActivateMercenary)
		&& Ending is RunEnding.None or RunEnding.SurfaceBreach or RunEnding.Merc
		&& MercenaryEndingPlayers is not null
		&& MercenaryEndingPlayers.All(id => id != 0)
		&& MercenaryEndingPlayers.SequenceEqual(MercenaryEndingPlayers.Distinct().OrderBy(id => id))
		&& ((Ending == RunEnding.Merc) == (MercenaryEndingPlayers.Count != 0));
}
