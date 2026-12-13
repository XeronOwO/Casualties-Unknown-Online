using CasualtiesUnknownOnline.Runtime.Protocol;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

/// <summary>
/// A duplicate one-shot neither executes nor relays again. Repeatables do both twice.
/// Shard: machine/station entities (a partition of the archive — no row is duplicated;
/// see <see cref="EntityEventBehaviorData"/>). One row per archived kind in this shard.
/// </summary>
[Trait("Category", "Integration")]
public class EntityEventDuplicateGuardMachineTests
{
	[Theory]
	[MemberData(nameof(EntityEventBehaviorData.MachineKinds), MemberType = typeof(EntityEventBehaviorData))]
	public void DuplicateReport_GuardPerKind(EntityEventKind kind)
	{
		using var w = EntityEventSimWorld.Create();

		w.Trigger(w.G1, kind, 10f, 20f, extra: 7);
		w.Trigger(w.G1, kind, 10f, 20f, extra: 7); // a retransmit

		var accepted = EntityEventArchives.IsOneShot(kind) ? 1 : 2;
		Assert.Equal(accepted, w.HostExecutions.Value);
		Assert.Empty(w.G1Events);
		Assert.Equal(accepted, w.G2Events.Count);
		Assert.Equal(accepted, w.ReplaysOf(w.G2, kind));
	}
}
