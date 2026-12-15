using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Persistence;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Persistence;

/// <summary>
/// The restored-world replay's contract: WHICH rows reach the live world, in
/// which order, and what happens to a cut the world cannot take yet. The writes
/// themselves belong to the Game Adapter (behind
/// <see cref="IRestoredWorldFactSink"/>), so this suite runs without a game.
///
/// The handover is a READ-THEN-COMMIT: a generation that cannot take every value
/// must keep BOTH halves pending, or a retry would write an empty cut over tables
/// the world never received.
/// </summary>
public sealed class RestoredWorldFactReplayTests
{
	/// <summary>
	/// The ONE restore attempt these suites drive: the kernel restore sequence the fake
	/// world-fact tables are applied with, the account is opened for, and the entity arm
	/// is stamped with. It is the identity a contribution is attributed by, so a suite
	/// that models a second restore passes its own value.
	/// </summary>
	private const ulong Attempt = 1;

	[Fact]
	public void ApplyIfPending_WithNothingPending_LeavesTheLiveWorldAlone()
	{
		var (replay, _, _, sink) = Build();

		replay.ApplyIfPending();

		Assert.Empty(sink.Calls);
	}

	[Fact]
	public void HasPending_WithOnlyTheItemReconcileOwed_KeepsTheGateTrue()
	{
		// A restore whose block diff, native handover and world-entity facts have all
		// landed can still owe the ITEM half: the generation has not reconciled its
		// objects against the restored world items yet. The world-entry seam asks this
		// gate BEFORE it decides whether to run the layer-boundary reset, and that
		// reset drops every world-rooted row — taking it here would erase the very set
		// the reconcile is about to materialize, and the loss would be silent.
		var items = new FakeRestoredWorldItemSource { Armed = true };
		var replay = new RestoredWorldFactReplay(
			new FakeWorldFactSource(),
			new FakeNativeWorldFacts(),
			new FakeRestoredWorldFactSink(),
			new RecordingLogger<RestoredWorldFactReplay>(),
			audit: null,
			worldEntities: null,
			restoredWorldItems: items);

		Assert.True(replay.HasPending);
	}

	[Fact]
	public void HasPending_WithEverySourceWiredAndOnlyTheItemReconcileOwed_KeepsTheGateTrue()
	{
		// The production shape: all four sources are wired (the composition root passes
		// the item control it already holds), and only the item half is still owed. A
		// suite that armed this one through a null world-entity source would not notice
		// a gate that dropped the arm whenever another source was present.
		var items = new FakeRestoredWorldItemSource { Armed = true };
		var replay = new RestoredWorldFactReplay(
			new FakeWorldFactSource(),
			new FakeNativeWorldFacts(),
			new FakeRestoredWorldFactSink(),
			new RecordingLogger<RestoredWorldFactReplay>(),
			audit: new WorldRestoreAudit(),
			worldEntities: new FakeRestoredWorldEntitySource(),
			restoredWorldItems: items);

		Assert.True(replay.HasPending);
	}

	[Fact]
	public void HasPending_WithEveryHalfLanded_IsFalse()
	{
		var replay = new RestoredWorldFactReplay(
			new FakeWorldFactSource(),
			new FakeNativeWorldFacts(),
			new FakeRestoredWorldFactSink(),
			new RecordingLogger<RestoredWorldFactReplay>(),
			audit: null,
			worldEntities: null,
			restoredWorldItems: new FakeRestoredWorldItemSource());

		Assert.False(replay.HasPending);
	}

	[Fact]
	public void ApplyIfPending_WhenTheWorldIsNotReady_KeepsTheCutPending()
	{
		var (replay, facts, native, sink) = Build();
		facts.ApplyFacts([new BlockStateEntryMsg { X = 1, Y = 2, Block = 0 }], null, Attempt);
		sink.WorldReady = false;
		Assert.True(replay.HasPending);

		replay.ApplyIfPending();

		// The entry seam runs once per generation: a half-generated world must not
		// consume the values, or they would be dropped silently.
		Assert.True(facts.HasPendingLiveReplay);
		Assert.True(replay.HasPending);
		Assert.DoesNotContain("read-pending", native.Calls);
		Assert.Empty(sink.Calls);
	}

	[Fact]
	public void ApplyIfPending_WhenTheGeysersAreNotYetLive_WritesTheCutAnyway()
	{
		var (replay, facts, native, sink) = Build();
		facts.ApplyFacts([new BlockStateEntryMsg { X = 1, Y = 2, Block = 0 }], null, Attempt);
		native.SeedGeyser(7f, 8f, 3);
		native.ApplyGeysers(native.Geysers);
		sink.LiveGeysers = 0;

		replay.ApplyIfPending();

		// A wait for the live set to grow forked the result: it applied 47 of 106 rows after 40.6 s, and the
		// same restore applied 107 of 107 the moment the wait stopped (2026-11-29). So the write goes out at
		// the seam and the refused rows are reported, never held for a count on a clock.
		Assert.False(replay.HasPending);
		Assert.Contains("apply-geysers", sink.Calls);
		Assert.Null(sink.AppliedMercRun);
	}

	[Fact]
	public void ApplyIfPending_WritesTheCutInTheLoadBearingOrder()
	{
		var (replay, facts, native, sink) = Build();
		facts.ApplyFacts(
			[new BlockStateEntryMsg { X = 1, Y = 2, Block = 0 }],
			new RadiationLineStateMsg { Active = true, TimeGone = 1f }, Attempt);
		native.SeedKeypad(5f, 6f, "1234");
		native.SeedGeyser(7f, 8f, 3);
		native.SeedBlockDamage(9, 10, 4f);
		native.ApplyKeypadCodes(native.Keypads);
		var geyser = new SaveGeneratedGeyserPlacement(7f, 6.75f, 20, 44);
		native.ApplyGeneratedGeysers([geyser]);
		native.ApplyGeysers(native.Geysers);
		native.ApplyBlockDamages(native.Damages);
		native.ApplyRecipeUnlocks([new SaveRecipeUnlockRow { Index = 2, MadeBefore = true, IntValue = 0 }], isMercRun: true);

		replay.ApplyIfPending();

		Assert.Equal(
			["write-block-states", "replace-game-damages", "apply-keypads", "apply-geyser-layout", "apply-geysers", "apply-recipes", "apply-merc-run", "apply-radiation"],
			sink.Calls);
		Assert.Equal(1, sink.WrittenBlockStates.Count);
		Assert.Equal(1, sink.AppliedKeypads);
		Assert.Equal(1, sink.AppliedGeysers);
		Assert.Equal(geyser, Assert.Single(sink.RestoredGeyserLayout!));
		Assert.Single(sink.AppliedRecipes);
		Assert.True(sink.AppliedMercRun);
		Assert.False(facts.HasPendingLiveReplay);
		Assert.False(replay.HasPending);
		Assert.Contains("commit-pending", native.Calls);
	}

	[Fact]
	public void ApplyIfPending_WhenTheGeneratedGeyserLayoutIsRefused_ReportsTheMissingLayout()
	{
		var facts = new FakeWorldFactSource();
		var native = new FakeNativeWorldFacts();
		var sink = new FakeRestoredWorldFactSink { RejectGeyserLayout = true };
		var audit = new WorldRestoreAudit();
		var reports = new List<WorldRestoreLiveWriteReport>();
		audit.Reported += reports.Add;
		audit.BeginRestore("w-geyser-layout-refused", Attempt, [WorldRestoreHalf.WorldFacts]);
		var replay = new RestoredWorldFactReplay(facts, native, sink, new RecordingLogger<RestoredWorldFactReplay>(), audit);
		facts.ApplyFacts([], null, Attempt);
		native.ApplyGeneratedGeysers([]);

		replay.ApplyIfPending();

		var report = Assert.Single(reports);
		Assert.False(report.Complete);
		Assert.Contains("the generated geyser layout", report.Refused);
		Assert.Empty(sink.RestoredGeyserLayout!);
		Assert.False(replay.HasPending);
		Assert.Null(native.ReadPendingRestore().GeneratedGeysers);
	}

	/// <summary>
	/// The game's own damage rows reach the game's own list, and nothing else does:
	/// the Runtime half of the cut has no partial-damage rows to contribute (CUO
	/// keeps no such table), so every row the live list receives came from the
	/// game's table the cut captured.
	/// </summary>
	[Fact]
	public void ApplyIfPending_WritesTheGameBlockDamageRowsIntoTheGameList()
	{
		var (replay, facts, native, sink) = Build();
		facts.ApplyFacts([new BlockStateEntryMsg { X = 1, Y = 2, Block = 0 }], null, Attempt);
		native.SeedBlockDamage(1000, 1000, 7f);
		native.ApplyBlockDamages(native.Damages);

		replay.ApplyIfPending();

		var cell = Assert.Single(sink.GameDamageTable);
		Assert.Equal(1000, cell.X);
		Assert.Equal(1000, cell.Y);
		Assert.Equal(7f, cell.Damage);
	}

	[Fact]
	public void ApplyIfPending_WhenTheLiveWorldRefusesRows_ReportsTheLossAndReleasesBothHandovers()
	{
		var facts = new FakeWorldFactSource();
		var native = new FakeNativeWorldFacts();
		var sink = new FakeRestoredWorldFactSink { Capacity = 0 };
		var log = new RecordingLogger<RestoredWorldFactReplay>();
		var replay = new RestoredWorldFactReplay(facts, native, sink, log);
		facts.ApplyFacts([new BlockStateEntryMsg { X = 1, Y = 2, Block = 0 }], null, Attempt);
		native.SeedBlockDamage(1, 1, 1f);
		native.SeedBlockDamage(2, 2, 1f);
		native.ApplyBlockDamages(native.Damages);

		replay.ApplyIfPending();

		// A restored crack the world did not take is lost state: it must reach the
		// log at error level, and BOTH handovers stay armed — the Runtime marker and
		// the adapter's pending rows — or the retry below would write an empty cut.
		Assert.True(log.HasError("the restored state is INCOMPLETE"));
		Assert.False(facts.HasPendingLiveReplay);
		Assert.False(native.HasPendingRestore);
		Assert.Contains("read-pending", native.Calls);
		Assert.Contains("cancel-pending", native.Calls);
		Assert.DoesNotContain("commit-pending", native.Calls);
		Assert.Empty(sink.GameDamageTable);
	}

	[Fact]
	public void ApplyIfPending_WhenTheWorldVanishesBeforeTheWrite_ReportsTheLoss()
	{
		var facts = new FakeWorldFactSource();
		var native = new FakeNativeWorldFacts();
		var sink = new FakeRestoredWorldFactSink { RefuseBlockWrites = true };
		var log = new RecordingLogger<RestoredWorldFactReplay>();
		var replay = new RestoredWorldFactReplay(facts, native, sink, log);
		facts.ApplyFacts([new BlockStateEntryMsg { X = 1, Y = 2, Block = 0 }], null, Attempt);

		replay.ApplyIfPending();

		// The readiness check passed and the world was gone by the time the rows
		// landed: the sink refuses every row, and the restore must stay armed so the
		// next generation retries instead of letting the layer reset wipe the tables.
		Assert.False(facts.HasPendingLiveReplay);
		Assert.True(log.HasError("the restored state is INCOMPLETE"));
	}

	[Fact]
	public void ApplyIfPending_WhenAKeypadHasNoLiveOpenable_ReportsTheLoss()
	{
		var facts = new FakeWorldFactSource();
		var native = new FakeNativeWorldFacts();
		var sink = new FakeRestoredWorldFactSink { RefuseKeypads = 1 };
		var log = new RecordingLogger<RestoredWorldFactReplay>();
		var replay = new RestoredWorldFactReplay(facts, native, sink, log);
		facts.ApplyFacts([new BlockStateEntryMsg { X = 1, Y = 2, Block = 0 }], null, Attempt);
		native.SeedKeypad(5f, 6f, "1234");
		native.ApplyKeypadCodes(native.Keypads);

		replay.ApplyIfPending();

		// "Zero Openables matched" can never mean "restored": the world-entry
		// broadcast that follows would hand every peer a freshly rolled code.
		Assert.True(log.HasError("the restored state is INCOMPLETE"));
		Assert.False(facts.HasPendingLiveReplay);
		Assert.False(native.HasPendingRestore);
	}

	[Fact]
	public void ApplyIfPending_RecipeRowsTheWorldCannotTake_ReachTheRestoreAccount()
	{
		// The recipe unlock table is applied at THIS seam (the world's recipe table is
		// only complete here — the game rebuilds it in Awake and CUO's mod-content
		// provider appends the custom recipes on a later Update frame), so a row whose
		// recipe is gone must reach the caller that started the restore, not only the
		// log: a silently re-locked recipe is a value the player can see.
		var facts = new FakeWorldFactSource();
		var native = new FakeNativeWorldFacts();
		var sink = new FakeRestoredWorldFactSink { RefuseRecipes = 1 };
		var audit = new WorldRestoreAudit();
		var reports = new List<WorldRestoreLiveWriteReport>();
		audit.Reported += reports.Add;
		facts.ApplyFacts([], null, Attempt); // the click applies the cut's fact set, then opens the account for that attempt
		audit.BeginRestore("w-recipes", Attempt, [WorldRestoreHalf.WorldFacts]);
		var replay = new RestoredWorldFactReplay(facts, native, sink, new RecordingLogger<RestoredWorldFactReplay>(), audit);
		native.ApplyRecipeUnlocks(
		[
			new SaveRecipeUnlockRow { Index = 0, MadeBefore = true, IntValue = 0 },
			new SaveRecipeUnlockRow { Index = 9, MadeBefore = true, IntValue = 0 },
		], isMercRun: false);

		replay.ApplyIfPending();

		var report = Assert.Single(reports);
		Assert.False(report.Complete);
		Assert.Contains("1 recipe unlock row(s)", string.Join(", ", report.Refused), StringComparison.Ordinal);
		Assert.Single(sink.AppliedRecipes);

		// The release rule is unchanged: a row the world did not take ends the
		// handover instead of staying armed for the next generation.
		Assert.False(native.HasPendingRestore);
	}

	[Fact]
	public void ApplyIfPending_MissingScarfIsReportedAndReleasesTheFlag()
	{
		var facts = new FakeWorldFactSource();
		var native = new FakeNativeWorldFacts();
		var sink = new FakeRestoredWorldFactSink { RefuseMercRun = true };
		var audit = new WorldRestoreAudit();
		var reports = new List<WorldRestoreLiveWriteReport>();
		audit.Reported += reports.Add;
		facts.ApplyFacts([], null, Attempt);
		audit.BeginRestore("merc-scarf", Attempt, [WorldRestoreHalf.WorldFacts]);
		var replay = new RestoredWorldFactReplay(facts, native, sink, new RecordingLogger<RestoredWorldFactReplay>(), audit);
		native.ApplyRecipeUnlocks([], isMercRun: true);

		replay.ApplyIfPending();

		var report = Assert.Single(reports);
		Assert.False(report.Complete);
		Assert.Contains("mercscarf", Assert.Single(report.Refused), StringComparison.Ordinal);
		Assert.False(replay.HasPending);
		native.ApplyKeypadCodes([]);
		Assert.Null(native.ReadPendingRestore().IsMercRun);
	}

	[Fact]
	public void ApplyIfPending_ReportsTheLiveWriteToTheRestoreAudit()
	{
		// The Continue click returned long before this seam ran, so the audit is the
		// only way the caller that started the restore learns what the live world
		// took. Both outcomes are reported — a complete restore and a partial one —
		// because "the click applied the kernel" is not the whole story.
		var facts = new FakeWorldFactSource();
		var native = new FakeNativeWorldFacts();
		var sink = new FakeRestoredWorldFactSink { RefuseBlockWrites = true };
		var audit = new WorldRestoreAudit();
		var reports = new List<WorldRestoreLiveWriteReport>();
		audit.Reported += reports.Add;
		audit.BeginRestore("w-audit", Attempt, [WorldRestoreHalf.WorldFacts]);
		var replay = new RestoredWorldFactReplay(facts, native, sink, new RecordingLogger<RestoredWorldFactReplay>(), audit);
		facts.ApplyFacts([new BlockStateEntryMsg { X = 1, Y = 2, Block = 0 }], null, Attempt);

		replay.ApplyIfPending();

		var report = Assert.Single(reports);
		Assert.Equal("w-audit", report.WorldId);
		Assert.False(report.Complete);
		Assert.True(
			report.Refused.Any(row => row.IndexOf("block-state", StringComparison.Ordinal) >= 0),
			string.Join(", ", report.Refused));
		Assert.False(audit.AwaitingLiveWrite);
	}

	[Fact]
	public void ApplyIfPending_CompleteRestore_ReportsAFullLiveWorld()
	{
		var facts = new FakeWorldFactSource();
		var native = new FakeNativeWorldFacts();
		var sink = new FakeRestoredWorldFactSink();
		var audit = new WorldRestoreAudit();
		var reports = new List<WorldRestoreLiveWriteReport>();
		audit.Reported += reports.Add;
		audit.BeginRestore("w-complete", Attempt, [WorldRestoreHalf.WorldFacts]);
		var replay = new RestoredWorldFactReplay(facts, native, sink, new RecordingLogger<RestoredWorldFactReplay>(), audit);
		facts.ApplyFacts([new BlockStateEntryMsg { X = 1, Y = 2, Block = 0 }], null, Attempt);

		replay.ApplyIfPending();

		var report = Assert.Single(reports);
		Assert.True(report.Complete);
		Assert.Empty(report.Refused);
		Assert.Contains("took every restored fact", report.Summary, StringComparison.Ordinal);
	}

	[Fact]
	public void ApplyIfPending_WhenTheWriteThrows_ReportsIncompleteAndReleasesBothHandovers()
	{
		// An engine call throwing mid-write is the one path the sink's own counts
		// cannot describe: nothing after the throw ran, so the replay reports the
		// loss and releases BOTH handovers — a left-armed handover would replay this
		// layer's rows into the next generation.
		var facts = new FakeWorldFactSource();
		var native = new FakeNativeWorldFacts();
		var sink = new FakeRestoredWorldFactSink { ThrowOnBlockWrite = true };
		var audit = new WorldRestoreAudit();
		var reports = new List<WorldRestoreLiveWriteReport>();
		audit.Reported += reports.Add;
		audit.BeginRestore("w-threw", Attempt, [WorldRestoreHalf.WorldFacts]);
		var replay = new RestoredWorldFactReplay(facts, native, sink, new RecordingLogger<RestoredWorldFactReplay>(), audit);
		facts.ApplyFacts([new BlockStateEntryMsg { X = 1, Y = 2, Block = 0 }], null, Attempt);

		replay.ApplyIfPending();

		var report = Assert.Single(reports);
		Assert.False(report.Complete);
		Assert.Contains("threw", Assert.Single(report.Refused), StringComparison.Ordinal);
		Assert.False(audit.AwaitingLiveWrite);
		Assert.False(facts.HasPendingLiveReplay);
		Assert.False(replay.HasPending);
	}

	[Fact]
	public void ApplyIfPending_WhenAWorldEntityRowThrows_DoesNotBlameTheHalvesThatLanded()
	{
		// A throwing ROW lives in the world-entity half, so it is that half's failure and
		// nothing else's: the block diff, the partial damage and the decided values were
		// written AND counted before the throw, and a report that names them as not taken
		// is a false alarm — while releasing their handover discards the record that they
		// did land. The half that threw is named, reported incomplete and released, exactly
		// like a REFUSED entity row (the row the regenerated layer has no entity for).
		var facts = new FakeWorldFactSource();
		var native = new FakeNativeWorldFacts();
		var sink = new FakeRestoredWorldFactSink { ThrowOnWorldEntityWrite = true };
		var entities = new FakeRestoredWorldEntitySource { Armed = true, Sequence = Attempt, Facts = EntityFacts() };
		var audit = new WorldRestoreAudit();
		var reports = new List<WorldRestoreLiveWriteReport>();
		audit.Reported += reports.Add;
		audit.BeginRestore("w-entity-threw", Attempt, [WorldRestoreHalf.WorldFacts, WorldRestoreHalf.WorldEntities]);
		var replay = new RestoredWorldFactReplay(
			facts, native, sink, new RecordingLogger<RestoredWorldFactReplay>(), audit, entities);
		facts.ApplyFacts([new BlockStateEntryMsg { X = 1, Y = 2, Block = 0 }], null, Attempt);
		native.SeedKeypad(5f, 6f, "1234");
		native.ApplyKeypadCodes(native.Keypads); // arm this half's handover: its COMMIT is what the throw must not take away

		replay.ApplyIfPending();

		var report = Assert.Single(reports);
		Assert.False(report.Complete);
		Assert.Contains("threw", string.Join("; ", report.Refused), StringComparison.Ordinal);
		Assert.DoesNotContain(
			report.Refused,
			entry => entry.IndexOf("the live-world write threw", StringComparison.Ordinal) >= 0);

		// The half that landed says so and stays committed: its rows ARE in the live world.
		Assert.Contains("took every restored fact", report.Summary, StringComparison.Ordinal);
		Assert.Contains("commit-pending", native.Calls);
		Assert.DoesNotContain("cancel-pending", native.Calls);
		Assert.False(facts.HasPendingLiveReplay);
		Assert.False(native.HasPendingRestore);

		// The half that threw is the one released — no leak into the next generation's layer.
		Assert.Equal(1, entities.Reads);
		Assert.Single(entities.Cancels);
		Assert.Equal(0, entities.Commits);
		Assert.False(entities.Armed);
		Assert.False(replay.HasPending);
	}

	[Fact]
	public void ApplyIfPending_NothingToWrite_CompletesAnAwaitingAudit()
	{
		// A layer-end cut carries no live-world fact, so its restore reaches the
		// world-entry seam with nothing to write. The audit must be told the restore
		// is complete instead of staying armed for a write that will never come — and
		// the report belongs to the attempt that applied the (empty) tables, which is
		// the order production runs: the click applies the cut's fact set, THEN opens
		// the account for it.
		var facts = new FakeWorldFactSource();
		var native = new FakeNativeWorldFacts();
		var sink = new FakeRestoredWorldFactSink();
		var audit = new WorldRestoreAudit();
		var reports = new List<WorldRestoreLiveWriteReport>();
		audit.Reported += reports.Add;
		facts.ApplyFacts([], null, Attempt);
		audit.BeginRestore("w-empty", Attempt, [WorldRestoreHalf.WorldFacts]);
		var replay = new RestoredWorldFactReplay(facts, native, sink, new RecordingLogger<RestoredWorldFactReplay>(), audit);

		replay.ApplyIfPending();

		var report = Assert.Single(reports);
		Assert.True(report.Complete);
		Assert.Equal("w-empty", report.WorldId);
		Assert.False(audit.AwaitingLiveWrite);
		Assert.Empty(sink.Calls);
	}

	[Fact]
	public void ApplyIfPending_WithOnlyTheWorldEntitiesPending_WritesAndCommitsThatHalf()
	{
		// A host restore whose world-fact tables came back empty (nothing mined, no
		// radiation line) still owes this write: the restored kernel DOES hold per-entity
		// facts, and reading "the Runtime tables are empty" as "the cut carried nothing"
		// would leave the host's regenerated world without them.
		var facts = new FakeWorldFactSource();
		var native = new FakeNativeWorldFacts();
		var sink = new FakeRestoredWorldFactSink();
		var entities = new FakeRestoredWorldEntitySource { Armed = true, Sequence = Attempt, Facts = EntityFacts() };
		var replay = new RestoredWorldFactReplay(
			facts, native, sink, new RecordingLogger<RestoredWorldFactReplay>(), worldEntities: entities);

		Assert.True(replay.HasPending);
		replay.ApplyIfPending();

		var written = Assert.Single(sink.WrittenWorldEntities);
		Assert.Equal(3, written.Count);
		Assert.Equal(1, entities.Reads);
		Assert.Equal(1, entities.Commits);
		Assert.False(entities.Armed);
		Assert.Empty(entities.Cancels);
		Assert.False(replay.HasPending);
	}

	[Fact]
	public void InstalledLayoutRetiresOnlySpentSpikesThatLostTheirSeat()
	{
		var spent = new EntityEventMsg { Kind = EntityEventKind.SpikeStabbed, Position = new(-65.5f, 252.5f) };
		var beside = new EntityEventMsg { Kind = EntityEventKind.SpikeStabbed, Position = new(-64.5f, 252.5f) };
		var other = new EntityEventMsg { Kind = EntityEventKind.MineExploded, Position = spent.Position };
		var facts = new RestoredWorldEntityFacts([spent, beside, other], [], []);
		var placement = new SaveGeneratedSpikePlacement(-64.9f, 252f, 0, 447, 763, Spent: true);
		Assert.Equal([beside, other], facts.WithRestoredSpikes([placement]).Traps);
		Assert.Same(other, Assert.Single(facts.WithRestoredSpikes([placement with { Spent = false }]).Traps));
		Assert.Same(other, Assert.Single(facts.WithRestoredSpikes([]).Traps));
		Assert.Equal(3, facts.Count);
	}

	[Theory]
	[InlineData(false, false)]
	[InlineData(true, false)]
	[InlineData(true, true)]
	public void SpikeHistoryIsSupersededOnlyAfterLayoutSuccess(bool hasLayout, bool refused)
	{
		var native = new FakeNativeWorldFacts();
		var sink = new FakeRestoredWorldFactSink { RejectSpikeLayout = refused };
		var spent = new EntityEventMsg { Kind = EntityEventKind.SpikeStabbed, Position = new(-65.5f, 252.5f) };
		var other = new EntityEventMsg { Kind = EntityEventKind.BioTerminalUnlocked, Position = new(12f, 30f) };
		var entities = new FakeRestoredWorldEntitySource { Armed = true, Sequence = Attempt, Facts = new([spent, other], [], []) };
		var replay = new RestoredWorldFactReplay(new FakeWorldFactSource(), native, sink,
			new RecordingLogger<RestoredWorldFactReplay>(), worldEntities: entities);
		if (hasLayout)
		{
			native.ApplyGeneratedSpikes([]);
		}
		replay.ApplyIfPending();
		var applied = Assert.Single(sink.WrittenWorldEntities).Traps;
		Assert.Same(other, applied[^1]);
		Assert.Equal(hasLayout && !refused ? 1 : 2, applied.Count);
	}

	[Fact]
	public void ApplyIfPending_RestoresSpikePlacementBeforeItsConsumedState()
	{
		var facts = new FakeWorldFactSource();
		var native = new FakeNativeWorldFacts();
		var sink = new FakeRestoredWorldFactSink();
		var spent = new EntityEventMsg { Kind = EntityEventKind.SpikeStabbed, Position = new NetVector2Msg(8f, 12f) };
		var entities = new FakeRestoredWorldEntitySource { Armed = true, Sequence = Attempt, Facts = new([spent], [], []) };
		var replay = new RestoredWorldFactReplay(
			facts, native, sink, new RecordingLogger<RestoredWorldFactReplay>(), worldEntities: entities);
		var placement = new SaveGeneratedSpikePlacement(8f, 12f, 45f, 20, 24, Spent: true);
		native.ApplyGeneratedSpikes([placement]);

		replay.ApplyIfPending();

		Assert.Equal(placement, Assert.Single(sink.RestoredSpikeLayout!));
		Assert.True(sink.Calls.IndexOf("apply-spike-layout") < sink.Calls.IndexOf("apply-world-entities"));
		Assert.Single(sink.WrittenWorldEntities);
		Assert.False(replay.HasPending);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(1)]
	public void ApplyIfPending_ReportsWhetherTheNativeTraderTookItsSavedState(int refused)
	{
		var facts = new FakeWorldFactSource();
		_ = facts.ApplyFacts([], null, Attempt);
		var native = new FakeNativeWorldFacts();
		var sink = new FakeRestoredWorldFactSink { RefuseTraders = refused };
		var audit = new WorldRestoreAudit();
		var reports = new List<WorldRestoreLiveWriteReport>();
		audit.Reported += reports.Add;
		audit.BeginRestore("w-trader", Attempt, [WorldRestoreHalf.WorldFacts]);
		var replay = new RestoredWorldFactReplay(facts, native, sink, new RecordingLogger<RestoredWorldFactReplay>(), audit);
		native.StageTraders([new SaveTraderState { ValueGiven = 30 }]);

		replay.ApplyIfPending();
		replay.ApplyIfPending();

		var report = Assert.Single(reports);
		Assert.Equal(refused == 0, report.Complete);
		if (refused == 0)
		{
			Assert.Equal(30, Assert.Single(sink.AppliedTraders).ValueGiven);
		}
		else
		{
			Assert.Empty(sink.AppliedTraders);
			Assert.Contains("1 trader row(s)", report.Summary, StringComparison.Ordinal);
		}
		Assert.False(replay.HasPending);
	}

	[Fact]
	public void ApplyIfPending_WithAnUnarmedWorldEntitySource_ReportsOnlyTheHalvesTheRestoreOwes()
	{
		// A layer-end cut drops the entity half BEFORE the audit begins, so this seam
		// must not report a contribution that restore does not owe: the audit raises
		// its report when the count reaches the expectation, and a late extra
		// contribution would raise a SECOND report for a restore already reported.
		var facts = new FakeWorldFactSource();
		var native = new FakeNativeWorldFacts();
		var sink = new FakeRestoredWorldFactSink();
		var entities = new FakeRestoredWorldEntitySource();
		var audit = new WorldRestoreAudit();
		var reports = new List<WorldRestoreLiveWriteReport>();
		audit.Reported += reports.Add;
		audit.BeginRestore("w-layer-end", Attempt, [WorldRestoreHalf.WorldFacts]);
		var replay = new RestoredWorldFactReplay(
			facts, native, sink, new RecordingLogger<RestoredWorldFactReplay>(), audit, entities);
		facts.ApplyFacts([new BlockStateEntryMsg { X = 1, Y = 2, Block = 0 }], null, Attempt);

		replay.ApplyIfPending();

		Assert.Single(reports);
		Assert.DoesNotContain("apply-world-entities", sink.Calls);
		Assert.Equal(0, entities.Reads);
		Assert.Equal(1, audit.Contributions);
	}

	[Fact]
	public void ApplyIfPending_WorldEntityRowsTheLayerDoesNotHave_ReachTheRestoreAccount()
	{
		// The regenerated layer is expected to hold the identical entity at the
		// identical position, so a refused row is divergence — and it says nothing
		// about the rows of the OTHER half, which really did land.
		var facts = new FakeWorldFactSource();
		var native = new FakeNativeWorldFacts();
		var sink = new FakeRestoredWorldFactSink { RefuseWorldEntities = true };
		var entities = new FakeRestoredWorldEntitySource { Armed = true, Sequence = Attempt, Facts = EntityFacts() };
		var audit = new WorldRestoreAudit();
		var reports = new List<WorldRestoreLiveWriteReport>();
		audit.Reported += reports.Add;
		audit.BeginRestore("w-entities", Attempt, [WorldRestoreHalf.WorldFacts, WorldRestoreHalf.WorldEntities]);
		var replay = new RestoredWorldFactReplay(
			facts, native, sink, new RecordingLogger<RestoredWorldFactReplay>(), audit, entities);
		facts.ApplyFacts([new BlockStateEntryMsg { X = 1, Y = 2, Block = 0 }], null, Attempt);

		replay.ApplyIfPending();

		var report = Assert.Single(reports);
		Assert.False(report.Complete);
		Assert.Contains("world-entity", string.Join("; ", report.Refused), StringComparison.Ordinal);
		Assert.Single(entities.Cancels);
		Assert.False(entities.Armed);
		Assert.Equal(0, entities.Commits);

		// The other half is not collateral damage: its rows reached the world, so its
		// handover is finished and its account stays complete.
		Assert.False(facts.HasPendingLiveReplay);
		Assert.False(native.HasPendingRestore);
	}

	[Fact]
	public void ApplyIfPending_AThrowingWorldEntityRowCostsOnlyItself()
	{
		// The row-level containment, one level below decision 175's half scoping: a row that
		// reaches an engine call the local copy cannot serve is refused BY NAME and the rows
		// BEHIND it still land, so the half's account carries an exact count — one lost row,
		// not "the write threw" and not the whole half.
		var facts = new FakeWorldFactSource();
		var native = new FakeNativeWorldFacts();
		var sink = new FakeRestoredWorldFactSink { ThrowOnWorldEntityRow = 1 };
		var entities = new FakeRestoredWorldEntitySource { Armed = true, Sequence = Attempt, Facts = TrapFacts() };
		var audit = new WorldRestoreAudit();
		var reports = new List<WorldRestoreLiveWriteReport>();
		audit.Reported += reports.Add;
		audit.BeginRestore("w-row-contained", Attempt, [WorldRestoreHalf.WorldFacts, WorldRestoreHalf.WorldEntities]);
		var replay = new RestoredWorldFactReplay(
			facts, native, sink, new RecordingLogger<RestoredWorldFactReplay>(), audit, entities);
		facts.ApplyFacts([new BlockStateEntryMsg { X = 1, Y = 2, Block = 0 }], null, Attempt);

		replay.ApplyIfPending();

		var report = Assert.Single(reports);
		Assert.False(report.Complete);
		Assert.Contains("1 world-entity row(s)", string.Join("; ", report.Refused), StringComparison.Ordinal);
		Assert.DoesNotContain("threw", string.Join("; ", report.Refused), StringComparison.Ordinal);

		// The row's IDENTITY is in the error line, so the copy the local world could not
		// serve is findable — that is the half of the trade the log owns.
		Assert.True(sink.RowLog.HasError("BearTrapClamped"));

		// The half is released like any half with a refused row (no leak into the next
		// generation's layer), while the world-fact half that landed keeps its own account.
		Assert.Single(entities.Cancels);
		Assert.Equal(0, entities.Commits);
		Assert.False(facts.HasPendingLiveReplay);
		Assert.False(native.HasPendingRestore);
	}

	[Fact]
	public void ApplyIfPending_AThrowingNativeRowCostsOnlyItself()
	{
		// The containment reaches the NATIVE tables too. The keypad and geyser writes iterate
		// the LIVE world (a throwing object costs itself, the object behind it still lands) and
		// the recipe table keeps its own accounting with a throwing row as a refusal class of
		// its own — so the restore's account must carry exact counts (one row each) instead of
		// "the live-world write threw" taking the whole half.
		var facts = new FakeWorldFactSource();
		var native = new FakeNativeWorldFacts();
		var sink = new FakeRestoredWorldFactSink
		{
			ThrowOnKeypadObject = 0,
			ThrowOnGeyserObject = 1,
			ThrowOnRecipeRow = 2,
		};
		var audit = new WorldRestoreAudit();
		var reports = new List<WorldRestoreLiveWriteReport>();
		audit.Reported += reports.Add;
		facts.ApplyFacts([new BlockStateEntryMsg { X = 1, Y = 2, Block = 0 }], null, Attempt);
		audit.BeginRestore("w-native-row-contained", Attempt, [WorldRestoreHalf.WorldFacts]);
		var replay = new RestoredWorldFactReplay(facts, native, sink, new RecordingLogger<RestoredWorldFactReplay>(), audit);

		native.SeedKeypad(5f, 6f, "1234");
		native.SeedKeypad(7f, 8f, "2345");
		native.SeedKeypad(9f, 10f, "3456");
		native.ApplyKeypadCodes(native.Keypads);
		native.SeedGeyser(1f, 2f, 1);
		native.SeedGeyser(3f, 4f, 2);
		native.SeedGeyser(5f, 6f, 3);
		native.ApplyGeysers(native.Geysers);
		native.ApplyRecipeUnlocks(
		[
			new SaveRecipeUnlockRow { Index = 0, MadeBefore = true, IntValue = 0 },
			new SaveRecipeUnlockRow { Index = 1, MadeBefore = true, IntValue = 0 },
			new SaveRecipeUnlockRow { Index = 2, MadeBefore = true, IntValue = 0 },
		], isMercRun: false);

		replay.ApplyIfPending();

		var report = Assert.Single(reports);
		Assert.False(report.Complete);

		// EXACT: one refused row per loop, each named by its own section, and no "the write
		// threw" verdict anywhere — the half's account carries the lost rows, not the whole
		// half's failure.
		Assert.Equal<string>(
			["1 keypad code(s)", "1 geyser type(s)", "1 recipe unlock row(s)"],
			report.Refused);

		// The rows BEHIND each throwing one still landed — the blast radius is one row, not the
		// table — and each throw is named by the row's own identity, never a generic loop index.
		Assert.Equal(2, sink.AppliedKeypads);
		Assert.Equal(2, sink.AppliedGeysers);
		Assert.Equal(2, sink.AppliedRecipes.Count);
		Assert.True(sink.RowLog.HasError("(5.0,6.0)")); // the first keypad's position
		Assert.True(sink.RowLog.HasError("(3.0,4.0)")); // the second geyser's position
		Assert.True(sink.RowLog.HasError("index 2"));

		// The release rule is unchanged: rows the world did not take end the handover instead of
		// staying armed for the next generation.
		Assert.False(native.HasPendingRestore);
	}

	[Fact]
	public void ApplyIfPending_MidRunRestore_ReportsTwoHalvesAndWaitsForTheItemReconcile()
	{
		// A mid-run cut owes THREE live-world halves at this seam's end: the world
		// facts, the restored world-entity facts, and the item reconcile that runs one
		// frame later. The report must not be raised from the first two — it would
		// tell the player a restore succeeded while the item half has not run.
		var facts = new FakeWorldFactSource();
		var native = new FakeNativeWorldFacts();
		var sink = new FakeRestoredWorldFactSink();
		var entities = new FakeRestoredWorldEntitySource { Armed = true, Sequence = Attempt, Facts = EntityFacts() };
		var audit = new WorldRestoreAudit();
		var reports = new List<WorldRestoreLiveWriteReport>();
		audit.Reported += reports.Add;
		audit.BeginRestore("w-midrun", Attempt, [WorldRestoreHalf.WorldFacts, WorldRestoreHalf.WorldEntities, WorldRestoreHalf.WorldItems]);
		var replay = new RestoredWorldFactReplay(
			facts, native, sink, new RecordingLogger<RestoredWorldFactReplay>(), audit, entities);
		facts.ApplyFacts([new BlockStateEntryMsg { X = 1, Y = 2, Block = 0 }], null, Attempt);

		replay.ApplyIfPending();

		Assert.Empty(reports);
		Assert.Equal(2, audit.Contributions);
		Assert.Equal(3, audit.ExpectedHalves.Count);
		Assert.True(audit.AwaitingLiveWrite);

		audit.LiveWriteFinished(WorldRestoreHalf.WorldItems, Attempt, complete: true, refused: [], summary: "the generation reconciled the restored item set (3 entries)");

		var report = Assert.Single(reports);
		Assert.True(report.Complete);
		Assert.Contains("world-entity", report.Summary, StringComparison.Ordinal);
		Assert.Contains("item set", report.Summary, StringComparison.Ordinal);
	}

	[Fact]
	public void ApplyIfPending_WhenTheWriteThrows_ReportsAndReleasesTheWorldEntityHalfToo()
	{
		// The throw path cannot know how far it got, so every half this restore owed
		// reports incomplete and every handover is released — including the entity
		// half, whose write never ran.
		var facts = new FakeWorldFactSource();
		var native = new FakeNativeWorldFacts();
		var sink = new FakeRestoredWorldFactSink { ThrowOnBlockWrite = true };
		var entities = new FakeRestoredWorldEntitySource { Armed = true, Sequence = Attempt, Facts = EntityFacts() };
		var audit = new WorldRestoreAudit();
		var reports = new List<WorldRestoreLiveWriteReport>();
		audit.Reported += reports.Add;
		audit.BeginRestore("w-threw-entities", Attempt, [WorldRestoreHalf.WorldFacts, WorldRestoreHalf.WorldEntities]);
		var replay = new RestoredWorldFactReplay(
			facts, native, sink, new RecordingLogger<RestoredWorldFactReplay>(), audit, entities);
		facts.ApplyFacts([new BlockStateEntryMsg { X = 1, Y = 2, Block = 0 }], null, Attempt);

		replay.ApplyIfPending();

		var report = Assert.Single(reports);
		Assert.False(report.Complete);
		Assert.Contains("world-entity", string.Join("; ", report.Refused), StringComparison.Ordinal);
		Assert.DoesNotContain("apply-world-entities", sink.Calls);
		Assert.Single(entities.Cancels);
		Assert.False(entities.Armed);
		Assert.Equal(0, entities.Commits);
		Assert.False(replay.HasPending);
	}

	[Fact]
	public void ApplyIfPending_OnTheGenerationAfterACompletedRestore_ReportsNothing()
	{
		// The world-entry seam calls this once per generation. A normal generation
		// after a completed restore finds nothing pending, and the restore's account is
		// CLOSED: reporting again would tell the player about a restore that is not
		// happening, for a world that is no longer the one being played.
		var facts = new FakeWorldFactSource();
		var native = new FakeNativeWorldFacts();
		var sink = new FakeRestoredWorldFactSink();
		var audit = new WorldRestoreAudit();
		var reports = new List<WorldRestoreLiveWriteReport>();
		audit.Reported += reports.Add;
		audit.BeginRestore("w-generation", Attempt, [WorldRestoreHalf.WorldFacts]);
		var replay = new RestoredWorldFactReplay(facts, native, sink, new RecordingLogger<RestoredWorldFactReplay>(), audit);
		facts.ApplyFacts([new BlockStateEntryMsg { X = 1, Y = 2, Block = 0 }], null, Attempt);

		replay.ApplyIfPending(); // the restore's own seam
		Assert.Single(reports);
		Assert.False(audit.AwaitingLiveWrite);
		var writes = sink.Calls.Count;

		replay.ApplyIfPending(); // the next generation's seam, with nothing pending

		Assert.Single(reports);
		Assert.Equal(writes, sink.Calls.Count);
		Assert.Equal(1, audit.Contributions);
	}

	/// <summary>Three trap rows and nothing else — the shape the per-row containment suite drives (its second row throws).</summary>
	private static RestoredWorldEntityFacts TrapFacts() => new(
		[
			new EntityEventMsg
			{
				Kind = EntityEventKind.BearTrapClamped,
				Extra = 1,
				Position = new NetVector2Msg(1.5f, 2.5f),
			},
			new EntityEventMsg
			{
				Kind = EntityEventKind.BearTrapClamped,
				Extra = 2,
				Position = new NetVector2Msg(3.5f, 4.5f),
			},
			new EntityEventMsg
			{
				Kind = EntityEventKind.BearTrapClamped,
				Extra = 3,
				Position = new NetVector2Msg(5.5f, 6.5f),
			},
		],
		[],
		[]);

	private static RestoredWorldEntityFacts EntityFacts() => new(
		[
			new EntityEventMsg
			{
				Kind = EntityEventKind.BearTrapClamped,
				Extra = 3,
				Position = new NetVector2Msg(1.5f, 2.5f),
			},
		],
		[new OpenedEntityFact(EntityPosition.FromPlacement(3.5f, 4.5f) with { PrefabId = "medcrate" })],
		[new BuildingEntityHealthEntryMsg { X = 5.5f, Y = 6.5f, Health = 12f }]);

	private static (RestoredWorldFactReplay Replay, FakeWorldFactSource Facts, FakeNativeWorldFacts Native, FakeRestoredWorldFactSink Sink) Build()
	{
		var facts = new FakeWorldFactSource();
		var native = new FakeNativeWorldFacts();
		var sink = new FakeRestoredWorldFactSink();
		var replay = new RestoredWorldFactReplay(facts, native, sink, new RecordingLogger<RestoredWorldFactReplay>());
		return (replay, facts, native, sink);
	}
}
