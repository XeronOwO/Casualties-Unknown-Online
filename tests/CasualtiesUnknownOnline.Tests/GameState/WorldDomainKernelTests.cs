using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.Tests.Persistence;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using System;
using System.IO;
using CasualtiesUnknownOnline.Application.Kernel;

namespace CasualtiesUnknownOnline.Tests.GameState;

public class WorldDomainKernelTests
{
	private static readonly RunEpoch Epoch = new(1);
	private static readonly ActorId Host = new(1001);

	[Fact]
	public void StartRun_CommitsRunBaselineAndCheckpoint()
	{
		var kernel = new GameStateKernel(Epoch);
		var decision = Start(kernel, 1, Run());

		Assert.True(decision.IsAccepted);
		var run = kernel.QueryRun();
		Assert.NotNull(run);
		Assert.Equal(42ul, run!.RunId);
		Assert.Equal([1, 2, 3], run.RandomState);
		Assert.Equal(2, run.BiomeDepth);
		Assert.Equal(10, run.TotalTraveled);
		var setting = Assert.Single(run.RunSettings!);
		Assert.Equal("speed", setting.Key);
		Assert.Equal(RunSettingKind.Float, setting.Kind);

		var checkpoint = kernel.CreateCheckpoint();
		var restored = new GameStateKernel(new RunEpoch(99));
		Assert.True(restored.Restore(checkpoint).Success);
		var restoredRun = restored.QueryRun()!;
		Assert.Equal(42ul, restoredRun.RunId);
		Assert.Equal([1, 2, 3], restoredRun.RandomState);
	}

	[Fact]
	public void DuplicateStartRun_IsRejected()
	{
		var kernel = new GameStateKernel(Epoch);
		Assert.True(Start(kernel, 1, Run()).IsAccepted);
		var second = Start(kernel, 2, Run(99));

		Assert.False(second.IsAccepted);
		Assert.Equal(RejectionReason.Conflict, second.Rejection!.Reason);
		Assert.Equal(42ul, kernel.QueryRun()!.RunId);
	}

	[Fact]
	public void AdvanceLayer_RequiresRunAndUpdatesBaseline()
	{
		var beforeRun = new GameStateKernel(Epoch);
		var before = beforeRun.Execute(
			new AdvanceLayerCommand(new OperationId(1), Host, Epoch, AuthorityKind.HostOnly, Run()),
			new CommandContext(Epoch, Host));
		Assert.False(before.IsAccepted);
		Assert.Equal(RejectionReason.UnknownAggregate, before.Rejection!.Reason);

		var kernel = new GameStateKernel(Epoch);
		Assert.True(Start(kernel, 1, Run()).IsAccepted);
		var advanced = kernel.Execute(
			new AdvanceLayerCommand(new OperationId(2), Host, Epoch, AuthorityKind.HostOnly, Run(layerIndex: 1)),
			new CommandContext(Epoch, Host));

		Assert.True(advanced.IsAccepted);
		Assert.Equal(1, kernel.QueryRun()!.LayerIndex);
		Assert.Equal(1, advanced.Batch!.Events.Count);
		Assert.IsType<RunAdvancedEvent>(advanced.Batch.Events[0]);
	}

	[Fact]
	public void Apply_RunStartedBatch_ReplaysRunStateOnGuestKernel()
	{
		var source = new GameStateKernel(Epoch);
		var batch = Start(source, 1, Run()).Batch!;

		var guest = new GameStateKernel(Epoch);
		Assert.True(guest.Apply(batch).Success);

		var run = guest.QueryRun();
		Assert.NotNull(run);
		Assert.Equal(42ul, run!.RunId);
		Assert.Equal([1, 2, 3], run.RandomState);
	}

	[Fact]
	public void WireBatchRoundTrip_PreservesRunStartedEvent()
	{
		var source = new GameStateKernel(Epoch);
		var batch = Start(source, 1, Run()).Batch!;

		var wire = KernelWireMapper.ToWireBatch(batch);
		var restored = KernelWireMapper.FromWireBatch(wire, Epoch);

		Assert.Equal(batch.OperationId.Value, restored.OperationId.Value);
		Assert.Equal(batch.GlobalRevision, restored.GlobalRevision);
		var @event = Assert.IsType<RunStartedEvent>(Assert.Single(restored.Events));
		Assert.Equal(42ul, @event.Run.RunId);
		Assert.Equal([1, 2, 3], @event.Run.RandomState);
	}

	[Theory]
	[InlineData(RunEnding.Merc)]
	[InlineData(RunEnding.SurfaceBreach)]
	public void Ending_CommitsBeforeAdvanceAndReplaysOnTheSameLayer(RunEnding ending)
	{
		var source = new GameStateKernel(Epoch);
		var initial = Run(layerIndex: 8) with { BiomeDepth = 10 };
		var guest = new GameStateKernel(Epoch);
		Assert.True(guest.Apply(Start(source, 1, initial).Batch!).Success);

		ulong[] mercenaryPlayers = ending == RunEnding.Merc ? [Host.Value, 2002UL] : [];
		var choice = source.Execute(new DecideRunEndingCommand(new OperationId(2), Host, Epoch, ending, mercenaryPlayers), new CommandContext(Epoch, Host));
		Assert.True(choice.IsAccepted);
		var wire = KernelWireMapper.ToWireBatch(choice.Batch!);
		var replay = KernelWireMapper.FromWireBatch(wire, Epoch);
		Assert.IsType<RunEndingDecidedEvent>(Assert.Single(replay.Events));
		Assert.True(guest.Apply(replay).Success);
		var restored = guest.QueryRun()!;
		Assert.Equal(8, restored.LayerIndex);
		Assert.Equal(initial.RandomState, restored.RandomState);
		Assert.Equal(ending, restored.Ending);
		Assert.Equal(mercenaryPlayers, restored.MercenaryEndingPlayers);

		var alternate = ending == RunEnding.Merc ? RunEnding.SurfaceBreach : RunEnding.Merc;
		ulong[] alternatePlayers = alternate == RunEnding.Merc ? [Host.Value] : [];
		var second = source.Execute(new DecideRunEndingCommand(new OperationId(3), Host, Epoch, alternate, alternatePlayers), new CommandContext(Epoch, Host));
		Assert.Equal(RejectionReason.Conflict, second.Rejection!.Reason);
		var advance = new AdvanceLayerCommand(new OperationId(4), Host, Epoch, AuthorityKind.HostOnly, initial with
		{
			LayerIndex = 9,
			Ending = RunEnding.None,
			MercenaryEndingPlayers = [],
		});
		Assert.True(source.Execute(advance, new CommandContext(Epoch, Host)).IsAccepted);
		Assert.Equal(ending, source.QueryRun()!.Ending);
		Assert.Equal(mercenaryPlayers, source.QueryRun()!.MercenaryEndingPlayers);
	}

	[Fact]
	public void LayerAdvanceCannotInventAPersonalSurfaceRoute()
	{
		var source = new GameStateKernel(Epoch);
		Assert.True(Start(source, 1, Run()).IsAccepted);
		var advance = new AdvanceLayerCommand(new OperationId(2), Host, Epoch, AuthorityKind.HostOnly,
			Run(layerIndex: 1) with { Ending = RunEnding.Merc, MercenaryEndingPlayers = [Host.Value] });

		Assert.True(source.Execute(advance, new CommandContext(Epoch, Host)).IsAccepted);
		Assert.Equal(RunEnding.None, source.QueryRun()!.Ending);
		Assert.Empty(source.QueryRun()!.MercenaryEndingPlayers);
	}

	[Fact]
	public void GuestCannotChooseTheRunEnding()
	{
		var source = new GameStateKernel(Epoch);
		Assert.True(Start(source, 1, Run()).IsAccepted);
		var guest = new ActorId(2002);
		var rejected = source.Execute(new DecideRunEndingCommand(new OperationId(2), guest, Epoch, RunEnding.Merc, [guest.Value]), new CommandContext(Epoch, Host));
		Assert.False(rejected.IsAccepted);
		Assert.Equal(RejectionReason.NotAuthorized, rejected.Rejection!.Reason);
		Assert.Equal(RunEnding.None, source.QueryRun()!.Ending);
	}

	[Fact]
	public void CheckpointSplitAssemble_RoundTripsRunState()
	{
		var kernel = new GameStateKernel(Epoch);
		Assert.True(Start(kernel, 1, Run()).IsAccepted);
		var checkpoint = kernel.CreateCheckpoint();

		var restored = WireCheckpointAssembler.Assemble(WireCheckpointAssembler.Split(checkpoint));

		var run = restored.Run;
		Assert.NotNull(run);
		Assert.Equal(42ul, run!.RunId);
		Assert.Equal([1, 2, 3], run.RandomState);
		Assert.Equal(1ul, restored.GlobalRevision);
	}

	[Fact]
	public void SaveLoad_RoundTripsRunState()
	{
		var path = Path.Combine(TestScratch.Root, $"cuo-world-run-{Guid.NewGuid():N}.bin");
		try
		{
			var authority = new ItemKernelAuthority(NullLogger<ItemKernelAuthority>.Instance);
			Assert.True(authority.TryStartRun(Host.Value, Run(), out _, out _));
			var checkpoint = authority.CreateCheckpoint();

			var loaded = WorldArchiveRoundTrip.ThroughArchive(authority);

			var run = loaded.Run;
			Assert.NotNull(run);
			Assert.Equal(42ul, run!.RunId);
			Assert.Equal([1, 2, 3], run.RandomState);
			Assert.Equal(2, run.BiomeDepth);
			var setting = Assert.Single(run.RunSettings!);
			Assert.Equal("speed", setting.Key);
		}
		finally
		{
			if (File.Exists(path))
			{
				File.Delete(path);
			}
		}
	}

	private static Decision Start(GameStateKernel kernel, ulong operation, RunState run) =>
		kernel.Execute(
			new StartRunCommand(new OperationId(operation), Host, Epoch, AuthorityKind.HostOnly, run),
			new CommandContext(Epoch, Host));

	private static RunState Run(ulong id = 42, int layerIndex = 0) =>
		new(
			id,
			[1, 2, 3],
			BiomeOverride: 0,
			BiomeDepth: 2,
			TotalTraveled: 10,
			LoadedRun: false,
			[new RunSetting("speed", RunSettingKind.Float, FloatValue: 1.5f)],
			layerIndex);
}
