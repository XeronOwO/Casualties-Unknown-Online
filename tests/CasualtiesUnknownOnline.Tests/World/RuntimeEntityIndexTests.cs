using CasualtiesUnknownOnline.Runtime.Session.World;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

public class RuntimeEntityIndexTests
{
	private static readonly RuntimeEntityKey Key = new("containercrate", -13, 466, 2001, 42);

	[Fact]
	public void ReplayingTheSameTableRetainsOneCopyPerKeyUntilSceneUnload()
	{
		var index = new RuntimeEntityIndex<object>();
		var sibling = Key with { CreationSequence = 43 };
		var first = new object();
		var second = new object();
		for (var i = 0; i < 1000; i++)
		{
			index.Track(Key, first);
			index.Track(sibling, second);
		}

		Assert.Equal(2, index.Count);
		Assert.Same(first, index.Find(Key));
		Assert.Same(second, index.Find(sibling));
		Assert.True(index.Retire(Key, first));
		Assert.Same(second, Assert.Single(index.Copies));
		index.Clear();
		Assert.Empty(index.Copies);
		Assert.Null(index.Find(sibling));
	}

	[Fact]
	public void OnlyTheOriginalIdentityBindsRegardlessOfLivePosition()
	{
		var index = new RuntimeEntityIndex<object>();
		var copy = new object();
		Assert.Null(index.Find(Key));
		index.Track(Key, copy);
		Assert.Null(index.Find(Key with { Id = "medcrate" }));
		Assert.Null(index.Find(Key with { X = 0 }));
		Assert.Null(index.Find(Key with { Y = 0 }));
		Assert.Null(index.Find(Key with { CreatorSteamId = 2002 }));
		Assert.Null(index.Find(Key with { CreationSequence = 43 }));
		Assert.Same(copy, index.Find(Key));
	}

	[Fact]
	public void DelayedDeathCannotUnregisterAnotherCopy()
	{
		var index = new RuntimeEntityIndex<object>();
		var old = new object();
		var current = new object();
		index.Track(Key, old);
		index.Track(Key, current);
		Assert.False(index.Retire(Key, old));
		Assert.Same(current, index.Find(Key));
		Assert.True(index.Retire(Key, current));
		Assert.Empty(index.Copies);
	}

	[Fact]
	public void DirectRemovalOnlyRetiresTheCurrentlyTrackedInstanceOnce()
	{
		var index = new RuntimeEntityIndex<object>();
		var old = new object();
		var active = new object();
		index.Track(Key, old);
		index.Track(Key, active);
		Assert.False(index.RetireTracked(Key, old));
		Assert.True(index.RetireTracked(Key, active));
		Assert.False(index.RetireTracked(Key, active));
		index.Track(Key, old);
		Assert.True(index.Retire(Key, old));
		Assert.False(index.RetireTracked(Key, old));
		index.Track(Key, active);
		index.Clear();
		Assert.False(index.RetireTracked(Key, active));
	}

	[Fact]
	public void RosterOwnedEntityCanRetireWithoutACreationSnapshot() =>
		Assert.True(new RuntimeEntityIndex<object>().Retire(Key, new object()));
}
