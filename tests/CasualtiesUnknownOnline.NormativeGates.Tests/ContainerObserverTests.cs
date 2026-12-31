using System.Collections.Generic;
using System.Text.Json;
using CasualtiesUnknownOnline.AcceptanceSuite.Cases;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Tooling.NormativeGates;

public sealed class ContainerObserverTests
{
	[Theory]
	[InlineData("unchanged", true)]
	[InlineData("closed", false)]
	[InlineData("switched", false)]
	[InlineData("stale owner", false)]
	[InlineData("wrong bag", false)]
	[InlineData("old copy", false)]
	[InlineData("lost", false)]
	[InlineData("reordered", false)]
	[InlineData("stale button", false)]
	public void ObserverNeedsBothBagsAndTheSameOpenPanel(string variant, bool valid)
	{
		var proxies = new List<object>
		{
			new { id = "left", owner = "a", parent = "" },
			new { id = "right", owner = "b", parent = "" },
			new { id = "one", owner = "a", parent = "left" },
			new { id = "two", owner = variant == "stale owner" ? "a" : "b", parent = variant == "wrong bag" ? "left" : "right" },
			new { id = "original", owner = "b", parent = "right" },
		};
		if (variant == "old copy")
		{
			proxies.Add(new { id = "two", owner = "a", parent = "left" });
		}
		if (variant == "lost")
		{
			proxies.RemoveAt(2);
		}
		string[] buttons = variant switch
		{
			"reordered" => ["two", "original"],
			"stale button" => ["original", "one"],
			_ => ["original", "two"],
		};
		var state = JsonSerializer.SerializeToElement(new
		{
			open = variant != "closed",
			panel = variant == "switched" ? "left" : "right",
			proxies,
			buttons,
		});

		Assert.Equal(valid, ContainerObserver.Matches(state, "a", "b", "left", "right", ["one"], ["original", "two"]));
	}
}
