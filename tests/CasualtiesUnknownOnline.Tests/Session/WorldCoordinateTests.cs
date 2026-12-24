using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public sealed class WorldCoordinateTests
{
	[Theory]
	[InlineData(16, 10, -8f, -5f, 0, 0)]
	[InlineData(16, 10, 7.99f, 4.99f, 15, 9)]
	[InlineData(17, 11, 8.5f, 5.9f, 16, 10)]
	[InlineData(16, 10, -0.01f, 0f, 7, 5)]
	[InlineData(16, 10, 0f, -1.01f, 8, 3)]
	public void GridOriginAndEdgesRoundTrip(int width, int height, float x, float y, int col, int row)
	{
		var grid = new WorldCoordinates(width, height);
		Assert.True(grid.TryCell(new NetVector2(x, y), out var cell));
		Assert.Equal((col, row), cell);
		Assert.True(grid.TryCell(grid.Center(col, row), out var back));
		Assert.Equal(cell, back);
	}

	[Theory]
	[InlineData(8f, 0f)]
	[InlineData(-8.01f, 0f)]
	[InlineData(0f, 5f)]
	[InlineData(0f, -5.01f)]
	[InlineData(float.NaN, 0f)]
	[InlineData(0f, float.PositiveInfinity)]
	public void TheNativeClampCannotTurnAnInvalidPointIntoAnEdgeWrite(float x, float y)
	{
		Assert.False(new WorldCoordinates(16, 10).TryCell(new NetVector2(x, y), out _));
	}

	[Theory]
	[InlineData("-1", -0.5f)]
	[InlineData("-1.0", -1f)]
	[InlineData("0", 0.5f)]
	[InlineData("2.125", 2.125f)]
	[InlineData("~", 0.25f)]
	[InlineData("~-2", -1.75f)]
	public void IntegerCentersAndExactOffsets(string token, float target)
	{
		Assert.True(WorldCoordinates.TryAxis(token, 0.25f, out var value));
		Assert.Equal(target, value);
	}

	[Theory]
	[InlineData(-1f, 0f)]
	[InlineData(313.12344f, -5.123456f)]
	[InlineData(-0.000027f, 18.25f)]
	public void CopiedPointKeepsIntegerAxesExact(float x, float y)
	{
		var parts = WorldCoordinates.TeleportCommand(new NetVector2(x, y)).Split(' ');
		Assert.Equal("/tp", parts[0]);
		Assert.Equal(3, parts.Length);
		Assert.True(WorldCoordinates.TryAxis(parts[1], 3.25f, out var copiedX));
		Assert.True(WorldCoordinates.TryAxis(parts[2], 4.75f, out var copiedY));
		Assert.Equal((x, y), (copiedX, copiedY));
	}
}
