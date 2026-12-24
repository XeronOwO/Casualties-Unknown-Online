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
	public void ClickingElsewhereInsideTheWindowDismissesTheOpenPopup()
	{
		var window = ReadAdapter("OnlineUiWindowView.cs");
		var popup = ReadAdapter("OnlineUiDropdownPopup.cs");

		Assert.Contains("if (Input.GetMouseButtonDown(0))", window, StringComparison.Ordinal);
		Assert.Contains("_popup.CloseIfOutside(Input.mousePosition);", window, StringComparison.Ordinal);
		Assert.Contains("RectangleContainsScreenPoint(_openList, screenPosition, camera)", popup, StringComparison.Ordinal);
		Assert.Contains("RectangleContainsScreenPoint(field, screenPosition, camera)", popup, StringComparison.Ordinal);
		Assert.Contains("dropdown.Hide();", popup, StringComparison.Ordinal);
	}

	[Fact]
	public void EscapeDismissesTheNativeDropdownBeforeTheWindow()
	{
		var overlay = ReadPlugin("OnlineUiOverlay.cs");
		var host = ReadPlugin("OnlineUiHost.cs");
		var surface = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "src", "CasualtiesUnknownOnline.Runtime", "GameAdapter", "IOnlineUiSurface.cs"));
		var popup = ReadAdapter("OnlineUiDropdownPopup.cs");

		Assert.Contains("TryDismissOpenDropdown?.Invoke() == true", overlay, StringComparison.Ordinal);
		Assert.Contains("CloseWindow();", overlay, StringComparison.Ordinal);
		Assert.Contains("TryDismissOpenDropdown = () => _surface?.TryDismissOpenDropdown() == true", host, StringComparison.Ordinal);
		Assert.Contains("bool TryDismissOpenDropdown();", surface, StringComparison.Ordinal);
		Assert.Contains("internal bool DismissIfOpen()", popup, StringComparison.Ordinal);
		Assert.Contains("dropdown.Hide();", popup, StringComparison.Ordinal);
	}

	[Fact]
	public void NativeDropdownListUsesNativeWheelAndScrollbarSupport()
	{
		var source = ReadAdapter("OnlineUiDropdownPopup.cs");

		var bar = ReadAdapter("OnlineUiSettingsScrollbar.cs");
		var window = ReadAdapter("OnlineUiWindowView.cs");
		Assert.Contains("template.GetComponent<ScrollRect>()", source, StringComparison.Ordinal);
		Assert.Contains("scroll.vertical = true;", source, StringComparison.Ordinal);
		Assert.Contains("scroll.scrollSensitivity = itemHeight;", source, StringComparison.Ordinal);
		Assert.Contains("scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, itemHeight);", source, StringComparison.Ordinal);
		Assert.Contains("OnlineUiDropdownPlacement.VisibleHeight(height, itemHeight, roomOnSide)", source, StringComparison.Ordinal);
		Assert.Contains("OnlineUiSettingsScrollbar.Bind(scroll, expandViewport: true)", source, StringComparison.Ordinal);
		Assert.Contains("OnlineUiSettingsScrollbar.Bind(scrollRect, expandViewport: false)", window, StringComparison.Ordinal);
		Assert.Contains("Stretch(viewport, 0f, OnlineUiSettingsScrollbar.GutterWidth, 0f, 0f)", window, StringComparison.Ordinal);
		Assert.Contains("Resources.Load<GameObject>(\"Special/SettingsMenu\")", bar, StringComparison.Ordinal);
		Assert.Contains("Object.Instantiate(source, scroll.transform, worldPositionStays: false)", bar, StringComparison.Ordinal);
		Assert.Contains("track.sizeDelta = new Vector2(track.sizeDelta.x, 0f)", bar, StringComparison.Ordinal);
		Assert.Contains("bar.handleRect.sizeDelta = new Vector2(bar.handleRect.sizeDelta.x, 0f)", bar, StringComparison.Ordinal);
		Assert.Contains("scroll.verticalScrollbar = bar;", bar, StringComparison.Ordinal);
		Assert.Contains("ScrollRect.ScrollbarVisibility.AutoHide;", bar, StringComparison.Ordinal);
		Assert.Contains("ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport", bar, StringComparison.Ordinal);
		Assert.DoesNotContain("new GameObject(", bar, StringComparison.Ordinal);
	}

	[Fact]
	public void AcceptanceWheelUsesTheNativeUnityScrollQuery()
	{
		var root = FindRepositoryRoot();
		var input = File.ReadAllText(Path.Combine(root, "src", "CasualtiesUnknownOnline.Acceptance", "VirtualInput.cs"));
		var installer = File.ReadAllText(Path.Combine(root, "src", "CasualtiesUnknownOnline.Acceptance", "InputPatchInstaller.cs"));
		var patches = File.ReadAllText(Path.Combine(root, "src", "CasualtiesUnknownOnline.Acceptance", "InputQueryPatches.cs"));
		var recipe = File.ReadAllText(Path.Combine(root, "tools", "acceptance", "recipes", "virtual-wheel.cs"));

		Assert.Contains("internal static void ScrollWheel(float delta)", input, StringComparison.Ordinal);
		Assert.Contains("nameof(Input.mouseScrollDelta)", installer, StringComparison.Ordinal);
		Assert.Contains("nameof(PostfixScrollWheel)", installer, StringComparison.Ordinal);
		Assert.Contains("VirtualInput.TryGetScrollWheel(out var staged)", patches, StringComparison.Ordinal);
		Assert.Contains("// recipe: virtual-wheel", recipe, StringComparison.Ordinal);
		Assert.Contains("ScrollWheel", recipe, StringComparison.Ordinal);
	}

	[Fact]
	public void SelectedValueAndOptionsShareTheSameFontSize()
	{
		var source = ReadAdapter("OnlineUiRowGeometry.cs");

		Assert.Contains("caption.fontSize = fontSize;", source, StringComparison.Ordinal);
		Assert.Contains("caption.enableAutoSizing = false;", source, StringComparison.Ordinal);
		Assert.Contains("itemText.fontSize = fontSize;", source, StringComparison.Ordinal);
		Assert.Contains("itemText.enableAutoSizing = false;", source, StringComparison.Ordinal);
	}

	[Fact]
	public void LogLevelDropdownHasRoomForItsLongestOption()
	{
		var source = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "src", "CasualtiesUnknownOnline.Plugin", "OnlineUiPreferencesDrawer.cs"));

		Assert.Contains("private const float LogLevelChoiceWidth = 200f;", source, StringComparison.Ordinal);
		Assert.Contains("width: LogLevelChoiceWidth", source, StringComparison.Ordinal);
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

	private static string ReadPlugin(string fileName) => File.ReadAllText(
		Path.Combine(FindRepositoryRoot(), "src", "CasualtiesUnknownOnline.Plugin", fileName));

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
