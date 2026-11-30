using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

/// <summary>
/// The damaged building-entity health registry (the late-joiner snapshot's
/// fact source): position-keyed latest-health semantics, reset lifecycle,
/// empty-table no-send, and the guest-side report no-op.
/// </summary>
[Trait("Category", "Integration")]
public class BuildingEntityHealthRegistryTests
{
	[Fact]
	public void Report_LatestHealthWins_SnapshotCarriesCellCenters()
	{
		using var w = EntityEventSimWorld.Create();
		var hostWorld = w.Host.Services.GetRequiredService<IWorldControl>();
		var received = new List<IReadOnlyList<BuildingEntityHealthEntryMsg>>();
		w.G1.Services.GetRequiredService<WorldEntityKernelProjection>().BuildingHealthProjected += list => received.Add(list);

		hostWorld.ReportBuildingEntityHealth(10.2f, 20.8f, 80f);
		hostWorld.ReportBuildingEntityHealth(10.9f, 20.1f, 35f); // the same cell — the latest health wins
		hostWorld.ReportBuildingEntityHealth(30f, 40f, 0f); // a destroyed entity stays destroyed
		w.SendCheckpoint(w.G1);

		Assert.Single(received);
		Assert.Equal(2, received[0].Count);
		Assert.True(received[0][0].X == 10.5f && received[0][0].Y == 20.5f && received[0][0].Health == 35f,
			$"the same-cell entry must carry the latest health at the cell centre, got {received[0][0].X}/{received[0][0].Y}/{received[0][0].Health}");
		Assert.True(received[0][1].X == 30.5f && received[0][1].Y == 40.5f && received[0][1].Health == 0f,
			$"a destroyed entity's health 0 must survive the wire, got {received[0][1].X}/{received[0][1].Y}/{received[0][1].Health}");
	}

	[Fact]
	public void StableHealthCheckpoint_PreservesSameCellSiblingsAndAStockMount()
	{
		using var w = EntityEventSimWorld.Create();
		var host = w.Host.Services.GetRequiredService<IWorldControl>();
		var received = new List<BuildingEntityHealthEntryMsg>();
		w.G1.Services.GetRequiredService<WorldEntityKernelProjection>().BuildingHealthProjected += rows => received.AddRange(rows);
		var first = new EntityPosition(10, 20) { PrefabId = "fan", CreatorId = 1001, CreationSequence = 11 };
		var sibling = first with { CreationSequence = 12 };
		var stock = EntityPosition.FromPlacement(10.125f, 20.625f) with { PrefabId = "laserdrone" };

		host.ReportBuildingEntityHealth(19f, 32f, 325f, first);
		host.ReportBuildingEntityHealth(10f, 20f, 940f, sibling);
		host.ReportBuildingEntityHealth(80f, 70f, 520f, stock);
		host.ReportBuildingEntityHealth(30f, 50f, 0f, first);
		w.SendCheckpoint(w.G1);

		Assert.Equal(3, received.Count);
		Assert.Equal(0f, received.Single(row => row.Target!.CreationSequence == 11).Health);
		Assert.Equal(940f, received.Single(row => row.Target!.CreationSequence == 12).Health);
		var originalMount = received.Single(row => row.Target!.PrefabId == "laserdrone");
		Assert.Equal(10.125f, originalMount.Target!.Placement!.X);
		Assert.Equal(20.625f, originalMount.Target.Placement.Y);
		Assert.Equal(520f, originalMount.Health);
	}

	[Fact]
	public void Report_NegativePostBlastHealth_IsRecordedAsDestroyed()
	{
		// The explosion's building-damage report is the same family as the trap
		// batch: the host reads the live entity's health after its own blast
		// subtracted past zero (batch 20261019-a read -295.9813), and the kernel's
		// fact has a floor of 0 — a destroyed entity.
		using var w = EntityEventSimWorld.Create();
		var hostWorld = w.Host.Services.GetRequiredService<IWorldControl>();
		var authority = w.Host.Services.GetRequiredService<ItemKernelAuthority>();

		hostWorld.ReportBuildingEntityHealth(10.2f, 20.8f, -295.9813f);

		var state = authority.QueryWorldEntities();
		Assert.NotNull(state);
		Assert.Equal(0f, Assert.Single(state!.BuildingHealth).Health);
	}

	[Fact]
	public void EmptyTable_SendsNothing()
	{
		using var w = EntityEventSimWorld.Create();
		var received = new List<IReadOnlyList<BuildingEntityHealthEntryMsg>>();
		w.G1.Services.GetRequiredService<WorldEntityKernelProjection>().BuildingHealthProjected += list => received.Add(list);

		w.SendCheckpoint(w.G1);

		Assert.Empty(received);
	}

	[Fact]
	public void Reset_ClearsTheTable()
	{
		using var w = EntityEventSimWorld.Create();
		var hostWorld = w.Host.Services.GetRequiredService<IWorldControl>();
		var received = new List<IReadOnlyList<BuildingEntityHealthEntryMsg>>();
		w.G1.Services.GetRequiredService<WorldEntityKernelProjection>().BuildingHealthProjected += list => received.Add(list);

		hostWorld.ReportBuildingEntityHealth(10f, 20f, 25f);
		hostWorld.ResetDamagedBlocks(); // a new world layer is generating — the table's lifecycle

		w.SendCheckpoint(w.G1);

		Assert.Empty(received);
	}

	[Fact]
	public void GuestReport_IsANoOp()
	{
		using var w = EntityEventSimWorld.Create();
		var hostWorld = w.Host.Services.GetRequiredService<IWorldControl>();
		var guestWorld = w.G1.Services.GetRequiredService<IWorldControl>();
		var received = new List<IReadOnlyList<BuildingEntityHealthEntryMsg>>();
		w.G1.Services.GetRequiredService<WorldEntityKernelProjection>().BuildingHealthProjected += list => received.Add(list);

		hostWorld.ReportBuildingEntityHealth(10f, 20f, 25f);
		guestWorld.ReportBuildingEntityHealth(99f, 99f, 1f); // a guest never owns the snapshot's fact source

		w.SendCheckpoint(w.G1);

		Assert.Single(received);
		Assert.Single(received[0]);
		Assert.True(received[0][0].X == 10.5f && received[0][0].Y == 20.5f,
			"the guest's report must not enter the host's snapshot");
	}
}
