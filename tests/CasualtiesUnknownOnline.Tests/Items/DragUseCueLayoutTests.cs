using CasualtiesUnknownOnline.GameAdapter;
using CasualtiesUnknownOnline.GameAdapter.OnlineUi;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Gate;

public class DragUseCueLayoutTests
{
	[Theory]
	[InlineData(20, 20, 32)]
	[InlineData(20, 40, 52)]
	[InlineData(20, 200, 72)]
	public void ALongRecipientCanWrapWithinThreeLines(float line, float wrapped, float height) =>
		Assert.Equal(height, DragUseCuePresenter.CueHeight(line, wrapped));

	[Theory]
	[InlineData(0, 1280, 164, 22, 164)]
	[InlineData(1279, 1280, 164, 1093, 164)]
	[InlineData(720, 720, 48, 650, 48)]
	[InlineData(130, 260, 380, 8, 244)]
	public void CursorLabelFlipsBeforeClamping(float cursor, float extent, float desired, float start, float size) =>
		Assert.Equal((start, size), DragUseCuePresenter.Place(cursor, extent, desired));

	[Theory]
	[InlineData(498, 1280, 1, 498)]
	[InlineData(-80, 1280, 1, 289)]
	[InlineData(720, 720, 1, 431)]
	[InlineData(0, 1440, 2, 578)]
	[InlineData(0, 540, 1, 270)]
	public void RemoteRingKeepsItsSlotRadiusOnScreen(float target, float extent, float scale, float expected) =>
		Assert.Equal(expected, RemoteBackpackView.VisibleAxis(target, extent, scale));
}
