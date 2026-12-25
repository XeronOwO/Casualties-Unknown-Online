using System;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public class ConsoleCompletionMenuTests
{
	[Fact]
	public void ScrolledPointerPreviewAndTabUseTheSameDisplayedRowWithoutEditingOnHover()
	{
		var queries = 0;
		var session = ConsoleInputSessionTests.WithSuggestions(_ => ++queries == 1
			? [new("/a1"), new("/a2"), new("/a3"), new("/a4")] : [new("/another")]);
		session.Open();
		session.SetInput("/a");
		var menu = session.ShowMenu(2);
		menu.Point(1, scrollRows: 2);
		Assert.Equal(2, menu.First);
		Assert.Equal(3, menu.Active);
		Assert.Equal("4", session.PreviewSuffix(menu.Rows[menu.Active]));
		Assert.Equal("/a", session.Input);
		Assert.False(session.CanUndo);
		Assert.True(session.CycleCompletion());
		Assert.Equal("/a4", session.Input);
		Assert.True(session.CycleCompletion());
		Assert.Equal("/a1", session.Input);
		Assert.Equal(0, menu.First);
		Assert.Equal(1, queries);
		Assert.True(session.Undo());
		Assert.Equal("/a", session.Input);
		Assert.False(session.CanUndo);
		Assert.Empty(menu.Rows);
		Assert.Equal("/another", Assert.Single(session.ShowMenu(2).Rows).Text);
	}

	[Theory]
	[InlineData(1, 3, 2)]
	[InlineData(-1, 1, 1)]
	public void KeyboardStepsFromThePointedRowAndKeepsThePreviewVisible(int direction, int index, int first)
	{
		var session = ConsoleInputSessionTests.WithSuggestions(_ => [new("/a"), new("/b"), new("/c"), new("/d")]);
		session.Open();
		var menu = session.ShowMenu(2);
		menu.Point(1, 1);
		Assert.True(session.MoveSelection(direction));
		Assert.Equal(index, menu.Active);
		Assert.Equal(first, menu.First);
		Assert.Equal(menu.Rows[index].Text, session.Input);
		Assert.True(session.CycleCompletion());
		Assert.Equal(index, menu.Active);
		menu.Point(0, -50);
		Assert.True(session.CycleCompletionBackwards());
		Assert.Equal("/d", session.Input);
		Assert.Equal(2, menu.First);
	}

	[Fact]
	public void PointedRowIsDiscardedOnEditNavigationCloseAndWhenTheCatalogShrinks()
	{
		var shortList = false;
		var session = ConsoleInputSessionTests.WithSuggestions(_ => shortList ? [new("/h")] : [new("/a"), new("/b"), new("/c")]);
		session.Open();
		var menu = session.ShowMenu(2);
		menu.Point(1, 99);
		Assert.Equal(2, menu.Active);
		shortList = true;
		session.ShowMenu(2);
		Assert.Equal(0, menu.Active);
		Assert.Equal(0, menu.First);
		Assert.Equal(1, menu.Visible);
		shortList = false;
		foreach (var reset in new Action[] { () => session.InsertText("a"), () => session.MoveHome(), session.Close })
		{
			session.ShowMenu(2).Point(1, 1);
			reset();
			Assert.Empty(menu.Rows);
			Assert.Equal(-1, menu.Active);
			Assert.Equal(0, menu.First);
		}
	}

	[Fact]
	public void PointedStructuredCompletionRefreshesFieldsAndKeepsTheRestOfTheLine()
	{
		var session = ConsoleInputSessionTests.WithSuggestions(prefix => prefix.EndsWith('{')
			? [new("casualties_unknown:cup{Liquid:", Verbatim: true) { ResetCycle = true }]
			: [new("casualties_unknown:jug"), new("casualties_unknown:cup{", Verbatim: true) { ResetCycle = true }]);
		session.Open();
		const string input = "/give @s cas";
		session.SetInput(input + " 3", input.Length);
		var menu = session.ShowMenu(1);
		menu.Point(0, 1);
		Assert.True(session.CycleCompletion());
		Assert.Equal("/give @s casualties_unknown:cup{ 3", session.Input);
		Assert.Empty(menu.Rows);
		Assert.Equal("casualties_unknown:cup{Liquid:", Assert.Single(session.ShowMenu(1).Rows).Text);
		Assert.True(session.CycleCompletion());
		Assert.Equal("/give @s casualties_unknown:cup{Liquid: 3", session.Input);
	}
}
