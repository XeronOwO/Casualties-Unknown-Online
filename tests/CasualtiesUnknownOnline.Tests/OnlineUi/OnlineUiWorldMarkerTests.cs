using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.OnlineUi;

public sealed class OnlineUiWorldMarkerTests
{
	private static readonly OnlineUiNativeRgba Color = new(0.2f, 0.4f, 0.6f, 0.8f);

	[Fact]
	public void OnlyTheOffScreenNameplateAddsDistance()
	{
		var marker = OnlineUiWorldMarker.Nameplate(12f, -3f, "Ana", "42 m", Color, memberId: 24);

		Assert.Equal(OnlineUiWorldMarkerKind.Nameplate, marker.Kind);
		Assert.Equal(24UL, marker.MemberId);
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
		Assert.Equal(0UL, marker.MemberId);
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
