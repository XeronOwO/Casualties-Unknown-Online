using System;
using System.IO;
using BepInEx.Configuration;
using CasualtiesUnknownOnline.Runtime.Configuration;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Configuration;

public sealed class WorldPaletteTests
{
	[Fact]
	public void AClientCanChooseReopenAndRestoreWithoutChangingAnotherClient()
	{
		var path = Path.Combine(TestScratch.Root, $"palette-{Guid.NewGuid():N}.cfg");
		var other = Open(path + ".other");
		var own = Open(path);
		Assert.Equal(WorldPalette.Original, own.Current);
		own.Current = WorldPalette.Violet;
		var restored = Open(path);
		Assert.Equal(WorldPalette.Violet, restored.Current);
		restored.Current = WorldPalette.Teal;
		Assert.Equal(WorldPalette.Teal, Open(path).Current);
		Assert.Equal(WorldPalette.Original, other.Current);
		restored.Current = WorldPalette.Original;
		Assert.Equal(WorldPalette.Original, Open(path).Current);
	}

	[Fact]
	public void OriginalAndUnknownSchemesAreIdentity()
	{
		foreach (var scheme in new[] { WorldPalette.Original, (WorldPalette)99 })
		{
			Assert.Equal((0.9f, 0.25f, 0.02f), WorldColors.Map(scheme, 0.9f, 0.25f, 0.02f));
		}
	}

	[Fact]
	public void BothSchemesKeepEveryGreyAndWhite()
	{
		foreach (var palette in Enum.GetValues<WorldPalette>())
		{
			for (var i = 0; i <= 255; i++)
			{
				var grey = i / 255f;
				Assert.Equal((grey, grey, grey), WorldColors.Map(palette, grey, grey, grey));
			}
		}
	}

	[Fact]
	public void AColourCannotGainLuminanceOrEscapeItsOwnChannelRange()
	{
		foreach (var palette in Enum.GetValues<WorldPalette>())
		{
			for (var i = 0; i < 32768; i++)
			{
				var r = (i & 31) / 31f;
				var g = ((i >> 5) & 31) / 31f;
				var b = (i >> 10) / 31f;
				var c = WorldColors.Map(palette, r, g, b);
				var min = Math.Min(r, Math.Min(g, b));
				var max = Math.Max(r, Math.Max(g, b));
				Assert.InRange(c.R, min, max);
				Assert.InRange(c.G, min, max);
				Assert.InRange(c.B, min, max);
				var error = 0.2126 * (c.R - r) + 0.7152 * (c.G - g) + 0.0722 * (c.B - b);
				Assert.InRange(Math.Abs(error), 0, 1e-7);
			}
		}
	}

	[Fact]
	public void AnyTwoColoursKeepOrReduceTheLargestChannelDifference()
	{
		// For a linear map these are the extrema of every possible difference in [-1,1]^3.
		foreach (var palette in Enum.GetValues<WorldPalette>())
		{
			for (var i = 0; i < 8; i++)
			{
				var r = i & 1;
				var g = (i >> 1) & 1;
				var b = (i >> 2) & 1;
				var x = WorldColors.Map(palette, r, g, b);
				var y = WorldColors.Map(palette, 1 - r, 1 - g, 1 - b);
				Assert.InRange(Math.Abs(x.R - y.R), 0, 1);
				Assert.InRange(Math.Abs(x.G - y.G), 0, 1);
				Assert.InRange(Math.Abs(x.B - y.B), 0, 1);
			}
		}
	}

	[Fact]
	public void TheTwoSchemesMoveDifferentConfusionsOntoAnotherChannel()
	{
		var red = WorldColors.Map(WorldPalette.Violet, 0.22f, 0.035f, 0.025f);
		var green = WorldColors.Map(WorldPalette.Violet, 0.03f, 0.09145f, 0.025f);
		Assert.True(red.B - green.B > 0.09f);
		var blue = WorldColors.Map(WorldPalette.Teal, 0.035f, 0.1f, 0.255f);
		var cyan = WorldColors.Map(WorldPalette.Teal, 0.035f, 0.12f, 0.057f);
		Assert.True(blue.R - cyan.R > 0.05f);
	}

	private static WorldPalettePreference Open(string path)
	{
		var config = new ConfigFile(path, saveOnInit: false);
		return new WorldPalettePreference(config.Bind("UI", "WorldPalette", WorldPalette.Original, "test"));
	}
}
