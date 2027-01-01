using System;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>Reusable scratch space for the native left/right/down liquid placement rule.
/// A pool exceeding the limit is rejected in full, even when only one more cell is reachable.</summary>
internal sealed class BoundedFluidFill
{
	private bool[,] _seen = new bool[0, 0];
	private (int X, int Y)[] _pool = [];

	internal void Apply(ushort[,] blocks, byte[,] liquid, int x, int y, byte value, int limit)
	{
		var width = blocks.GetLength(0);
		var height = blocks.GetLength(1);
		if (x < 1 || y < 1 || x >= width || y >= height || limit < 1 || value == 0
			|| blocks[x, y] != 0 || liquid[x, y] != 0)
		{
			return;
		}

		if (_seen.GetLength(0) != width || _seen.GetLength(1) != height)
		{
			_seen = new bool[width, height];
		}

		// The queue doubles as the commit list. No cell is written until the
		// whole pool fits, and neither the world nor its arrays escape this call.
		var count = 0;
		Visit(x, y);
		var fits = true;
		for (var i = 0; i < count; i++)
		{
			var cell = _pool[i];
			if (!Visit(cell.X + 1, cell.Y) || !Visit(cell.X - 1, cell.Y) || !Visit(cell.X, cell.Y - 1))
			{
				fits = false;
				break;
			}
		}
		for (var i = 0; i < count; i++)
		{
			var cell = _pool[i];
			_seen[cell.X, cell.Y] = false;
			if (fits)
			{
				liquid[cell.X, cell.Y] = value;
			}
		}

		bool Visit(int col, int row)
		{
			if (col < 1 || col >= width || row < 1 || _seen[col, row]
				|| blocks[col, row] != 0 || liquid[col, row] != 0)
			{
				return true;
			}
			if (count == limit)
			{
				return false;
			}
			if (count == _pool.Length)
			{
				Array.Resize(ref _pool, Math.Max(64, count * 2));
			}
			_seen[col, row] = true;
			_pool[count++] = (col, row);
			return true;
		}
	}
}
