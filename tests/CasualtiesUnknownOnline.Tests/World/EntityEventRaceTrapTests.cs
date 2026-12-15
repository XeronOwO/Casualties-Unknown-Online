using CasualtiesUnknownOnline.Runtime.Protocol;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

/// <summary>
/// Two guests race in the same cell. Only accepted triggers reach the other guest.
/// Shard: trap/hazard entities (a partition of the archive — no row is duplicated;
/// see <see cref="EntityEventBehaviorData"/>). One row per archived kind in this shard.
/// </summary>
[Trait("Category", "Integration")]
public class EntityEventRaceTrapTests
{
	[Theory]
	[MemberData(nameof(EntityEventBehaviorData.TrapKinds), MemberType = typeof(EntityEventBehaviorData))]
	public void DoubleTriggerRace_RelaysOnlyAcceptedReports(EntityEventKind kind)
	{
		using var w = EntityEventSimWorld.Create();

		w.Trigger(w.G1, kind, 10.1f, 20.2f, extra: 1);
		w.Trigger(w.G2, kind, 10.8f, 20.9f, extra: 2);

		if (kind == EntityEventKind.MineExploded)
		{
			Assert.Equal(0, w.HostExecutions.Value);
			Assert.Empty(w.G1Events);
			Assert.Empty(w.G2Events);
			w.Trigger(w.Host, kind, 10f, 20f);
			Assert.Equal(kind, Assert.Single(w.G1Events).Kind);
			Assert.Equal(kind, Assert.Single(w.G2Events).Kind);
			return;
		}

		var oneShot = EntityEventArchives.IsOneShot(kind) || kind == EntityEventKind.MinePressed;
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
