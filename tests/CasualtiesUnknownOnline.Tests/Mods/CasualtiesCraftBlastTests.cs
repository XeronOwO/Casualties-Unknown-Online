using System.Linq;
using CasualtiesCraft;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Mods;

public sealed class CasualtiesCraftBlastTests
{
	[Fact]
	public void PressureStartsOneFuseAndDisarmingCancelsEvenAnArmedCharge()
	{
		var fuse = new ChargeFuse();
		Assert.False(fuse.Tick(2f));
		Assert.True(fuse.Press());
		Assert.False(fuse.Tick(0.5f));
		Assert.False(fuse.Press());
		Assert.False(fuse.Tick(0f));
		Assert.False(fuse.Tick(float.NaN));
		Assert.True(fuse.Tick(0.3f));
		Assert.False(fuse.Finish());
		Assert.False(fuse.Tick(1f));

		var disarmed = new ChargeFuse();
		Assert.True(disarmed.Press());
		Assert.False(disarmed.Tick(0.79f));
		Assert.True(disarmed.Finish());
		Assert.False(disarmed.Tick(1f));
		Assert.False(disarmed.Press());
		Assert.False(disarmed.Finish());

		var broken = new ChargeFuse();
		Assert.True(broken.Finish());
		Assert.False(broken.Finish());
		Assert.False(broken.Press());
	}

	[Theory]
	[InlineData(false, 0f, false)]
	[InlineData(true, 0.00051f, false)]
	[InlineData(true, 0.0005f, true)]
	[InlineData(true, 0f, true)]
	[InlineData(true, float.NaN, false)]
	public void OnlyAnExhaustedBagWithACellCanExplode(bool cell, float condition, bool expected) =>
		Assert.Equal(expected, EquipmentRules.UnstableBag(cell, condition));

	[Fact]
	public void HostAppliesOneWorldBlastAndGuestsReplayOnlyCurrentLiveEvents()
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
		Assert.False(owner.Blasts.Publish(BlastSession.Charge, 1f, 2f));
		host.Session.ReportSceneState(SceneStateType.InWorld, "level1");
		guest.Session.ReportSceneState(SceneStateType.InWorld, "level1");
		WorldGenerationReports.CommitRun(host, 0);
		host.Update();
		guest.Update();
		Assert.True(CraftScene.TryGet(owner.Context, out var scene));
		Assert.False(peer.Blasts.Publish(BlastSession.Charge, 1f, 2f));
		Assert.True(owner.Blasts.Publish(BlastSession.Arm, 1f, 2f));
		Assert.True(owner.Blasts.Publish(BlastSession.Remove, 1f, 2f));
		Assert.Empty(native.Detonations);
		Assert.Empty(native.Replays);
		Assert.True(owner.Blasts.Publish(BlastSession.Charge, 1f, 2f));
		Assert.Equal(6f, Assert.Single(native.Detonations).Radius);
		var charge = Assert.Single(native.Replays);
		Assert.Equal(10f, charge.Velocity);
		Assert.Equal(30f, charge.MaxMuscleDamage);
		Assert.Equal(40f, charge.MaxSkinDamage);
		Assert.Equal(0f, charge.DisfigureChance);

		ModValue Frame(ModValue visit, int sequence) => ModValue.Map(("scene", visit),
			("action", ModValue.Text("charge")), ("x", ModValue.Number(1)), ("y", ModValue.Number(2)),
			("id", ModValue.Integer(0)), ("sequence", ModValue.Integer(sequence)));
		Assert.True(owner.Context.Packets.Broadcast("demolition.event", Frame(scene, 3)));
		Assert.True(owner.Context.Packets.Broadcast("demolition.event", Frame(ModValue.Integer(99), 4)));
		Assert.False(peer.Context.Packets.SendToHost("demolition.event", Frame(scene, 4)));
		peer.Blasts.RequestHost(BlastSession.Charge, 3f, 4f);
		peer.Blasts.RequestHost(BlastSession.Bag, 3f, 4f, 35);
		Assert.Single(native.Detonations);
		Assert.Single(native.Replays);
		Assert.False(owner.Blasts.Publish(BlastSession.Bag, 3f, 4f));
		Assert.True(owner.Blasts.Publish(BlastSession.Bag, 3f, 4f, 35));
		Assert.False(owner.Blasts.Publish(BlastSession.Bag, 3f, 4f, 35));
		Assert.True(peer.Blasts.Spent(35));
		Assert.Equal(2, native.Detonations.Count);
		Assert.Equal(2, native.Replays.Count);
		Assert.Equal(20f, native.Replays[1].Radius);
		Assert.Equal(0.15f, native.Replays[1].DisfigureChance);
		Assert.Equal(4f, native.Replays[1].Y);

		static CasualtiesCraftMod Active(TestNode node) =>
			Assert.IsType<CasualtiesCraftMod>(node.Services.GetRequiredService<ModService>().LoadedMods.Single());
	}
}
