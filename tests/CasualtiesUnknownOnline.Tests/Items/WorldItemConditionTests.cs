using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Tests.Persistence;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Items;

public sealed class WorldItemConditionTests
{
	[Fact]
	public void SavingAGroundContainerTakesBothLiveConditionsWithoutMovingItemsOrChangingTheKernel()
	{
		var native = new FakeNativeWorldFacts();
		native.ItemConditions[(1, "belt", 0)] = 0.4f;
		native.ItemConditions[(2, "cell", 1)] = 0.85f;
		native.ItemConditions[(3, "cell", 1)] = 1f;
		native.ItemConditions[(4, "cell", 0)] = 1f;
		native.ItemConditions[(5, "cell", 1)] = 0.35f;
		native.ItemConditions[(6, "cell", 4)] = 1f;
		var checkpoint = new GameCheckpoint(default, 8, [
			new ItemState(new ItemIdentity(1, "belt"), 5, ItemLocation.World(5, 6)),
			new ItemState(new ItemIdentity(2, "cell"), 6, ItemLocation.World(5, 6, 1)),
			new ItemState(new ItemIdentity(3, "cell"), 7, ItemLocation.World(5, 6, 9)),
			new ItemState(new ItemIdentity(4, "cell"), 8, ItemLocation.Carried(new(44))),
			new ItemState(new ItemIdentity(5, "cell"), 8, ItemLocation.Contained(new(44), 1)),
			new ItemState(new ItemIdentity(6, "cell"), 8, ItemLocation.Contained(new(44), 4))
		]);
		var saved = WorldItemConditions.Capture(checkpoint, native);
		Assert.Equal(0.4f, saved.Items[0].Data.Condition);
		Assert.Equal(0.85f, saved.Items[1].Data.Condition);
		Assert.Equal(1UL, saved.Items[1].Location.ParentItemId);
		Assert.Equal(6UL, saved.Items[1].Revision);
		Assert.Equal(checkpoint.Items[2], saved.Items[2]);
		Assert.Equal(checkpoint.Items[3], saved.Items[3]);
		Assert.Equal(0.35f, saved.Items[4].Data.Condition);
		Assert.Equal(checkpoint.Items[5], saved.Items[5]);
		Assert.All(checkpoint.Items, item => Assert.Equal(0f, item.Data.Condition));
		Assert.Same(saved, WorldItemConditions.Capture(saved, native));
	}

	[Theory]
	[InlineData(-0.1f)]
	[InlineData(1.1f)]
	[InlineData(float.NaN)]
	public void InvalidLiveConditionsDoNotReplaceKnownState(float invalid)
	{
		var native = new FakeNativeWorldFacts();
		native.ItemConditions[(2, "cell", 1)] = invalid;
		var checkpoint = new GameCheckpoint(default, 1, [
			new ItemState(new ItemIdentity(2, "cell"), 1, ItemLocation.World(5, 6, 1))
		]);
		Assert.Same(checkpoint, WorldItemConditions.Capture(checkpoint, native));
	}
}
