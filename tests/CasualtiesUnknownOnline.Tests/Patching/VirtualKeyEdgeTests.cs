using CasualtiesUnknownOnline.GameAdapter.Acceptance;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

public class VirtualKeyEdgeTests
{
	[Theory]
	[InlineData(9)]
	[InlineData(10)]
	[InlineData(13)]
	public void OnlyTheFirstReaderFrameSeesThePress(int firstFrame)
	{
		var key = new VirtualInput.ButtonState { Held = true, DownPending = true, DownFrame = 10 };
		Assert.True(key.ReadKeyDown(firstFrame));
		Assert.True(key.ReadKeyDown(firstFrame));
		Assert.False(key.ReadKeyDown(firstFrame + 1));
		Assert.False(key.ReadKeyDown(firstFrame + 2));
	}

	[Fact]
	public void ReleaseBeforeFirstReaderCancelsTheEstimatedEdge()
	{
		var key = new VirtualInput.ButtonState { DownFrame = 10, DownPending = false };
		Assert.False(key.ReadKeyDown(10));
		Assert.False(key.ReadKeyDown(11));
	}
}
