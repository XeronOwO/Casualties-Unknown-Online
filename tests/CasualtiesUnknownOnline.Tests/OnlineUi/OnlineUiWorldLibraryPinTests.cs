using System;
using Xunit;
using static CasualtiesUnknownOnline.Tests.OnlineUi.OnlineUiWindowSurfacePinTests;

namespace CasualtiesUnknownOnline.Tests.OnlineUi;

public sealed class OnlineUiWorldLibraryPinTests
{
	private static string Source => Flatten(Plugin("OnlineUiWorldsDrawer.cs"));

	[Fact]
	public void SavePointsAppearOnlyUnderTheirOwnRun() => Assert.True(OwnsSavePoints(Source));

	[Fact]
	public void GuestsCanOnlyBrowseTheLibrary() => Assert.True(OffersReadOnlyLibrary(Source));

	[Theory]
	[InlineData("BuildWorlds(ctx, page, library);", "BuildWorlds(ctx, page, library); BuildBackups(ctx, page, library);")]
	[InlineData("canDelete: index > 0", "canDelete: true")]
	public void RejectsDuplicatedOrUnprotectedBackups(string before, string after) => Assert.False(OwnsSavePoints(Source.Replace(before, after)));

	[Theory]
	[InlineData("var canManage = library.CanManage;", "var canManage = true;")]
	[InlineData("ctx.State.PendingWorldAction = null;", "")]
	public void RejectsGuestControlsOrStaleConfirmations(string before, string after) => Assert.False(OffersReadOnlyLibrary(Source.Replace(before, after)));

	private static bool OwnsSavePoints(string flat)
	{
		const string draw = "BuildBackups(ctx, page, library);";
		return flat.IndexOf(draw, StringComparison.Ordinal) == flat.LastIndexOf(draw, StringComparison.Ordinal)
			&& flat.Contains("if (string.Equals(state.BackupRowsWorldId, row.World.WorldId, StringComparison.Ordinal)) { " + draw, StringComparison.Ordinal)
			&& flat.Contains("canDelete: index > 0", StringComparison.Ordinal)
			&& flat.Contains("state.PendingWorldAction != (restoring ? restore : delete)", StringComparison.Ordinal);
	}

	private static bool OffersReadOnlyLibrary(string flat) =>
		flat.Contains("if (!library.CanManage) { ctx.State.PendingWorldAction = null; return; }", StringComparison.Ordinal)
		&& flat.Contains("var canManage = library.CanManage;", StringComparison.Ordinal)
		&& flat.Contains("else if (canManage)", StringComparison.Ordinal)
		&& flat.Contains("if (canManage && state.PendingWorldAction != delete)", StringComparison.Ordinal)
		&& flat.Contains("if (!library.CanManage) { page.IndentedRow(BlockIndent, page.LabelElement(label)); continue; }", StringComparison.Ordinal);
}
