using System.Collections.Generic;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using CasualtiesUnknownOnline.Runtime.Protocol;

namespace CasualtiesUnknownOnline.Tests.World;

/// <summary>
/// The world-event relays that ride the thin handlers: the host's earthquake
/// announcement (host authority — guests suppress their own timer and show the
/// host's) and the building-entity damage reports (star semantics: a guest's
/// report applies on the host and relays to the other guests, the source
/// excluded — it already applied locally).
/// </summary>
[Trait("Category", "Integration")]
public class WorldEventRelayTests
{
	[Fact]
	public void EarthquakeStart_HostBroadcast_ReachesEveryGuest()
	{
		using var w = ItemSimWorld.Create();
		var g1Quakes = new List<(float Duration, float NextDelay)>();
		var g2Quakes = new List<(float Duration, float NextDelay)>();
		w.G1.Services.GetRequiredService<IWorldControl>().EarthquakeStartReceived += (d, n) => g1Quakes.Add((d, n));
		w.G2.Services.GetRequiredService<IWorldControl>().EarthquakeStartReceived += (d, n) => g2Quakes.Add((d, n));

		w.Host.Services.GetRequiredService<IWorldControl>().BroadcastEarthquakeStart(duration: 12f, nextDelay: 240f);
		w.Driver.Tick(50);

		Assert.True(g1Quakes.Count == 1 && g2Quakes.Count == 1,
			$"every guest must get the quake (g1: {g1Quakes.Count}, g2: {g2Quakes.Count})");
		Assert.True(g1Quakes[0].Duration == 12f && g1Quakes[0].NextDelay == 240f,
			$"the duration and the next-delay ride through, got {g1Quakes[0]}");
	}

	[Fact]
	public void CorePulseStaysInTheCurrentWorldAndExcludesItsSource()
	{
		using var world = ItemSimWorld.Create();
		var authority = world.Host.Services.GetRequiredService<ItemKernelAuthority>();
		Assert.True(authority.TryStartRun(
			world.Host.SteamId, new RunState(1UL, [1, 2, 3, 4, 5, 6, 7, 8], 0, 0, 0, false, null, 4), out _, out _));
		var protocol = world.Host.Services.GetRequiredService<IKernelProtocolControl>();
		protocol.SendCheckpoint(world.G1.SteamId);
		protocol.SendCheckpoint(world.G2.SteamId);
		world.Host.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		world.G1.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		world.Driver.Tick(100);

		var host = world.Host.Services.GetRequiredService<IWorldControl>();
		var member = world.G1.Services.GetRequiredService<IWorldControl>();
		var menu = world.G2.Services.GetRequiredService<IWorldControl>();
		var reports = new List<ulong>();
		var pulses = new List<HazardPulseMsg>();
		host.Hazards.HazardPulseReceived += (sender, pulse) =>
		{
			reports.Add(pulse.ItemInstanceId);
			host.Hazards.SendHazardPulse(pulse, sender);
		};
		member.Hazards.HazardPulseReceived += (_, pulse) => pulses.Add(pulse);
		menu.Hazards.HazardPulseReceived += (_, _) => Assert.Fail("A menu client has no body to cool.");
		var sample = new HazardPulseMsg { Kind = HazardPulseKind.CryogenicCore, ItemInstanceId = 26, Position = new NetVector2Msg(4f, 7f) };
		host.Hazards.SendHazardPulse(sample);
		Assert.Equal(26ul, Assert.Single(pulses).ItemInstanceId);
		sample.ItemInstanceId = 27;
		member.Hazards.SendHazardPulse(sample);
		Assert.Equal(27ul, Assert.Single(reports));
		sample.Generation!.LayerIndex++;
		member.Hazards.FireHazardPulseReceived(world.Host.SteamId, sample);
		sample.Generation.LayerIndex--;
		member.Hazards.FireHazardPulseReceived(world.G2.SteamId, sample);
		sample.ItemInstanceId = 0;
		member.Hazards.FireHazardPulseReceived(world.Host.SteamId, sample);
		sample.ItemInstanceId = 28;
		sample.Kind = (HazardPulseKind)255;
		member.Hazards.FireHazardPulseReceived(world.Host.SteamId, sample);
		sample.Kind = HazardPulseKind.Keypad;
		member.Hazards.FireHazardPulseReceived(world.Host.SteamId, sample);
		sample.Kind = HazardPulseKind.GravityBag;
		sample.Position.X = float.NaN;
		member.Hazards.FireHazardPulseReceived(world.Host.SteamId, sample);
		Assert.Single(pulses);
	}

	[Fact]
	public void HazardMotionFollowsMountOrCreationAndRejectsInvalidSamplesAndOtherLayers()
	{
		using var world = ItemSimWorld.Create();
		var authority = world.Host.Services.GetRequiredService<ItemKernelAuthority>();
		Assert.True(authority.TryStartRun(
			world.Host.SteamId, new RunState(1UL, [1, 2, 3, 4, 5, 6, 7, 8], 0, 0, 0, false, null, 4), out _, out _));
		var protocol = world.Host.Services.GetRequiredService<IKernelProtocolControl>();
		protocol.SendCheckpoint(world.G1.SteamId);
		protocol.SendCheckpoint(world.G2.SteamId);
		world.G1.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		world.Driver.Tick(100);

		var host = world.Host.Services.GetRequiredService<IWorldControl>();
		var member = world.G1.Services.GetRequiredService<IWorldControl>();
		var menu = world.G2.Services.GetRequiredService<IWorldControl>();
		var received = new List<(EntityPosition Target, HazardMotionMsg Sample)>();
		member.Hazards.HazardMotionReceived += (target, sample) => received.Add((target, sample));
		menu.Hazards.HazardMotionReceived += (_, _) => Assert.Fail("A menu client has no fan.");
		host.Hazards.HazardMotionReceived += (_, _) => Assert.Fail("The host owns flight.");

		var mount = EntityPosition.FromPlacement(4.125f, 12.75f) with { PrefabId = "fan" };
		var created = new EntityPosition(4, 12) { PrefabId = "fan", CreatorId = world.Host.SteamId, CreationSequence = 17 };
		var motion = new HazardMotionMsg
		{
			Target = KernelDomainWireMapper.ToWireEntityPosition(mount),
			Position = new(22, 67),
			Velocity = new(3, -4),
			Angle = 78,
			AngularVelocity = 90,
			Detached = true,
			Phase = 0.75f,
			Speed = 4,
			Sequence = 132,
		};
		host.Hazards.SendHazardMotion(motion);
		motion.Target = KernelDomainWireMapper.ToWireEntityPosition(created);
		host.Hazards.SendHazardMotion(motion);
		member.Hazards.SendHazardMotion(motion);
		world.Driver.Tick(100);
		Assert.Equal([mount, created], received.ConvertAll(pair => pair.Target));
		var sample = received[0].Sample;
		Assert.True(sample.Detached);
		Assert.Equal(132u, sample.Sequence);
		Assert.Equal((22f, 67f, 3f, -4f), (sample.Position.X, sample.Position.Y, sample.Velocity.X, sample.Velocity.Y));
		Assert.Equal((78f, 90f, 0.75f, 4f), (sample.Angle, sample.AngularVelocity, sample.Phase, sample.Speed));

		var capsule = created with { PrefabId = "techball", CreationSequence = 18 };
		motion.Target = KernelDomainWireMapper.ToWireEntityPosition(capsule);
		motion.Speed = motion.Phase = 0f;
		motion.BounceVolume = 0.4f;
		host.Hazards.SendHazardMotion(motion);
		world.Driver.Tick(100);
		Assert.Equal(capsule, received[2].Target);
		Assert.Equal(0.4f, received[2].Sample.BounceVolume);
		motion.BounceVolume = float.NaN;
		member.Hazards.FireHazardMotionReceived(motion);
		motion.BounceVolume = 0;
		motion.Target = KernelDomainWireMapper.ToWireEntityPosition(mount with { PrefabId = "techball" });
		member.Hazards.FireHazardMotionReceived(motion);
		motion.Target = sample.Target;
		motion.Generation = new WorldGenerationMsg { RunEpoch = host.CurrentGeneration!.RunEpoch, LayerIndex = 3 };
		member.Hazards.FireHazardMotionReceived(motion);
		motion.Generation = sample.Generation;
		motion.Target = KernelDomainWireMapper.ToWireEntityPosition(created with { PrefabId = "drillpod" });
		member.Hazards.FireHazardMotionReceived(motion);
		motion.Target = sample.Target;
		motion.Phase = float.NaN;
		member.Hazards.FireHazardMotionReceived(motion);
		motion.Phase = 0;
		motion.Velocity.X = float.PositiveInfinity;
		member.Hazards.FireHazardMotionReceived(motion);
		Assert.Equal(3, received.Count);
	}

	[Fact]
	public void CeilingTurretShot_ReachesAnInWorldGuestInTheCurrentGeneration()
	{
		using var world = ItemSimWorld.Create();
		var authority = world.Host.Services.GetRequiredService<ItemKernelAuthority>();
		Assert.True(authority.TryStartRun(
			world.Host.SteamId, new RunState(1UL, [1, 2, 3, 4, 5, 6, 7, 8], 0, 0, 0, false, null, 4), out _, out _));
		var protocol = world.Host.Services.GetRequiredService<IKernelProtocolControl>();
		protocol.SendCheckpoint(world.G1.SteamId);
		protocol.SendCheckpoint(world.G2.SteamId);
		world.G1.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		world.Driver.Tick(100);

		var host = world.Host.Services.GetRequiredService<IWorldControl>();
		var member = world.G1.Services.GetRequiredService<IWorldControl>();
		var menu = world.G2.Services.GetRequiredService<IWorldControl>();
		var received = new List<CeilingTurretShotMsg>();
		member.Hazards.CeilingTurretShotReceived += received.Add;
		menu.Hazards.CeilingTurretShotReceived += _ => Assert.Fail("A menu client has no body to test.");
		host.Hazards.CeilingTurretShotReceived += _ => Assert.Fail("The host already runs the shot.");

		var ray = new CeilingTurretShotMsg { Muzzle = new(20f, 30f), Direction = new(0f, -1f), TurretPosition = new(20f, 32f) };
		host.Hazards.SendCeilingTurretShot(ray);
		member.Hazards.SendCeilingTurretShot(ray);
		member.Hazards.FireCeilingTurretShotReceived(new CeilingTurretShotMsg
		{
			Generation = new WorldGenerationMsg { RunEpoch = host.CurrentGeneration!.RunEpoch, LayerIndex = 3 },
		});
		world.Driver.Tick(100);

		var result = Assert.Single(received);
		Assert.Equal(4, result.Generation!.LayerIndex);
		Assert.Equal(-1f, result.Direction.Y);
		Assert.Equal(30f, result.Muzzle.Y);
	}

	[Fact]
	public void RadiationLineState_HostBroadcast_ReachesEveryGuest()
	{
		using var w = ItemSimWorld.Create();
		var g1States = new List<RadiationLineStateMsg>();
		var g2States = new List<RadiationLineStateMsg>();
		w.G1.Services.GetRequiredService<IWorldControl>().RadiationLineStateReceived += msg => g1States.Add(msg);
		w.G2.Services.GetRequiredService<IWorldControl>().RadiationLineStateReceived += msg => g2States.Add(msg);

		w.Host.Services.GetRequiredService<IWorldControl>()
			.BroadcastRadiationLineState(new RadiationLineStateMsg { Active = true, TimeGone = 42.5f });
		w.Driver.Tick(50);

		Assert.True(g1States.Count == 1 && g2States.Count == 1,
			$"every guest must get the radiation-line state (g1: {g1States.Count}, g2: {g2States.Count})");
		Assert.True(g1States[0].Active && g1States[0].TimeGone == 42.5f,
			$"active + timeGone ride through, got {g1States[0]}");
	}

	[Fact]
	public void BuildingDamaged_GuestReport_RelayedToOtherGuest_SourceExcluded()
	{
		using var w = ItemSimWorld.Create();
		StartSharedLayer(w);
		var hostDamages = new List<(float X, float Y, float Damage, bool PlayHitSound, bool PlayHitFlash)>();
		var g1Damages = new List<(float X, float Y, float Damage, bool PlayHitSound, bool PlayHitFlash)>();
		var g2Damages = new List<(float X, float Y, float Damage, bool PlayHitSound, bool PlayHitFlash)>();
		w.Host.Services.GetRequiredService<IWorldControl>().BuildingEntityDamagedReceived += msg => hostDamages.Add((msg.Position.X, msg.Position.Y, msg.Damage, msg.PlayHitSound, msg.PlayHitFlash));
		w.G1.Services.GetRequiredService<IWorldControl>().BuildingEntityDamagedReceived += msg => g1Damages.Add((msg.Position.X, msg.Position.Y, msg.Damage, msg.PlayHitSound, msg.PlayHitFlash));
		w.G2.Services.GetRequiredService<IWorldControl>().BuildingEntityDamagedReceived += msg => g2Damages.Add((msg.Position.X, msg.Position.Y, msg.Damage, msg.PlayHitSound, msg.PlayHitFlash));

		// g1's attack (local compute) — report → host applies to its own copy
		// (which rolls the host-side drops) and relays, the source excluded.
		w.G1.Services.GetRequiredService<IWorldControl>().SendBuildingEntityDamaged(new NetVector2(7f, 8f), 3.5f);
		w.Driver.Tick(50);

		Assert.True(hostDamages.Count == 1, $"the host must apply the report, got {hostDamages.Count}");
		Assert.True(hostDamages[0].X == 7f && hostDamages[0].Damage == 3.5f, "the position key and the damage ride through");
		Assert.True(hostDamages[0].PlayHitSound, "attack damage must default to replaying the entity hitSound");
		Assert.True(g2Damages.Count == 1, $"the other guest must get the relay, got {g2Damages.Count}");
		Assert.True(g2Damages[0].PlayHitSound, "the relay must carry the attack's playHitSound=true");
		Assert.True(g2Damages[0].PlayHitFlash == false, "a non-melee damage source must not invent the red HitFlash");
		Assert.True(g1Damages.Count == 0, $"the source already applied locally — no echo, got {g1Damages.Count}");
	}

	private static void StartSharedLayer(ItemSimWorld world)
	{
		var authority = world.Host.Services.GetRequiredService<ItemKernelAuthority>();
		Assert.True(authority.TryStartRun(world.Host.SteamId, new RunState(1UL, [1, 2, 3, 4, 5, 6, 7, 8], 0, 0, 0, false, null, 4), out _, out _));
		var protocol = world.Host.Services.GetRequiredService<IKernelProtocolControl>();
		protocol.SendCheckpoint(world.G1.SteamId);
		protocol.SendCheckpoint(world.G2.SteamId);
		world.Driver.Tick(100);
	}

	[Fact]
	public void PositionOnlyBuildingDamage_RequiresCurrentLayerAndFiniteInput()
	{
		using var world = ItemSimWorld.Create();
		StartSharedLayer(world);
		var host = world.Host.Services.GetRequiredService<IWorldControl>();
		var observer = world.G2.Services.GetRequiredService<IWorldControl>();
		var current = host.CurrentGeneration!;
		var reports = new List<BuildingEntityDamagedMsg>();
		host.BuildingEntityDamagedReceived += reports.Add;
		observer.BuildingEntityDamagedReceived += reports.Add;
		var sender = world.G1.Services.GetRequiredService<PacketSender>();
		var hit = new BuildingEntityDamagedMsg { Damage = 1f };
		void Report() => sender.Send(world.Host.SteamId, NetMsg.BuildingEntityDamaged, hit);
		Report();
		hit.Generation = new() { RunEpoch = current.RunEpoch, LayerIndex = current.LayerIndex + 1 };
		Report();
		hit.Generation.LayerIndex = current.LayerIndex;
		hit.Damage = -1f;
		Report();
		hit.Damage = float.NaN;
		Report();
		hit.Damage = 1f;
		hit.Position.X = float.PositiveInfinity;
		Report();
		world.Driver.Tick(50);
		Assert.Empty(reports);
	}

	[Fact]
	public void MovingTargetDamage_OnlyRelaysAnIdentifiedHitConfirmedByTheHost()
	{
		using var world = ItemSimWorld.Create();
		StartSharedLayer(world);
		var host = world.Host.Services.GetRequiredService<IWorldControl>();
		var owner = world.G1.Services.GetRequiredService<IWorldControl>();
		var observer = world.G2.Services.GetRequiredService<IWorldControl>();
		var seen = new List<BuildingEntityDamagedMsg>();
		var reported = new List<BuildingEntityDamagedMsg>();
		var target = new NetworkEntityId(77, 0, 2);
		var position = new NetVector2(1f, 5f);
		host.BuildingEntityDamagedReceived += hit =>
		{
			reported.Add(hit);
			Assert.Null(hit.Health);
			if (hit.EnemyId?.ToNetworkEntityId() == target)
			{
				hit.Health = 13f;
			}
		};
		owner.BuildingEntityDamagedReceived += seen.Add;
		observer.BuildingEntityDamagedReceived += seen.Add;
		owner.SendBuildingEntityDamaged(position, 3, enemyId: default(NetworkEntityId));
		owner.SendBuildingEntityDamaged(position, 3, target: EntityPosition.FromPlacement(1f, 5f) with { PrefabId = "fan" }, enemyId: target);
		owner.SendBuildingEntityDamaged(position, 3, enemyId: new NetworkEntityId(77, 0, 1));
		owner.SendBuildingEntityDamaged(position, 3, playHitFlash: true, health: 1, enemyId: target);
		world.Driver.Tick(100);
		Assert.Equal(2, reported.Count);
		var relay = Assert.Single(seen);
		Assert.Equal(target, relay.EnemyId!.ToNetworkEntityId());
		Assert.True(relay.PlayHitFlash);
		Assert.Equal(13f, relay.Health);
		host.SendBuildingEntityDamaged(position, 1, enemyId: target);
		host.SendBuildingEntityDamaged(position, 1, enemyId: target, health: float.NaN);
		host.SendBuildingEntityDamaged(position, 1, enemyId: target, health: 0f);
		world.Driver.Tick(100);
		Assert.Equal(3, seen.Count);
		Assert.All(seen.GetRange(1, 2), hit => Assert.Equal(0f, hit.Health));
	}

	[Fact]
	public void Sawblade_OnlyHostSimulatesWorldHits_AndOwnerGetsSilentWearCorrection()
	{
		using var world = ItemSimWorld.Create();
		StartSharedLayer(world);

		var blade = EntityPosition.FromPlacement(2.5f, 8.5f) with { PrefabId = "sawblade" };
		var pos = new NetVector2(7f, 8f);
		var host = world.Host.Services.GetRequiredService<IWorldControl>();
		var owner = world.G1.Services.GetRequiredService<IWorldControl>();
		var observer = world.G2.Services.GetRequiredService<IWorldControl>();
		var reports = new List<SawContact>();
		var corrections = new List<BuildingEntityDamagedMsg>();
		var replays = new List<BuildingEntityDamagedMsg>();
		owner.BuildingEntityDamagedReceived += corrections.Add;
		observer.BuildingEntityDamagedReceived += replays.Add;
		host.BuildingEntityDamagedReceived += report =>
		{
			reports.Add(report.Contact);
			Assert.Null(report.Health);
			report.Health = 62.675f;
		};

		owner.SendBuildingEntityDamaged(pos, 80f, false, target: blade, contact: SawContact.World);
		owner.SendBuildingEntityDamaged(pos, 80f, false, target: blade with { PrefabId = "fan" }, contact: SawContact.Body);
		owner.SendBuildingEntityDamaged(pos, 80f, false, contact: SawContact.Body);
		owner.SendBuildingEntityDamaged(pos, 80f, true, target: blade, contact: SawContact.Body);
		owner.SendBuildingEntityDamaged(pos, 80f, false, target: blade, contact: (SawContact)123);
		world.Driver.Tick(100);
		Assert.Empty(reports);
		Assert.Empty(corrections);
		Assert.Empty(replays);

		owner.SendBuildingEntityDamaged(pos, 302.5f, false, target: blade, contact: SawContact.Body);
		world.Driver.Tick(100);
		Assert.Equal(SawContact.Body, Assert.Single(reports));
		var correction = Assert.Single(corrections);
		Assert.Equal(SawContact.None, correction.Contact);
		Assert.False(correction.PlayHitFlash || correction.PlayHitSound);
		Assert.Equal(62.675f, correction.Health);
		Assert.Equal(SawContact.Body, Assert.Single(replays).Contact);
		Assert.Equal(62.675f, replays[0].Health);

		host.SendBuildingEntityDamaged(pos, 24.6095f, false, target: blade, health: 38.0655f, contact: SawContact.World);
		world.Driver.Tick(100);
		Assert.Equal(2, corrections.Count);
		Assert.Equal(2, replays.Count);
		Assert.Equal(SawContact.World, corrections[1].Contact);
		Assert.Equal(SawContact.World, replays[1].Contact);
		Assert.Equal(blade, KernelDomainWireMapper.FromWireEntityPosition(replays[1].Target!));
	}

	[Fact]
	public void BuildingDamaged_KeyedRequest_RelaysHostHealthIncludingZero()
	{
		using var world = ItemSimWorld.Create();
		StartSharedLayer(world);

		var target = new EntityPosition(7, 8) { CreatorId = world.Host.SteamId, CreationSequence = 42, PrefabId = "fan" };
		var host = world.Host.Services.GetRequiredService<IWorldControl>();
		var attacker = world.G1.Services.GetRequiredService<IWorldControl>();
		var observer = world.G2.Services.GetRequiredService<IWorldControl>();
		var results = new List<BuildingEntityDamagedMsg>();
		observer.BuildingEntityDamagedReceived += results.Add;
		host.BuildingEntityDamagedReceived += report =>
		{
			Assert.Null(report.Health);
			Assert.Equal(target, KernelDomainWireMapper.FromWireEntityPosition(report.Target!));
			report.Health = 0f;
		};

		attacker.SendBuildingEntityDamaged(new NetVector2(13f, 14f), 38f, target: target, health: 47f);
		world.Driver.Tick(100);

		var result = Assert.Single(results);
		Assert.Equal(target, KernelDomainWireMapper.FromWireEntityPosition(result.Target!));
		Assert.Equal(0f, result.Health);
	}

	[Fact]
	public void Open_GuestUsesCreationIdentity_HostCommitsOnceAndOnlyRelaysToObserver()
	{
		using var world = ItemSimWorld.Create();
		StartSharedLayer(world);
		var authority = world.Host.Services.GetRequiredService<ItemKernelAuthority>();

		var crate = new EntityPosition(7, 8) { CreatorId = world.Host.SteamId, CreationSequence = 42, PrefabId = "containercrate" };
		var other = crate with { CreationSequence = 43 };
		var host = world.Host.Services.GetRequiredService<IWorldControl>();
		var opener = world.G1.Services.GetRequiredService<IWorldControl>();
		var observer = world.G2.Services.GetRequiredService<IWorldControl>();
		var received = new List<EntityPosition>();
		var checkedTargets = new List<EntityPosition>();
		host.BuildingOpenRequested += (address, _) =>
		{
			checkedTargets.Add(address);
			return address == crate;
		};
		opener.BuildingEntityOpenedReceived += _ => throw new Xunit.Sdk.XunitException("Opener received an echo.");
		observer.BuildingEntityOpenedReceived += address =>
		{
			received.Add(address);
			return true;
		};
		var generation = host.CurrentGeneration!;
		var report = new BuildingEntityOpenedMsg { Target = KernelDomainWireMapper.ToWireEntityPosition(crate) };
		Assert.False(host.FireBuildingEntityOpenedReceived(world.G1.SteamId, report));
		report.Generation = new WorldGenerationMsg { RunEpoch = generation.RunEpoch, LayerIndex = generation.LayerIndex + 1 };
		Assert.False(host.FireBuildingEntityOpenedReceived(world.G1.SteamId, report));
		report.Generation = new WorldGenerationMsg { RunEpoch = generation.RunEpoch + 1, LayerIndex = generation.LayerIndex };
		Assert.False(observer.FireBuildingEntityOpenedReceived(world.Host.SteamId, report));
		report.Generation = generation;
		report.Target = KernelDomainWireMapper.ToWireEntityPosition(crate with { Placement = (7f, 8f) });
		Assert.False(host.FireBuildingEntityOpenedReceived(world.G1.SteamId, report));
		Assert.Empty(checkedTargets);

		opener.SendBuildingEntityOpened(other, []);
		opener.SendBuildingEntityOpened(crate, []);
		opener.SendBuildingEntityOpened(crate, []);
		world.Driver.Tick(100);

		Assert.Equal([other, crate], checkedTargets);
		Assert.Equal(crate, Assert.Single(received));
		var state = authority.QueryWorldEntities()!;
		Assert.Equal(crate, Assert.Single(state.OpenedEntities).Position);
		Assert.Empty(state.BuildingHealth);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void Open_OnlyTheWinningRollSurvivesSimultaneousOpensAndRedelivery(bool hostWins)
	{
		using var world = ItemSimWorld.Create();
		StartSharedLayer(world);
		var crate = EntityPosition.FromPlacement(2.15f, 4.75f) with { PrefabId = "medcrate" };
		var authority = world.Host.Services.GetRequiredService<ItemKernelAuthority>();
		var host = world.Host.Services.GetRequiredService<IWorldControl>();
		var opener = (hostWins ? world.Host : world.G1).Services.GetRequiredService<IWorldControl>();
		var other = world.G2.Services.GetRequiredService<IWorldControl>();
		var removed = 0;
		host.BuildingOpenRequested += (target, drops) => target == crate && drops.Count == 1;
		host.BuildingEntityOpenedReceived += target =>
		{
			Assert.Equal(crate, target);
			Assert.True(world.HostTable(6101));
			removed++;
			return true;
		};
		other.BuildingEntityOpenedReceived += _ => true;
		static TrapDropEntryMsg Roll(ulong id) => new()
		{
			ItemId = id,
			Item = new() { ItemId = "bandage", InstanceId = id, Condition = 0.8f },
			Position = new(2.15f, 4.75f),
			Velocity = new(-3f, 2f),
			Rotation = 14f,
			FreshItemDrop = true,
		};
		other.SendBuildingEntityOpened(crate, [Roll(6099), Roll(6100)]);
		Assert.Empty((authority.QueryWorldEntities() ?? WorldEntityState.Empty).OpenedEntities);
		Assert.Equal(0, removed);
		var revision = authority.CurrentGlobalRevision;
		Assert.True(opener.SendBuildingEntityOpened(crate, [Roll(6101)]));
		other.SendBuildingEntityOpened(crate, [Roll(6102)]);
		opener.SendBuildingEntityOpened(crate, [Roll(6101)]);
		world.Driver.Tick(50);
		Assert.Equal(revision + 1, authority.CurrentGlobalRevision);
		Assert.Equal(crate, Assert.Single(authority.QueryWorldEntities()!.OpenedEntities).Position);
		Assert.Equal(hostWins ? 0 : 1, removed);
		Assert.True(world.HostTable(6101));
		Assert.False(world.HostTable(6102));
		Assert.Equal(1, world.SpawnedEvents(world.G1));
		Assert.Equal(1, world.SpawnedEvents(world.G2));
		Assert.Empty(world.Rejects(world.G1));
		Assert.Equal([6099UL, 6100UL, 6102UL], world.Rejects(world.G2).ConvertAll(reject => reject.ItemId));
	}

	[Fact]
	public void BuildingDamaged_HostBroadcast_ReachesEveryGuest()
	{
		using var w = ItemSimWorld.Create();
		StartSharedLayer(w);
		var g1Damages = new List<(float X, float Y, float Damage, bool PlayHitSound, bool PlayHitFlash)>();
		var g2Damages = new List<(float X, float Y, float Damage, bool PlayHitSound, bool PlayHitFlash)>();
		w.G1.Services.GetRequiredService<IWorldControl>().BuildingEntityDamagedReceived += msg => g1Damages.Add((msg.Position.X, msg.Position.Y, msg.Damage, msg.PlayHitSound, msg.PlayHitFlash));
		w.G2.Services.GetRequiredService<IWorldControl>().BuildingEntityDamagedReceived += msg => g2Damages.Add((msg.Position.X, msg.Position.Y, msg.Damage, msg.PlayHitSound, msg.PlayHitFlash));

		w.Host.Services.GetRequiredService<IWorldControl>().SendBuildingEntityDamaged(new NetVector2(1f, 2f), 9f);
		w.Driver.Tick(50);

		Assert.True(g1Damages.Count == 1 && g2Damages.Count == 1,
			$"the host's attack must reach every guest (g1: {g1Damages.Count}, g2: {g2Damages.Count})");
		Assert.True(g1Damages[0].Damage == 9f && g2Damages[0].Y == 2f, "the damage and the position ride through");
		Assert.True(g1Damages[0].PlayHitSound && g2Damages[0].PlayHitSound, "host attack damage must stay playHitSound=true");
	}

	[Fact]
	public void BuildingDamaged_HitFlashFlag_RidesThroughRelay()
	{
		using var w = ItemSimWorld.Create();
		StartSharedLayer(w);
		var hostDamages = new List<(float X, float Y, float Damage, bool PlayHitSound, bool PlayHitFlash)>();
		var g2Damages = new List<(float X, float Y, float Damage, bool PlayHitSound, bool PlayHitFlash)>();
		w.Host.Services.GetRequiredService<IWorldControl>().BuildingEntityDamagedReceived += msg => hostDamages.Add((msg.Position.X, msg.Position.Y, msg.Damage, msg.PlayHitSound, msg.PlayHitFlash));
		w.G2.Services.GetRequiredService<IWorldControl>().BuildingEntityDamagedReceived += msg => g2Damages.Add((msg.Position.X, msg.Position.Y, msg.Damage, msg.PlayHitSound, msg.PlayHitFlash));

		// A Body.Attack melee hit: the source side played the native red
		// HitFlash, so the report must carry playHitFlash=true through the star.
		w.G1.Services.GetRequiredService<IWorldControl>()
			.SendBuildingEntityDamaged(new NetVector2(5f, 6f), 4f, playHitSound: true, playHitFlash: true);
		w.Driver.Tick(50);

		Assert.True(hostDamages.Count == 1, $"the host must receive the hit-flash report, got {hostDamages.Count}");
		Assert.True(hostDamages[0].PlayHitFlash, "the host must know a red HitFlash belongs to this attack");
		Assert.True(g2Damages.Count == 1, $"the other guest must receive the hit-flash relay, got {g2Damages.Count}");
		Assert.True(g2Damages[0].PlayHitFlash, "the relay must keep the melee hit-flash presentation flag");
	}

	[Fact]
	public void BuildingDamaged_SilentDamageFlag_RidesThroughRelay()
	{
		using var w = ItemSimWorld.Create();
		StartSharedLayer(w);
		var hostDamages = new List<(float X, float Y, float Damage, bool PlayHitSound, bool PlayHitFlash)>();
		var g2Damages = new List<(float X, float Y, float Damage, bool PlayHitSound, bool PlayHitFlash)>();
		w.Host.Services.GetRequiredService<IWorldControl>().BuildingEntityDamagedReceived += msg => hostDamages.Add((msg.Position.X, msg.Position.Y, msg.Damage, msg.PlayHitSound, msg.PlayHitFlash));
		w.G2.Services.GetRequiredService<IWorldControl>().BuildingEntityDamagedReceived += msg => g2Damages.Add((msg.Position.X, msg.Position.Y, msg.Damage, msg.PlayHitSound, msg.PlayHitFlash));

		// Cactus collision self-damage: the trigger side never plays the entity
		// hitSound, so the report must carry playHitSound=false through the star.
		w.G1.Services.GetRequiredService<IWorldControl>().SendBuildingEntityDamaged(new NetVector2(3f, 4f), 30f, playHitSound: false);
		w.Driver.Tick(50);

		Assert.True(hostDamages.Count == 1, $"the host must receive the silent damage report, got {hostDamages.Count}");
		Assert.True(hostDamages[0].PlayHitSound == false, "the host must know this is silent damage");
		Assert.True(g2Damages.Count == 1, $"the other guest must receive the silent damage relay, got {g2Damages.Count}");
		Assert.True(g2Damages[0].PlayHitSound == false, "the relay must keep silent-damage semantics");
	}
}
