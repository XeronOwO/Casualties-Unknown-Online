using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>
/// The LIVE-WORLD half of a restored-world replay: the writes only the Game
/// Adapter can perform, because only it holds the game's own types. The Runtime
/// owns everything else — which restored facts a cut carries, the order they land
/// in, what is accounted and when the pending handover is finished — through
/// <see cref="RestoredWorldFactReplay"/>, so a replay is verifiable without a
/// running game.
///
/// Every write is ABSOLUTE: the restored cut is the whole truth for each table a
/// method names, and none of them merges.
/// </summary>
internal interface IRestoredWorldFactSink
{
	/// <summary>True when the live world exists and its generation has completed — the world-entry seam's precondition.</summary>
	bool IsWorldReady { get; }

	/// <summary>
	/// Write the restored block difference into the freshly generated world.
	/// Returns the rows it actually changed and the rows it could NOT write — the
	/// readiness check and this write are not atomic, so a world that vanished in
	/// between refuses every row, and the replay must not treat that as restored.
	/// </summary>
	LiveWorldWriteOutcome WriteBlockStates(IReadOnlyList<BlockStateEntryMsg> states);

	/// <summary>
	/// Replace the game's own partial-damage list with the restored rows — the cut
	/// is the whole truth for it, so the list is emptied first. Returns the rows the
	/// write took and the rows it refused; a world that vanished in between refuses
	/// every row.
	/// </summary>
	LiveWorldWriteOutcome ReplaceGameBlockDamages(IReadOnlyList<BlockDamageEntryMsg> rows);

	/// <summary>Write the restored keypad codes onto the live Openables. Returns the codes applied and the codes the live world had no Openable for.</summary>
	LiveWorldWriteOutcome ApplyKeypadCodes(IReadOnlyList<KeypadEntryMsg> codes);

	/// <summary>
	/// How many native geysers the live world holds at the moment of the write. The
	/// replay reports it beside the cut's row count, so a restore whose rows the live
	/// set refused names both numbers; the write itself goes out at once and is never
	/// held for this count to grow (2026-11-29: holding it applied 47 of 106 rows).
	/// </summary>
	int LiveGeyserCount { get; }

	/// <summary>Write the restored geyser liquid types. Returns the entries applied and the entries the live world had no geyser for.</summary>
	LiveWorldWriteOutcome ApplyGeysers(IReadOnlyList<GeyserStateEntryMsg> geysers);

	/// <summary>Reconciles the generated stock geysers before their saved liquid types are applied.</summary>
	bool ApplyGeneratedGeysers(IReadOnlyList<SaveGeneratedGeyserPlacement> placements);

	/// <summary>Restores the positions of generated spike traps before their spent state is applied.</summary>
	bool ApplyGeneratedSpikes(IReadOnlyList<SaveGeneratedSpikePlacement> placements);

	/// <summary>Applies the cut's stock and interaction state to each matching native trader.</summary>
	LiveWorldWriteOutcome ApplyTraders(IReadOnlyList<SaveTraderState> traders);

	/// <summary>
	/// Write the restored recipe unlock table. It lands HERE rather than at the
	/// native save slot because the game rebuilds <c>Recipes.recipes</c> in
	/// <c>WorldGeneration.Awake</c> and CUO's mod-content provider appends the custom
	/// recipes on a later Update frame: by the world-entry edge the table is the one
	/// this world will use, so a saved row's index means the recipe it meant. Returns
	/// the rows the live table took and the rows it has no recipe for (a mod update
	/// removed it) — the restore report names those.
	/// </summary>
	LiveWorldWriteOutcome ApplyRecipeUnlocks(IReadOnlyList<SaveRecipeUnlockRow> recipes);

	/// <summary>Restore the live mercenary status after recipe writes. False if the world or required scarf recipe is absent.</summary>
	bool ApplyMercRun(bool isMercRun);

	/// <summary>Write the restored radiation line. False when the live world has no line object to write it onto.</summary>
	bool ApplyRadiationLine(RadiationLineStateMsg line);

	/// <summary>
	/// Recreate placed native structure contents, then write the restored
	/// world-entity facts: the trap consumptions replayed onto
	/// the regenerated entities, the opened lockable entities applied through the
	/// same path the live relay uses (health = 0 plus a REMOTE death, so a death
	/// the saved world already rolled is not rolled a second time), and the
	/// building-entity health rows written with that same remote-death marking.
	/// Returns the rows the live world took and the rows it has no entity for —
	/// the regenerated layer is expected to hold the identical entities at the
	/// identical positions, so a missing one is divergence, not a detail.
	/// </summary>
	LiveWorldWriteOutcome ApplyWorldEntities(RestoredWorldEntityFacts facts);
}
