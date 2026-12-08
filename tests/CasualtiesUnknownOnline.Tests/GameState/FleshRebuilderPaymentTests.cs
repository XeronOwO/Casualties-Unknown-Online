using System.Linq;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.GameState;

public sealed class FleshRebuilderPaymentTests
{
	private static readonly RunEpoch Epoch = new(1);
	private static readonly ActorId Operator = new(10);
	private static readonly ActorId Other = new(11);
	private const ulong Tool = 2;
	private const ulong Carrier = 1;
	private const ulong Unrelated = 9;
	private const AuthorityKind Authority = AuthorityKind.HostOnly;
	private static readonly ExpectedRevision[] Stock = [new(3, 1), new(4, 1), new(5, 1)];

	[Fact]
	public void SpendWholeVerifiedLoadOnceAndKeepToolAndUnrelatedItem()
	{
		var kernel = WithLoad();
		Spawn(kernel, 6, SpendFleshRebuilderLoadCommand.IngredientDefinition, ItemLocation.Contained(Operator, Tool));
		var load = new ExpectedRevision[] { new(6, 1), Stock[2], Stock[0], Stock[1] };
		var accepted = Spend(kernel, load);
		Assert.True(accepted.IsAccepted, accepted.Rejection?.Message);
		Assert.Equal(new ulong[] { 3, 4, 5, 6 }, accepted.Batch!.Events.Cast<ItemDestroyedEvent>().Select(row => row.Identity.InstanceId));
		Assert.All(accepted.Batch.Events.Cast<ItemDestroyedEvent>(), row => Assert.Equal(TerminalKind.Consumed, row.Kind));
		Assert.Equal(1ul, kernel.FindItem(Tool)!.Value.Revision);
		Assert.Equal(ItemLocationKind.Contained, kernel.FindItem(Tool)!.Value.Location.Kind);
		Assert.Equal(ItemLocationKind.Carried, kernel.FindItem(Unrelated)!.Value.Location.Kind);
		var settledRevision = kernel.GlobalRevision;
		Assert.True(Spend(kernel, load).IsAccepted); // kernel replay is the original batch, not fresh payment
		Assert.False(Spend(kernel, load, operation: 101).IsAccepted);
		Assert.Equal(settledRevision, kernel.GlobalRevision);
	}

	[Theory]
	[InlineData("too few")]
	[InlineData("duplicate")]
	[InlineData("fourth added")]
	[InlineData("wrong definition")]
	[InlineData("ingredient moved")]
	[InlineData("ingredient changed")]
	[InlineData("tool changed")]
	[InlineData("ancestor transferred")]
	[InlineData("ancestor dropped")]
	[InlineData("unnamed descendant")]
	public void RefuseWholePaymentWhenItsInputChanged(string cause)
	{
		var kernel = WithLoad(cause == "wrong definition" ? "rope" : SpendFleshRebuilderLoadCommand.IngredientDefinition);
		var offered = Stock;
		if (cause == "too few")
		{
			offered = [Stock[0], Stock[1]];
		}
		else if (cause == "duplicate")
		{
			offered = [Stock[0], Stock[0], Stock[2]];
		}
		var change = cause switch
		{
			"ingredient moved" => (GameCommand)new DropItemCommand(new(42), Operator, Epoch, Authority, 3, ItemLocation.Contained(Operator, Carrier), 1),
			"ingredient changed" => new UpdateItemStateCommand(new(42), Operator, Epoch, Authority, 3, ItemData.Empty with { Condition = .5f }, 1),
			"tool changed" => new UpdateItemStateCommand(new(42), Operator, Epoch, Authority, Tool, ItemData.Empty with { Condition = .5f }, 1),
			"ancestor transferred" => new TransferItemCommand(new(42), Operator, Epoch, Authority, Carrier, Other, null, 1),
			"ancestor dropped" => new DropItemCommand(new(42), Operator, Epoch, Authority, Carrier, ItemLocation.World(0, 0), 1),
			_ => null,
		};
		if (change is not null)
		{
			var result = kernel.Execute(change, new(Epoch, Operator));
			Assert.True(result.IsAccepted, result.Rejection?.Message);
		}

		if (cause == "fourth added")
		{
			Spawn(kernel, 6, SpendFleshRebuilderLoadCommand.IngredientDefinition, ItemLocation.Contained(Operator, Tool));
		}
		else if (cause == "unnamed descendant")
		{
			Spawn(kernel, 6, "rope", ItemLocation.Contained(Operator, 3));
		}

		var before = kernel.GlobalRevision;
		Assert.False(Spend(kernel, offered).IsAccepted);
		Assert.Equal(before, kernel.GlobalRevision);
		Assert.All(Stock, row => Assert.NotEqual(ItemLocationKind.Terminal, kernel.FindItem(row.AggregateId)!.Value.Location.Kind));
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void PaymentAndPatientUpdateAreOneRevisionOrNeitherCommits(bool patientUpdateRejected)
	{
		var kernel = WithLoad();
		var context = new CommandContext(Epoch, Operator);
		Assert.True(kernel.Execute(new UpdatePlayerStatusCommand(new(100), Operator, Epoch, Authority,
			new PlayerState(Operator.Value, true, true)), context).IsAccepted);
		var before = kernel.GlobalRevision;
		var command = new CompositeGameCommand(new(103), Operator, Epoch, Authority,
		[
			new SpendFleshRebuilderLoadCommand(new(101), Operator, Epoch, new(Tool, 1), Stock),
			new UpdatePlayerStatusCommand(new(102), Operator, Epoch, Authority, new PlayerState(Other.Value, !patientUpdateRejected, true)),
		]);
		var result = kernel.Execute(command, new(Epoch, Operator));
		if (patientUpdateRejected)
		{
			Assert.Contains("cannot be conscious", result.Rejection?.Message ?? "accepted");
			Assert.Equal(before, kernel.GlobalRevision);
			Assert.Equal(Operator.Value, Assert.Single(kernel.QueryPlayers()!.Players).SteamId);
			Assert.All(Stock, row => Assert.Equal(ItemLocationKind.Contained, kernel.FindItem(row.AggregateId)!.Value.Location.Kind));
			return;
		}

		Assert.True(result.IsAccepted, result.Rejection?.Message);
		Assert.Equal(before + 1, kernel.GlobalRevision);
		Assert.Equal(4, result.Batch!.Events.Count);
		Assert.Equal(3, result.Batch.Events.OfType<ItemDestroyedEvent>().Count());
		Assert.Contains(kernel.QueryPlayers()!.Players, player => player.SteamId == Other.Value && player.Alive);
		Assert.True(kernel.Execute(command, new(Epoch, Operator)).IsAccepted);
		Assert.Equal(before + 1, kernel.GlobalRevision);
	}

	private static GameStateKernel WithLoad(string first = SpendFleshRebuilderLoadCommand.IngredientDefinition)
	{
		var kernel = new GameStateKernel(Epoch);
		Spawn(kernel, Carrier, "bag", ItemLocation.Carried(Operator));
		Spawn(kernel, Tool, SpendFleshRebuilderLoadCommand.ToolDefinition, ItemLocation.Contained(Operator, Carrier));
		Spawn(kernel, 3, first, ItemLocation.Contained(Operator, Tool));
		Spawn(kernel, 4, SpendFleshRebuilderLoadCommand.IngredientDefinition, ItemLocation.Contained(Operator, Tool));
		Spawn(kernel, 5, SpendFleshRebuilderLoadCommand.IngredientDefinition, ItemLocation.Contained(Operator, Tool));
		Spawn(kernel, Unrelated, SpendFleshRebuilderLoadCommand.IngredientDefinition, ItemLocation.Carried(Operator));
		return kernel;
	}

	private static Decision Spend(GameStateKernel kernel, ExpectedRevision[] offered, ulong operation = 100) => kernel.Execute(
		new SpendFleshRebuilderLoadCommand(new(operation), Operator, Epoch, new(Tool, 1), offered), new(Epoch, Operator));

	private static void Spawn(GameStateKernel kernel, ulong id, string definition, ItemLocation location) => Assert.True(kernel.Execute(
		new SpawnItemCommand(new(id), Operator, Epoch, Authority, new(id, definition), location, 0,
			ItemData.Empty with { Condition = 1f }), new(Epoch, Operator)).IsAccepted);
}
