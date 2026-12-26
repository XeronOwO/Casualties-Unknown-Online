using System.Linq;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.NativeGameplayFixture;

namespace CasualtiesUnknownOnline.Tests.Session;

public sealed class NativeSpawnTests
{
	[Fact]
	public void CategoriesUseTheMemberPointerAndTheUsualLooseItemPath()
	{
		var (host, guest, _) = Pair();
		Port(guest).Pointer = new(12f, 19f);
		Assert.True(Console(guest).TryExecute("/spawncategory medical"));
		var scene = (FakeWorldSummon)host.Services.GetRequiredService<IWorldSummon>();
		Assert.Equal([("bandage", WorldSummonKind.Item, ""), ("waterbottle", WorldSummonKind.Item, "")], scene.Attempts);
		Assert.Equal(2, scene.CreatedItems.Count);
		foreach (var peer in new[] { host, guest })
		{
			var loose = peer.Services.GetRequiredService<ItemService>().GetWorldItemsForDiagnostics();
			Assert.Equal(2, loose.Select(row => row.ItemId).Distinct().Count());
			Assert.All(loose, row => Assert.Equal(new NetVector2(12f, 19f), row.Pos));
		}
		Assert.Empty(Port(guest).Actions);
		Assert.True(Console(guest).TryExecute("/spawncategory missing"));
		Assert.Equal(ConsoleLineKind.Error, Console(guest).Lines[^1].Kind);
		Assert.Equal(2, scene.Attempts.Count);
	}

	[Fact]
	public void LooseSpawnsUseTypedItemState()
	{
		var (host, guest, _) = Pair();
		Port(guest).Pointer = new(12f, 19f);
		Assert.True(Console(guest).TryExecute("/spawn bandage cursor 0.5 2"));
		var scene = (FakeWorldSummon)host.Services.GetRequiredService<IWorldSummon>();
		Assert.Equal(2, scene.CreatedItems.Count);
		Assert.All(scene.CreatedItems, item => Assert.Equal(0.5f, item.Condition));
		Assert.True(Console(guest).TryExecute("/plushies"));
		var plush = scene.Attempts[^1];
		Assert.Equal("plushie", plush.PrefabId);
		Assert.Contains("PlushScript", plush.State);
	}

	[Theory]
	[InlineData("bandage", true)]
	[InlineData("casualties_unknown:bandage", false)]
	public void AmbiguousSpawnHasNoSideEffectsAndSummonChoosesTheRequestedKind(string id, bool member)
	{
		var (host, guest, _) = Pair();
		var issuer = member ? guest : host;
		var scene = (FakeWorldSummon)host.Services.GetRequiredService<IWorldSummon>();
		scene.EntityPrefabs.Add("bandage");
		Assert.True(Console(issuer).TryExecute($"/spawn {id} player 1 2"));
		var refusal = Console(issuer).Lines[^1];
		Assert.Equal(ConsoleLineKind.Error, refusal.Kind);
		Assert.Contains("/summon item " + id, refusal.Text);
		Assert.Contains("/summon entity " + id, refusal.Text);
		Assert.Empty(scene.Attempts);
		Assert.Empty(scene.CreatedItems);
		Assert.Empty(host.Services.GetRequiredService<ItemService>().GetWorldItemsForDiagnostics());

		Assert.True(Console(issuer).TryExecute($"/summon entity {id} player"));
		Assert.Equal(("bandage", WorldSummonKind.Entity, ""), Assert.Single(scene.Attempts));
		Assert.Empty(scene.CreatedItems);
		Assert.True(Console(issuer).TryExecute($"/summon item {id} player {{Condition:0.5f}}"));
		Assert.Equal(0.5f, Assert.Single(scene.CreatedItems).Condition);
		Assert.Equal(2, scene.Attempts.Count);
	}

	[Fact]
	public void NativeSpawnTakesEitherKindInTheSameSlotAndOnlyAppliesConditionToItems()
	{
		var (host, guest, _) = Pair();
		Port(guest).Pointer = new(12f, 19f);
		var scene = (FakeWorldSummon)host.Services.GetRequiredService<IWorldSummon>();
		Assert.True(Console(guest).TryExecute("/spawn casualties_unknown:beartrap cursor 0.4 2"));
		Assert.Equal(2, scene.Attempts.Count);
		Assert.All(scene.Attempts, call => Assert.Equal(("beartrap", WorldSummonKind.Entity, ""), call));
		Assert.True(Console(guest).TryExecute("/spawn medcrate"));
		Assert.Equal("medcrate", scene.Attempts[^1].PrefabId);
		Assert.True(Console(guest).TryExecute("/spawn casualties_unknown:bandage cursor 0.4 2"));
		Assert.Equal(2, scene.CreatedItems.Count);
		Assert.All(scene.CreatedItems, item => Assert.Equal(0.4f, item.Condition));
		Assert.True(Console(host).TryExecute("/spawn casualties_unknown:medcrate 12,19"));
		Assert.Equal(("medcrate", WorldSummonKind.Entity, ""), scene.Attempts[^1]);
	}

	[Theory]
	[InlineData("/spawn beartrap player 1 0")]
	[InlineData("/spawn beartrap player 1 129")]
	[InlineData("/spawn beartrap player 2")]
	[InlineData("/spawn missing:beartrap player")]
	[InlineData("/spawn item beartrap player")]
	[InlineData("/spawn entity bandage player")]
	[InlineData("/spawn missing:bandage player")]
	[InlineData("/spawn beartrap player 1 1 extra")]
	public void InvalidSpawnArgumentsNeverCreateOrGiveAnything(string line)
	{
		var (host, guest, _) = Pair();
		Assert.True(Console(guest).TryExecute(line));
		Assert.Equal(ConsoleLineKind.Error, Console(guest).Lines[^1].Kind);
		var scene = (FakeWorldSummon)host.Services.GetRequiredService<IWorldSummon>();
		Assert.Empty(scene.CreatedItems);
		Assert.Empty(scene.Attempts);
	}
}
