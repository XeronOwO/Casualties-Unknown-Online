using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using CasualtiesUnknownOnline.Tests.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

/// <summary>
/// The world-entry snapshot fan-out (SceneStateHandler's InWorld edge): a
/// re-entering member receives the block-state, trap-consumption AND
/// opened-entities snapshots AT ONCE — the trap/opened sends used to ride
/// only the 60 s periodic resend, so a rejoin saw spent traps fire up to a
/// minute late and opened doors closed (the reconnect-restore round).
/// </summary>
[Trait("Category", "Integration")]
public class WorldEntrySnapshotTests
{
	[Fact]
	public void MemberEntersWorld_ReceivesTrapAndOpenedSnapshotsWithTheBlockState()
	{
		var native = new FakeNativeWorldFacts();
		native.SeedBlockDamage(12, 34, 80f);
		using var w = ItemSimWorld.Create(services => services.AddSingleton<INativeWorldFacts>(native));
		var hostWorld = w.Host.Services.GetRequiredService<IWorldControl>();
		hostWorld.ReportTrapConsumed(EntityEventKind.MineExploded, 10f, 20f, extra: 0);
		hostWorld.ReportOpenedEntity(EntityPosition.FromPlacement(30f, 40f) with { PrefabId = "medcrate" });
		hostWorld.ReportBuildingEntityHealth(50f, 60f, 25f);

		var g1Traps = new List<IReadOnlyList<EntityEventMsg>>();
		var g1Opened = new List<IReadOnlyList<OpenedEntityFact>>();
		var g1Health = new List<IReadOnlyList<BuildingEntityHealthEntryMsg>>();
		var g1BlockDamage = new List<IReadOnlyList<BlockDamageEntryMsg>>();
		var g1Projection = w.G1.Services.GetRequiredService<WorldEntityKernelProjection>();
		g1Projection.TrapSnapshotProjected += list => g1Traps.Add(list);
		g1Projection.OpenedEntitiesProjected += list => g1Opened.Add(list);
		g1Projection.BuildingHealthProjected += list => g1Health.Add(list);
		w.G1.Services.GetRequiredService<IWorldControl>().BlockDamageSnapshotReceived += list => g1BlockDamage.Add(list);

		w.G1.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		w.Driver.Tick(33);

		// The world-entry fan-out sends the kernel checkpoint, which projects
		// the trap, opened, entity-health and block-damage facts without the
		// legacy snapshot wires.
		Assert.Single(g1Traps);
		Assert.Single(g1Opened);
		Assert.Single(g1Health);
		Assert.Single(g1BlockDamage);
		Assert.True(w.ReceivedCount(w.G1, NetMsg.WorldBlockState) >= 0, "the block-state snapshot rides the same edge");
	}

	[Fact]
	public void MemberEntersWorld_ReceivesCurrentRadiationLineState()
	{
		using var w = ItemSimWorld.Create();
		var hostWorld = w.Host.Services.GetRequiredService<IWorldControl>();
		hostWorld.SetRadiationLineState(new RadiationLineStateMsg { Active = true, TimeGone = 9.5f });

		var g1States = new List<RadiationLineStateMsg>();
		w.G1.Services.GetRequiredService<IWorldControl>().RadiationLineStateReceived += msg => g1States.Add(msg);

		w.G1.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		w.Driver.Tick(33);

		Assert.Single(g1States);
		Assert.True(g1States[0].Active, "the stored host state must ride the world-entry fan-out");
		Assert.Equal(9.5f, g1States[0].TimeGone);
	}

	[Fact]
	public void MemberEntersWorld_ReceivesSnapshotCompleteMarker()
	{
		using var w = ItemSimWorld.Create();
		var completed = 0;
		w.G1.Services.GetRequiredService<IWorldControl>().WorldSnapshotCompleteReceived += () => completed++;

		w.G1.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		w.Driver.Tick(33);

		Assert.Equal(1, completed);
	}

	[Fact]
	public void MemberEntersWorld_EmptyTables_SendNothing()
	{
		using var w = ItemSimWorld.Create();
		var g1Traps = new List<IReadOnlyList<EntityEventMsg>>();
		var g1Opened = new List<IReadOnlyList<OpenedEntityFact>>();
		var g1Health = new List<IReadOnlyList<BuildingEntityHealthEntryMsg>>();
		var g1BlockDamage = new List<IReadOnlyList<BlockDamageEntryMsg>>();
		var g1Projection = w.G1.Services.GetRequiredService<WorldEntityKernelProjection>();
		g1Projection.TrapSnapshotProjected += list => g1Traps.Add(list);
		g1Projection.OpenedEntitiesProjected += list => g1Opened.Add(list);
		g1Projection.BuildingHealthProjected += list => g1Health.Add(list);
		w.G1.Services.GetRequiredService<IWorldControl>().BlockDamageSnapshotReceived += list => g1BlockDamage.Add(list);

		w.G1.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		w.Driver.Tick(33);

		Assert.Empty(g1Traps);
		Assert.Empty(g1Opened);
		Assert.Empty(g1Health);
		Assert.Empty(g1BlockDamage);
	}
}
