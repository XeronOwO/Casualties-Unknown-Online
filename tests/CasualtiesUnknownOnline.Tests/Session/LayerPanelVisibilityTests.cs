using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

/// <summary>
/// The end-of-layer panel's visibility rule (ticket `layer-end-save-and-exit-native-write.md`, the user's 2026-10-24
/// ruling): the panel appears on the host when the share of LIVING players that finished the layer reaches the host
/// rule's threshold, and the host's own body's state does not enter the rule — a host who died is not one of the
/// living bodies counted, and its panel can still appear.
/// </summary>
[Trait("Category", "Unit")]
public class LayerPanelVisibilityTests
{
	// The default: every living player. Three living, three at the floor.
	[Fact]
	public void EveryoneLivingIsAtTheFloor_ShowsAtTheFullThreshold() =>
		Assert.True(LayerPanelVisibility.ShouldShow(livingBodies: 3, bodiesAtTheFloor: 3, requiredShare: 1f));

	[Fact]
	public void OneLivingPlayerShort_HidesAtTheFullThreshold() =>
		Assert.False(LayerPanelVisibility.ShouldShow(livingBodies: 3, bodiesAtTheFloor: 2, requiredShare: 1f));

	// The host's body is dead: it is not one of the living bodies, so two living members both at the floor meet the
	// full threshold and the host sees the panel.
	[Fact]
	public void ADeadHost_IsNotCounted_SoTwoOfTwoLivingStillShows() =>
		Assert.True(LayerPanelVisibility.ShouldShow(livingBodies: 2, bodiesAtTheFloor: 2, requiredShare: 1f));

	[Fact]
	public void AMajorityThreshold_ShowsBelowUnanimity()
	{
		Assert.True(LayerPanelVisibility.ShouldShow(livingBodies: 3, bodiesAtTheFloor: 2, requiredShare: 0.5f));
		Assert.False(LayerPanelVisibility.ShouldShow(livingBodies: 3, bodiesAtTheFloor: 1, requiredShare: 0.5f));
	}

	[Fact]
	public void NobodyAlive_ShowsNothing()
	{
		// A group with no living body has nobody to press the panel, so it stays hidden whatever the floor count says.
		Assert.False(LayerPanelVisibility.ShouldShow(livingBodies: 0, bodiesAtTheFloor: 0, requiredShare: 1f));
		Assert.False(LayerPanelVisibility.ShouldShow(livingBodies: 0, bodiesAtTheFloor: 0, requiredShare: 0f));
	}

	[Fact]
	public void AZeroThreshold_ShowsAsSoonAsAnybodyIsAlive() =>
		Assert.True(LayerPanelVisibility.ShouldShow(livingBodies: 2, bodiesAtTheFloor: 0, requiredShare: 0f));
}

[Trait("Category", "Integration")]
public class LayerPanelRosterTests
{
	private const float Floor = -100f;
	private const float Below = Floor - 0.1f;

	[Fact]
	public void Entry_ReservesTheDenominatorBeforeAnEntityOrHealthReportExists()
	{
		using var world = ItemSimWorld.Create();
		world.SetInWorld(world.G1, true);
		world.SetInWorld(world.G2, false);
		var first = Count(world);
		Assert.Equal(new LayerPanelVisibility.Arrivals(1, 1, 1), first);
		Assert.True(first.Meets(0.5f));
		Assert.False(first.Meets(1f));
		Assert.False(Count(world, hostAlive: false).Meets(0f));

		world.SetInWorld(world.G2, true);
		Assert.False(Count(world).Meets(0.5f));
		ReportHealth(world, world.G1, alive: false);
		Assert.True(Count(world).Meets(0.5f));
		ReportHealth(world, world.G2, alive: true);
		Assert.Equal(new LayerPanelVisibility.Arrivals(1, 2, 0), Count(world));
		Assert.False(Count(world).Meets(1f));
		world.SetInWorld(world.G2, false);
		Assert.True(Count(world).Meets(1f));
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void ThreeLivingPlayers_UseCurrentPositionsRegardlessOfArrivalOrder(bool hostFirst)
	{
		using var world = ItemSimWorld.Create();
		var (first, last) = StartEntities(world);
		var hostY = hostFirst ? Below : Floor;
		Position(first, hostFirst ? Floor : Below);
		Position(last, Floor);
		var one = Count(world, hostY: hostY);
		Assert.Equal(new LayerPanelVisibility.Arrivals(1, 3, 0), one);
		Assert.False(one.Meets(0.5f));

		Position(last, Below);
		var two = Count(world, hostY: hostY);
		Assert.True(two.Meets(0.5f));
		Assert.False(two.Meets(1f));
		Position(first, Below);
		Assert.True(Count(world).Meets(1f));
		Position(last, Floor);
		Assert.False(Count(world).Meets(1f));
		world.SetInWorld(world.G2, false);
		Assert.True(Count(world).Meets(1f));
	}

	[Fact]
	public void FirstPosition_AndSubsequentLifeChanges_OverrideTheSpawnAnchorAndSlowVitals()
	{
		using var world = ItemSimWorld.Create();
		var (first, last) = StartEntities(world);
		first.Position = new NetVector2(0, Below);
		ReportHealth(world, world.G1, alive: true);
		ReportHealth(world, world.G2, alive: false);
		Assert.False(Count(world, hostAlive: false).Meets(1f));
		Position(first, Below);
		Assert.True(Count(world, hostAlive: false).Meets(1f));
		Position(last, Floor);
		Assert.False(Count(world, hostAlive: false).Meets(1f));
		first.Alive = false;
		Assert.Equal(new LayerPanelVisibility.Arrivals(0, 1, 0), Count(world, hostAlive: false));
		last.Alive = false;
		Assert.False(Count(world, hostAlive: false).Meets(0f));
	}

	private static LayerPanelVisibility.Arrivals Count(ItemSimWorld world, bool hostAlive = true, float hostY = Below) =>
		LayerPanelVisibility.CountArrivals(Floor, hostAlive, hostY, world.Host.Session,
			world.Host.Services.GetRequiredService<IEntitySyncControl>(), world.Host.Services.GetRequiredService<RemoteVitalsService>());

	private static (PlayerEntity, PlayerEntity) StartEntities(ItemSimWorld world)
	{
		world.Host.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		world.SetInWorld(world.G1, true);
		world.SetInWorld(world.G2, true);
		var entities = world.Host.Services.GetRequiredService<IEntitySyncControl>();
		entities.MaybeStartEntitySync();
		return (entities.GetRemotePlayer(world.G1.SteamId)!, entities.GetRemotePlayer(world.G2.SteamId)!);
	}

	private static void ReportHealth(ItemSimWorld world, TestNode member, bool alive)
	{
		_ = world.Host.Services.GetRequiredService<RemoteVitalsService>();
		world.Host.Services.GetRequiredService<ICharacterDataControl>().FireCharacterDataReceived(member.SteamId,
			new CharacterDataMsg { Health = new CharacterHealthMsg { Alive = alive, BrainHealth = alive ? 100f : 0f } });
	}

	private static void Position(PlayerEntity player, float y)
	{
		player.StateReceivedMs = 0;
		player.Position = new NetVector2(0, y);
	}
}
