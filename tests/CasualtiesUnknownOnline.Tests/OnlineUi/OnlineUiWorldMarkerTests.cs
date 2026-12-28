using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.OnlineUi;

public sealed class OnlineUiWorldMarkerTests
{
	private static readonly OnlineUiNativeRgba Color = new(0.2f, 0.4f, 0.6f, 0.8f);

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void ThePixelFrameHasNoPaintOverTheTargetAndFitsTheScreenGuard(bool urgent)
	{
		foreach (var step in new[] { 0, 1, 2 })
		{
			foreach (var edge in new[] { false, true })
			{
				var pixels = new HashSet<(int, int)>();
				var red = false;
				foreach (var run in LocationPingArt.Frame(urgent, edge, step))
				{
					red |= run.Ink == '!';
					Assert.InRange(run.Bottom * LocationPingArt.Pitch, -48, 45);
					for (var x = run.Left; x < run.Left + run.Width; x++)
					{
						Assert.True(pixels.Add((x, run.Bottom)), "Overdraw changes the fade.");
						Assert.InRange(x * LocationPingArt.Pitch, -48, 45);
						if (!edge)
						{
							Assert.False(x is >= -5 and < 5 && run.Bottom is >= -5 and < 5);
						}
					}
				}
				Assert.Equal(urgent, red);
				Assert.Contains((-10 - step, 8), pixels);
				Assert.Contains((9 + step, -9), pixels);
			}
		}
	}

	[Fact]
	public void OnlyTheOffScreenNameplateAddsDistance()
	{
		var marker = OnlineUiWorldMarker.Nameplate(12f, -3f, "Ana", "42 m", Color);

		Assert.Equal(OnlineUiWorldMarkerKind.Nameplate, marker.Kind);
		Assert.Equal(12f, marker.X);
		Assert.Equal(-3f, marker.Y);
		Assert.Equal("Ana", marker.OnScreenText);
		Assert.Equal("Ana  42 m", marker.OffScreenText);
		Assert.False(marker.Urgent);
		Assert.Equal(0f, marker.Pulse);
		Assert.Equal(Color, marker.Color);
	}

	[Theory]
	[InlineData(LocationPingKind.Circle, false, 1100)]
	[InlineData(LocationPingKind.Exclamation, true, 700)]
	public void TheShapePulsesWithoutRequiringGlyphsInEitherLabel(LocationPingKind kind, bool urgent, int period)
	{
		var marker = OnlineUiWorldMarker.Ping(5f, 6f, "Bo", kind, period / 2, Color);

		Assert.Equal(OnlineUiWorldMarkerKind.LocationPing, marker.Kind);
		Assert.Equal(5f, marker.X);
		Assert.Equal(6f, marker.Y);
		Assert.Equal(urgent, marker.Urgent);
		Assert.Equal(0.5f, marker.Pulse);
		Assert.Equal("Bo", marker.OnScreenText);
		Assert.Equal("Bo", marker.OffScreenText);
		Assert.Equal(Color, marker.Color);
		Assert.Equal(0f, OnlineUiWorldMarker.Ping(0f, 0f, "Bo", kind, period, Color).Pulse);
		Assert.Equal(0f, OnlineUiWorldMarker.Ping(0f, 0f, "Bo", kind, -10, Color).Pulse);
	}

	[Theory]
	[InlineData(50, 0, 0, 1)]
	[InlineData(50, 100, 0, -1)]
	[InlineData(100, 50, 1, 0)]
	[InlineData(0, 50, -1, 0)]
	[InlineData(110, -30, 0.6f, 0.8f)]
	[InlineData(-10, 130, -0.6f, -0.8f)]
	[InlineData(50, 50, 0, 0)]
	public void ArrowsPointToTheUnclampedTarget(float x, float y, float dx, float dy)
	{
		var bearing = OffScreenArrowGeometry.Bearing(x, y, 100, 100);
		Assert.Equal(dx, bearing.X, 5);
		Assert.Equal(dy, bearing.Y, 5);
	}

	[Fact]
	public void AnEmptyOverlayShowsNothing()
	{
		var none = OnlineUiWorldOverlay.None;
		Assert.Null(none.Hud);
		Assert.NotNull(none.Markers);
		Assert.Empty(none.Markers);
	}
}
