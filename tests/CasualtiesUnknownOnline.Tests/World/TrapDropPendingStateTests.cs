using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

public class TrapDropPendingStateTests
{
	private readonly WorldGenerationMsg _generation = new() { RunEpoch = 1, LayerIndex = 2 };
	[Fact]
	public void ShakingCrystalKeepsItsMountButUsesTheNativeBlastCentreForTheLiveRoll()
	{
		var state = new TrapDropPendingState();
		state.Enter(EntityEventKind.CrystalUnstableExploded, 10.875f, 20f, 0, 10, _generation, new(11.125f, 20));
		state.Enter(EntityEventKind.CrystalFragileBroken, 11.1f, 20f, 0, 10, _generation, new(10.975f, 20));
		Assert.True(state.TryAddDrop(NewDrop(51, 11.125f, 20f), _generation));
		Assert.True(state.TryFlush(12, out var reports));
		var explosion = Assert.Single(reports, row => row.Kind == EntityEventKind.CrystalUnstableExploded);
		Assert.Equal(10.875f, explosion.Position.X);
		Assert.Equal(11.125f, explosion.BlastPoint!.X);
		Assert.Equal(51UL, Assert.Single(explosion.Drops).ItemId);
		Assert.Null(Assert.Single(reports, row => row.Kind == EntityEventKind.CrystalFragileBroken).BlastPoint);
		Assert.True(EntityEventProfiles.ValidLaunch(explosion, host: false));
		explosion.BlastPoint.X = 14f;
		Assert.False(EntityEventProfiles.ValidLaunch(explosion, host: false));
		explosion.BlastPoint.X = float.NaN;
		Assert.False(EntityEventProfiles.ValidLaunch(explosion, host: false));
	}

	[Fact]
	public void TryAddDrop_WithoutPending_ReturnsFalse()
	{
		var state = new TrapDropPendingState();

		Assert.False(state.TryAddDrop(NewDrop(1, 0f, 0f), _generation));
	}

	[Fact]
	public void Enter_TracksPendingAndRejectsDuplicateAtSamePosition()
	{
		var state = new TrapDropPendingState();
		state.Enter(EntityEventKind.MineExploded, 1f, 2f, 0, 10, _generation);
		state.Enter(EntityEventKind.MineExploded, 1.2f, 2.1f, 0, 10, _generation);

		Assert.Equal(1, state.Count);
	}

	[Theory]
	[InlineData(-0.2f, 0.2f)]
	[InlineData(0.125f, 0.875f)]
	public void AdjacentTriggersHaveIndependentDropsEvenInsideTheMatchingRadius(float leftX, float rightX)
	{
		var pending = new TrapDropPendingState();
		pending.Enter(EntityEventKind.CrystalFragileBroken, leftX, 0, 0, 1, _generation);
		pending.Enter(EntityEventKind.CrystalFragileBroken, rightX, 0, 0, 1, _generation);
		Assert.True(pending.TryAddDrop(NewDrop(7, rightX - 0.1f, 0), _generation));
		Assert.True(pending.TryAddDrop(NewDrop(8, leftX + 0.1f, 0), _generation));
		Assert.True(pending.TryFlush(3, out var events));
		Assert.Collection(events, left => Assert.Equal(8ul, Assert.Single(left.Drops).ItemId),
			right => Assert.Equal(7ul, Assert.Single(right.Drops).ItemId));
	}

	[Fact]
	public void SameCellInNewLayer_CannotDonateDropsToAnOlderTrigger()
	{
		var pending = new TrapDropPendingState();
		pending.Enter(EntityEventKind.CrystalFragileBroken, 0, 0, 0, 1, _generation);
		_generation.LayerIndex++;
		Assert.False(pending.TryAddDrop(NewDrop(6, 0, 0), _generation));
		pending.Enter(EntityEventKind.CrystalFragileBroken, 0, 0, 0, 2, _generation);
		Assert.True(pending.TryAddDrop(NewDrop(7, 0, 0), _generation));
		Assert.True(pending.TryFlush(4, out var events));
		Assert.Collection(events, old =>
		{
			Assert.Equal(2, old.Generation!.LayerIndex);
			Assert.Empty(old.Drops);
		}, current => Assert.Equal(7ul, Assert.Single(current.Drops).ItemId));
	}

	[Fact]
	public void TryAddDrop_MatchesNearestPendingTrap()
	{
		var state = new TrapDropPendingState();
		state.Enter(EntityEventKind.MineExploded, 0f, 0f, 0, 10, _generation);
		state.Enter(EntityEventKind.TurretSelfDestructed, 100f, 100f, 0, 10, _generation);

		Assert.True(state.TryAddDrop(NewDrop(7, 1f, 1f), _generation));
		Assert.True(state.TryFlush(12, out var events));

		var mine = Assert.Single(events, e => e.Kind == EntityEventKind.MineExploded);
		Assert.Single(mine.Drops);
		var turret = Assert.Single(events, e => e.Kind == EntityEventKind.TurretSelfDestructed);
		Assert.Empty(turret.Drops);
	}

	[Fact]
	public void TryFlush_WaitsHoldFramesAndReturnsCollectedDrops()
	{
		var state = new TrapDropPendingState();
		state.Enter(EntityEventKind.CrystalUnstableExploded, 3f, 4f, 2, 10, _generation);
		Assert.True(state.TryAddDrop(NewDrop(9, 3f, 4f), _generation));

		Assert.False(state.TryFlush(11, out _));
		Assert.True(state.TryFlush(12, out var events));

		var evt = Assert.Single(events);
		Assert.Equal(EntityEventKind.CrystalUnstableExploded, evt.Kind);
		Assert.Equal(3f, evt.Position.X);
		Assert.Equal(4f, evt.Position.Y);
		Assert.Equal(2, evt.Extra);
		Assert.Single(evt.Drops);
		Assert.Equal(9ul, evt.Drops[0].ItemId);
	}

	[Fact]
	public void DestroyingAnUnsentDrop_KeepsTheExplosionAndItsSurvivingDrop()
	{
		var state = new TrapDropPendingState();
		state.Enter(EntityEventKind.MineExploded, 3f, 4f, 0, 10, _generation);
		Assert.True(state.TryAddDrop(NewDrop(8, 3f, 4f), _generation));
		Assert.True(state.TryAddDrop(NewDrop(9, 3f, 4f), _generation));

		Assert.True(state.TryDiscardDrop(8));
		Assert.False(state.TryDiscardDrop(8));
		Assert.True(state.TryFlush(12, out var events));
		var explosion = Assert.Single(events);
		Assert.Equal(EntityEventKind.MineExploded, explosion.Kind);
		Assert.Equal(9ul, Assert.Single(explosion.Drops).ItemId);
		Assert.False(state.TryDiscardDrop(9));
	}

	[Fact]
	public void Reset_ClearsPending()
	{
		var state = new TrapDropPendingState();
		state.Enter(EntityEventKind.MineExploded, 0f, 0f, 0, 10, _generation);

		state.Reset();

		Assert.Equal(0, state.Count);
		Assert.False(state.TryFlush(12, out _));
	}

	private static TrapDropEntryMsg NewDrop(ulong itemId, float x, float y) =>
		new()
		{
			ItemId = itemId,
			Position = new NetVector2Msg(x, y),
		};
}
