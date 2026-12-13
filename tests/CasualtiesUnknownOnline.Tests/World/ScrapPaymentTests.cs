using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Persistence;
using CasualtiesUnknownOnline.Tests.Session;
using Microsoft.Extensions.DependencyInjection;
using ProtoBuf;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

public sealed class ScrapPaymentTests
{
	private const ulong Host = 1001;
	private const ulong Guest = 2001;
	private const float Target = 1.5f;
	private static readonly EntityPosition Mount = EntityPosition.FromPlacement(7.125f, 8.25f);
	private static readonly EntityPosition Other = EntityPosition.FromPlacement(7.75f, 8.25f);
	private static readonly WorldReportGeneration Generation = new(5, 2);

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void BothOrders_ExactContributionsTravelWithTheirDebits_OnlyTheFirstFinisherPays(bool hostFirst)
	{
		var (state, kernel) = Create();
		Spawn(kernel, Host, 11, 1f);
		Spawn(kernel, Guest, 12, 0.5f);
		Spawn(kernel, Guest, 13, 1f);
		var replay = new GameStateKernel(kernel.CurrentRunEpoch);
		Assert.True(replay.Restore(kernel.CreateCheckpoint()).Success);
		var committed = new List<CommittedBatch>();
		kernel.BatchCommitted += committed.Add;

		var first = hostFirst ? (Owner: Host, Id: 11UL, Amount: 1f) : (Owner: Guest, Id: 12UL, Amount: 0.5f);
		var second = hostFirst ? (Owner: Guest, Id: 12UL) : (Owner: Host, Id: 11UL);
		Assert.True(state.TryFeedScrap(first.Owner, Mount, first.Id, Target));
		Assert.False(state.TryFeedScrap(first.Owner, Mount, first.Id, Target));
		Assert.True(state.TryFeedScrap(second.Owner, Mount, second.Id, Target));
		Assert.False(state.TryFeedScrap(Guest, Mount, 13, Target));
		Assert.False(state.TryFeedScrap(Guest, Mount, 13, Target + 0.25f));

		Assert.Equal(2, committed.Count);
		Check(committed[0], first.Owner, first.Id, first.Amount, TrapPhase.Triggered);
		Check(committed[1], second.Owner, second.Id, Target, TrapPhase.Disabled);
		Assert.Equal(ItemLocationKind.Carried, kernel.FindItem(13)!.Value.Location.Kind);
		Assert.Empty(kernel.QueryWorldEntities()!.Consumptions);
		Assert.Equal(Target, Assert.Single(kernel.QueryWorldEntities()!.TrapStates).PaidAmount);

		void Check(CommittedBatch batch, ulong owner, ulong id, float amount, TrapPhase phase)
		{
			var received = KernelWireMapper.FromWireBatch(Serializer.DeepClone(KernelWireMapper.ToWireBatch(batch)), kernel.CurrentRunEpoch);
			Assert.Equal(owner, received.Actor.Value);
			Assert.Collection(received.Events,
				fact =>
				{
					var progress = Assert.IsType<TrapStateChangedEvent>(fact);
					Assert.Equal(Mount, progress.Position);
					Assert.Equal(phase, progress.Phase);
					Assert.Equal(amount, progress.PaidAmount);
					Assert.Equal(0, progress.Extra);
				},
				fact =>
				{
					var debit = Assert.IsType<ItemDestroyedEvent>(fact);
					Assert.Equal(id, debit.Identity.InstanceId);
					Assert.Equal(TerminalKind.Consumed, debit.Kind);
				});
			Assert.True(replay.Apply(received).Success);
			Assert.Equal(ItemLocationKind.Terminal, replay.FindItem(id)!.Value.Location.Kind);
			Assert.Equal(amount, Assert.Single(replay.QueryWorldEntities()!.TrapStates).PaidAmount);
		}
	}

	[Fact]
	public void CheckpointAndContinue_PreserveTinyPaymentsAndDistinctMachinesWithoutLiveEvents()
	{
		var (_, host, guest) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(9001);
		host.Steam.LobbyMembers = [Host, Guest];
		guest.Steam.FireLobbyEntered(9001);
		var kernel = host.Services.GetRequiredService<ItemKernelAuthority>();
		var state = host.Services.GetRequiredService<TrapStateRegistry>();
		Spawn(kernel, Host, 11, 1f);
		Spawn(kernel, Guest, 12, 0.5f);
		Spawn(kernel, Guest, 13, 0.00125f);
		var runtime = new EntityPosition(7, 8) { CreatorId = Host, CreationSequence = 4, PrefabId = "machine" };
		Spawn(kernel, Guest, 14, 0.425125f);
		Assert.True(state.TryFeedScrap(Host, Mount, 11, Target));
		Assert.True(state.TryFeedScrap(Guest, Other, 13, Target));
		Assert.True(state.TryFeedScrap(Guest, runtime, 14, Target));

		var current = kernel.CreateCheckpoint();
		var checkpoint = WireCheckpointAssembler.Assemble(WireCheckpointAssembler.Split(current));
		IReadOnlyList<EntityEventMsg>? rows = null;
		guest.Services.GetRequiredService<WorldEntityKernelProjection>().TrapSnapshotProjected += facts => rows = facts;
		var receiving = guest.Services.GetRequiredService<ItemKernelAuthority>();
		Assert.True(receiving.Restore(checkpoint).Success);
		Assert.Equal(3, rows!.Count);
		Assert.All(rows, row => Assert.Equal(ScrapPayment.Kind, row.Kind));
		var totals = rows.ToDictionary(row => EntityEventProfiles.ReadExactAddress(row)!.Value, row => row.ScrapAmount);
		Assert.Equal(1f, totals[Mount]);
		Assert.Equal(0.00125f, totals[Other]);
		Assert.Equal(0.425125f, totals[runtime]);
		Assert.Equal(ItemLocationKind.Terminal, receiving.FindItem(11)!.Value.Location.Kind);
		Assert.False(guest.Services.GetRequiredService<TrapStateRegistry>().TryFeedScrap(Guest, Mount, 12, Target));

		// Runtime creation keys are session-local. Continue keeps only stock mounts and all paid item IDs.
		var restored = WorldArchiveRoundTrip.ThroughArchive(current);
		var (continued, authority) = Create();
		Assert.True(authority.Restore(restored).Success);
		var saved = authority.QueryWorldEntities()!.TrapStates.ToDictionary(row => row.Position, row => row.PaidAmount);
		Assert.Equal(2, saved.Count);
		Assert.Equal(1f, saved[Mount]);
		Assert.Equal(0.00125f, saved[Other]);
		Assert.False(saved.ContainsKey(runtime));
		Assert.Equal(ItemLocationKind.Terminal, authority.FindItem(14)!.Value.Location.Kind);
		Assert.True(continued.TryFeedScrap(Guest, Mount, 12, Target));
		var final = authority.QueryWorldEntities()!.TrapStates.Single(row => row.Position == Mount);
		Assert.Equal(TrapPhase.Disabled, final.Phase);
		Assert.Equal(Target, final.PaidAmount);
	}

	[Fact]
	public void MissingWrongSpentAndWorldItems_DoNotAdvanceTheMachine()
	{
		var (state, kernel) = Create();
		Spawn(kernel, Guest, 11, 0.75f);
		Spawn(kernel, Guest, 12, 1f, "bandage");
		Spawn(kernel, Guest, 13, 1f);
		Assert.True(kernel.TryDrop(Guest, 13, ItemLocation.World(7f, 8f), null, out _, out _));
		var before = kernel.CurrentGlobalRevision;
		Assert.False(state.TryFeedScrap(Guest, Mount, 999, Target));
		Assert.False(state.TryFeedScrap(Host, Mount, 11, Target));
		Assert.False(state.TryFeedScrap(Guest, Mount, 12, Target));
		Assert.False(state.TryFeedScrap(Guest, Mount, 13, Target));
		Assert.False(state.TryFeedScrap(Guest, new EntityPosition(7, 8), 11, Target));
		Assert.False(state.ReportBatch(ScrapPayment.Kind, 7, 8, 100));
		state.Report(ScrapPayment.Kind, 7, 8, 100);
		Assert.Equal(before, kernel.CurrentGlobalRevision);
		Assert.True(state.TryFeedScrap(Guest, Mount, 11, Target));
		Assert.False(state.TryFeedScrap(Guest, Other, 11, Target));
		Assert.Equal(Mount, Assert.Single(kernel.QueryWorldEntities()!.TrapStates).Position);
	}

	[Theory]
	[InlineData(0f)]
	[InlineData(-0.25f)]
	[InlineData(float.NaN)]
	[InlineData(float.PositiveInfinity)]
	public void InvalidConditionDoesNotSpendScrap(float condition)
	{
		var (state, kernel) = Create();
		Spawn(kernel, Guest, 11, condition);
		var before = kernel.CurrentGlobalRevision;
		Assert.False(state.TryFeedScrap(Guest, Mount, 11, Target));
		Assert.Equal(before, kernel.CurrentGlobalRevision);
		Assert.Equal(ItemLocationKind.Carried, kernel.FindItem(11)!.Value.Location.Kind);
	}

	[Theory]
	[InlineData(-1f)]
	[InlineData(float.NaN)]
	[InlineData(float.PositiveInfinity)]
	public void InvalidPaidAmountsDoNotEnterCheckpointsOrBatches(float amount)
	{
		Assert.Throws<InvalidOperationException>(() => KernelDomainWireMapper.FromWireTrapStateFact(new() { PaidAmount = amount }));
		Assert.Throws<InvalidOperationException>(() => KernelDomainWireMapper.FromWireTrapStateEvent(new() { EntityPosition = new(), TrapPaidAmount = amount }));
	}

	[Fact]
	public void DirectContainerContentsFollowTheCurrentHolder_AndTheLastItemIsConsumedInFull()
	{
		var (state, kernel) = Create();
		Spawn(kernel, Guest, 11, 1f, "bag");
		Assert.True(kernel.TrySpawn(Guest, new(12, ScrapPayment.Material), ItemLocation.Contained(new(Guest), 11),
			new() { Condition = 0.875f }, out _, out _));
		Spawn(kernel, Host, 13, 1f);
		Assert.True(kernel.TryExecuteCommand(new TransferItemCommand(kernel.NextOperationId(), new(Guest), kernel.CurrentRunEpoch,
			AuthorityKind.HostOnly, 11, new(Host), null, 1), Guest, out _, out _));
		Assert.False(state.TryFeedScrap(Guest, Mount, 12, Target));
		Assert.True(state.TryFeedScrap(Host, Mount, 12, Target));
		Assert.True(state.TryFeedScrap(Host, Mount, 13, Target));
		Assert.Equal(1.875f, Assert.Single(kernel.QueryWorldEntities()!.TrapStates).PaidAmount);
		Assert.Equal(ItemLocationKind.Terminal, kernel.FindItem(12)!.Value.Location.Kind);
		Assert.Equal(ItemLocationKind.Terminal, kernel.FindItem(13)!.Value.Location.Kind);
		Assert.Equal(ItemLocation.Carried(new(Host)), kernel.FindItem(11)!.Value.Location);
	}

	[Fact]
	public void GuestIntentOnlyTravelsUpstream_AndOnlyForAnExactMachine()
	{
		var (_, host, guest) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(9001);
		host.Steam.LobbyMembers = [Host, Guest];
		guest.Steam.FireLobbyEntered(9001);
		var from = guest.Services.GetRequiredService<IWorldControl>();
		var to = host.Services.GetRequiredService<IWorldControl>();
		var received = new List<(ulong Sender, EntityEventMsg Intent)>();
		to.EntityEventReceived += (sender, intent) => received.Add((sender, intent));
		var request = ScrapPayment.Request(Mount, 123, Generation);
		Assert.False(to.SendEntityEvent(request));
		Assert.True(from.SendEntityEvent(request));
		request.Extra = 100;
		Assert.False(from.SendEntityEvent(request));
		var (sender, intent) = Assert.Single(received);
		Assert.Equal(Guest, sender);
		Assert.Equal(123UL, intent.ScrapItemId);
		Assert.Equal(Mount, ScrapPayment.ReadRequest(intent, Generation));

		var target = new TrapLayoutEntryMsg { Kind = ScrapPayment.Kind, X = 7.125f, Y = 8.25f };
		var nearby = new TrapLayoutEntryMsg { Kind = ScrapPayment.Kind, X = 7.75f, Y = 8.25f };
		var plan = TrapLayoutAlign.Align([target], [nearby]);
		Assert.Same(target, Assert.Single(plan.ToSpawn));
		Assert.Equal(0, Assert.Single(plan.ToDestroy));
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void FirstUseBeforeTheScheduledReport_RegistersTheContainedPieceBeforeTheIntent(bool localHost)
	{
		var (_, host, guest) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(9001);
		host.Steam.LobbyMembers = [Host, Guest];
		guest.Steam.FireLobbyEntered(9001);
		var payer = localHost ? host : guest;
		var kernel = host.Services.GetRequiredService<ItemKernelAuthority>();
		var state = host.Services.GetRequiredService<TrapStateRegistry>();
		var items = payer.Services.GetRequiredService<IItemControl>();
		var local = payer.Services.GetRequiredService<ItemKernelAuthority>();
		var piece = new CharacterItemMsg { InstanceId = 12, ItemId = ScrapPayment.Material, Condition = 0.875f };
		var bag = new CharacterItemMsg { InstanceId = 11, ItemId = "bag", Contents = [piece] };
		var spare = new CharacterItemMsg { InstanceId = 13, ItemId = "bandage", Condition = 1f };
		Assert.False(state.TryFeedScrap(payer.SteamId, Mount, 12, Target));
		var id = CarriedInventoryReporter.RegisterForUse(12, [bag, spare], payer.Session, items, local);
		Assert.Equal(12UL, id);
		Assert.Equal(ItemLocation.Contained(new(payer.SteamId), 11), kernel.FindItem(id)!.Value.Location);
		if (localHost)
		{
			Assert.Null(kernel.FindItem(13));
			Assert.True(state.TryFeedScrap(Host, Mount, id, Target));
		}
		else
		{
			Assert.Equal(ItemLocation.Carried(new(Guest)), kernel.FindItem(13)!.Value.Location);
			host.Services.GetRequiredService<IWorldControl>().EntityEventReceived += (sender, intent) =>
				state.TryFeedScrap(sender, Mount, intent.ScrapItemId, Target);
			Assert.True(guest.Services.GetRequiredService<IWorldControl>().SendEntityEvent(ScrapPayment.Request(Mount, id, Generation)));
		}

		Assert.Equal(0.875f, Assert.Single(kernel.QueryWorldEntities()!.TrapStates).PaidAmount);
		Assert.Equal(ItemLocationKind.Terminal, kernel.FindItem(id)!.Value.Location.Kind);
		Assert.False(state.TryFeedScrap(payer.SteamId, Mount, id, Target));
	}

	[Fact]
	public void FirstUseCannotAdoptAnotherOwnersContainerOrReachPastADirectChild()
	{
		var (_, host, _) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(9001);
		var kernel = host.Services.GetRequiredService<ItemKernelAuthority>();
		var items = host.Services.GetRequiredService<IItemControl>();
		Spawn(kernel, Guest, 11, 0.5f, "bag");
		var piece = new CharacterItemMsg { InstanceId = 12, ItemId = ScrapPayment.Material, Condition = 1f };
		var bag = new CharacterItemMsg { InstanceId = 11, ItemId = "bag", Contents = [piece] };
		var outer = new CharacterItemMsg { InstanceId = 13, ItemId = "bag", Contents = [bag] };
		var revision = kernel.CurrentGlobalRevision;
		Assert.Equal(0UL, CarriedInventoryReporter.RegisterForUse(12, [bag], host.Session, items, kernel));
		Assert.Equal(0UL, CarriedInventoryReporter.RegisterForUse(12, [outer], host.Session, items, kernel));
		Assert.Equal(revision, kernel.CurrentGlobalRevision);
		Assert.Null(kernel.FindItem(12));
	}

	[Fact]
	public void RequestRejectsStaleGenerationFabricatedResultsAndAmbiguousAddresses()
	{
		var request = Serializer.DeepClone(ScrapPayment.Request(Mount, 123, Generation));
		Assert.Equal(123UL, request.ScrapItemId);
		Assert.Equal(Mount, ScrapPayment.ReadRequest(request, Generation));
		Assert.Null(ScrapPayment.ReadRequest(request, Generation with { LayerIndex = 3 }));
		Assert.Null(ScrapPayment.ReadRequest(request, Generation with { RunEpoch = 7 }));
		Assert.Null(ScrapPayment.ReadRequest(request, null));
		request.Extra = 100;
		Assert.Null(ScrapPayment.ReadRequest(request, Generation));
		request.Extra = 0;
		request.ScrapAmount = 1.5f;
		Assert.Equal(0f, Serializer.DeepClone(request).ScrapAmount);
		Assert.Null(ScrapPayment.ReadRequest(request, Generation));
		request.ScrapAmount = 0f;
		request.ExactPlacement = false;
		Assert.Null(ScrapPayment.ReadRequest(request, Generation));
		request.ExactPlacement = true;
		request.Position.Y = float.NaN;
		Assert.Null(ScrapPayment.ReadRequest(request, Generation));
		var runtime = new EntityPosition(7, 8) { CreatorId = Host, CreationSequence = 2, PrefabId = "machine" };
		request = Serializer.DeepClone(ScrapPayment.Request(runtime, 123, Generation));
		Assert.Equal(runtime, ScrapPayment.ReadRequest(request, Generation));
		request.CreationKey!.CellX++;
		Assert.Null(ScrapPayment.ReadRequest(request, Generation));
	}

	[Fact]
	public void Continue_SkipsInvalidMechanismRowsWithoutChangingTheExactMount()
	{
		var checkpoint = WorldSnapshotCodecTests.StartedAuthority().CreateCheckpoint();
		var cell = new EntityPosition(7, 8);
		const int kind = (int)ScrapPayment.Kind;
		var precise = new TrapStateFact(Mount, kind, TrapPhase.Triggered, 0, 0) { PaidAmount = 0.125f };
		var facts = WorldEntityState.Empty.WithConsumption(new(cell, kind, 50, 0))
			.WithTrapState(precise)
			.WithTrapState(new(cell, kind, TrapPhase.Triggered, 50, 0))
			.WithTrapState(new(Other, kind, TrapPhase.Triggered, 0, 0))
			.WithTrapState(new(cell, (int)EntityEventKind.FanBladesChanged, TrapPhase.Triggered, 1, 0));

		var (saved, salvage) = WorldSnapshotCodecTests.MidRunCodecRoundTrip(checkpoint with { WorldEntities = facts });
		Assert.Equal(4, salvage.SkippedEntries.Count);
		Assert.Empty(saved.WorldEntities!.Consumptions);
		Assert.Equal(precise, Assert.Single(saved.WorldEntities.TrapStates));
	}

	[Fact]
	public void KernelRequiresAnExactPaymentAddressAndRejectsMixedResults()
	{
		var (_, kernel) = Create();
		var before = kernel.CurrentGlobalRevision;
		foreach (var address in new[] { new EntityPosition(7, 8), Mount with { X = 9 }, Mount with { CreatorId = Host } })
		{
			var payment = new RecordTrapStateCommand(kernel.NextOperationId(), new(Host), kernel.CurrentRunEpoch,
				AuthorityKind.HostOnly, address, (int)ScrapPayment.Kind, TrapPhase.Triggered, 0, 0)
			{ Payment = (1f, Target) };
			Assert.False(kernel.TryExecuteCommand(payment, Host, out _, out _));
		}
		var mixed = new RecordTrapStateCommand(kernel.NextOperationId(), new(Host), kernel.CurrentRunEpoch,
			AuthorityKind.HostOnly, Mount, (int)ScrapPayment.Kind, TrapPhase.Triggered, 50, 0)
		{ Payment = (1f, Target) };
		Assert.False(kernel.TryExecuteCommand(mixed, Host, out _, out _));
		Assert.Equal(before, kernel.CurrentGlobalRevision);
	}

	private static (TrapStateRegistry, ItemKernelAuthority) Create()
	{
		var (_, host, _) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(9001);
		return (host.Services.GetRequiredService<TrapStateRegistry>(), host.Services.GetRequiredService<ItemKernelAuthority>());
	}

	private static void Spawn(ItemKernelAuthority kernel, ulong payer, ulong id, float condition, string definition = ScrapPayment.Material) =>
		Assert.True(kernel.TrySpawnCarried(payer, id, definition, new() { Condition = condition }, out _, out _));
}
