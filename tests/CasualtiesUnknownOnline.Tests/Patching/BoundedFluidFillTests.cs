using System;
using System.Collections.Generic;
using System.Reflection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

public sealed class BoundedFluidFillTests
{
	private delegate void Fill(ushort[,] blocks, byte[,] fluid, int x, int y, byte value, int limit);

	private static Fill Create()
	{
		var type = GameAssemblyHost.Adapter.GetType("CasualtiesUnknownOnline.GameAdapter.World.BoundedFluidFill", true)!;
		var method = type.GetMethod("Apply", BindingFlags.Instance | BindingFlags.NonPublic)!;
		return method.CreateDelegate<Fill>(Activator.CreateInstance(type));
	}

	[Fact]
	public void LimitsAreAtomicAndTheNextPoolStartsClean()
	{
		var fill = Create();
		var blocks = new ushort[5, 5];
		var liquid = new byte[5, 5];
		liquid[3, 1] = 9;
		blocks[2, 2] = 3;
		fill(blocks, liquid, 1, 2, 2, 2);
		Assert.Equal(0, liquid[1, 1]);
		Assert.Equal(0, liquid[1, 2]);
		fill(blocks, liquid, 1, 2, 2, 3);
		Assert.Equal(2, liquid[1, 1]);
		Assert.Equal(2, liquid[1, 2]);
		Assert.Equal(2, liquid[2, 1]);
		Assert.Equal(9, liquid[3, 1]);
		Assert.Equal(0, liquid[1, 3]);
		Assert.Equal(0, liquid[3, 2]);
	}

	[Fact]
	public void RepeatedFillsMatchNativeReachabilityAcrossSeedsShapesAndLimits()
	{
		var fill = Create();
		var random = new Random(1043);
		for (var round = 0; round < 100; round++)
		{
			var w = random.Next(2, 35);
			var h = random.Next(2, 35);
			var blocks = new ushort[w, h];
			var expected = new byte[w, h];
			for (var x = 0; x < w; x++)
			{
				for (var y = 0; y < h; y++)
				{
					blocks[x, y] = (ushort)(random.Next(4) == 0 ? 3 : 0);
					expected[x, y] = (byte)(random.Next(10) == 0 ? 7 : 0);
				}
			}
			var actual = (byte[,])expected.Clone();
			for (var step = 0; step < 60; step++)
			{
				var x = random.Next(-1, w + 1);
				var y = random.Next(-1, h + 1);
				var value = (byte)random.Next(0, 9);
				var limit = random.Next(-1, 129);
				var visited = new HashSet<(int X, int Y)>();
				Visit(x, y);
				if (visited.Count <= limit)
				{
					foreach (var cell in visited)
					{
						expected[cell.X, cell.Y] = value;
					}
				}
				fill(blocks, actual, x, y, value, limit);
				Assert.Equal(expected, actual);

				void Visit(int col, int row)
				{
					if (col < 1 || col >= w || row < 1 || row >= h || visited.Count > limit ||
						blocks[col, row] != 0 || expected[col, row] != 0 || !visited.Add((col, row)))
					{
						return;
					}
					Visit(col + 1, row);
					Visit(col - 1, row);
					Visit(col, row - 1);
				}
			}
		}
	}

	[Fact]
	public void DeepShaftDoesNotRecurseOrAllocatePerAttempt()
	{
		var fill = Create();
		var blocks = new ushort[2, 50001];
		var liquid = new byte[2, 50001];
		fill(blocks, liquid, 1, 50000, 5, 49999);
		Assert.Equal(0, liquid[1, 1]);
		var before = GC.GetAllocatedBytesForCurrentThread();
		fill(blocks, liquid, 1, 50000, 5, 50000);
		var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
		Assert.Equal(0, allocated);
		Assert.Equal(5, liquid[1, 1]);
		Assert.Equal(5, liquid[1, 50000]);
	}
}
