using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.Persistence;

/// <summary>
/// The native values one cut reads that the kernel's run baseline does NOT hold
/// (§3.4, <c>run.json</c>'s <c>native-run-fields</c> row):
///
/// - <see cref="SavedRunTime"/> is the run clock base — the game writes
///   <c>SaveSystem.savedRunTime + WorldGeneration.world.realTimeElapsed</c> into
///   its save (<c>SaveSystem.cs:165</c>) and reads it back into
///   <c>savedRunTime</c> (<c>:439</c>), which is what
///   <c>WorldGeneration.TotalRunTime</c> adds the current layer's elapsed time
///   to. A cut has to read it at the cut instant because it grows every frame
///   inside a layer.
/// - <see cref="Recipes"/> is the recipe table's unlock state
///   (<c>Recipes.recipes[].hasMadeBefore</c> / <c>.INT</c>, written at
///   <c>SaveSystem.cs:151-157</c>, read at <c>:442-447</c>). A recipe domain
///   would own it later; until one exists, the archive carries the game's own
///   rows so a continued world does not silently re-lock everything the player
///   learned to craft.
///
/// The run baseline holds the rarity multipliers and route used to generate this layer.
/// This row preserves the live route even if the host activated it during the layer.
///
/// A field this row could not read is the ABSENCE of the row, and the restore
/// names it — never a quiet default.
/// </summary>
public sealed class SaveNativeRunFields
{
	/// <summary>
	/// The run clock base at the cut instant (seconds), exactly the game's own
	/// <c>runTime</c> value. It is read at the cut rather than at the generation
	/// boundary (where the run baseline's own fields are captured) because it grows
	/// every frame inside a layer.
	/// </summary>
	public float SavedRunTime { get; init; }

	/// <summary>
	/// Host's live value at the cut. A mid-layer activation takes effect after
	/// regeneration, alongside the saved recipes (SaveSystem.cs:495-499).
	/// </summary>
	public bool IsMercRun { get; init; }

	/// <summary>
	/// One row per entry of the game's recipe table, in table order. Written as a
	/// list (not a dictionary) because the native write/read pair is positional.
	/// </summary>
	public List<SaveRecipeUnlockRow> Recipes { get; init; } = [];

	/// <summary>
	/// The layer's own radiation-timer accounting at the cut instant
	/// (<c>WorldGeneration.world.layerTimeSpent</c>, seconds), null when the reader could
	/// not read it. A MID-RUN cut records it so a continued layer resumes the radiation
	/// line's countdown instead of restarting it (the native continue restarts it: its own
	/// save carries no such value and the game zeroes the timer when a layer finishes generating (<c>WorldGeneration.cs:3609</c>, <c>FinishWorldGeneration</c>)), and a
	/// LAYER-END cut records nothing here — the layer it names is regenerated, so the timer
	/// is the new layer's own. The LIMIT is deliberately not carried: the game recomputes
	/// <c>maxTimePerLayer</c> from the restored run settings.
	/// </summary>
	public float? LayerTimeSpent { get; init; }
}
