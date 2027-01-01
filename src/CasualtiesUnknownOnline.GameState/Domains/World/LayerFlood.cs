using System;

namespace CasualtiesUnknownOnline.GameState.Domains.World;

/// <summary>One bit per cell the host actually flooded. Other liquids and player-built blocks are never overwritten.</summary>
public sealed record LayerFlood(int Width, int Height, byte[] Added)
{
	public bool IsValid => Width > 0 && Height > 0 && (long)Width * Height <= 4_194_304
		&& Added?.Length == (Width * Height + 7) / 8;

	public static LayerFlood Capture(byte[,] before, byte[,] after)
	{
		var width = before.GetLength(0);
		var height = before.GetLength(1);
		if (after.GetLength(0) != width || after.GetLength(1) != height)
		{
			throw new ArgumentException("Flood dimensions changed.", nameof(after));
		}
		var bits = new byte[(before.Length + 7) / 8];
		for (var x = 0; x < width; x++)
		{
			for (var y = 0; y < height; y++)
			{
				if (before[x, y] == 0 && after[x, y] == 1)
				{
					var cell = x * height + y;
					bits[cell >> 3] |= (byte)(1 << (cell & 7));
				}
			}
		}
		return new(width, height, bits);
	}

	public int Apply(byte[,] liquid, ushort[,] blocks, out int existingWater, out int protectedCells)
	{
		if (!IsValid || liquid.GetLength(0) != Width || liquid.GetLength(1) != Height
			|| blocks.GetLength(0) != Width || blocks.GetLength(1) != Height)
		{
			throw new ArgumentException("Flood does not match this layer.", nameof(liquid));
		}
		var count = 0;
		existingWater = 0;
		protectedCells = 0;
		for (var i = 0; i < Added.Length; i++)
		{
			var bits = Added[i];
			for (var cell = i * 8; bits != 0 && cell < liquid.Length; cell++, bits >>= 1)
			{
				if ((bits & 1) == 0)
				{
					continue;
				}
				var x = cell / Height;
				var y = cell % Height;
				if (liquid[x, y] == 1)
				{
					existingWater++;
				}
				else if (liquid[x, y] != 0 || blocks[x, y] != 0)
				{
					protectedCells++;
				}
				else
				{
					liquid[x, y] = 1;
					count++;
				}
			}
		}
		return count;
	}
}
