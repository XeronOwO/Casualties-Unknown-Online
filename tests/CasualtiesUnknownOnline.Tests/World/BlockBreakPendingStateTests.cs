using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

/// <summary>
/// The block-break report state machine (BlockBreakPendingState): a local
/// break holds its report one frame for the drops (the break + drops go out as
/// ONE BlockDamagedMsg — one message, one verdict), the flush is refused on the
/// break frame itself (the drops' Item.Start runs the frame AFTER the break),
/// and a world-left resets it so the operation trace stays balanced. Frame and
/// coordinates are explicit inputs.
/// </summary>
public class BlockBreakPendingStateTests
{
	private const int BreakFrame = 100;
	private const long Op = 777;

	private static BlockDropEntryMsg Drop(ulong itemId) => new()
	{
		ItemId = itemId,
		Item = new CharacterItemMsg { ItemId = "water" },
		Position = new NetVector2Msg { X = 1f, Y = 2f },
		Velocity = new NetVector2Msg { X = 0f, Y = 0f },
	};

	private static TrapDropEntryMsg BuildingDrop(ulong itemId) => new()
	{
		ItemId = itemId,
		Item = new CharacterItemMsg { ItemId = "metalscrap" },
		Position = new NetVector2Msg { X = 1f, Y = 2f },
		Velocity = new NetVector2Msg { X = 3f, Y = -4f },
		FreshItemDrop = true,
	};

	[Fact]
	public void EnterBreak_CurrentBroken()
	{
		var state = new BlockBreakPendingState();

		state.EnterBreak(5, -3, 40f, true, Op, BreakFrame);

		Assert.Equal(1, state.Count);
	}

	[Fact]
	public void EnterBreak_ThenSameFrameFlush_Refused()
	{
		var state = new BlockBreakPendingState();
		state.EnterBreak(5, -3, 40f, true, Op, BreakFrame);

		// The drops' Item.Start runs NEXT frame — flushing now sends half the drops.
		Assert.False(state.TryFlush(BreakFrame, out _));
		Assert.Equal(1, state.Count);
	}

	[Fact]
	public void EnterBreak_ThenNextFrameFlush_ReturnsFullPayload()
	{
		var state = new BlockBreakPendingState();
		state.EnterBreak(5, -3, 40f, true, Op, BreakFrame);
		Assert.True(state.TryAddDrop(Drop(1), 5, -3));
		Assert.True(state.TryAddDrop(Drop(2), 5, -3));

		Assert.True(state.TryFlush(BreakFrame + 1, out var flushed));
		Assert.Equal(5, flushed.CellX);
		Assert.Equal(-3, flushed.CellY);
		Assert.Equal(40f, flushed.Dmg);
		Assert.True(flushed.MetalBonus, "the bonus-metal flag must survive the pending hold");
		Assert.Equal(Op, flushed.Op);
		Assert.Equal(2, flushed.Drops.Count);
		Assert.Equal(0, state.Count);
	}

	[Fact]
	public void DestroyBeforeFlush_DiscardsOnlyTheUnsentDropAndKeepsBreakOrder()
	{
		var state = new BlockBreakPendingState();
		state.EnterBreak(5, -3, 40f, true, Op, BreakFrame);
		Assert.True(state.TryAddDrop(Drop(1), 5, -3));
		Assert.True(state.TryAddBuildingDrop(BuildingDrop(2), 5, -3));
		state.EnterBreak(5, -3, 10f, false, Op + 1, BreakFrame);
		Assert.True(state.TryAddDrop(Drop(3), 5, -3));
		Assert.True(state.TryAddBuildingDrop(BuildingDrop(4), 5, -3));

		Assert.True(state.TryDiscardDrop(2));
		Assert.False(state.TryDiscardDrop(2));
		Assert.True(state.TryDiscardDrop(3));
		Assert.False(state.TryDiscardDrop(5));
		Assert.False(state.TryFlush(BreakFrame, out _));
		Assert.True(state.TryFlush(BreakFrame + 1, out var first));
		Assert.Equal(Op, first.Op);
		Assert.Equal(1UL, Assert.Single(first.Drops).ItemId);
		Assert.Empty(first.BuildingDrops);
		Assert.True(state.TryFlush(BreakFrame + 1, out var second));
		Assert.Equal(Op + 1, second.Op);
		Assert.Empty(second.Drops);
		Assert.Equal(4UL, Assert.Single(second.BuildingDrops).ItemId);
		Assert.False(state.TryDiscardDrop(4));
	}

	[Fact]
	public void DestroyLastBuildingDrop_StillReportsTheBrokenCell()
	{
		var state = new BlockBreakPendingState();
		state.EnterBreak(5, -3, 40f, true, Op, BreakFrame);
		Assert.True(state.TryAddBuildingDrop(BuildingDrop(9), 5, -3));
		Assert.True(state.TryDiscardDrop(9));
		Assert.True(state.TryFlush(BreakFrame + 1, out var report));
		Assert.Equal((5, -3), (report.CellX, report.CellY));
		Assert.Empty(report.BuildingDrops);
		Assert.Empty(report.Drops);
	}

	[Fact]
	public void Flush_Twice_SecondRefused()
	{
		var state = new BlockBreakPendingState();
		state.EnterBreak(5, -3, 40f, true, Op, BreakFrame);
		Assert.True(state.TryFlush(BreakFrame + 1, out _));

		Assert.False(state.TryFlush(BreakFrame + 2, out _));
	}

	[Fact]
	public void Flush_WithoutBreak_Refused()
	{
		var state = new BlockBreakPendingState();

		Assert.False(state.TryFlush(0, out _));
	}

	[Fact]
	public void TryAddDrop_WithoutBreak_False()
	{
		var state = new BlockBreakPendingState();

		// The drop falls back to a standalone spawn report.
		Assert.False(state.TryAddDrop(Drop(1), 5, -3));
	}

	[Fact]
	public void TryAddDrop_FoldsIntoThePendingList()
	{
		var state = new BlockBreakPendingState();
		state.EnterBreak(5, -3, 40f, true, Op, BreakFrame);

		Assert.True(state.TryAddDrop(Drop(1), 5, -3));
		Assert.True(state.TryAddDrop(Drop(2), 5, -3));

		state.TryFlush(BreakFrame + 1, out var flushed);
		Assert.Equal(2, flushed.Drops.Count);
	}

	[Fact]
	public void TryAddBuildingDrop_FoldsIntoThePendingList()
	{
		var state = new BlockBreakPendingState();
		state.EnterBreak(5, -3, 40f, true, Op, BreakFrame);

		Assert.True(state.TryAddBuildingDrop(BuildingDrop(9), 5, -3));
		Assert.True(state.TryAddBuildingDrop(BuildingDrop(10), 5, -3));

		state.TryFlush(BreakFrame + 1, out var flushed);
		Assert.Equal(2, flushed.BuildingDrops.Count);
		Assert.Equal(9ul, flushed.BuildingDrops[0].ItemId);
		Assert.Equal(10ul, flushed.BuildingDrops[1].ItemId);
		Assert.True(flushed.BuildingDrops[0].FreshItemDrop);
	}

	[Fact]
	public void TryAddBuildingDrop_FromAnotherCell_IsNotFolded()
	{
		// A building that died somewhere else inside this break's one-frame window is
		// NOT this break's death: the host judges the report's building drops against
		// the buildings that lost support at the REPORT's cell, so folding a foreign
		// drop in would have it refused there and cost the breaker a real item.
		var state = new BlockBreakPendingState();
		state.EnterBreak(5, -3, 40f, true, Op, BreakFrame);

		Assert.False(state.TryAddBuildingDrop(BuildingDrop(9), 6, -3));
		Assert.False(state.TryAddBuildingDrop(BuildingDrop(10), 5, -2));

		state.TryFlush(BreakFrame + 1, out var flushed);
		Assert.Empty(flushed.BuildingDrops);
	}

	[Fact]
	public void TryAddBuildingDrop_FoldsOnlyTheCellsOwnDrops()
	{
		var state = new BlockBreakPendingState();
		state.EnterBreak(5, -3, 40f, true, Op, BreakFrame);

		Assert.False(state.TryAddBuildingDrop(BuildingDrop(8), 4, -3));
		Assert.True(state.TryAddBuildingDrop(BuildingDrop(9), 5, -3));

		state.TryFlush(BreakFrame + 1, out var flushed);
		Assert.Single(flushed.BuildingDrops);
		Assert.Equal(9ul, flushed.BuildingDrops[0].ItemId);
	}

	[Fact]
	public void TryAddBuildingDrop_WithoutBreak_False()
	{
		var state = new BlockBreakPendingState();

		// The building drop falls back to a standalone spawn report.
		Assert.False(state.TryAddBuildingDrop(BuildingDrop(1), 5, -3));
	}

	[Fact]
	public void TryReset_CancelsAndReturnsOp()
	{
		var state = new BlockBreakPendingState();
		state.EnterBreak(5, -3, 40f, true, Op, BreakFrame);

		Assert.True(state.TryReset(out var resetOp));
		Assert.Equal(Op, resetOp);
		Assert.Equal(0, state.Count);
	}

	[Fact]
	public void TryReset_WithoutBreak_False()
	{
		var state = new BlockBreakPendingState();

		Assert.False(state.TryReset(out _));
	}

	[Fact]
	public void ConsecutiveFrames_PublishOnlyMatureReportsWithTheirOwnDrops()
	{
		var state = new BlockBreakPendingState();
		state.EnterBreak(1, 1, 10f, false, 11, BreakFrame);
		Assert.True(state.TryAddBuildingDrop(BuildingDrop(7), 1, 1));
		state.EnterBreak(2, 2, 20f, true, Op, BreakFrame + 1);
		Assert.True(state.TryAddDrop(Drop(8), 1, 1));
		Assert.True(state.TryAddDrop(Drop(9), 2, 2));
		Assert.False(state.TryAddDrop(Drop(10), 1, 2));
		Assert.Equal(2, state.Count);
		Assert.True(state.TryFlush(BreakFrame + 1, out var first));
		Assert.Equal(11, first.Op);
		Assert.Equal(7ul, Assert.Single(first.BuildingDrops).ItemId);
		Assert.Equal(8ul, Assert.Single(first.Drops).ItemId);
		Assert.False(state.TryFlush(BreakFrame + 1, out _));

		Assert.True(state.TryFlush(BreakFrame + 2, out var flushed));
		Assert.Equal(2, flushed.CellX);
		Assert.Equal(20f, flushed.Dmg);
		Assert.True(flushed.MetalBonus);
		Assert.Equal(9ul, Assert.Single(flushed.Drops).ItemId);
		Assert.Empty(flushed.BuildingDrops);
		Assert.Equal(Op, flushed.Op);
		Assert.Equal(0, state.Count);
	}

	[Fact]
	public void SameFrameBurrow_RetainsAllSupportDropsAndResetsAllCells()
	{
		var state = new BlockBreakPendingState();
		for (var i = 0; i < 4; i++)
		{
			state.EnterBreak(3, i, 10f, false, Op + i, BreakFrame);
		}
		Assert.True(state.TryAddBuildingDrop(BuildingDrop(12), 3, 1));
		Assert.True(state.TryAddBuildingDrop(BuildingDrop(11), 3, 0));
		Assert.True(state.TryFlush(BreakFrame + 1, out var first));
		Assert.True(state.TryFlush(BreakFrame + 1, out var second));
		Assert.Equal(11ul, Assert.Single(first.BuildingDrops).ItemId);
		Assert.Equal(12ul, Assert.Single(second.BuildingDrops).ItemId);
		Assert.True(state.TryReset(out var third));
		Assert.True(state.TryReset(out var fourth));
		Assert.Equal(Op + 2, third);
		Assert.Equal(Op + 3, fourth);
		Assert.False(state.TryAddBuildingDrop(BuildingDrop(13), 3, 2));
		Assert.False(state.TryFlush(BreakFrame + 2, out _));
	}

	[Fact]
	public void ReplacedCell_RetiringFirstBreakKeepsTheNewBreakAddressable()
	{
		var state = new BlockBreakPendingState();
		state.EnterBreak(0, 0, 1, false, Op, BreakFrame);
		state.EnterBreak(0, 0, 2, true, Op + 1, BreakFrame + 1);
		Assert.True(state.TryFlush(BreakFrame + 1, out var old));
		Assert.True(state.TryAddDrop(Drop(1), 0, 0));
		Assert.True(state.TryFlush(BreakFrame + 2, out var current));
		Assert.Empty(old.Drops);
		Assert.Equal(1ul, Assert.Single(current.Drops).ItemId);
	}

	[Fact]
	public void FullSequence_BreakFoldFlushReset()
	{
		var state = new BlockBreakPendingState();
		state.EnterBreak(5, -3, 40f, true, Op, BreakFrame);
		Assert.True(state.TryAddDrop(Drop(1), 5, -3));
		Assert.True(state.TryFlush(BreakFrame + 1, out var flushed));
		Assert.Single(flushed.Drops);
		Assert.Equal(0, state.Count);

		// A new break starts clean.
		state.EnterBreak(9, 9, 50f, false, Op + 1, BreakFrame + 2);
		Assert.Equal(1, state.Count);
		Assert.True(state.TryReset(out var resetOp));
		Assert.Equal(Op + 1, resetOp);
	}
}
