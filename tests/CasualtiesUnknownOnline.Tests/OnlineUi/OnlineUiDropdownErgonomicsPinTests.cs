using System;
using System.IO;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.OnlineUi;

public sealed class OnlineUiDropdownErgonomicsPinTests
{
	[Fact]
	public void ClickingAnOpenNativeDropdownClosesIt()
	{
		var source = ReadAdapter("OnlineUiDropdownToggle.cs");

		Assert.Contains("IPointerDownHandler, IPointerClickHandler", source, StringComparison.Ordinal);
		Assert.Contains("_wasExpandedOnPointerDown = _dropdown != null && _dropdown.IsExpanded;", source, StringComparison.Ordinal);
		Assert.Contains("_closeAfterClick = _wasExpandedOnPointerDown;", source, StringComparison.Ordinal);
		Assert.Contains("if (_dropdown != null && _dropdown.IsExpanded)", source, StringComparison.Ordinal);
		Assert.Contains("_dropdown.Hide();", source, StringComparison.Ordinal);
	}

	[Fact]
	public void NativeDropdownListUsesNativeWheelAndScrollbarSupport()
	{
		var source = ReadAdapter("OnlineUiDropdownPopup.cs");

		Assert.Contains("template.GetComponent<ScrollRect>() ?? template.gameObject.AddComponent<ScrollRect>()", source, StringComparison.Ordinal);
		Assert.Contains("scroll.vertical = true;", source, StringComparison.Ordinal);
		Assert.Contains("scroll.scrollSensitivity = 28f;", source, StringComparison.Ordinal);
		Assert.Contains("scroll.content = content;", source, StringComparison.Ordinal);
		Assert.Contains("scroll.viewport = viewport;", source, StringComparison.Ordinal);
		Assert.Contains("var scrollbar = scroll.verticalScrollbar ?? template.GetComponentInChildren<Scrollbar>(includeInactive: true);", source, StringComparison.Ordinal);
		Assert.Contains("scroll.verticalScrollbar = scrollbar;", source, StringComparison.Ordinal);
		Assert.Contains("height = roomOnSide;", source, StringComparison.Ordinal);
	}

	[Fact]
	public void SelectedValueAndOptionsShareTheSameFontSize()
	{
		var source = ReadAdapter("OnlineUiRowGeometry.cs");

		Assert.Contains("caption.fontSize = fontSize;", source, StringComparison.Ordinal);
		Assert.Contains("itemText.fontSize = fontSize;", source, StringComparison.Ordinal);
	}

	[Fact]
	public void PageFrameBelongsToTheFixedViewport()
	{
		var window = ReadAdapter("OnlineUiWindowView.cs");
		var parts = ReadAdapter("OnlineUiSurfaceParts.cs");

		Assert.Contains("OnlineUiSurfaceParts.CreatePageBox(viewport, sprite, imageType, pixelsPerUnit, PanelTint);", window, StringComparison.Ordinal);
		Assert.DoesNotContain("CreatePageBox(content,", window, StringComparison.Ordinal);
		Assert.Contains("CreateRect(\"Page Box\", viewport, typeof(Image), typeof(LayoutElement))", parts, StringComparison.Ordinal);
	}

	private static string ReadAdapter(string fileName) => File.ReadAllText(
		Path.Combine(FindRepositoryRoot(), "src", "CasualtiesUnknownOnline.GameAdapter", "OnlineUi", fileName));

	private static string FindRepositoryRoot()
	{
		var directory = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
		while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "CasualtiesUnknownOnline.slnx")))
		{
			directory = directory.Parent;
		}

		return directory?.FullName ?? throw new InvalidOperationException("could not locate repository root (CasualtiesUnknownOnline.slnx)");
	}
}
