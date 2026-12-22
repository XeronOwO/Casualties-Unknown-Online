using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Items;

public sealed class CarriedInventoryBoundaryTests
{
	[Fact]
	public void MissingContainer_RetiresItsEntireTreeBeforeLosingTheOwner()
	{
		using var world = ItemSimWorld.Create();
		var inner = new CharacterItemMsg
		{
			InstanceId = 402,
			ItemId = "trashbag",
			Contents = [new CharacterItemMsg { InstanceId = 403, ItemId = "waterbottle" }],
		};
		world.CarriedSet(world.G1, new CharacterItemMsg { InstanceId = 401, ItemId = "trashbag", Contents = [inner] });
		world.Driver.Tick(33);
		Assert.Equal(ItemLocationKind.Contained, world.KernelRow(403)!.Value.Location.Kind);

		world.Host.Services.GetRequiredService<ItemService>().FireCarriedInventoryReceived(
			world.G1.SteamId, [], isBoundary: true);

		foreach (var id in new ulong[] { 401, 402, 403 })
		{
			Assert.Equal(ItemLocationKind.Terminal, world.KernelRow(id)!.Value.Location.Kind);
		}
	}

	[Fact]
	public void BoundaryStatement_RetiresRowsMissingFromTheCompleteCarriedSet()
	{
		using var world = ItemSimWorld.Create();

		world.CarriedSet(world.G1,
			new CharacterItemMsg { InstanceId = 101, ItemId = "lantern" },
			new CharacterItemMsg { InstanceId = 102, ItemId = "waterbottle" });
		world.Driver.Tick(33);

		world.Host.Services.GetRequiredService<ItemService>().FireCarriedInventoryReceived(
			world.G1.SteamId,
			[new CharacterItemMsg { InstanceId = 101, ItemId = "lantern" }],
			isBoundary: true);

		Assert.Equal(ItemLocationKind.Carried, world.KernelRow(101)!.Value.Location.Kind);
		Assert.Equal(ItemLocationKind.Terminal, world.KernelRow(102)!.Value.Location.Kind);
	}

	[Fact]
	public void BoundaryStatement_CollectsNestedIds_AndLeavesOtherOwnersAlone()
	{
		using var world = ItemSimWorld.Create();
		var bag = new CharacterItemMsg
		{
			InstanceId = 201,
			ItemId = "trashbag",
			Contents = [new CharacterItemMsg { InstanceId = 202, ItemId = "dogfood" }],
		};

		world.CarriedSet(world.G1, bag, new CharacterItemMsg { InstanceId = 203, ItemId = "waterbottle" });
		world.CarriedSet(world.G2, new CharacterItemMsg { InstanceId = 204, ItemId = "lantern" });
		world.Driver.Tick(33);

		world.Host.Services.GetRequiredService<ItemService>().FireCarriedInventoryReceived(
			world.G1.SteamId,
			[bag],
			isBoundary: true);

		Assert.Equal(ItemLocationKind.Carried, world.KernelRow(201)!.Value.Location.Kind);
		Assert.Equal(ItemLocationKind.Contained, world.KernelRow(202)!.Value.Location.Kind);
		Assert.Equal(ItemLocationKind.Terminal, world.KernelRow(203)!.Value.Location.Kind);
		Assert.Equal(ItemLocationKind.Carried, world.KernelRow(204)!.Value.Location.Kind);
	}

	[Fact]
	public void OrdinaryRegistrationRepeat_DoesNotRetireAnOmittedRow()
	{
		using var world = ItemSimWorld.Create();

		world.CarriedSet(world.G1,
			new CharacterItemMsg { InstanceId = 301, ItemId = "lantern" },
			new CharacterItemMsg { InstanceId = 302, ItemId = "waterbottle" });
		world.Driver.Tick(33);

		world.Host.Services.GetRequiredService<ItemService>().FireCarriedInventoryReceived(
			world.G1.SteamId,
			[new CharacterItemMsg { InstanceId = 301, ItemId = "lantern" }]);

		Assert.Equal(ItemLocationKind.Carried, world.KernelRow(302)!.Value.Location.Kind);
	}
}
