using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public class DragWheelTests
{
	[Theory]
	[InlineData(-96, -64, "Backpack")]
	[InlineData(96, -64, "Medical")]
	[InlineData(-96, 64, "Backpack")]
	[InlineData(96, 64, "Medical")]
	[InlineData(-40, -92, "Backpack")]
	[InlineData(40, -92, "Medical")]
	[InlineData(10, 10, "None")]
	[InlineData(24, 12, "None")]
	[InlineData(-110, 110, "None")]
	[InlineData(110, 110, "None")]
	[InlineData(0, -90, "None")]
	[InlineData(0, 90, "None")]
	public void TheRingUsesDirectionAndDistanceIncludingItsGaps(float x, float y, string expected)
	{
		Assert.Equal(expected, DragWheelSelection.PartAt(x, y).ToString());
	}

	[Fact]
	public void DisabledHalvesKeepTheirDirectionAndCannotAccumulateDwell()
	{
		var wheel = new DragWheelSelection();
		wheel.Open(1, [1]);
		var left = new DragWheelHit(DragWheelSelection.PartAt(-95, 0));
		var right = new DragWheelHit(DragWheelSelection.PartAt(95, 0));
		Assert.Equal(DragWheelPart.None, wheel.Move(left, 0, -95, 0));
		Assert.Equal(DragWheelPart.None, wheel.Move(left, 0.3f, -95, 0, enabled: false));
		Assert.Equal(0f, wheel.Progress);
		Assert.Equal(DragWheelPart.None, wheel.Move(left, 0.6f, -95, 0));
		Assert.Equal(DragWheelPart.Backpack, wheel.Move(left, 0.9f, -95, 0));
		Assert.Equal(DragWheelPart.None, wheel.Move(right, 1f, 95, 0));
		Assert.Equal(DragWheelPart.Medical, wheel.Move(right, 1.3f, 95, 0));
	}

	[Fact]
	public void ScrollFollowsVisibleRowsAndCannotTriggerThePanelUnderThePointer()
	{
		var wheel = new DragWheelSelection();
		wheel.Open(5, [5, 6, 7]);
		var row = new DragWheelHit(DragWheelPart.Name, 5);
		var right = new DragWheelHit(DragWheelPart.Medical);
		wheel.Move(row, 0, 0, 154, scroll: -1);
		Assert.Equal(7UL, wheel.Target);
		wheel.Move(row, 1, 0, 154);
		wheel.Move(row, 2, 0, 154);
		Assert.Equal(7UL, wheel.Target);
		wheel.Move(default, 3, 0, 0, scroll: 1);
		Assert.Equal(5UL, wheel.Target);
		wheel.Move(right, 4, 90, 0);
		Assert.Equal(DragWheelPart.None, wheel.Move(right, 4.2f, 90, 0, scroll: 1));
		Assert.Equal(6UL, wheel.Target);
		Assert.Equal(DragWheelPart.None, wheel.Move(right, 5, 90, 0));
		Assert.Equal(DragWheelPart.None, wheel.Move(right, 6, 90, 0));
		wheel.Move(default, 7, 0, 0);
		wheel.Move(right, 8, 90, 0);
		Assert.Equal(DragWheelPart.Medical, wheel.Move(right, 8.5f, 90, 0));
		wheel.Open(7, [7]);
		wheel.Move(right, 9, 90, 0);
		Assert.Equal(DragWheelPart.Medical, wheel.Move(right, 10, 90, 0, scroll: 1));
		Assert.Equal(7UL, wheel.Target);
	}

	[Fact]
	public void SlowTraverseAcrossOneBodyNeverOpensAPanel()
	{
		var hover = new DragOpenHover();
		for (var i = 0; i < 32; i++)
		{
			Assert.False(hover.Advance(1, i * 0.05f, i * 2, 50));
		}

		Assert.True(hover.Advance(1, 1.85f, 62, 50));
	}

	[Fact]
	public void IdleCentreAndPassingThroughAnActionDoNothing()
	{
		var wheel = new DragWheelSelection();
		wheel.Open(1, [1]);
		Assert.Equal(DragWheelPart.None, wheel.Move(default, 1f, 0, 0));
		Assert.Equal(DragWheelPart.None, wheel.Move(default, 9f, 0, 0));
		Assert.Equal(DragWheelPart.None, wheel.Move(new(DragWheelPart.Backpack), 10f, 110, 0));
		Assert.Equal(DragWheelPart.None, wheel.Move(new(DragWheelPart.Backpack), 10.15f, 130, 0));
		Assert.Equal(DragWheelPart.None, wheel.Move(default, 10.23f, 0, 0));
		Assert.Equal(DragWheelPart.None, wheel.Move(new(DragWheelPart.Medical), 11f, -100, 0));
		Assert.Equal(DragWheelPart.Medical, wheel.Move(new(DragWheelPart.Medical), 11.24f, -99, 0));
	}

	[Fact]
	public void ExposedAndSharedRegionsSelectOnlyTheNamedBodyUntilExplicitlySwitched()
	{
		var hit = new DragTargetSelection();
		void Frame(float x)
		{
			hit.BeginFrame(x, 0);
			hit.Consider(7, -0.5f, 0, 1);
			hit.Consider(9, 0.5f, 0, 1);
			hit.EndFrame();
		}

		Frame(-1);
		Assert.Equal(7UL, Assert.Single(hit.Candidates));
		Frame(0);
		Assert.Equal(9UL, hit.Target);
		var wheel = new DragWheelSelection();
		wheel.Open(9, hit.Candidates);
		Frame(-1);
		Assert.Equal(9UL, wheel.Target);
		Assert.Equal(new ulong[] { 7, 9 }, wheel.Players);
		Assert.True(wheel.Lists(7));
		Assert.True(wheel.Lists(9));
		Assert.False(wheel.Lists(3));
		wheel.Move(new(DragWheelPart.Name, 7), 1, 0, 80);
		Assert.Equal(9UL, wheel.Target);
		wheel.Move(new(DragWheelPart.Name, 7), 1.25f, 0, 80);
		Assert.Equal(7UL, wheel.Target);
		wheel.Move(new(DragWheelPart.Name, 3), 2, 0, 80);
		wheel.Move(new(DragWheelPart.Name, 3), 2.3f, 0, 80);
		Assert.Equal(7UL, wheel.Target);
		wheel.Close();
		Assert.Equal(0UL, wheel.Target);
		Assert.Empty(wheel.Players);
		Assert.False(wheel.Lists(7));
	}

	[Fact]
	public void TheNamePrefixMatchesTheRosterEvenWhenOnlyOneOfTwoNamesIsUnderThePointer()
	{
		ulong[] roster = [10007, 20007, 11];
		static string Name(ulong id) => id == 11 ? "Kai" : id == 10007 ? "Mar" : " mar ";
		var labels = OnlineUiMemberLabel.ForRoster(roster, Name);
		Assert.Equal("#10007 Mar", labels[10007]);
		Assert.Equal("#20007 mar", labels[20007]);
		Assert.Equal("Kai", labels[11]);
	}
}
