using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Protocol.Wire;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Session;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Application.Kernel;

namespace CasualtiesUnknownOnline.Tests.World;

public class WorldRunStateProjectionTests
{
	private const ulong HostId = 1001;
	private const ulong LobbyId = 9001;

	[Fact]
	public void SkySurvivesNewLayerRandomnessAndALateCheckpoint()
	{
		var (_, host, guest) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(LobbyId);
		host.Steam.LobbyMembers = [HostId, 2001];
		var world = host.Services.GetRequiredService<IWorldControl>();
		var authority = host.Services.GetRequiredService<ItemKernelAuthority>();
		byte[] entry = [18, 52, 86, 254, 1, 2, 3, 4];
		var seed = new WorldSeed(12345, 2);
		world.PublishWorldParams(new WorldStartParams { RandomState = entry, Seed = seed });
		var first = Assert.IsType<RunState>(authority.QueryRun());
		Assert.Equal(0xfe563412u, first.SkySample);
		Assert.Equal(new byte[] { 18, 52, 86, 254, 1, 2, 3, 4 }, first.RandomState);

		byte[] layer = [77, 12, 38, 0, 0, 0, 0, 0];
		world.PublishWorldParams(new WorldStartParams { RandomState = layer, BiomeDepth = 1 });
		var next = Assert.IsType<RunState>(authority.QueryRun());
		Assert.Equal(first.SkySample, next.SkySample);
		Assert.Equal(seed, next.Seed);
		Assert.Equal(layer, next.RandomState);

		guest.Steam.FireLobbyEntered(LobbyId);
		var late = Assert.IsType<RunState>(guest.Services.GetRequiredService<ItemKernelAuthority>().QueryRun());
		Assert.Equal(first.SkySample, late.SkySample);
		Assert.Equal(seed, late.Seed);
		Assert.Equal(seed, guest.Services.GetRequiredService<IWorldControl>().WorldParams!.Seed);
		Assert.Equal(layer, late.RandomState);
	}


	[Theory]
	[InlineData("invite")]
	[InlineData("targeted")]
	[InlineData("handshake")]
	public void StartingItemsBeforeSceneEntry_HaveBothOwnersAndAllowLaterStatusUpdates(string entry)
	{
		const ulong guestId = 2001;
		var (_, host, guest) = HandshakeTests.CreateHostAndGuest();
		using (host)
		using (guest)
		{
			host.Steam.FireLobbyCreated(LobbyId);
			host.Steam.LobbyMembers = [HostId, guestId];
			var world = host.Services.GetRequiredService<IWorldControl>();
			var kernel = host.Services.GetRequiredService<ItemKernelAuthority>();
			var status = host.Services.GetRequiredService<PlayerKernelStatusProjection>();
			if (entry != "handshake")
			{
				guest.Steam.FireLobbyEntered(LobbyId);
			}
			world.ResetRunState();
			world.PublishWorldParams(new WorldStartParams { RandomState = [1, 2, 3] });
			world.SetHostRunPending(true);
			if (entry == "handshake")
			{
				guest.Steam.FireLobbyEntered(LobbyId);
			}
			else if (entry == "targeted")
			{
				world.SendWorldJoinTo(guestId);
			}
			else
			{
				world.SendWorldJoin(false);
			}
			// WorldGeneration.Start auto-picks each client's challenge item before either scene reports InWorld.
			foreach (var owner in new[] { HostId, guestId })
			{
				kernel.ObserveSpawn(owner, owner, "heroin", 0, 0);
				kernel.ObservePickup(owner, owner);
				Assert.True(kernel.OwnsCarriedItem(owner, owner));
			}
			status.Sync(HostId, true, false);
			status.Sync(guestId, false, false);
			var players = kernel.QueryPlayers() ?? PlayerStateTable.Empty;
			Assert.Contains(players.Players, player => player.SteamId == HostId && player.Alive && !player.Conscious);
			Assert.Contains(players.Players, player => player.SteamId == guestId && !player.Alive && !player.Conscious);
			var revision = kernel.CurrentGlobalRevision;
			world.SendWorldJoin(false, retry: true);
			Assert.Equal(revision, kernel.CurrentGlobalRevision);
			var replica = guest.Services.GetRequiredService<ItemKernelAuthority>();
			Assert.True(replica.OwnsCarriedItem(HostId, HostId));
			Assert.True(replica.OwnsCarriedItem(guestId, guestId));
			Assert.Contains(replica.QueryPlayers()!.Players, player => player.SteamId == guestId && !player.Alive);
		}
	}

	[Fact]
	public void HostPublishWorldParams_CommitsKernelRunState()
	{
		var (_, host, _) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(LobbyId);

		var world = host.Services.GetRequiredService<IWorldControl>();
		var authority = host.Services.GetRequiredService<ItemKernelAuthority>();
		var parameters = new WorldStartParams
		{
			RandomState = [1, 2, 3],
			BiomeOverride = 1,
			BiomeDepth = 2,
			TotalTraveled = 10,
			RunSettings = new Dictionary<string, object>
			{
				["speed"] = 1.5f,
			},
		};

		world.PublishWorldParams(parameters);

		var run = authority.QueryRun();
		Assert.NotNull(run);
		Assert.Equal(1ul, run!.RunId);
		Assert.Equal([1, 2, 3], run.RandomState);
		Assert.Equal(2, run.BiomeDepth);
		Assert.Equal(1.5f, Assert.Single(run.RunSettings!).FloatValue);
		Assert.Same(parameters, world.WorldParams);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void GuestHandshake_ReceivesRunBaselineViaKernelCheckpoint(bool allowMovement)
	{
		var (_, host, guest) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(LobbyId);
		host.Steam.LobbyMembers = [HostId, 2001];

		var hostWorld = host.Services.GetRequiredService<IWorldControl>();
		hostWorld.PublishWorldParams(new WorldStartParams
		{
			RandomState = [4, 5, 6],
			TotalTraveled = 9,
			IsMercRun = true,
			RunSettings = new Dictionary<string, object> { ["allowlayerendmovement"] = allowMovement },
		});

		guest.Steam.FireLobbyEntered(LobbyId);

		var guestWorld = guest.Services.GetRequiredService<IWorldControl>();
		Assert.NotNull(guestWorld.WorldParams);
		Assert.Equal([4, 5, 6], guestWorld.WorldParams!.RandomState);
		Assert.Equal(9, guestWorld.WorldParams.TotalTraveled);
		Assert.True(guestWorld.WorldParams.IsMercRun);
		Assert.Equal(allowMovement, Assert.IsType<bool>(guestWorld.WorldParams.RunSettings!["allowlayerendmovement"]));
	}

	[Fact]
	public void GuestAppliesRunBatch_ProjectsWorldParams()
	{
		var (_, host, guest) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(LobbyId);

		var hostAuthority = host.Services.GetRequiredService<ItemKernelAuthority>();
		var guestAuthority = guest.Services.GetRequiredService<ItemKernelAuthority>();
		var guestWorld = guest.Services.GetRequiredService<IWorldControl>();
		var run = WorldRunStateMapper.ToRunState(1, new WorldStartParams
		{
			RandomState = [4, 5, 6],
			BiomeOverride = 0,
			TotalTraveled = 7,
		});

		Assert.True(hostAuthority.TryStartRun(HostId, run, out var batch, out _));
		Assert.True(guestAuthority.Apply(batch!).Success);

		var projected = guestWorld.WorldParams;
		Assert.NotNull(projected);
		Assert.Equal([4, 5, 6], projected!.RandomState);
		Assert.Equal(7, projected.TotalTraveled);
	}

	/// <summary>
	/// The rarity multipliers are world-generation inputs, so they have to survive
	/// every hop a guest receives the baseline through: the adapter's capture, the
	/// kernel's run state, the wire checkpoint and back to the adapter's projection.
	/// A guest that generated with the game's fresh 1f would build a different layer
	/// than the host's.
	/// </summary>
	[Fact]
	public void RunBaseline_CarriesTheRarityMultipliersThroughTheWireAndBack()
	{
		var run = WorldRunStateMapper.ToRunState(7, new WorldStartParams
		{
			RandomState = [1, 2, 3],
			LootRarityMultiplier = 2.5f,
			TrapRarityMultiplier = 3.5f,
		}, layerIndex: 4);

		var wire = KernelDomainWireMapper.ToWireRun(run);
		Assert.Equal(2.5f, wire.LootRarityMultiplier);
		Assert.Equal(3.5f, wire.TrapRarityMultiplier);

		var roundTripped = KernelDomainWireMapper.FromWireRun(wire);
		Assert.Equal(2.5f, roundTripped.LootRarityMultiplier);
		Assert.Equal(3.5f, roundTripped.TrapRarityMultiplier);

		var projected = WorldRunStateMapper.ToWorldStartParams(roundTripped);
		Assert.Equal(2.5f, projected.LootRarityMultiplier);
		Assert.Equal(3.5f, projected.TrapRarityMultiplier);
	}

	[Fact]
	public void RunBaseline_CarriesTheCompletedEndlessLoopAndDefaultsOldBaselinesToZero()
	{
		var run = WorldRunStateMapper.ToRunState(7, new WorldStartParams
		{
			RandomState = [1, 2, 3],
			BiomeDepth = 1,
			EndlessLoops = 2,
		}, layerIndex: 10);

		var wire = KernelDomainWireMapper.ToWireRun(run);
		Assert.Equal(2, wire.EndlessLoops);
		var projected = WorldRunStateMapper.ToWorldStartParams(KernelDomainWireMapper.FromWireRun(wire));
		Assert.Equal(2, projected.EndlessLoops);
		Assert.Equal(0, KernelDomainWireMapper.FromWireRun(new WireRunState()).EndlessLoops);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void RunBaseline_PreservesTheRouteUsedToGenerateThisLayer(bool merc)
	{
		var run = WorldRunStateMapper.ToRunState(7, new WorldStartParams
		{
			IsMercRun = merc,
		});
		var wire = KernelDomainWireMapper.ToWireRun(run);
		var projected = WorldRunStateMapper.ToWorldStartParams(KernelDomainWireMapper.FromWireRun(wire));

		Assert.Equal(merc, wire.IsMercRun);
		Assert.Equal(merc, projected.IsMercRun);
	}

	/// <summary>
	/// A sender that predates the field carries none, which means the game's own
	/// starting value — the value that sender generated with — and never a guessed
	/// non-neutral one.
	/// </summary>
	[Fact]
	public void RunBaseline_WithoutTheWireMultipliers_DegradesToTheGameDefault()
	{
		var restored = KernelDomainWireMapper.FromWireRun(new WireRunState { RunId = 9, RandomState = [5] });

		Assert.Equal(RunRarityMultipliers.Neutral, restored.LootRarityMultiplier);
		Assert.Equal(RunRarityMultipliers.Neutral, restored.TrapRarityMultiplier);
	}
}
