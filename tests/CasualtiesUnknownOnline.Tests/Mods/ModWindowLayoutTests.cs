using System;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Mods;

public sealed class ModWindowLayoutTests
{
	private static ModUiWindow Register(string mod, string id = "status") => new(mod, id, "Status", _ => { });

	[Fact]
	public void ReorderingDoesNotTransferFocusIdentityDragOrScrollToAnotherRegistration()
	{
		var layout = new ModWindowLayout();
		layout.Arrange([Register("first"), Register("second"), Register("first", "other")], 1280, 720);
		var first = layout.Windows[0];
		var second = layout.Windows[1];
		var other = layout.Windows[2];
		Assert.NotEqual(first.Id, second.Id);
		Assert.NotEqual(first.Id, other.Id);
		var original = (second.X, second.Y);
		layout.Move(first, 50f, 160f);
		first.Scroll = (5f, 132f);

		layout.Arrange([Register("second"), Register("first")], 1280, 720);

		Assert.Equal(second.Id, layout.Windows[0].Id);
		Assert.Equal(original, (layout.Windows[0].X, layout.Windows[0].Y));
		Assert.Equal((0f, 0f), layout.Windows[0].Scroll);
		Assert.Equal(first.Id, layout.Windows[1].Id);
		Assert.Equal((50f, 160f), (layout.Windows[1].X, layout.Windows[1].Y));
		Assert.Equal((5f, 132f), layout.Windows[1].Scroll);
	}

	[Fact]
	public void ANewWindowTakesTheReleasedCellWithoutMovingItsNeighbour()
	{
		var layout = new ModWindowLayout();
		layout.Arrange([Register("one"), Register("two")], 640, 360);
		var old = layout.Windows[0];
		var neighbour = (layout.Windows[1].X, layout.Windows[1].Y);
		old.Scroll = (0f, 46f);
		layout.Arrange([Register("three"), Register("two")], 640, 360);
		Assert.Equal(neighbour, (layout.Windows[1].X, layout.Windows[1].Y));
		Assert.Equal((old.X, old.Y), (layout.Windows[0].X, layout.Windows[0].Y));
		Assert.NotEqual(old.Id, layout.Windows[0].Id);
		Assert.Equal((0f, 0f), layout.Windows[0].Scroll);
	}

	[Theory]
	[InlineData(1920, 1080, 12)]
	[InlineData(1280, 720, 12)]
	[InlineData(640, 360, 4)]
	[InlineData(240, 300, 2)]
	public void InitialRowsAndColumnsFitWithoutOverlap(int width, int height, int count)
	{
		var layout = new ModWindowLayout();
		layout.Arrange([.. Enumerable.Range(1, count).Select(i => Register($"mod.{i}"))], width, height);
		Assert.Equal(count, layout.Windows.Count);
		for (var i = 0; i < layout.Windows.Count; i++)
		{
			var window = layout.Windows[i];
			Assert.InRange(window.X, 0f, width - layout.Width);
			Assert.InRange(window.Y, 0f, height - layout.Height);
			for (var j = 0; j < i; j++)
			{
				var previous = layout.Windows[j];
				Assert.True(Math.Abs(window.X - previous.X) >= layout.Width || Math.Abs(window.Y - previous.Y) >= layout.Height);
			}
		}
	}

	[Fact]
	public void ShrinkingTheScreenKeepsADraggedWindowReachableAndRestoresThePreferredPositionOnExpansion()
	{
		var layout = new ModWindowLayout();
		layout.Arrange([Register("one")], 1280, 720);
		var window = Assert.Single(layout.Windows);
		layout.Move(window, -100, -10);
		Assert.Equal((0f, 0f), (window.X, window.Y));
		layout.Move(window, 950, 450);
		layout.Arrange([Register("one")], 210, 132);
		Assert.InRange(window.X, 0f, 210 - layout.Width);
		Assert.InRange(window.Y, 0f, 132 - layout.Height);
		layout.Move(window, window.X, window.Y);
		layout.Arrange([Register("one")], 1280, 720);
		Assert.Equal((950f, 450f), (window.X, window.Y));
	}
}
