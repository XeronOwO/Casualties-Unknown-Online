using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Items;

public sealed class ItemDropMotionTests
{
	[Fact]
	public void AGuestSeesItsOwnFastLaunchOnlyOnce()
	{
		Assert.False(GuestLaunch.Predict(4f, 0f));
		Assert.True(GuestLaunch.Predict(140f, -5f));
		var flight = new GuestLaunch(20f, 485f, 140f, -5f, 0);
		Assert.True(flight.Acknowledge(20f, 485f, 140f, -5f, 150));
		Assert.True(flight.Ahead(42f, 483f, 22f, 484f, 140f, -6f, 170));
		Assert.False(flight.Acknowledge(20f, 485f, 140f, -5f, 180));
	}

	[Theory]
	[InlineData(0, 0, 22, 484, 180)]
	[InlineData(-135, 0, 22, 484, 180)]
	[InlineData(140, 0, 22, 490, 180)]
	[InlineData(140, 0, 45, 484, 180)]
	[InlineData(140, 0, -80, 484, 180)]
	[InlineData(140, 0, 22, 484, 2200)]
	public void HostStopsBouncesAndCorrectionsAlwaysWin(float vx, float vy, float x, float y, int now)
	{
		var flight = new GuestLaunch(20f, 485f, 140f, -5f, 0);
		Assert.False(flight.Ahead(42f, 484f, x, y, vx, vy, now));
	}

	[Fact]
	public void AnEchoMustMatchTheReleaseAndCannotRestartAnExpiredPrediction()
	{
		var flight = new GuestLaunch(2f, 3f, 0f, 75f, int.MaxValue);
		Assert.False(flight.Acknowledge(2f, 4f, 0f, 75f, int.MinValue));
		Assert.False(flight.Acknowledge(2f, 3f, 1f, 75f, int.MinValue));
		Assert.True(flight.Ahead(2f, 18f, 2f, 5f, 0f, 74f, int.MinValue));
		Assert.False(flight.Acknowledge(2f, 3f, 0f, 75f, int.MinValue + 500));
	}

	[Theory]
	[InlineData(float.NaN, 0f, 0f, 0f)]
	[InlineData(0f, float.PositiveInfinity, 0f, 0f)]
	[InlineData(0f, 0f, float.NegativeInfinity, 0f)]
	[InlineData(0f, 0f, 0f, float.NaN)]
	public void InvalidMotionCannotCreateAnItemOrRemoveItFromTheOwner(float x, float y, float angle, float spin)
	{
		using var world = ItemSimWorld.Create();
		var kernel = world.Host.Services.GetRequiredService<ItemKernelAuthority>();
		var identity = new ItemIdentity(42, "test_item");
		var item = new CharacterItemMsg { ItemId = "test_item", InstanceId = 42, Condition = 1f };
		var place = ItemLocation.World(0, 0);
		Assert.False(kernel.TrySpawn(1001, identity, place, item, out _, out _, x, y, angle, false, spin));
		var original = ItemLocation.Carried(new ActorId(1001));
		Assert.True(kernel.TrySpawn(1001, identity, original, item, out _, out _));
		Assert.False(kernel.TryDrop(1001, 42, place, item, out _, out _, x, y, angle, spin));
		Assert.Equal(original, kernel.FindItem(42)!.Value.Location);
	}

	[Theory]
	[InlineData(true, 121.5f, -64.4f, 270f, 0f)]
	[InlineData(false, 45f, 10f, 70f, -730f)]
	[InlineData(true, 0f, 0f, 0f, 0f)]
	public void TheThrowReachesTheObserversWithTheSameVelocityAndSpin(bool guest, float x, float y, float angle, float spin)
	{
		using var world = ItemSimWorld.Create();
		var sender = guest ? world.G1 : world.Host;
		var item = new CharacterItemMsg { ItemId = "test_item", InstanceId = 42, Condition = 0.9f };
		world.Spawn(sender, 42, item);
		world.Pickup(sender, 42, item);
		var received = new List<WorldItem>();
		world.G2.Services.GetRequiredService<IItemControl>().ItemDropped +=
			(id, body, at, velocity, parent, rotation, angular, origin) =>
				received.Add(new WorldItem(id, body, at, velocity, parent, rotation, false, origin, angular));
		var pos = new NetVector2(3, 4);
		var vel = new NetVector2(x, y);
		sender.Services.GetRequiredService<IItemControl>().SendItemDropped(42, item, pos, vel, 0, angle, angularVelocity: spin);
		var projected = Assert.Single(received);
		var authority = Assert.Single(world.Items.GetWorldItemsForDiagnostics(), row => row.ItemId == 42);
		foreach (var actual in new[] { projected, authority })
		{
			Assert.Equal(pos, actual.Pos);
			Assert.Equal(vel, actual.Vel);
			Assert.Equal(angle, actual.Rotation);
			Assert.Equal(spin, actual.AngularVelocity);
			Assert.Equal(0.9f, actual.Item.Condition);
		}
	}
}
