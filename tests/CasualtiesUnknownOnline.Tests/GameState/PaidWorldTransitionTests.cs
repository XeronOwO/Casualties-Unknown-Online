using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.GameState;

public sealed class PaidWorldTransitionTests
{
	private static readonly RunEpoch Epoch = new(1);
	private static readonly ActorId Host = new(100);
	private static readonly ActorId Guest = new(200);
	private const AuthorityKind Authority = AuthorityKind.HostOnly;
	private const string Kit = "drillrepairkit";
	private const int Kind = (int)EntityEventKind.DrillPodRepaired;
	private static readonly EntityPosition FirstPod = EntityPosition.FromPlacement(10.25f, -3.75f) with { PrefabId = "drillpod" };
	private static readonly EntityPosition SecondPod = EntityPosition.FromPlacement(10.75f, -3.75f) with { PrefabId = "drillpod" };

	[Fact]
	public void OnlyFirstPayerIsCharged_AndSameCellDifferentMountIsIndependent()
	{
		var kernel = new GameStateKernel(Epoch);
		Spawn(kernel, 10, Kit, ItemLocation.Carried(Guest));
		Spawn(kernel, 11, Kit, ItemLocation.Carried(Host));
		var first = Repair(kernel, 100, FirstPod, 10, Guest);
		Assert.True(first.IsAccepted);
		Assert.Equal(2, first.Batch!.Events.Count);
		Assert.Equal(TerminalKind.Consumed, Assert.IsType<ItemDestroyedEvent>(first.Batch.Events[0]).Kind);
		Assert.Single(kernel.QueryWorldEntities()!.TrapStates);

		var repeated = Repair(kernel, 200, FirstPod, 11, Host);
		Assert.Equal(RejectionReason.Conflict, repeated.Rejection!.Reason);
		Assert.Equal(first.Batch.GlobalRevision, kernel.GlobalRevision);
		Assert.Equal(ItemLocationKind.Carried, kernel.FindItem(11)!.Value.Location.Kind);

		Assert.True(Repair(kernel, 300, SecondPod, 11, Host).IsAccepted);
		Assert.Equal(2, kernel.QueryWorldEntities()!.TrapStates.Count);
	}

	[Fact]
	public void StagedRepairRollsBack_OnWrongDefinitionOrKitAlreadySpentAtAnotherMount()
	{
		var kernel = new GameStateKernel(Epoch);
		Spawn(kernel, 10, Kit, ItemLocation.Carried(Guest));
		Spawn(kernel, 11, "bandage", ItemLocation.Carried(Guest));
		var before = kernel.GlobalRevision;
		Assert.Equal(RejectionReason.NotAuthorized, Repair(kernel, 100, FirstPod, 11, Guest, repairFirst: true).Rejection!.Reason);
		Assert.Equal(before, kernel.GlobalRevision);
		Assert.Null(kernel.QueryWorldEntities());
		Assert.True(Repair(kernel, 200, FirstPod, 10, Guest).IsAccepted);

		Assert.Equal(RejectionReason.InvalidTransition, Repair(kernel, 300, SecondPod, 10, Guest, repairFirst: true).Rejection!.Reason);
		Assert.Equal(FirstPod, Assert.Single(kernel.QueryWorldEntities()!.TrapStates).Position);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void PaymentFollowsContainerHolder_NotTheChildsOriginalOwner(bool drop)
	{
		var kernel = new GameStateKernel(Epoch);
		Spawn(kernel, 10, "bag", ItemLocation.Carried(Guest));
		Spawn(kernel, 11, Kit, ItemLocation.Contained(Guest, 10));
		var move = drop
			? (GameCommand)new DropItemCommand(new(20), Guest, Epoch, Authority, 10, ItemLocation.World(0, 0), 1)
			: new TransferItemCommand(new(20), Guest, Epoch, Authority, 10, Host, null, 1);
		var changed = kernel.Execute(move, new(Epoch, move.Actor));
		Assert.True(changed.IsAccepted, changed.Rejection?.Message);
		Assert.Equal(1ul, kernel.FindItem(11)!.Value.Revision);
		Assert.Equal(RejectionReason.NotAuthorized, Repair(kernel, 100, FirstPod, 11, Guest).Rejection!.Reason);
		Assert.Equal(ItemLocationKind.Contained, kernel.FindItem(11)!.Value.Location.Kind);
		if (!drop)
		{
			Assert.True(Repair(kernel, 200, FirstPod, 11, Host).IsAccepted);
		}
	}

	private static Decision Repair(GameStateKernel kernel, ulong operation, EntityPosition pod, ulong item, ActorId payer, bool repairFirst = false)
	{
		var spend = new DestroyItemCommand(new(operation + 1), Host, Epoch, Authority, item, TerminalKind.Consumed, 1)
		{
			RequiredCarriedItem = (payer, Kit),
		};
		var repair = new RecordTrapStateCommand(new(operation + 2), Host, Epoch, Authority, pod, Kind, TrapPhase.Triggered, 0, 0)
		{
			RequiresAbsentFact = true,
		};
		GameCommand[] commands = repairFirst ? [repair, spend] : [spend, repair];
		return kernel.Execute(new CompositeGameCommand(new(operation), Host, Epoch, Authority, commands), new(Epoch, Host));
	}

	private static void Spawn(GameStateKernel kernel, ulong id, string definition, ItemLocation location) =>
		Assert.True(kernel.Execute(new SpawnItemCommand(new(id), Host, Epoch, Authority, new ItemIdentity(id, definition), location, 0), new(Epoch, Host)).IsAccepted);
}
