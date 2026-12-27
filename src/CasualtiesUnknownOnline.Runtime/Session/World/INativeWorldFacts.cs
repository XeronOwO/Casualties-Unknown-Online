using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>
/// The world facts that only the Game Adapter can read back and re-apply: the
/// DECIDED values a layer's generation produced but the Runtime cannot see —
/// keypad codes and geyser liquid types — plus the partial block damage, which
/// has NO Runtime table at all and lives only in the GAME's own list. Keypads and
/// geysers are captured with their entity's world position, which is the identity
/// (both sides regenerate the same object at the same place); the damage table is
/// keyed by its block cell.
///
/// It is the native half of <see cref="IWorldFactSource"/> and is deliberately
/// OPTIONAL: a build that registers no implementation captures and restores no
/// native fact, which is the layer-end path (a layer-end cut writes no in-layer
/// fact at all, so nothing is lost silently). A caller that HAS one captures it
/// into the cut and applies it after the Runtime facts.
///
/// The capture/apply split follows the game's own lifetime: every table here
/// exists only while a GENERATED world object does. A restore therefore cannot
/// write them at the Continue click — the world is still generating, and the
/// entities a keypad code or a geyser type belongs to do not exist yet. The
/// adapter holds the handed-over values and applies them at the world-entry edge
/// (the host's first frame after the generation completed, the same seam the
/// world-entry broadcasts use), which is why the apply methods are
/// "carry these until the world exists" rather than an immediate write. The
/// adapter must NOT try to write while the world object is absent.
///
/// The partial block damage has its own kind in the file
/// (<c>native-block-damage</c>) because only this port can read and write the
/// list it lives in. CUO keeps no copy of it: a second bounded registry beside
/// the game's own 128-entry list is exactly what let the two sets drift, so the
/// registry was DELETED rather than taught the same eviction. The kind is carried
/// by the PAYLOAD the caller hands over, so an implementation never has to guess
/// where a row belongs.
/// </summary>
public interface INativeWorldFacts
{
	/// <summary>
	/// ONE read of every native table the cut carries: the decided keypad codes,
	/// the geyser liquid types and the game's OWN partial block-damage list
	/// (<c>WorldGeneration.world.blockDamages</c> — the live table the game breaks
	/// blocks from, including damage CUO's report hooks never observed). All three
	/// are read at one instant, and a table that cannot be read is reported
	/// through <see cref="NativeWorldFactCapture.Failure"/> instead of coming back
	/// as "empty" (which the save layer could not tell apart from a real one).
	/// </summary>
	NativeWorldFactCapture Capture();

	/// <summary>
	/// The game's own partial-damage list, and ONLY that — the late-joiner
	/// snapshot's read (world entry / reconnect / the 60 s resend). It is
	/// deliberately narrower than <see cref="Capture"/>: reading the keypad codes
	/// GENERATES the ones the game has not rolled yet
	/// (<c>KeypadMinigame.GenerateCode</c> consumes the host's random stream), so a
	/// damage snapshot must not move that roll. Null = the list could not be read
	/// (there is no live world); an empty list is a real empty table.
	/// </summary>
	IReadOnlyList<BlockDamageEntryMsg>? CaptureBlockDamages();

	/// <summary>
	/// Whether a live world is present to answer <see cref="LiveBuildingHealthAt"/>.
	/// This is a separate question from the answer itself: a cut taken where no world
	/// exists cannot say whether a building still stands, and "unknown" must keep the
	/// kernel's facts rather than record every named building as destroyed.
	/// </summary>
	bool CanReadLiveBuildings { get; }

	/// <summary>
	/// The health the live world's own building at this world point carries, or null
	/// when no building entity stands there. The lookup is the same point query the
	/// restore uses to apply a health row, so a cut and its restore address one fact
	/// the same way.
	///
	/// The game destroys a building whose support the blast removed WITHOUT reporting
	/// it, so the kernel's last positive health for that building names an entity the
	/// world no longer has; a cut that stored it would be refused by its own restore
	/// (measured 2026-11-17: a cut named health 1437.9 at cell (5,492) whose building
	/// the blast had already felled, and the continue reported the row as refused).
	/// Reading the live world at the cut instant records that building as destroyed
	/// instead, which is what the world shows.
	/// </summary>
	float? LiveBuildingHealthAt(EntityPosition position);



	/// <summary>
	/// The live recipe table's UNLOCKED indices — every recipe that currently
	/// draws no INT requirement (<c>Recipe.INT == 0</c>, the state the game's OWN
	/// blueprint use writes, <c>Item.cs:4284</c>). This is the recipe-unlock
	/// backfill's read (sync-coverage audit I6), and both halves of it are the
	/// same fact: the host's world-entry / 60 s repair set and a guest's
	/// re-reported set are read from the same table at send time.
	///
	/// Deliberately narrower than <see cref="CaptureRunFields"/>: no
	/// <c>hasMadeBefore</c> (a per-player crafting history, not a run fact) and no
	/// clock. Null = the table could not be read (no live world, or a slot this
	/// build cannot describe); an EMPTY list is a real "nothing is unlocked"
	/// table, which is why a caller must never send one as if it were a refusal —
	/// the set is unlock-only, so an empty one asks for no write at all.
	/// </summary>
	IReadOnlyList<int>? CaptureUnlockedRecipeIndexes();

	/// <summary>
	/// The live table's CUO-owned shared Intelligence discoveries. They are
	/// projected through <c>Recipe.specialKnown</c> on each client, but remain
	/// separate from native special-known facts such as the mercenary scarf and
	/// from blueprint unlocks. Null means the table cannot be read.
	/// </summary>
	IReadOnlyList<int>? CaptureSharedRecipeVisibilityIndexes();

	/// <summary>
	/// Capture the live rarity multipliers, run clock, recipe unlocks and layer timer together.
	///
	/// Separate from <see cref="Capture"/> because it is safe at every seam — it
	/// rolls no random value — so the layer-end cut carries them too (a cut that
	/// did not would let a continued world start its clock at zero and re-lock
	/// every recipe). A reader that met no live world reports the failure instead
	/// of returning defaults.
	/// </summary>
	NativeRunFields CaptureRunFields();

	/// <summary>
	/// Host only: a RESTORED cut's run clock base (and, when the archive carries one, the
	/// layer's already-spent time) is waiting for the world. The adapter writes the clock when
	/// a live world can take it (the world does not exist at the Continue click, and
	/// <c>WorldGeneration.Start</c> derives the layer's time limit from the clock before any
	/// later seam); the layer timer waits one seam longer, because the game zeroes it while the
	/// generation finishes (see <see cref="TryWritePendingLayerTimer"/>).
	/// <paramref name="layerTimeSpent"/> null = a layer-end cut, or an archive
	/// written before the value was carried. The rarity multipliers are NOT handed over
	/// here — they ride the restored run baseline, which the generation-parameter path
	/// applies. The recipe unlock table is not handed over here either: it needs the world's
	/// COMPLETE recipe table, so it goes through <see cref="ApplyRecipeUnlocks"/> and lands
	/// at the world-entry seam.
	/// </summary>
	void ApplyCutRunFields(float savedRunTime, float? layerTimeSpent);

	/// <summary>
	/// Host only: stage the recipe table and the checkpoint's mercenary status together.
	/// The flag may have changed after generation and reveals the scarf recipe. The game
	/// rebuilds <c>Recipes.recipes</c> in <c>WorldGeneration.Awake</c> and CUO's
	/// mod-content provider appends the custom recipes on a LATER Update frame
	/// (<c>GameAdapterRecipeContentProvider</c>) — a row written before that would
	/// name a recipe the table does not have yet.
	/// </summary>
	void ApplyRecipeUnlocks(IReadOnlyList<SaveRecipeUnlockRow> recipes, bool isMercRun);

	/// <summary>
	/// Both roles: apply the run baseline's generation-boundary rarity multipliers.
	/// They belong to the baseline (a layer's loot/trap distribution is scaled by
	/// them), so a side that generates with the game's fresh 1f builds a different
	/// layer than the run's authority. Returns false when there is no live world
	/// yet (the host's Continue click runs before the scene loads) — the values are
	/// then held for <see cref="TryWritePendingRunFields"/>.
	/// </summary>
	bool ApplyRunGenerationMultipliers(float lootRarityMultiplier, float trapRarityMultiplier);

	/// <summary>
	/// Host only: ONE read of the two clocks the kernel run baseline does not hold — the
	/// run clock's CURRENT TOTAL (<c>SaveSystem.savedRunTime + world.realTimeElapsed</c>,
	/// the value the game's own save carries) and the layer's radiation-timer accounting
	/// (<c>layerTimeSpent</c> / <c>maxTimePerLayer</c>). Read where a member is brought up
	/// to date — the sender re-reads it AT EACH SEND (the world-entry group and the 60 s
	/// repair), so the total a joining member receives is the one valid at its own entry —
	/// and at the generation boundary, which is the last instant the old world's totals are
	/// the current ones and the base the new scene must derive from.
	///
	/// The value is not a generation INPUT: nothing about the layer's shape is generated
	/// from a clock, so it does not ride the run baseline. The generation stamp is added by
	/// the Runtime when the message is sent — the kernel run baseline is its authority on
	/// both sides. An unreadable read is <see cref="RunClockFacts.Unreadable"/>, never a
	/// zero pair, and a send whose read fails sends nothing: the receiver maps the total
	/// onto its own world epoch (see <see cref="ApplyRunFacts"/>), so a stale total would be
	/// mapped as if it described the current moment.
	/// </summary>
	RunClockFacts CaptureRunClockFacts();

	/// <summary>
	/// Both roles: the run clock TOTAL and layer timer a peer read off its live world at a
	/// send point (the world-entry message and the 60 s repair). The clock is mapped onto
	/// THIS world's own epoch before it is written — the elapsed this world has already run
	/// is subtracted, because the game's own display derives
	/// <c>savedRunTime + realTimeElapsed</c> and this world started its counter at its own
	/// entry — and is written into the live world when one exists, otherwise held for
	/// <see cref="TryWritePendingRunFields"/>; the layer timer is offered to
	/// <see cref="TryWritePendingLayerTimer"/> at once, and — because the game zeroes the
	/// value while the generation finishes — it stays pending for the world-entry edge when
	/// the world is not ready yet, while a member that is ALREADY in the world (the 60 s
	/// repair) takes it immediately. The write never moves either value backwards: the
	/// mapped clock is written at most once per world (a later total maps back onto the same
	/// base and is kept), and the layer timer only when it advances. An unreadable capture
	/// (<see cref="RunClockFacts.Failure"/>) writes nothing and is named, so the receiver
	/// keeps its own clock.
	/// </summary>
	void ApplyRunFacts(RunClockFacts facts);

	/// <summary>
	/// Both roles: a generation boundary is starting a NEW world — the per-world
	/// once-only clock marker is re-armed and any value still waiting for the old world
	/// is dropped. Without this a new layer would keep the previous world's final clock
	/// (or write a value captured in the layer being replaced onto the new one).
	/// </summary>
	void SettleRunClockFacts();

	/// <summary>
	/// Write every restored or received run value the native save slot can take, into
	/// the live world: the run clock base and the layer limit. Called from the slot the
	/// native <c>SaveSystem.TryLoadGame</c> used to run in, before
	/// <c>WorldGeneration.Start</c> derives the layer's state, and again at the
	/// world-entry edge (where a member that joined a run in progress takes the clock the
	/// host sent). The world object normally exists at that slot
	/// (<c>WorldGeneration.Awake</c> assigns it before <c>Start</c>), so a <c>false</c>
	/// return means the caller met a composition that has no live world at all and the
	/// values stay pending for the next seam — never written, never silently dropped.
	///
	/// The LAYER TIMER is deliberately NOT written here: this slot runs before the
	/// generation coroutine, and <c>WorldGeneration.FinishWorldGeneration</c> zeroes
	/// <c>layerTimeSpent</c> on its first line, so a timer written now is erased and the
	/// continued layer restarts its radiation countdown. It waits for
	/// <see cref="TryWritePendingLayerTimer"/> at the world-entry seam.
	/// The recipe unlock table is not waiting here either: it needs the world's complete
	/// recipe table and is read through <see cref="ReadPendingRestore"/> at the
	/// world-entry seam instead.
	/// </summary>
	bool TryWritePendingRunFields();

	/// <summary>
	/// Both roles: write the layer timer a cut or a peer handed over, into the live
	/// world. The implementation refuses while there is no live world OR the world is
	/// still generating — <c>WorldGeneration.FinishWorldGeneration</c> zeroes
	/// <c>layerTimeSpent</c> at its start and <c>generatingWorld</c> only falls at its
	/// end, so an earlier write is erased — and the value then stays pending with a
	/// <c>false</c> return. The guard lives here so no caller can erase the timer by
	/// calling too early; the callers are the world-entry edge (the first seam after the
	/// generation) and the application of a message that reached a member already in the
	/// world. The timer only ever moves forward: a value that does not advance the live
	/// timer is consumed without writing.
	/// </summary>
	bool TryWritePendingLayerTimer();

	/// <summary>Host only: apply the restored keypad codes absolutely (replace, never merge).</summary>
	void ApplyKeypadCodes(IReadOnlyList<KeypadEntryMsg> codes);

	/// <summary>Host only: apply the restored geyser liquid types absolutely.</summary>
	void ApplyGeysers(IReadOnlyList<GeyserStateEntryMsg> geysers);

	/// <summary>Holds an authoritative generated geyser layout for the restored layer. Null denotes a legacy cut.</summary>
	void ApplyGeneratedGeysers(IReadOnlyList<SaveGeneratedGeyserPlacement>? placements);

	/// <summary>Queues an archived spike layout for the live world-entry seam.</summary>
	void ApplyGeneratedSpikes(IReadOnlyList<SaveGeneratedSpikePlacement>? placements);

	/// <summary>Stages saved trader state for the regenerated layer.</summary>
	void StageTraders(IReadOnlyList<SaveTraderState> traders);

	/// <summary>
	/// Host only: apply the restored entries of the game's partial-damage list
	/// absolutely (replace, never merge). A row this list's own cap refuses is
	/// named by the LIVE-WORLD replay, which returns every write's applied/refused
	/// counts — the account a restore's caller reads (the restore-report
	/// completeness rule of the format doc §6).
	/// </summary>
	void ApplyBlockDamages(IReadOnlyList<BlockDamageEntryMsg> damages);

	/// <summary>
	/// Host only: restored native values are waiting for the world-entry seam —
	/// the adapter holds them because the world they belong to does not exist yet.
	/// False for every normal run.
	/// </summary>
	bool HasPendingRestore { get; }

	/// <summary>
	/// Host only: read the waiting restored values WITHOUT consuming them. A
	/// generation that cannot take every value must keep them for the retry, so
	/// the replay reads first and commits only after the live world has them all.
	/// <see cref="NativeWorldFactRestore.Empty"/> when nothing is pending.
	/// </summary>
	NativeWorldFactRestore ReadPendingRestore();

	/// <summary>Host only: the waiting restored values ARE in the live world — the handover is done, and a second generation must never be handed the same set.</summary>
	void CommitPendingRestore();

	/// <summary>
	/// Host only: a run that will never reach the world-entry seam supersedes the
	/// waiting values — a refused or abandoned Continue, or the end of the
	/// session. Without this the NEXT run's first generation would be mistaken for
	/// the generation the cut was restored for and would receive the old world's
	/// keypad codes, geyser liquid types, block damage, run clock and recipe
	/// unlocks.
	/// </summary>
	void CancelPendingRestore();
}
