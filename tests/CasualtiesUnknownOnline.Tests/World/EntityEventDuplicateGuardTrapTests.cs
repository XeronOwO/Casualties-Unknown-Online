using CasualtiesUnknownOnline.Runtime.Protocol;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

/// <summary>
/// A duplicate one-shot neither executes nor relays again. Repeatables do both twice.
/// Shard: trap/hazard entities (a partition of the archive — no row is duplicated;
/// see <see cref="EntityEventBehaviorData"/>). One row per archived kind in this shard.
/// </summary>
[Trait("Category", "Integration")]
public class EntityEventDuplicateGuardTrapTests
{
	[Theory]
	[MemberData(nameof(EntityEventBehaviorData.TrapKinds), MemberType = typeof(EntityEventBehaviorData))]
	public void DuplicateReport_GuardPerKind(EntityEventKind kind)
	{
		using var w = EntityEventSimWorld.Create();

		var hostOwned = kind == EntityEventKind.MineExploded;
		var source = hostOwned ? w.Host : w.G1;
		w.Trigger(source, kind, 10f, 20f, extra: 7);
		w.Trigger(source, kind, 10f, 20f, extra: 7); // a retransmit

		var accepted = EntityEventArchives.IsOneShot(kind) || kind == EntityEventKind.MinePressed ? 1 : 2;
		Assert.Equal(hostOwned ? 0 : accepted, w.HostExecutions.Value);
		Assert.Equal(hostOwned ? 1 : 0, w.G1Events.Count);
		Assert.Equal(accepted, w.G2Events.Count);
		Assert.Equal(accepted, w.ReplaysOf(w.G2, kind));
	}
}
