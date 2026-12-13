using CasualtiesUnknownOnline.Runtime.Session.Commands;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public class ConsoleScrollbackTests
{
	[Fact]
	public void InactiveTabCountsArrivalsWithoutMarkingThemReadOrMovingTheAnchor()
	{
		var history = new ConsoleScrollback();
		var a = new ConsoleLine(ConsoleLineKind.Info, "same", 1);
		var b = a with { };
		var c = a with { };
		Assert.Equal(2, history.Pending([a, b]));
		history.Measure([a, b], [48, 48], 48);
		history.Scroll(24);
		Assert.Equal(1, history.Pending([a, b, c]));
		Assert.Equal(24, history.Offset);
		history.Measure([a, b, c], [48, 48, 36], 48);
		Assert.Equal(60, history.Offset);
		Assert.Equal(1, history.Pending([a, b, c]));
		history.Follow();
		Assert.Equal(0, history.Pending([a, b, c]));
		Assert.Equal(0, history.Pending([]));
	}

	[Fact]
	public void WrappedMessagesPreserveReadingPositionEvenWhenTheBufferRolls()
	{
		var history = new ConsoleScrollback();
		var first = new ConsoleLine(ConsoleLineKind.Info, "same", 1);
		var second = first with { };
		var third = first with { };
		history.Measure([first, second, third], [24, 72, 24], 48);
		history.Scroll(24);
		var fourth = first with { };
		history.Measure([second, third, fourth], [72, 24, 48], 48);
		Assert.Equal(72, history.Offset);
		Assert.Equal(1, history.Unread);
		history.Measure([second, third, fourth], [72, 24, 48], 48);
		Assert.Equal(1, history.Unread);
		history.Follow();
		Assert.Equal(0, history.Offset);
		Assert.Equal(0, history.Unread);
	}

	[Fact]
	public void ViewClampsAtOldestAndReturnsToLiveOnResetOrResize()
	{
		var history = new ConsoleScrollback();
		var line = new ConsoleLine(ConsoleLineKind.Info, "long", 1);
		history.Measure([line], [144], 48);
		history.Scroll(400);
		Assert.Equal(96, history.Offset);
		history.Measure([line], [144], 200);
		Assert.Equal(0, history.Offset);
		history.Measure([line], [144], 48);
		history.Scroll(36);
		history.Measure([line with { }], [144], 48);
		Assert.Equal(0, history.Offset);
		Assert.Equal(0, history.Unread);
	}
}
