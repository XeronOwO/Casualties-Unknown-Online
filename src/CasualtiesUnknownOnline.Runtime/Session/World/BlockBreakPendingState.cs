using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>
/// The block-break report state machine (PURE — no Unity, the frame and
/// coordinates are explicit inputs): a local break spans two frames — the
/// DamageBlock postfix sees the block gone and holds the report, the drops'
/// Item.Start (the NEXT frame) folds each drop in, the frame-end flush sends
/// ONE BlockDamagedMsg carrying the break + all drops. Every change is a
/// transition, failure paths are explicit (world left → Reset). The GameAdapter
/// feeds the game inputs (world coordinates, Time.frameCount) and reads the
/// flushed payload — this machine is what the tests lock.
/// </summary>
internal sealed class BlockBreakPendingState
{
	internal sealed record Break(int CellX, int CellY, float Dmg, bool MetalBonus, long Op, int Frame)
	{
		internal List<BlockDropEntryMsg> Drops { get; } = [];
		internal List<TrapDropEntryMsg> BuildingDrops { get; } = [];
	}

	private readonly Queue<Break> _pending = new();
	private readonly Dictionary<(int X, int Y), Break> _byCell = [];

	internal int Count => _pending.Count;

	internal void EnterBreak(int cellX, int cellY, float dmg, bool metalBonus, long op, int currentFrame)
	{
		var report = new Break(cellX, cellY, dmg, metalBonus, op, currentFrame);
		_pending.Enqueue(report);
		_byCell[(cellX, cellY)] = report;
	}

	/// <summary>Use the cell from DamageBlock, even if the item has moved before Start.</summary>
	internal bool TryAddDrop(BlockDropEntryMsg drop, int cellX, int cellY)
	{
		if (!_byCell.TryGetValue((cellX, cellY), out var pending))
		{
			return false;
		}

		pending.Drops.Add(drop);
		return true;
	}

	/// <summary>Broken → stays Broken: one building-death drop's Item.Start ran (a
	/// requireGround building lost its support block in the same break) — fold
	/// it in so the break and the building drops share one message/verdict, but
	/// ONLY when that building stood on THIS break's cell. The host judges a
	/// report's building drops against the tables of the buildings that lost
	/// support at the report's own cell, so a drop from a building elsewhere is
	/// refused there and the breaker destroys an item it really rolled. False in
	/// both shapes (no break pending, or a break pending under another cell) —
	/// the drop then falls back to a standalone spawn report.</summary>
	internal bool TryAddBuildingDrop(TrapDropEntryMsg drop, int supportCellX, int supportCellY)
	{
		if (!_byCell.TryGetValue((supportCellX, supportCellY), out var pending))
		{
			return false;
		}

		pending.BuildingDrops.Add(drop);
		return true;
	}

	/// <summary>A drop destroyed before publication never entered the world ledger. Keep
	/// the break itself, including older breaks superseded in the cell index.</summary>
	internal bool TryDiscardDrop(ulong itemId)
	{
		foreach (var pending in _pending)
		{
			var index = pending.Drops.FindIndex(drop => drop.ItemId == itemId);
			if (index >= 0)
			{
				pending.Drops.RemoveAt(index);
				return true;
			}

			index = pending.BuildingDrops.FindIndex(drop => drop.ItemId == itemId);
			if (index >= 0)
			{
				pending.BuildingDrops.RemoveAt(index);
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// Reports leave in native break order. A same-frame flush is
	/// refused: the drops' Item.Start only runs the frame AFTER the break —
	/// flushing early would send the break with half its drops (the rest would
	/// then report as standalone spawns and split the verdict).
	/// </summary>
	internal bool TryFlush(int currentFrame, out Break flushed)
	{
		if (_pending.Count == 0 || currentFrame <= _pending.Peek().Frame)
		{
			flushed = null!;
			return false;
		}

		flushed = RemoveFirst();
		return true;
	}

	/// <summary>Return each cancelled operation to the trace on exit or descent.</summary>
	internal bool TryReset(out long op)
	{
		if (_pending.Count == 0)
		{
			op = 0;
			return false;
		}

		op = RemoveFirst().Op;
		return true;
	}

	private Break RemoveFirst()
	{
		var report = _pending.Dequeue();
		var cell = (report.CellX, report.CellY);
		if (ReferenceEquals(_byCell[cell], report))
		{
			_byCell.Remove(cell);
		}
		return report;
	}
}
