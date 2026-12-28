using System.Linq;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.OnlineUi;

public sealed class RemoteTargetPickerTests
{
	[Fact]
	public void OverlapResolvesToNearestBodyWithStableIdentityTieBreak()
	{
		var matches = RemoteTargetPicker.Find([
			new(9, 70f, 80f, 108f, 120f),
			new(6, 90f, 70f, 110f, 130f),
			new(3, 90f, 70f, 110f, 130f),
			new(7, 101f, 90f, 115f, 110f),
		], 100f, 100f);
		Assert.Equal([3UL, 6UL, 9UL], matches.Select(match => match.SteamId));
	}

	[Theory]
	[InlineData(-20, 30, 0, 80)]
	[InlineData(100, 30, 104, 80)]
	[InlineData(20, -20, 50, -1)]
	[InlineData(20, 100, 50, 150)]
	[InlineData(40, 40, 40, 60)]
	public void OffScreenBodiesCannotBeSelectedAtAnEdge(float left, float top, float right, float bottom)
	{
		Assert.False(new RemoteScreenTarget(1, left, top, right, bottom).TryClip(100, 100, out _));
	}

	[Fact]
	public void OnlyTheVisiblePartOfAPartiallyClippedBodyCanBeClicked()
	{
		Assert.True(new RemoteScreenTarget(1, -5, 82, 12, 113).TryClip(100, 100, out var target));
		Assert.Equal(new RemoteScreenTarget(1, 0, 82, 12, 100), target);
		var selected = Assert.Single(RemoteTargetPicker.Find([target], 0f, 98f));
		Assert.Equal(target.SteamId, selected.SteamId);
		Assert.Empty(RemoteTargetPicker.Find([target], 12f, 90f));
		Assert.Empty(RemoteTargetPicker.Find([target], 1f, 81f));
		Assert.Empty(RemoteTargetPicker.Find([], 2f, 86f));
	}
}
