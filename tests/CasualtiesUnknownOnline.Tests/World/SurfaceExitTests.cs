using System.Linq;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

[Trait("Category", "Integration")]
public class SurfaceExitTests
{
	[Fact]
	public void TheHostUsesItsNativeInventoryAndOnlyCountsLivingInWorldMembers()
	{
		using var w = ItemSimWorld.Create();
		var (exit, player) = Start(w);
		Assert.Equal(RunEnding.Merc, exit.Choose(RunEnding.Merc));
		Assert.Equal([w.Host.SteamId], exit.MercenaryEndingPlayers(RunEnding.Merc));
		var guest = new ActorId(w.G1.SteamId);
		Place(w, 41, "mercscarf", ItemLocation.Carried(guest));
		Assert.Equal(RunEnding.SurfaceBreach, exit.Choose(RunEnding.SurfaceBreach));
		Assert.Empty(exit.MercenaryEndingPlayers(RunEnding.SurfaceBreach));
		w.Host.Services.GetRequiredService<ICharacterDataControl>().FireCharacterDataReceived(guest.Value,
			new CharacterDataMsg { Health = new CharacterHealthMsg { Alive = true, BrainHealth = 100f } });
		Assert.Equal(RunEnding.Merc, exit.Choose(RunEnding.SurfaceBreach));
		Assert.Equal([w.G1.SteamId], exit.MercenaryEndingPlayers(RunEnding.SurfaceBreach));
		player.StateReceivedMs = 0;
		player.Alive = false;
		Assert.Equal(RunEnding.SurfaceBreach, exit.Choose(RunEnding.SurfaceBreach));
		Assert.Empty(exit.MercenaryEndingPlayers(RunEnding.SurfaceBreach));
		player.Alive = true;
		Assert.Equal(RunEnding.Merc, exit.Choose(RunEnding.SurfaceBreach));
		w.SetInWorld(w.G1, false);
		Assert.Equal(RunEnding.SurfaceBreach, exit.Choose(RunEnding.SurfaceBreach));
	}

	[Fact]
	public void SimultaneousCarriersProduceASortedStableIdentitySetAndPreDecisionTransfersAreObserved()
	{
		using var w = ItemSimWorld.Create();
		var (exit, player) = Start(w);
		player.StateReceivedMs = 1;
		player.Alive = true;
		var host = new ActorId(w.Host.SteamId);
		var guest = new ActorId(w.G1.SteamId);
		Place(w, 51, "mercscarf", ItemLocation.Carried(host));
		Place(w, 52, "mercscarf", ItemLocation.Carried(guest));

		Assert.Equal(new[] { w.Host.SteamId, w.G1.SteamId }.Order(), exit.MercenaryEndingPlayers(RunEnding.Merc));

		Assert.True(w.Host.Services.GetRequiredService<ItemKernelAuthority>()
			.TryDrop(w.G1.SteamId, 52, ItemLocation.World(0, 0), null, out _, out _));
		Assert.Equal([w.Host.SteamId], exit.MercenaryEndingPlayers(RunEnding.Merc));
	}

	[Theory]
	[InlineData(0, false)]
	[InlineData(1, true)]
	[InlineData(2, false)]
	public void OnlyDirectContentsOfACarriedRootQualifyAfterATransfer(int depth, bool qualifies)
	{
		using var w = ItemSimWorld.Create();
		var (exit, player) = Start(w);
		player.StateReceivedMs = 1;
		player.Alive = true;
		var original = new ActorId(w.G2.SteamId);
		Place(w, 42, "trashbag", depth == 0 ? ItemLocation.World(0, 0) : ItemLocation.Carried(new ActorId(w.G1.SteamId)));
		Place(w, 43, "trashbag", ItemLocation.Contained(original, 42));
		Place(w, 44, "mercscarf", ItemLocation.Contained(original, depth == 2 ? 43UL : 42UL));
		Place(w, 45, "mercscarf", ItemLocation.World(0, 1));
		Assert.Equal(qualifies ? [w.G1.SteamId] : [], exit.MercenaryEndingPlayers(RunEnding.SurfaceBreach));
	}

	[Fact]
	public void SpectatorNeedsALivePositionStrictlyAboveTheExit()
	{
		using var w = ItemSimWorld.Create();
		var (exit, player) = Start(w);
		player.Alive = true;
		player.Position = new NetVector2(0, 101);
		Assert.False(exit.LivingMemberReached(100));
		player.StateReceivedMs = 2;
		Assert.False(exit.LivingMemberReached(101));
		Assert.True(exit.LivingMemberReached(100));
		player.Alive = false;
		Assert.False(exit.LivingMemberReached(100));
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void CraftSpendsSharedChipsOnceAndOnlyAnActualProductQualifies(bool success)
	{
		using var w = ItemSimWorld.Create();
		var (exit, player) = Start(w);
		player.StateReceivedMs = 1;
		player.Alive = true;
		var owner = new ActorId(w.G1.SteamId);
		string[] chips = ["regenerationchip", "capacitorchip", "swapchip", "rejuvenationchip", "aichip", "kineticchip"];
		var ingredients = chips.Select((type, index) => Place(w, 100UL + (ulong)index, type, ItemLocation.Carried(owner))).ToArray();
		w.Craft(w.G1, new CraftReportMsg
		{
			Kind = CraftOperationKind.Craft,
			Entries = [.. ingredients.Select(item => new CraftEntryMsg { Item = item, Disposition = CraftEntryDisposition.Destroyed })],
			Products = success ? [new CharacterItemMsg { InstanceId = 110, ItemId = "mercscarf", SlotIndex = 1, Condition = 0.4f }] : [],
		});
		w.Driver.Tick(33);
		Assert.All(ingredients, item => Assert.Equal(ItemLocationKind.Terminal, w.KernelRow(item.InstanceId)!.Value.Location.Kind));
		Assert.Equal(success ? [w.G1.SteamId] : [], exit.MercenaryEndingPlayers(RunEnding.SurfaceBreach));
		Assert.Equal(1, w.ReceivedCount(w.G2, NetMsg.CraftReport));
	}

	private static CharacterItemMsg Place(ItemSimWorld w, ulong id, string type, ItemLocation location)
	{
		var item = new CharacterItemMsg { ItemId = type, InstanceId = id, Condition = 1f };
		Assert.True(w.StageKernelRow(location.Owner.Value == 0 ? w.Host.SteamId : location.Owner.Value, id, type, location, item));
		return item;
	}

	private static (SurfaceExit, PlayerEntity) Start(ItemSimWorld w)
	{
		w.Host.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		w.SetInWorld(w.G1, true);
		w.SetInWorld(w.G2, false);
		var services = w.Host.Services;
		var entities = services.GetRequiredService<IEntitySyncControl>();
		entities.MaybeStartEntitySync();
		return (new SurfaceExit(w.Host.Session, entities, services.GetRequiredService<RemoteVitalsService>(),
			services.GetRequiredService<ItemKernelAuthority>()), entities.GetRemotePlayer(w.G1.SteamId)!);
	}
}
