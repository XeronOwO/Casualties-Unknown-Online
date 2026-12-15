using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Handlers;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using CasualtiesUnknownOnline.Tests.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

/// <summary>
/// The reconnect-restore round: a guest that drops from the link while still
/// IN the world and reconnects must get the world snapshots back (trap layout,
/// block state, trap consumptions, opened entities, world items) — not just
/// the character restore. The handshake restores <c>member.InWorld</c> from the
/// peer's reported scene state, which bypasses <see cref="SceneStateHandler"/>'s
/// InWorld EDGE — the only place the world snapshots fan out — so a
/// still-in-world reconnect got the character save but no world snapshots
/// (observed live: the spent spike not shown, the shuttle door closed again,
/// the trashbag contents regressed).
/// </summary>
[Trait("Category", "Integration")]
public class ReconnectWorldSnapshotTests
{
	private const ulong LobbyId = 9001;

	[Fact]
	public void GuestReconnects_WhileStillInWorld_ReceivesTheWorldSnapshotsAgain()
	{
		using var w = ItemSimWorld.Create();

		var hostWorld = w.Host.Services.GetRequiredService<IWorldControl>();
		hostWorld.ReportTrapLayout(EntityEventKind.SpikeStabbed, -13f, 466.8f, "spikestabber");

		// g1 enters the world — the first fan-out sends the layout.
		w.G1.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		w.Driver.Tick(50);
		Assert.True(w.ReceivedCount(w.G1, NetMsg.TrapLayoutSnapshot) == 1,
			$"the first world entry sends the layout, got {w.ReceivedCount(w.G1, NetMsg.TrapLayoutSnapshot)}");

		ReconnectGuestStillInWorld(w);

		Assert.True(w.ReceivedCount(w.G1, NetMsg.TrapLayoutSnapshot) >= 2,
			$"the reconnect must resend the world snapshots, got {w.ReceivedCount(w.G1, NetMsg.TrapLayoutSnapshot)}");
	}

	[Fact]
	public void GuestReconnects_WhileStillInWorld_ReceivesTheLiveLayout()
	{
		using var w = ItemSimWorld.Create(FakeLiveLayoutSource.Register);
		var hostWorld = w.Host.Services.GetRequiredService<IWorldControl>();
		var live = w.Host.Services.GetRequiredService<FakeLiveLayoutSource>();

		// The table as last derived still lists the turret the world has since
		// removed (it self-destructed); the live scene holds only what is there.
		hostWorld.ReportTrapLayout(EntityEventKind.TurretSelfDestructed, 12f, 34f, "turret");
		live.LiveScene.Add(new TrapLayoutEntryMsg { Kind = EntityEventKind.SpikeStabbed, X = -13f, Y = 466.8f, PrefabName = "spikestabber" });

		w.G1.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		w.Driver.Tick(50);

		var received = new List<IReadOnlyList<TrapLayoutEntryMsg>>();
		w.G1.Services.GetRequiredService<IWorldControl>().TrapLayoutReceived += received.Add;

		// The handshake restores member.InWorld from the peer's report, bypassing
		// the InWorld edge — the reconnect fan-out is its own entry path.
		ReconnectGuestStillInWorld(w);
		w.Driver.Tick(50);

		Assert.True(received.Count >= 1, $"the reconnect send carries the layout, got {received.Count}");
		Assert.True(received.TrueForAll(entries => entries.Count == 1 && entries[0].Kind == EntityEventKind.SpikeStabbed),
			"EVERY send around the reconnect must carry the LIVE table — a stale send is not masked by a fresh one after it");
	}

	[Fact]
	public void GuestReconnects_WhileStillInWorld_ReceivesAllSevenWorldSnapshotsAgain()
	{
		var native = new FakeNativeWorldFacts();
		native.SeedBlockDamage(5, 6, 70f);
		using var w = ItemSimWorld.Create(services => services.AddSingleton<INativeWorldFacts>(native));

		// Populate every world-state table the snapshots carry.
		w.Items.PublishGeneratedItems([]);
		var hostWorld = w.Host.Services.GetRequiredService<IWorldControl>();
		hostWorld.ReportTrapLayout(EntityEventKind.SpikeStabbed, -13f, 466.8f, "spikestabber");
		hostWorld.ReportTrapConsumed(EntityEventKind.MineExploded, 10f, 20f, extra: 0);
		var crate = new EntityPosition(30, 40) { CreatorId = w.Host.SteamId, CreationSequence = 7, PrefabId = "containercrate" };
		hostWorld.ReportOpenedEntity(crate);
		hostWorld.ReportBuildingEntityHealth(50f, 60f, 25f);
		hostWorld.ReportBlockState(5, 6, 7);
		w.Spawn(w.G1, 100, new CharacterItemMsg { ItemId = "ore", Condition = 1f });
		var itemSnapshots = new List<IReadOnlyList<WorldItem>>();
		w.G1.Services.GetRequiredService<IItemControl>().ItemSnapshotReceived += items => itemSnapshots.Add(items);
		var trapProjections = new List<IReadOnlyList<EntityEventMsg>>();
		var openedProjections = new List<IReadOnlyList<OpenedEntityFact>>();
		var healthProjections = new List<IReadOnlyList<BuildingEntityHealthEntryMsg>>();
		var g1Projection = w.G1.Services.GetRequiredService<WorldEntityKernelProjection>();
		g1Projection.TrapSnapshotProjected += list => trapProjections.Add(list);
		g1Projection.OpenedEntitiesProjected += list => openedProjections.Add(list);
		g1Projection.BuildingHealthProjected += list => healthProjections.Add(list);

		// g1 enters the world — the first fan-out sends the snapshot group.
		w.G1.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		w.Driver.Tick(50);
		Assert.True(w.ReceivedCount(w.G1, NetMsg.TrapLayoutSnapshot) == 1, "first entry: trap layout");
		Assert.Single(itemSnapshots);
		Assert.True(trapProjections.Count == 1 && openedProjections.Count == 1 && healthProjections.Count == 1,
			$"first entry: kernel checkpoint projects world entities, got traps={trapProjections.Count}, opened={openedProjections.Count}, health={healthProjections.Count}");

		ReconnectGuestStillInWorld(w);

		// The reconnect must re-fan-out the WHOLE snapshot group — a missing one
		// is exactly the reconnect-restore regression this guard exists for. The
		// world-entity facts now ride the kernel checkpoint (KernelEnvelope) and
		// its guest projection instead of three legacy snapshot message ids.
		Assert.True(w.ReceivedCount(w.G1, NetMsg.TrapLayoutSnapshot) >= 2, $"reconnect: trap layout, got {w.ReceivedCount(w.G1, NetMsg.TrapLayoutSnapshot)}");
		Assert.True(w.ReceivedCount(w.G1, NetMsg.KernelEnvelope) >= 2, $"reconnect: kernel checkpoint, got {w.ReceivedCount(w.G1, NetMsg.KernelEnvelope)}");
		Assert.True(trapProjections.Count >= 2, $"reconnect: trap projection, got {trapProjections.Count}");
		Assert.True(openedProjections.Count >= 2, $"reconnect: opened projection, got {openedProjections.Count}");
		Assert.All(openedProjections, list => Assert.Equal(crate, Assert.Single(list).Position));
		Assert.True(healthProjections.Count >= 2, $"reconnect: building health projection, got {healthProjections.Count}");
		Assert.True(w.ReceivedCount(w.G1, NetMsg.BlockDamageSnapshot) >= 2, $"reconnect: block damage, got {w.ReceivedCount(w.G1, NetMsg.BlockDamageSnapshot)}");
		Assert.True(w.ReceivedCount(w.G1, NetMsg.WorldBlockState) >= 2, $"reconnect: block state, got {w.ReceivedCount(w.G1, NetMsg.WorldBlockState)}");
		Assert.True(itemSnapshots.Count >= 2, $"reconnect: world items, got {itemSnapshots.Count}");
		Assert.True(w.ReceivedCount(w.G1, NetMsg.WorldSnapshotComplete) >= 2,
			$"reconnect: snapshot-complete marker, got {w.ReceivedCount(w.G1, NetMsg.WorldSnapshotComplete)}");
	}

	[Fact]
	public void GuestReconnects_WhileStillInWorld_FiresRemoteSceneChangedForTheAdapter()
	{
		using var w = ItemSimWorld.Create();

		// g1 enters the world once.
		w.G1.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		w.Driver.Tick(50);

		// Subscribe AFTER the first entry — the reconnect must fire the entry
		// signal again so the Game Adapter re-fans-out its world-entry state
		// (geyser liquid types, keypad codes) instead of waiting up to 60 s.
		var entered = new List<ulong>();
		w.Host.Session.RemoteSceneChanged += (id, inWorld) => { if (inWorld) { entered.Add(id); } };

		ReconnectGuestStillInWorld(w);

		Assert.Contains(w.G1.SteamId, entered);
	}

	private static void ReconnectGuestStillInWorld(ItemSimWorld w)
	{
		// g1 drops from the lobby — the host removes the member (presence check).
		w.Host.Steam.LobbyMembers = [w.Host.SteamId, w.G2.SteamId];
		// The host needs three 2 s presence readings. The drop can fall anywhere between checks.
		w.Driver.TickUntil(() => !w.Host.Session.Members.Any(m => m.SteamId == w.G1.SteamId), maxMs: 6500);
		Assert.True(!w.Host.Session.Members.Any(m => m.SteamId == w.G1.SteamId), "g1 left the host's roster");

		// g1 returns, still IN the world (its LocalInWorld survived — only the
		// link dropped, the process never left the world). The handshake
		// restores member.InWorld = true from the peer's scene report.
		w.Host.Steam.LobbyMembers = [w.Host.SteamId, w.G1.SteamId, w.G2.SteamId];
		w.G1.Steam.LobbyMembers = [w.Host.SteamId, w.G1.SteamId, w.G2.SteamId];
		w.G1.Steam.FireLobbyEntered(LobbyId);
		w.Driver.TickUntil(
			() => w.Host.Session.Members.Any(m => m.SteamId == w.G1.SteamId && m.Handshaken),
			maxMs: 5000);
	}
}
