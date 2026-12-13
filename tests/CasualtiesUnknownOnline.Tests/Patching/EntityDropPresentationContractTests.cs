using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using CasualtiesUnknownOnline.Tests.World;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

/// <summary>
/// Exercise the item event the adapter actually consumes, including the
/// reporting node's own projection and a third-party observer.
/// </summary>
[Trait("Category", "Integration")]
public class EntityDropPresentationContractTests
{
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void TrapDrops_ProjectOnceWithInitialMotion_IndependentOfTheVisualRelay(bool hostTriggered)
	{
		using var world = EntityEventSimWorld.Create();
		var source = hostTriggered ? world.Host : world.G1;
		var host = ObserveSpawns(world.Host);
		var first = ObserveSpawns(world.G1);
		var second = ObserveSpawns(world.G2);

		// G1 gets no visual relay and receives the committed batch twice.
		world.Host.Transport.Network.SetFaults(world.Host.SteamId, world.G1.SteamId,
			new LinkFaults { DropMessageId = NetMsg.EntityEvent, Duplicate = true });
		Assert.True(source.Services.GetRequiredService<IWorldControl>().SendEntityEvent(new EntityEventMsg
		{
			Kind = EntityEventKind.CrystalFragileBroken,
			Position = new(10, 20),
			Drops =
			[
				new TrapDropEntryMsg
				{
					ItemId = 501,
					Item = new CharacterItemMsg { InstanceId = 501, ItemId = "rock", Condition = 0.75f, Label = "sample" },
					Position = new(10.5f, 20.25f),
					Velocity = new(-1.25f, 3.5f),
					Rotation = 45f,
					AngularVelocity = -8f,
					FreshItemDrop = true,
				},
				new TrapDropEntryMsg
				{
					ItemId = 502,
					Item = new CharacterItemMsg { InstanceId = 502, ItemId = "rock", Condition = 0.5f },
					Position = new(10.5f, 20.25f),
				},
			],
		}));

		Assert.Empty(world.G1Events);
		Assert.Empty(Assert.Single(world.G2Events).Drops);
		AssertSpawns(host);
		AssertSpawns(first);
		AssertSpawns(second);
	}

	private static List<WorldItem> ObserveSpawns(TestNode node)
	{
		var spawns = new List<WorldItem>();
		node.Services.GetRequiredService<IItemControl>().ItemSpawned += spawns.Add;
		return spawns;
	}

	private static void AssertSpawns(List<WorldItem> spawns)
	{
		Assert.Collection(spawns, fresh =>
		{
			Assert.Equal(501ul, fresh.ItemId);
			Assert.Equal(fresh.ItemId, fresh.Item.InstanceId);
			Assert.Equal("rock", fresh.Item.ItemId);
			Assert.Equal(0.75f, fresh.Item.Condition);
			Assert.Equal("sample", fresh.Item.Label);
			Assert.Equal((10.5f, 20.25f), (fresh.Pos.X, fresh.Pos.Y));
			Assert.Equal((-1.25f, 3.5f), (fresh.Vel.X, fresh.Vel.Y));
			Assert.Equal(45f, fresh.Rotation);
			Assert.Equal(-8f, fresh.AngularVelocity);
			Assert.True(fresh.FreshItemDrop);
		}, other =>
		{
			Assert.Equal(502ul, other.ItemId);
			Assert.Equal(0.5f, other.Item.Condition);
			Assert.False(other.FreshItemDrop);
		});
	}
}
