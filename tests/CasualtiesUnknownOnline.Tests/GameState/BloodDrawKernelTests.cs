using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.GameState;

public sealed class BloodDrawKernelTests
{
	private static readonly RunEpoch Epoch = new(1);
	private static readonly ActorId Host = new(1001);

	[Theory]
	[InlineData(1ul, 2001ul, true, false)]
	[InlineData(0ul, 2001ul, false, false)]
	[InlineData(1ul, 2002ul, false, false)]
	[InlineData(1ul, 2001ul, true, true)]
	[InlineData(1ul, 2002ul, false, true)]
	public void BloodDrawCommitsBagAndDonorTogetherAndRoundTrips(ulong bagRevision, ulong owner, bool accepted, bool packed)
	{
		var kernel = new GameStateKernel(Epoch);
		var context = new CommandContext(Epoch, Host);
		const AuthorityKind authority = AuthorityKind.HostOnly;
		var id = new ItemIdentity(42, "bloodbag");
		var before = new ItemData(0f, true, 3, [], [], "Marked bag", 4);
		var location = ItemLocation.Carried(new ActorId(owner));
		Assert.True(kernel.Execute(new UpdatePlayerStatusCommand(new OperationId(10), Host, Epoch, authority,
			new PlayerState(2001, true, true)), context).IsAccepted);
		Assert.True(kernel.Execute(new UpdatePlayerStatusCommand(new OperationId(11), Host, Epoch, authority,
			new PlayerState(2002, true, false)), context).IsAccepted);
		if (packed)
		{
			Assert.True(kernel.Execute(new SpawnItemCommand(new OperationId(3), Host, Epoch, authority,
				new ItemIdentity(10, "pack"), location, 0, ItemData.Empty), context).IsAccepted);
			location = ItemLocation.Contained(new ActorId(owner == 2001ul ? 2002ul : 2001ul), 10);
		}
		Assert.True(kernel.Execute(new SpawnItemCommand(new OperationId(1), Host, Epoch, authority,
			id, location, 0, before), context).IsAccepted);

		var after = before with { Condition = 1f, Liquids = [new ItemLiquidStack("blood", 750f)] };
		var op = new OperationId(2);
		var update = new UpdateItemStateCommand(op, Host, Epoch, authority, 42, after, bagRevision);
		var draw = new RecordPlayerItemUseResultCommand(op, Host, Epoch, authority,
			2001, 2002, 42, false, new PlayerInteractionItem(id, after), null, null, [], [], 1, [],
			BloodVolumeAfterDraw: 70f, BagRevision: bagRevision + 1);
		var command = new CompositeGameCommand(op, Host, Epoch, authority, [update, draw]);
		var result = kernel.Execute(command, context);
		Assert.True(accepted == result.IsAccepted, result.Rejection?.Message ?? "unexpected accepted draw");
		var row = kernel.FindItem(42)!.Value;
		Assert.Equal(location, row.Location);
		Assert.Equal(accepted ? 2ul : 1ul, row.Revision);
		Assert.True(row.Data.SemanticallyEquals(accepted ? after : before));
		if (!accepted)
		{
			Assert.Null(result.Batch);
			return;
		}

		var restored = KernelWireMapper.FromWireBatch(KernelWireMapper.ToWireBatch(result.Batch!), Epoch);
		Assert.Collection(restored.Events,
			e => Assert.Equal(750f, Assert.Single(Assert.IsType<ItemDataUpdatedEvent>(e).NewData.Liquids).Amount),
			e =>
			{
				var drawResult = Assert.IsType<PlayerItemUseResultEvent>(e);
				Assert.Equal(70f, drawResult.BloodVolumeAfterDraw);
				Assert.Equal(2002ul, drawResult.TargetSteamId);
				Assert.Null(drawResult.Health);
				Assert.Empty(drawResult.Limbs);
			});
		Assert.True(kernel.Execute(command, context).IsAccepted);
		Assert.Equal(2ul, kernel.FindItem(42)!.Value.Revision);
	}
}
