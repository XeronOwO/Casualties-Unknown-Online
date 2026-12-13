using CasualtiesUnknownOnline.Runtime.Protocol;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

/// <summary>
/// A late joiner sees the first committed payload, even when another report differs.
/// Shard: machine/station entities (a partition of the archive — no row is duplicated;
/// see <see cref="EntityEventBehaviorData"/>). One row per archived kind in this shard.
/// </summary>
[Trait("Category", "Integration")]
public class EntityEventSnapshotExtraMachineTests
{
	[Theory]
	[MemberData(nameof(EntityEventBehaviorData.MachineOneShotKinds), MemberType = typeof(EntityEventBehaviorData))]
	public void OneShot_SnapshotCarriesFirstExtra(EntityEventKind kind)
	{
		using var w = EntityEventSimWorld.Create();

		w.HostChannel.ReportTrapConsumed(kind, 30f, 40f, extra: 25);
		w.HostChannel.ReportTrapConsumed(kind, 30f, 40f, extra: 50);
		w.SendCheckpoint(w.G1);

		var consumed = Assert.Single(Assert.Single(w.Snapshots(w.G1)));
		Assert.Equal(kind, consumed.Kind);
		Assert.Equal(25, consumed.Extra);
	}
}
