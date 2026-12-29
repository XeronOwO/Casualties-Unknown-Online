using System;
using System.Linq;
using CasualtiesCraft;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Mods;

public sealed class CasualtiesCraftArcheryTests
{
	[Fact]
	public void TheLastFastStepCanReachTheWallButRewindsAndRollingCannotWound()
	{
		Assert.True(Archery.SweptForward(140, -6, 2, -0.1f));
		Assert.True(Archery.SweptForward(0, -50, 0, -1));
		Assert.False(Archery.SweptForward(140, -6, -22, 1));
		Assert.False(Archery.SweptForward(-3, 0, -0.06f, 0));
		Assert.False(Archery.SweptForward(30, 0, 1, 0));
		Assert.False(Archery.SweptForward(0, 0, 3, 0));
	}

	[Theory]
	[InlineData("makeshiftbow", 20, 18, 2, 30)]
	[InlineData("metalbow", 30, 26, 2.5, 100)]
	[InlineData("titaniumbow", 50, 42, 3, 500)]
	public void BowsCarryAllThreeDrawFramesAndRetainTheirOwnWearAndForce(string id, float main, float other, float force, int uses)
	{
		var profile = BowProfile.For(id);
		Assert.Equal(main, profile.Power(0));
		Assert.Equal(other, profile.Power(1));
		Assert.Equal(force, profile.Force);
		Assert.Equal(1f / uses, profile.Wear);
		var item = Catalog.Rows<ItemSpec>("items.json").Single(row => row.Id == id).Build(key => key, false);
		Assert.True(item.AutoAttack);
		Assert.Equal(typeof(BowString), Type.GetType(Assert.Single(item.SpawnComponents)));
		for (var i = 2; i <= 4; i++)
		{
			using var frame = typeof(Catalog).Assembly.GetManifestResourceStream($"{profile.Art}_{i}.png");
			Assert.NotNull(frame);
			Assert.True(frame.Length > 0);
		}
	}

	[Fact]
	public void OnlyIntactShaftsCanBeLoadedAndNeitherHandIsReplaced()
	{
		var rows = Catalog.Rows<ItemSpec>("items.json").Select(row => row.Build(key => key, false)).ToArray();
		Assert.Equal(new[] { "arrow", "plasticarrow" }, rows.Where(row => Archery.Shaft(row.Id)).Select(row => row.Id));
		Assert.All(rows.Where(row => Archery.Shaft(row.Id)), row =>
			Assert.Equal(typeof(ArrowFlight), Type.GetType(Assert.Single(row.SpawnComponents))));
		Assert.All(rows.Where(row => row.Id.EndsWith("arrow_broken", StringComparison.Ordinal)), row => Assert.Empty(row.SpawnComponents));
		Assert.Equal(1, Archery.OtherHand(0));
		Assert.Equal(0, Archery.OtherHand(1));
		Assert.Equal(-1, Archery.OtherHand(2));
		Assert.True(Archery.CanLoad("quiver", true, false));
		Assert.True(Archery.CanLoad("rechargebelt", false, false));
		Assert.False(Archery.CanLoad("backpack", false, false));
		Assert.True(Archery.CanLoad("backpack", false, true));
	}

	[Fact]
	public void DrawStrengthSaturatesAndImpactUsesRelativeSpeedAndDurability()
	{
		Assert.Equal(0.25f, Archery.Tension(0.5f, -5f));
		Assert.Equal(0.75f, Archery.Tension(0.5f, 5f));
		Assert.Equal(1f, Archery.Tension(12f, 5f));
		Assert.Equal(1, Archery.Frame(0.32f));
		Assert.Equal(2, Archery.Frame(0.33f));
		Assert.Equal(3, Archery.Frame(0.66f));
		Assert.Equal(30f, Archery.Damage(20f, 49f, 1f), 4);
		Assert.Equal(22.5f, Archery.Damage(20f, 49f, 0.5f), 4);
		Assert.Equal(0.97f, Archery.AfterWall(1f, 30f), 5);
		Assert.Equal(0f, Archery.AfterWall(0.25f, 333f));
		Assert.Equal(0.2f, Archery.AfterWall(1f, 1000f), 5);
	}

	[Theory]
	[InlineData(false, false)]
	[InlineData(true, false)]
	[InlineData(false, true)]
	[InlineData(true, true)]
	public void OtherPlayerAndArcherDamageAreIndependent(bool self, bool others)
	{
		Assert.Equal(self, Archery.CanHit(1, 1, self, others));
		Assert.Equal(others, Archery.CanHit(1, 2, self, others));
		Assert.False(Archery.CanHit(0, 2, self, others));
		Assert.False(Archery.CanHit(2, 0, self, others));
	}

	[Fact]
	public void WallContactRoundTripsPositionSupportWearAndRotation()
	{
		var pin = new ArrowPins.Pin(1f, 2f, 133f, 1f, 3f, 0.85f);
		Assert.True(ArrowPins.Pin.Read(pin.Write(), out var copy));
		Assert.Equal(pin.Write(), copy.Write());
		Assert.False(ArrowPins.Pin.Read(new ArrowPins.Pin(1f, 2f, 0f, 9f, 4f, 1f).Write(), out _));
		Assert.False(ArrowPins.Pin.Read(new ArrowPins.Pin(1f, 2f, 0f, 1f, 3f, 0f).Write(), out _));
		Assert.False(ArrowPins.Pin.Read(ModValue.Boolean(true), out _));
	}

	[Fact]
	public void OnlyTheCrossedPlayerCanCorroborateTheCurrentReleaseBeforeTheHostStopsTheShaft()
	{
		var options = new MutableOptionsMonitor<HostRulesOptions>(new());
		var (host, guest) = TestNode.CreatePair(1001, 2001, 9001, services =>
		{
			CasualtiesCraftTests.Install(services);
			services.AddSingleton<IOptionsMonitor<HostRulesOptions>>(options);
		});
		using var ownerScope = host;
		using var peerScope = guest;
		var owner = Assert.IsType<CasualtiesCraftMod>(host.Services.GetRequiredService<ModService>().LoadedMods.Single());
		var peer = Assert.IsType<CasualtiesCraftMod>(guest.Services.GetRequiredService<ModService>().LoadedMods.Single());
		host.Session.ReportSceneState(SceneStateType.InWorld, "level1");
		guest.Session.ReportSceneState(SceneStateType.InWorld, "level1");
		host.Services.GetRequiredService<ModWorldStateStore>().SelectEmptyWorld("crossing");
		WorldGenerationReports.CommitRun(host, 0);
		host.Update();
		guest.Update();
		Assert.Equal(0ul, owner.Context.GameState.PvpActivationId);
		owner.Bows.Change(50, Archery.Released, 26f);
		var safe = owner.Bows.Take(50);
		Assert.False(owner.Bows.Impact(50, safe, 2001, 70, 3, 10, 0, 1, 0, 20));
		Assert.True(owner.Bows.Impact(50, safe, 0, 0, -1, 10, 0, 1, 0, 20));
		Assert.False(owner.ArrowSelfHarm.Value);
		options.Set(new HostRulesOptions { PvpEnabled = true });
		host.Update();
		guest.Update();
		Assert.NotEqual(0ul, peer.Context.GameState.PvpActivationId);
		Assert.False(owner.Bows.Allowed(safe, 2001));
		owner.Bows.Change(51, Archery.Released, 26f);
		var original = owner.Bows.Take(51);
		var seen = peer.Bows.Take(51);
		Assert.Equal(1001ul, seen.Owner);
		Assert.Equal(original.Serial, seen.Serial);
		Assert.NotEqual(0ul, seen.Serial);
		var path = owner.Bows.Begin(51, original);
		path.Track(2001, 10, 0, new ArrowPassage.Segment(9, 0, 11, 0, 90, 0), Environment.TickCount);
		peer.Bows.Observe(51, seen, 70, 3, 10, 0, -5, 0);
		Assert.True(path.Ready(Environment.TickCount, out var hit));
		Assert.Equal(2001ul, hit.Player);
		Assert.Equal(3, hit.Limb);
		Assert.Equal(95f, hit.RelativeSpeed);
		owner.Bows.End(51, path);
		owner.Bows.Change(51, Archery.Released, 26f);
		var second = owner.Bows.Take(51);
		Assert.NotEqual(original.Serial, second.Serial);
		var reused = owner.Bows.Begin(51, second);
		reused.Track(2001, 10, 0, new ArrowPassage.Segment(9, 0, 11, 0, 90, 0), Environment.TickCount);
		peer.Bows.Observe(51, seen, 70, 3, 10, 0, -5, 0);
		Assert.False(reused.Ready(Environment.TickCount, out _));
		options.Set(new HostRulesOptions());
		options.Set(new HostRulesOptions { PvpEnabled = true });
		host.Update();
		guest.Update();
		Assert.False(owner.Bows.Allowed(second, 2001));
		Assert.False(owner.Bows.Impact(51, second, 2001, 70, 3, 10, 0, 1, 0, 20));
		Assert.False(peer.Bows.Allowed(seen, 2001));
		owner.Bows.ChangeScene(ModValue.Integer(3));
		Assert.False(owner.Bows.Active(51, reused));
	}

	[Fact]
	public void HostBindsOneReleaseToTheGuestShaftAndRestoresTheSupportedWorldItem()
	{
		var native = new FakeModNativeApiProvider();
		native.RegisteredOperations.Remove(ModNativeApiOperations.LocalPlayerState);
		var (host, guest) = TestNode.CreatePair(1001, 2001, 9001, services =>
		{
			CasualtiesCraftTests.Install(services);
			services.AddSingleton<IModNativeApiProvider>(native);
		});
		using var ownerScope = host;
		using var peerScope = guest;
		var owner = Active(host);
		var peer = Active(guest);
		host.Session.ReportSceneState(SceneStateType.InWorld, "level1");
		guest.Session.ReportSceneState(SceneStateType.InWorld, "level1");
		host.Services.GetRequiredService<ModWorldStateStore>().SelectEmptyWorld("archery");
		WorldGenerationReports.CommitRun(host, 0);
		host.Update();
		guest.Update();
		var kernel = host.Services.GetRequiredService<ItemKernelAuthority>();
		var arrow = new CharacterItemMsg { InstanceId = 51, ItemId = "arrow", SlotIndex = 0, Condition = 1f };
		var bow = new CharacterItemMsg { InstanceId = 52, ItemId = "metalbow", SlotIndex = 1, Condition = 1f };
		Assert.True(kernel.TrySpawn(2001, new ItemIdentity(51, "arrow"), ItemLocation.Carried(new ActorId(2001)), arrow, out _, out _));
		Assert.True(kernel.TrySpawn(2001, new ItemIdentity(52, "metalbow"), ItemLocation.Carried(new ActorId(2001)), bow, out _, out _));
		((ISessionControl)host.Session).FireRemoteSceneChanged(2001, true);
		host.Services.GetRequiredService<ICharacterDataControl>()
			.FireCharacterDataReceived(2001, new CharacterDataMsg { HandSlot = 2, Items = [arrow, bow] });
		peer.Bows.Change(51, 2, 999f);
		Assert.Equal(2, owner.Bows.Seen(2001).Frame);
		peer.Bows.Change(51, 0, 0f);
		Assert.Equal(0, owner.Bows.Seen(2001).Frame);
		Assert.Equal(0ul, owner.Bows.Take(51).Owner);
		peer.Bows.Change(52, Archery.Released, 999f);
		Assert.Equal(0ul, owner.Bows.Take(52).Owner);
		peer.Bows.Change(51, Archery.Released, 999f);
		var shot = owner.Bows.Take(51);
		Assert.Equal(2001ul, shot.Owner);
		Assert.Equal(26f, shot.Power);
		Assert.Equal(0ul, owner.Bows.Take(51).Owner);
		owner.Bows.Change(61, 3, 0);
		Assert.Equal(3, peer.Bows.Seen(1001).Frame);
		owner.Bows.Change(61, 0, 0);
		Assert.Equal(0, peer.Bows.Seen(1001).Frame);

		var loose = new CharacterItemMsg { InstanceId = 53, ItemId = "plasticarrow", Condition = 0.8f };
		Assert.True(kernel.TrySpawn(1001, new ItemIdentity(53, "plasticarrow"), ItemLocation.World(1, 2), loose, out _, out _));
		peer.Bows.Change(53, Archery.Released, 999f);
		Assert.Equal(0ul, owner.Bows.Take(53).Owner);
		owner.Pins.Set(53, new ArrowPins.Pin(1f, 2f, 90f, 2f, 2f, 0.8f));
		Assert.True(peer.Pins.TryGet(53, out var received));
		Assert.Equal(0.8f, received.Condition);
		Assert.True(owner.Context.WorldState.Items.TryGet(53, "arrow.support", out var saved));
		owner.Pins.Release(53);
		Assert.False(peer.Pins.TryGet(53, out _));
		Assert.False(owner.Context.WorldState.Items.TryGet(53, "arrow.support", out _));
		Assert.True(owner.Context.WorldState.Items.TrySet(53, "arrow.support", saved!));
		owner.Pins.Restore(53);
		Assert.True(peer.Pins.TryGet(53, out var restored));
		Assert.Equal(received.Write(), restored.Write());

		static CasualtiesCraftMod Active(TestNode node) =>
			Assert.IsType<CasualtiesCraftMod>(node.Services.GetRequiredService<ModService>().LoadedMods.Single());
	}
}
