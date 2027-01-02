using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.Persistence;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Persistence;

/// <summary>
/// S3.4's run-level parity: the native values a continued run needs that no CUO
/// domain owns. The kernel's run baseline already carries the generation random
/// state and the run settings; these tests pin the other half — the two accumulated
/// rarity multipliers (stamped into the baseline, so a side that GENERATES the
/// layer uses them) and the run clock base plus the recipe unlock table (their own
/// typed row), and the rule that a reader which cannot read them refuses the cut
/// instead of storing defaults.
/// </summary>
public sealed class WorldRunFieldTests
{
	private const ulong HostId = 1001UL;

	[Fact]
	public void MidRunCut_WritesTheRunBaselineAndTheNativeRunFields()
	{
		var native = new FakeNativeWorldFacts();
		native.SeedRunFields(2.5f, 3.5f, 42.5f, Recipe(0, madeBefore: true, intValue: 0), Recipe(3, madeBefore: false, intValue: 7));
		native.SeedLayerTime(366.5f);

		using var fixture = WorldSaveFixture.Create("run-fields-midrun", nativeWorldFacts: native);
		Assert.True(fixture.Service.TryBeginRun(isTutorial: false));
		Assert.True(fixture.Kernel.TryStartRun(HostId, Run(layerIndex: 2, loot: 2.5f, trap: 3.5f), out _, out _));

		var report = Cut(fixture);

		Assert.True(report.Captured, report.Summary);
		var rows = LiveRunRows(fixture);
		var baseline = rows.Single(row => KindOf(row) == SaveRunRow.RunKind).GetProperty("run");

		// The multipliers are the run baseline's own generation-boundary values (the
		// value the named layer was generated with) — the cut does not re-stamp them.
		Assert.Equal(2.5f, baseline.GetProperty("lootRarityMultiplier").GetSingle());
		Assert.Equal(3.5f, baseline.GetProperty("trapRarityMultiplier").GetSingle());

		var fields = rows.Single(row => KindOf(row) == SaveRunRow.NativeRunFieldsKind).GetProperty("nativeRunFields");
		Assert.Equal(42.5f, fields.GetProperty("savedRunTime").GetSingle());
		// The layer's own countdown rides the run row too, so a continued layer resumes the
		// radiation line instead of restarting it (the native continue restarts it).
		Assert.Equal(366.5f, fields.GetProperty("layerTimeSpent").GetSingle());
		var recipes = fields.GetProperty("recipes").EnumerateArray().ToList();
		Assert.Equal(2, recipes.Count);
		Assert.Equal(0, recipes[0].GetProperty("index").GetInt32());
		Assert.True(recipes[0].GetProperty("madeBefore").GetBoolean());
		Assert.Equal(3, recipes[1].GetProperty("index").GetInt32());
		Assert.Equal(7, recipes[1].GetProperty("intValue").GetInt32());
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void Continue_RestoresTheHostMercRunOnlyAfterRegeneration(bool activeAtCut)
	{
		var native = new FakeNativeWorldFacts();
		using var fixture = WorldSaveFixture.Create("merc-run", nativeWorldFacts: native);
		Assert.True(fixture.Service.TryBeginRun(isTutorial: false));
		var initial = Run(layerIndex: 0) with { BiomeDepth = 0, SkySample = 0x98765432u, Seed = new WorldSeed(1977, 2) };
		Assert.True(fixture.Kernel.TryStartRun(HostId, initial, out _, out _));
		var draw = new DecideLayerModifierCommand(fixture.Kernel.NextOperationId(), new ActorId(HostId), fixture.Kernel.CurrentRunEpoch,
			0, new LayerModifierDraw(LayerModifierDraw.Dry, [4, 3, 2, 1]) { PreserveDryLiquids = true });
		Assert.True(fixture.Kernel.TryExecuteHostCommand(draw, HostId, "modifier", out _, out _));
		if (activeAtCut)
		{
			var scan = new ActivateMercenaryRunCommand(fixture.Kernel.NextOperationId(), new ActorId(HostId), fixture.Kernel.CurrentRunEpoch,
				AuthorityKind.HostOnly, 0, 0);
			Assert.True(fixture.Kernel.TryExecuteHostCommand(scan, HostId, "scan", out _, out _));
		}
		native.SeedRunFields(1f, 1f, 42f, Recipe(1, madeBefore: false, intValue: activeAtCut ? 18 : 99));
		Assert.True(Cut(fixture).Captured);
		Assert.True(fixture.Repository.Repository.SetLastOpenedWorld(fixture.WorldId));

		var restored = new FakeNativeWorldFacts();
		using var restarted = WorldSaveFixture.Create("merc-run-resume", repository: fixture.Repository, nativeWorldFacts: restored);
		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);
		var resumed = Assert.IsType<RunState>(restarted.Kernel.QueryRun());
		Assert.Equal(initial.SkySample, resumed.SkySample);
		Assert.Equal(initial.Seed, resumed.Seed);
		Assert.False(resumed.IsMercRun);
		Assert.Equal(activeAtCut, resumed.MercenaryActive);
		Assert.Equal(LayerModifierDraw.Dry, resumed.Modifier!.Index);
		Assert.True(resumed.Modifier.PreserveDryLiquids);
		Assert.Equal(new byte[] { 4, 3, 2, 1 }, resumed.Modifier.InitializationState);
		Assert.True(restored.TryWritePendingRunFields());
		Assert.False(restored.IsMercRun);
		var sink = new FakeRestoredWorldFactSink { WorldReady = false };
		var replay = new RestoredWorldFactReplay(restarted.WorldFacts, restored, sink, new RecordingLogger<RestoredWorldFactReplay>());
		replay.ApplyIfPending();
		Assert.Null(sink.AppliedMercRun);
		Assert.Equal(activeAtCut, restored.ReadPendingRestore().IsMercRun);

		sink.WorldReady = true;
		replay.ApplyIfPending();
		replay.ApplyIfPending();
		Assert.Equal(activeAtCut, sink.AppliedMercRun);
		Assert.Equal(activeAtCut ? 18 : 99, Assert.Single(sink.AppliedRecipes).IntValue);
		Assert.Single(sink.Calls, call => call == "apply-merc-run");
		Assert.False(restored.HasPendingRestore);
		Assert.False(restarted.Kernel.QueryRun()!.IsMercRun);
	}

	[Fact]
	public void MidRunCut_WithNoLayerTimerRead_WritesNoLayerTimeProperty()
	{
		// The layer timer is OPTIONAL in the row, and its absence must stay an absence: a
		// reader that met a world which could not report one must not write a zero, which
		// would be read back as "the layer has just started".
		var native = new FakeNativeWorldFacts();
		native.SeedRunFields(1f, 1f, 20f);
		native.SeedLayerTime(null);

		using var fixture = WorldSaveFixture.Create("run-fields-no-layer-time", nativeWorldFacts: native);
		Assert.True(fixture.Service.TryBeginRun(isTutorial: false));
		Assert.True(fixture.Kernel.TryStartRun(HostId, Run(layerIndex: 1), out _, out _));

		Assert.True(Cut(fixture).Captured);

		var fields = LiveRunRows(fixture).Single(row => KindOf(row) == SaveRunRow.NativeRunFieldsKind).GetProperty("nativeRunFields");
		Assert.False(fields.TryGetProperty("layerTimeSpent", out _), "an unread layer timer must not be recorded as a zero");
	}

	[Fact]
	public void Continue_CarriesTheLayerTimerBackToTheNativeApplier()
	{
		var cutNative = new FakeNativeWorldFacts();
		cutNative.SeedRunFields(1f, 1f, 120f, Recipe(0, madeBefore: true, intValue: 0));
		cutNative.SeedLayerTime(410.5f);

		using var fixture = WorldSaveFixture.Create("run-fields-layer-resume", nativeWorldFacts: cutNative);
		Assert.True(fixture.Service.TryBeginRun(isTutorial: false));
		Assert.True(fixture.Kernel.TryStartRun(HostId, Run(layerIndex: 1), out _, out _));
		Assert.True(Cut(fixture).Captured);
		Assert.True(fixture.Repository.Repository.SetLastOpenedWorld(fixture.WorldId));

		var restoreNative = new FakeNativeWorldFacts();
		using var restarted = WorldSaveFixture.Create("run-fields-layer-resume-restart", repository: fixture.Repository, nativeWorldFacts: restoreNative);

		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);

		// The handover arms a pending write (the world does not exist at the click). The
		// clock lands at the save-slot seam; the layer timer must NOT — the game zeroes it
		// while the generation finishes (WorldGeneration.cs:3609) — so it lands one seam
		// later, at the world-entry edge the adapter drives.
		Assert.Contains("apply-cut-run-fields", restoreNative.Calls);
		Assert.Equal(120f, restoreNative.RunFields.SavedRunTime);
		Assert.True(restoreNative.HasPendingClockFacts, "the layer timer a restore handed over must be waiting for the live world");
		Assert.True(restoreNative.TryWritePendingRunFields(), "the save-slot flush must take the handed-over clock");
		Assert.Null(restoreNative.RunFields.LayerTimeSpent);

		Assert.True(restoreNative.TryWritePendingLayerTimer(), "the world-entry seam takes the handed-over layer timer");
		Assert.Equal(410.5f, restoreNative.RunFields.LayerTimeSpent);
		Assert.Contains(restoreNative.ClockWrites, write => write.StartsWith("layer-time 410.5", StringComparison.Ordinal));
	}

	[Fact]
	public void Continue_DoesNotWriteTheLayerTimerBeforeTheWorldFinishedGenerating()
	{
		// The SaveSystem.TryLoadGame slot runs inside WorldGeneration.Start, BEFORE
		// the generation coroutine — and FinishWorldGeneration's first line zeroes
		// layerTimeSpent (WorldGeneration.cs:3609). A timer written at that seam is
		// erased by the game's own generation clear, so the continued layer restarts
		// its radiation countdown (batch 20261001-m Run A, row 1). The early seam
		// must leave the timer waiting for the world-entry edge, which runs after
		// the generation finished.
		var cutNative = new FakeNativeWorldFacts();
		cutNative.SeedRunFields(1f, 1f, 120f, Recipe(0, madeBefore: true, intValue: 0));
		cutNative.SeedLayerTime(410.5f);

		using var fixture = WorldSaveFixture.Create("run-fields-layer-early-seam", nativeWorldFacts: cutNative);
		Assert.True(fixture.Service.TryBeginRun(isTutorial: false));
		Assert.True(fixture.Kernel.TryStartRun(HostId, Run(layerIndex: 1), out _, out _));
		Assert.True(Cut(fixture).Captured);
		Assert.True(fixture.Repository.Repository.SetLastOpenedWorld(fixture.WorldId));

		// The continued world mid-generation: the game's own Update is counting its timer
		// up (WorldGeneration.cs:860) and FinishWorldGeneration will zero it.
		var restoreNative = new FakeNativeWorldFacts();
		restoreNative.SeedLayerTime(5f);
		using var restarted = WorldSaveFixture.Create("run-fields-layer-early-seam-restart", repository: fixture.Repository, nativeWorldFacts: restoreNative);

		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);

		// The native save slot: the clock and the limit may land, the layer timer must
		// not — it waits for the world-entry seam that follows the generation.
		Assert.True(restoreNative.TryWritePendingRunFields());
		Assert.Equal(5f, restoreNative.LayerTimeSpent);
		Assert.True(restoreNative.HasPendingClockFacts, "the layer timer stays waiting for the seam after the generation");

		// The generation's own clear (WorldGeneration.cs:3609) runs after the save slot.
		restoreNative.SeedLayerTime(0f);

		// The world-entry seam is the first write that survives: the countdown resumes
		// where the cut left it.
		Assert.True(restoreNative.TryWritePendingLayerTimer());
		Assert.Equal(410.5f, restoreNative.LayerTimeSpent);
		Assert.Contains(restoreNative.ClockWrites, write => write.StartsWith("layer-time 410.5", StringComparison.Ordinal));
	}

	[Fact]
	public void Continue_NeverMovesTheLayerTimerBackwards()
	{
		// A repeated or late value must not rewind a layer that has already spent longer:
		// the timer only ever moves forward, so a stale handover is consumed without a write.
		var cutNative = new FakeNativeWorldFacts();
		cutNative.SeedRunFields(1f, 1f, 120f, Recipe(0, madeBefore: true, intValue: 0));
		cutNative.SeedLayerTime(410.5f);

		using var fixture = WorldSaveFixture.Create("run-fields-layer-no-rewind", nativeWorldFacts: cutNative);
		Assert.True(fixture.Service.TryBeginRun(isTutorial: false));
		Assert.True(fixture.Kernel.TryStartRun(HostId, Run(layerIndex: 1), out _, out _));
		Assert.True(Cut(fixture).Captured);
		Assert.True(fixture.Repository.Repository.SetLastOpenedWorld(fixture.WorldId));

		var restoreNative = new FakeNativeWorldFacts();
		restoreNative.SeedLayerTime(500f); // the live layer has already spent longer than the cut
		using var restarted = WorldSaveFixture.Create("run-fields-layer-no-rewind-restart", repository: fixture.Repository, nativeWorldFacts: restoreNative);

		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);

		Assert.True(restoreNative.TryWritePendingLayerTimer());
		Assert.Equal(500f, restoreNative.LayerTimeSpent);
		Assert.DoesNotContain(restoreNative.ClockWrites, write => write.StartsWith("layer-time ", StringComparison.Ordinal));
	}

	[Fact]
	public void Continue_FromAnArchiveWithoutTheLayerTime_KeepsTheLiveTimer()
	{
		// A snapshot written before the layer timer existed carries no property at all: the
		// continued layer then keeps the game's own (restarted) timer, and the value is not
		// invented here.
		var cutNative = new FakeNativeWorldFacts();
		cutNative.SeedRunFields(1f, 1f, 30f, Recipe(0, madeBefore: true, intValue: 0));
		cutNative.SeedLayerTime(null);

		using var fixture = WorldSaveFixture.Create("run-fields-layer-absent", nativeWorldFacts: cutNative);
		Assert.True(fixture.Service.TryBeginRun(isTutorial: false));
		Assert.True(fixture.Kernel.TryStartRun(HostId, Run(layerIndex: 1), out _, out _));
		Assert.True(Cut(fixture).Captured);
		Assert.True(fixture.Repository.Repository.SetLastOpenedWorld(fixture.WorldId));

		var restoreNative = new FakeNativeWorldFacts();
		using var restarted = WorldSaveFixture.Create("run-fields-layer-absent-restart", repository: fixture.Repository, nativeWorldFacts: restoreNative);

		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);

		Assert.Contains("apply-cut-run-fields", restoreNative.Calls);
		Assert.Null(restoreNative.RunFields.LayerTimeSpent);

		// The world-entry seam runs with nothing to take: the absence stays an absence.
		Assert.True(restoreNative.TryWritePendingLayerTimer());
		Assert.Null(restoreNative.RunFields.LayerTimeSpent);
		Assert.DoesNotContain(restoreNative.ClockWrites, write => write.StartsWith("layer-time ", StringComparison.Ordinal));
	}

	[Fact]
	public void MidRunCut_WhileTheWorldIsAlreadyOnTheNextLayer_KeepsTheBaselineMultipliers()
	{
		// The game accumulates the NEXT layer's multipliers while it clears the old
		// one (WorldGeneration.cs:1061-1062, before the kernel commits the advance), so
		// a cut taken in that window sees live values that no longer belong to the
		// layer its baseline names. Stamping the live read there would rebuild the
		// named layer with the next layer's loot/trap density.
		var native = new FakeNativeWorldFacts();
		native.SeedRunFields(9f, 9f, 10f);

		using var fixture = WorldSaveFixture.Create("run-fields-window", nativeWorldFacts: native);
		Assert.True(fixture.Service.TryBeginRun(isTutorial: false));
		Assert.True(fixture.Kernel.TryStartRun(HostId, Run(layerIndex: 1, loot: 2f, trap: 3f), out _, out _));

		Assert.True(Cut(fixture).Captured);

		var baseline = LiveRunRows(fixture).Single(row => KindOf(row) == SaveRunRow.RunKind).GetProperty("run");
		Assert.Equal(2f, baseline.GetProperty("lootRarityMultiplier").GetSingle());
		Assert.Equal(3f, baseline.GetProperty("trapRarityMultiplier").GetSingle());
	}

	[Fact]
	public void LayerEndCut_CarriesTheRunFieldsAndStampsTheBaseline()
	{
		var native = new FakeNativeWorldFacts();
		native.SeedRunFields(4f, 5f, 11.5f, Recipe(1, madeBefore: true, intValue: 0));
		native.SeedLayerTime(500f);

		using var fixture = WorldSaveFixture.Create("run-fields-layerend", nativeWorldFacts: native);
		Assert.True(fixture.Service.TryBeginRun(isTutorial: false));
		Assert.True(fixture.Kernel.TryStartRun(HostId, Run(layerIndex: 0) with { IsMercRun = true }, out _, out _));

		// The layer advance is where the host publishes the boundary capture, so the
		// multipliers the layer it names was generated with ride the new baseline.
		Assert.True(fixture.Kernel.TryAdvanceLayer(HostId, Run(layerIndex: 1, loot: 4f, trap: 5f), out _, out _));

		var rows = LiveRunRows(fixture);
		Assert.Equal(4f, rows.Single(row => KindOf(row) == SaveRunRow.RunKind).GetProperty("run").GetProperty("lootRarityMultiplier").GetSingle());
		var fields = rows.Single(row => KindOf(row) == SaveRunRow.NativeRunFieldsKind).GetProperty("nativeRunFields");
		Assert.Equal(11.5f, fields.GetProperty("savedRunTime").GetSingle());
		Assert.True(rows.Single(row => KindOf(row) == SaveRunRow.RunKind).GetProperty("run").GetProperty("isMercRun").GetBoolean());
		// The layer timer is an IN-LAYER fact and this cut names a layer that is
		// regenerated: recording the replaced layer's elapsed time would hand the new
		// layer a countdown it never spent.
		Assert.False(fields.TryGetProperty("layerTimeSpent", out _), "a layer-end cut must not carry the replaced layer's timer");

		// The layer-end contract is untouched: the run fields are properties of the
		// RUN, so they travel with this cut too, while the two in-layer files stay
		// empty (the layer it names is regenerated from the baseline).
		Assert.Empty(LiveEntries(fixture, SaveArchiveFormat.WorldBlocksFileName));
		Assert.Empty(LiveEntries(fixture, SaveArchiveFormat.WorldTransientsFileName));
		Assert.Contains("capture-run-fields", native.Calls);
		Assert.DoesNotContain("capture-native", native.Calls);
	}

	[Fact]
	public void UnreadableRunFields_RefuseTheCut()
	{
		var native = new FakeNativeWorldFacts { CaptureRunFieldsFailure = "no live world holds the run clock" };

		using var fixture = WorldSaveFixture.Create("run-fields-unreadable", nativeWorldFacts: native);
		Assert.True(fixture.Service.TryBeginRun(isTutorial: false));
		Assert.True(fixture.Kernel.TryStartRun(HostId, Run(layerIndex: 0), out _, out _));

		var report = Cut(fixture);

		// A snapshot that reads back as "clock zero, nothing unlocked" is worse than
		// no snapshot: the refusal keeps the previous one intact and says why.
		Assert.False(report.Captured);
		Assert.Contains("no live world holds the run clock", report.Summary, StringComparison.Ordinal);
		Assert.False(Directory.Exists(fixture.Repository.Workspace.LiveDirectory(fixture.WorldId)));
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void Continue_HandsTheRestoredRunFieldsToTheNativeApplier(bool merc)
	{
		var cutNative = new FakeNativeWorldFacts();
		cutNative.SeedRunFields(6f, 7f, 88.5f, Recipe(2, madeBefore: true, intValue: 0, specialKnown: true));

		using var fixture = WorldSaveFixture.Create("run-fields-continue", nativeWorldFacts: cutNative);
		Assert.True(fixture.Service.TryBeginRun(isTutorial: false));
		var sourceRun = Run(layerIndex: 3, loot: 6f, trap: 7f) with
		{
			IsMercRun = merc,
		};
		Assert.True(fixture.Kernel.TryStartRun(HostId, sourceRun, out _, out _));
		Assert.True(Cut(fixture).Captured);
		Assert.True(fixture.Repository.Repository.SetLastOpenedWorld(fixture.WorldId));

		var restoreNative = new FakeNativeWorldFacts();
		using var restarted = WorldSaveFixture.Create("run-fields-continue-restart", repository: fixture.Repository, nativeWorldFacts: restoreNative);

		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);

		// The archive's clock base and unlock table are handed over, not written from
		// the Runtime (the world does not exist at the click).
		Assert.Contains("apply-cut-run-fields", restoreNative.Calls);
		Assert.Equal(88.5f, restoreNative.RunFields.SavedRunTime);
		var restored = Assert.Single(restoreNative.RunFields.Recipes);
		Assert.Equal(2, restored.Index);
		Assert.True(restored.MadeBefore);
		Assert.True(restored.SpecialKnown);

		// And the multipliers came back through the run baseline, which is what a
		// peer that generates the layer from this snapshot would be handed.
		var run = restarted.Kernel.QueryRun();
		Assert.NotNull(run);
		Assert.Equal(6f, run!.LootRarityMultiplier);
		Assert.Equal(7f, run.TrapRarityMultiplier);
		Assert.Equal(merc, run.IsMercRun);
		Assert.DoesNotContain("native run fields", outcome.Summary, StringComparison.Ordinal);
	}

	[Fact]
	public void Continue_WithoutTheNativeRow_NamesTheGapInsteadOfWritingDefaults()
	{
		// A composition with no native reader records no run-field row at all — the
		// shape an archive written before this row existed has.
		using var fixture = WorldSaveFixture.Create("run-fields-absent");
		Assert.True(fixture.Service.TryBeginRun(isTutorial: false));
		Assert.True(fixture.Kernel.TryStartRun(HostId, Run(layerIndex: 1), out _, out _));
		Assert.True(Cut(fixture).Captured);
		Assert.Single(LiveRunRows(fixture));
		Assert.True(fixture.Repository.Repository.SetLastOpenedWorld(fixture.WorldId));

		var restoreNative = new FakeNativeWorldFacts();
		using var restarted = WorldSaveFixture.Create("run-fields-absent-restart", repository: fixture.Repository, nativeWorldFacts: restoreNative);

		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);

		Assert.Contains("carries no native run fields", outcome.Summary, StringComparison.Ordinal);
		Assert.DoesNotContain("apply-cut-run-fields", restoreNative.Calls);
	}

	[Fact]
	public void Continue_WithoutANativeApplier_NamesTheRunFieldsItCouldNotRestore()
	{
		var cutNative = new FakeNativeWorldFacts();
		cutNative.SeedRunFields(1f, 1f, 5f, Recipe(0, madeBefore: true, intValue: 0));

		using var fixture = WorldSaveFixture.Create("run-fields-no-applier", nativeWorldFacts: cutNative);
		Assert.True(fixture.Service.TryBeginRun(isTutorial: false));
		Assert.True(fixture.Kernel.TryStartRun(HostId, Run(layerIndex: 0), out _, out _));
		Assert.True(Cut(fixture).Captured);
		Assert.True(fixture.Repository.Repository.SetLastOpenedWorld(fixture.WorldId));

		using var restarted = WorldSaveFixture.Create("run-fields-no-applier-restart", repository: fixture.Repository);

		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);

		// The account must name the run fields themselves, not a zero count of the
		// layer facts the snapshot never carried.
		Assert.Contains("no native applier", outcome.Summary, StringComparison.Ordinal);
		Assert.Contains("run clock base", outcome.Summary, StringComparison.Ordinal);
		Assert.Contains("1 recipe unlock row(s)", outcome.Summary, StringComparison.Ordinal);
	}

	[Fact]
	public void StartingGifts_ContinueKeepsTheReservedWorldIdAndCompletedClaims()
	{
		var native = new FakeNativeWorldFacts();
		native.SeedRunFields(1f, 1f, 1f, Recipe(1, true, 0));
		using var original = WorldSaveFixture.Create("holiday", nativeWorldFacts: native);
		Assert.True(original.Service.TryBeginRun(isTutorial: false));
		Assert.True(original.Kernel.TryStartRun(HostId, Run(0), out _, out _));
		var gifts = original.Kernel.Gifts;
		gifts.Start(3f, 5f);
		var host = original.Identity.CharacterOwners(HostId)[0];
		var guest = original.Identity.CharacterOwners(2002)[0];
		Assert.True(gifts.Reserve(host, 81));
		Assert.True(gifts.Reserve(guest, 82));
		gifts.Collected(82);
		original.Kernel.ObserveSpawn(HostId, 81, "present", 3f, 5f);
		Assert.True(Cut(original).Captured);
		Assert.True(original.Repository.Repository.SetLastOpenedWorld(original.WorldId));

		using var restart = WorldSaveFixture.Create("holiday-continue", repository: original.Repository, nativeWorldFacts: new FakeNativeWorldFacts());
		Assert.True(restart.Service.TryContinue(out var result), result.Summary);
		var loaded = restart.Kernel.Gifts;
		Assert.Equal((3f, 5f), loaded.Site);
		Assert.True(loaded.TryFind(host, out var id));
		Assert.Equal(81UL, id);
		Assert.True(restart.Kernel.IsWorldItem(id));
		Assert.True(loaded.TryFind(guest, out var collected));
		Assert.Equal(0UL, collected);
		Assert.False(loaded.Reserve(guest, 83));
	}

	[Fact]
	public void Continue_RetainsOfflineRecipesAndFirstCraftAcrossAnotherCut()
	{
		var native = new FakeNativeWorldFacts();
		native.SeedRunFields(1f, 1f, 1f, Recipe(2, true, 0), Recipe(7, false, 18));
		using var original = WorldSaveFixture.Create("blueprints", nativeWorldFacts: native);
		Assert.True(original.Service.TryBeginRun(isTutorial: false));
		Assert.True(original.Kernel.TryStartRun(HostId, Run(0), out _, out _));
		var book = original.Kernel.Recipes;
		var guestKeys = original.Identity.CharacterOwners(2002);
		book.Shared.Add(1);
		book.Personal(original.Identity.CharacterOwners(HostId), true)!.Blueprints.Add(2);
		var personal = book.Personal(guestKeys, true)!;
		personal.Blueprints.Add(7);
		personal.MadeBefore.Add(3);
		Assert.True(Cut(original).Captured);
		Assert.True(original.Repository.Repository.SetLastOpenedWorld(original.WorldId));

		using var solo = WorldSaveFixture.Create("blueprint-offline", repository: original.Repository, nativeWorldFacts: new FakeNativeWorldFacts());
		Assert.True(solo.Service.TryContinue(out var restored), restored.Summary);
		solo.Kernel.Recipes.Shared.Add(4);
		Assert.True(Cut(solo).Captured);

		using var restart = WorldSaveFixture.Create("blueprint-rejoin", repository: original.Repository, nativeWorldFacts: new FakeNativeWorldFacts());
		Assert.True(restart.Service.TryContinue(out var continued), continued.Summary);
		restart.Identity.Owners[3003] = guestKeys;
		var returned = restart.Kernel.Recipes.ForRecipient(1, restart.Identity.CharacterOwners(3003));
		Assert.Equal<int>([1, 4], returned.RecipeIndexes);
		Assert.Equal<int>([7], returned.PrivateRecipeIndexes);
		Assert.Equal<int>([3], returned.MadeBeforeIndexes);
		var fresh = restart.Kernel.Recipes.ForRecipient(1, restart.Identity.CharacterOwners(4004));
		Assert.Equal<int>([1, 4], fresh.RecipeIndexes);
		Assert.Empty(fresh.PrivateRecipeIndexes);
		Assert.Empty(fresh.MadeBeforeIndexes);
	}

	[Fact]
	public void DifferentHost_CannotInheritAnotherReadersNativeTable()
	{
		var book = new RecipeProgress();
		string[] first = [PlayerKey.ForSteam(1001)];
		string[] second = [PlayerKey.ForSteam(2002)];
		book.Personal(first, true)!.Blueprints.Add(2);
		book.Personal(second, true)!.Blueprints.Add(3);
		book.Personal(second, true)!.MadeBefore.Add(4);
		var fields = new SaveNativeRunFields
		{
			RecipeProgress = book.Capture(first),
			Recipes = [Recipe(2, true, 0), Recipe(3, false, 18), Recipe(4, false, 8)],
		};
		book.BindNativeTable(fields, second);
		Assert.Null(fields.Recipes[0].IntValue);
		Assert.False(fields.Recipes[0].MadeBefore);
		Assert.Equal(0, fields.Recipes[1].IntValue);
		Assert.True(fields.Recipes[2].MadeBefore);
		Assert.Null(book.Personal([first[0], second[0]], true));
		Assert.Null(book.Personal([], true));
	}

	// ---- helpers ----

	private static SaveRecipeUnlockRow Recipe(int index, bool madeBefore, int intValue, bool specialKnown = false) =>
		new() { Index = index, MadeBefore = madeBefore, IntValue = intValue, SpecialKnown = specialKnown };

	private static RunState Run(int layerIndex, float loot = RunRarityMultipliers.Neutral, float trap = RunRarityMultipliers.Neutral) =>
		new(7UL, [1, 2, 3, 4], 0, 2, 10, false, [new RunSetting("speed", RunSettingKind.Float, FloatValue: 1.5f)], layerIndex, loot, trap);

	/// <summary>Take a cut the way the pump does: arm it, then take it at the frame-end seam.</summary>
	private static WorldCutReport Cut(WorldSaveFixture fixture)
	{
		Assert.True(fixture.Service.TryRequestCut(WorldCutReason.MenuReturn, out var refusal), refusal);
		return Assert.IsType<WorldCutReport>(fixture.Service.TryCaptureArmedCut(null, frame: 0));
	}

	private static IReadOnlyList<JsonElement> LiveRunRows(WorldSaveFixture fixture) =>
		LiveEntries(fixture, SaveArchiveFormat.RunFileName);

	private static IReadOnlyList<JsonElement> LiveEntries(WorldSaveFixture fixture, string fileName)
	{
		var path = Path.Combine(fixture.Repository.Workspace.LiveDirectory(fixture.WorldId), fileName);
		using var document = JsonDocument.Parse(File.ReadAllBytes(path));
		return [.. document.RootElement.EnumerateArray().Select(element => element.Clone())];
	}

	private static string? KindOf(JsonElement row) => row.GetProperty("kind").GetString();
}
