using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

/// <summary>
/// Two guests race in the same cell. Only accepted triggers reach the other guest.
/// Shard: machine/station entities (a partition of the archive — no row is duplicated;
/// see <see cref="EntityEventBehaviorData"/>). One row per archived kind in this shard.
/// </summary>
[Trait("Category", "Integration")]
public class EntityEventRaceMachineTests
{
	[Fact]
	public void DistinctNestsInTheSameCellEachHatchOnce()
	{
		using var w = EntityEventSimWorld.Create();
		w.Trigger(w.G1, EntityEventKind.CaveTicksSpawned, 10.1f, 20.2f, extra: 0);
		w.Trigger(w.G2, EntityEventKind.CaveTicksSpawned, 10.8f, 20.9f, extra: 0);
		w.Trigger(w.G2, EntityEventKind.CaveTicksSpawned, 10.1f, 20.2f, extra: 0);

		Assert.Equal(2, w.HostExecutions.Value);
		Assert.Single(w.G1Events);
		Assert.Single(w.G2Events);
	}

	[Theory]
	[MemberData(nameof(EntityEventBehaviorData.MachineKinds), MemberType = typeof(EntityEventBehaviorData))]
	public void DoubleTriggerRace_RelaysOnlyAcceptedReports(EntityEventKind kind)
	{
		using var w = EntityEventSimWorld.Create();

		w.Trigger(w.G1, kind, 10.1f, 20.2f, extra: 1);
		var exact = EntityEventProfiles.IsPlacedHazard(kind);
		w.Trigger(w.G2, kind, exact ? 10.1f : 10.8f, exact ? 20.2f : 20.9f, extra: 2);

		var oneShot = EntityEventArchives.IsOneShot(kind);
		Assert.Equal(oneShot ? 1 : 2, w.HostExecutions.Value);
		Assert.Equal(1, Assert.Single(w.G2Events).Extra);
		if (oneShot)
		{
			Assert.Empty(w.G1Events);
		}
		else
		{
			Assert.Equal(2, Assert.Single(w.G1Events).Extra);
		}
	}
}
