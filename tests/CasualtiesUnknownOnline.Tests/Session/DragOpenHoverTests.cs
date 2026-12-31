using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public class DragOpenHoverTests
{
	[Fact]
	public void TheFirstFrameAlreadyBelongsToTheHoverUntilItEndsOrTheWheelTakesOver()
	{
		var hover = new DragOpenHover();
		Assert.False(hover.Pending);
		Assert.False(hover.Advance(1, 0f));
		Assert.True(hover.Pending);
		Assert.False(hover.Advance(2, 0.2f));
		Assert.True(hover.Pending);
		hover.Reset();
		Assert.False(hover.Pending);
		Assert.False(hover.Advance(1, 2f));
		Assert.True(hover.Advance(1, 2.25f));
		Assert.False(hover.Pending);
	}

	[Fact]
	public void AContinuousVisitOpensOnceEvenWhenAccessIsDenied()
	{
		var hover = new DragOpenHover();
		Assert.False(hover.Advance(1, 2f));
		Assert.False(hover.Advance(1, 2.125f));
		Assert.Equal(0.5f, hover.Progress);
		Assert.True(hover.Advance(1, 2.25f));
		Assert.False(hover.Advance(1, 4f));
		Assert.Equal(1f, hover.Progress);
		hover.Reset();
		Assert.False(hover.Advance(1, 5f));
		Assert.True(hover.Advance(1, 5.3f));
	}

	[Fact]
	public void CrossingAnotherPlayerStartsOverForEachNewRecipient()
	{
		var hover = new DragOpenHover();
		Assert.False(hover.Advance(1, 1f));
		Assert.False(hover.Advance(2, 1.2f));
		Assert.False(hover.Advance(1, 1.3f));
		Assert.False(hover.Advance(1, 1.5f));
		Assert.True(hover.Advance(1, 1.6f));
		Assert.False(hover.Advance(2, 2f));
		Assert.Equal(0f, hover.Progress);
	}

	[Fact]
	public void LeavingTheBodyOrInterruptingTheDragDiscardsElapsedTime()
	{
		var hover = new DragOpenHover();
		Assert.False(hover.Advance(1, 0f));
		Assert.False(hover.Advance(1, 0.2f));
		hover.Reset();
		Assert.Equal(0f, hover.Progress);
		Assert.False(hover.Advance(1, 7f));
		Assert.False(hover.Advance(1, 7.1f));
		Assert.True(hover.Advance(1, 7.25f));
	}
}
