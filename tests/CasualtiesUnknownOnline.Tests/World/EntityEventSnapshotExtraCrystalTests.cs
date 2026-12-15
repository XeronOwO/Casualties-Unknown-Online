using CasualtiesUnknownOnline.Runtime.Protocol;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

/// <summary>
/// A late joiner sees the first committed payload, even when another report differs.
/// Shard: crystal entities (a partition of the archive — no row is duplicated;
/// see <see cref="EntityEventBehaviorData"/>). One row per archived kind in this shard.
/// </summary>
[Trait("Category", "Integration")]
public class EntityEventSnapshotExtraCrystalTests
{
	[Theory]
	[MemberData(nameof(EntityEventBehaviorData.CrystalOneShotKinds), MemberType = typeof(EntityEventBehaviorData))]
	public void OneShot_SnapshotCarriesFirstExtra(EntityEventKind kind)
	{
		using var w = EntityEventSimWorld.Create();

		w.HostChannel.ReportTrapConsumed(kind, 30f, 40f, extra: 25);
		w.HostChannel.ReportTrapConsumed(kind, 30f, 40f, extra: 50);
		w.SendCheckpoint(w.G1);

		var consumed = Assert.Single(Assert.Single(w.Snapshots(w.G1)));
		Assert.Equal(kind, consumed.Kind);
		Assert.Equal(25, consumed.Extra);
		Assert.True(consumed.ExactPlacement);
		Assert.Equal(30f, consumed.Position.X);
		Assert.Equal(40f, consumed.Position.Y);
	}

	[Theory]
	[MemberData(nameof(EntityEventBehaviorData.CrystalOneShotKinds), MemberType = typeof(EntityEventBehaviorData))]
	public void TwoCrystalMountsInOneCellSurviveARepeatedCheckpoint(EntityEventKind kind)
	{
		using var w = EntityEventSimWorld.Create();
		w.HostChannel.ReportTrapConsumed(kind, 10.125f, -12.25f, extra: 1);
		w.HostChannel.ReportTrapConsumed(kind, 10.75f, -12.25f, extra: 2);
		w.SendCheckpoint(w.G1);
		w.SendCheckpoint(w.G1);
		Assert.Equal(2, w.Snapshots(w.G1).Count);
		Assert.All(w.Snapshots(w.G1), rows =>
		{
			Assert.Equal(2, rows.Count);
			Assert.Contains(rows, row => row.ExactPlacement && row.Position.X == 10.125f && row.Extra == 1);
			Assert.Contains(rows, row => row.ExactPlacement && row.Position.X == 10.75f && row.Extra == 2);
		});
	}
}
