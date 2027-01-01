using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Mods;

public sealed class ModUiLayoutTests
{
	private readonly Dictionary<string, Action<OnlineUiIntent>> _actions = [];

	private static ModUiAdapter Registry(string mod = "example") =>
		new(new ModManifest(mod, "Example", "1.0.0", NetworkMode.ClientOnly, null), NullLogger.Instance);

	private IReadOnlyList<OnlineUiRowModel>? Build(Action<IModUiLayout> draw)
	{
		var registry = Registry();
		Assert.True(registry.RegisterLayout("settings", "Settings", draw));
		return Assert.Single(registry.Layouts).Build(_actions);
	}

	private void Send(OnlineUiIntent intent) => _actions[intent.ControlId](intent);

	[Theory]
	[InlineData(0, 120, 0)]
	[InlineData(1, 20, 20)]
	[InlineData(2, 0, 120)]
	public void SelectingAnOverflowTabRevealsOnlyItsClippedEdge(int index, float previous, float expected)
	{
		Assert.Equal(expected, OnlineUiTabLayout.RevealOffset([100, 100, 100], index, previous, 200, 10));
	}

	[Fact]
	public void OnlineTabsUseScopedKeysAndUnregisterWithTheirPreview()
	{
		var first = Registry();
		var second = Registry("other");
		var pixels = new byte[400];
		Assert.True(first.RegisterOnlineTab("look", "example.title", page => page.Preview(pixels, 10)));
		Assert.False(first.RegisterLayout("look", "Existing", _ => { }));
		Assert.True(second.RegisterOnlineTab("look", "other.title", _ => { }));
		var tab = Assert.Single(first.Layouts);
		Assert.True(tab.IsTab);
		Assert.NotEqual(tab.TabKey, Assert.Single(second.Layouts).TabKey);
		Assert.True(first.ToggleOnlineTab("look"));
		Assert.True(tab.TakeToggle());
		Assert.False(tab.TakeToggle());
		var preview = Assert.Single(Assert.Single(tab.Build(_actions)!).Elements);
		Assert.Equal(OnlineUiElementKind.Preview, preview.Kind);
		Assert.Same(pixels, preview.PreviewRgba);
		Assert.Equal(10, preview.PreviewEdge);
		Assert.True(first.Unregister("look"));
		Assert.False(first.ToggleOnlineTab("look"));
		Assert.Empty(tab.Build(_actions)!);
		Assert.Null(Build(page => page.Preview(pixels, 11)));
	}

	[Fact]
	public void VisiblePreviewsRequestPixelsWithoutSelectingOrChangingPages()
	{
		var registry = Registry();
		var loads = 0;
		var selected = 0;
		var page = "gallery";
		var pixels = new byte[16];
		Assert.True(registry.RegisterOnlineTab("library", "example.title", ui =>
		{
			ui.ScrollPage(page);
			ui.Row(row =>
			{
				row.PreviewButton("one", "First", null, 2, false, () => selected++, () => loads++);
				row.PreviewButton("two", "Second", pixels, 2, true, () => selected++, () => loads++);
			});
		}));
		var tab = Assert.Single(registry.Layouts);
		var cards = Assert.Single(tab.Build(_actions)!).Elements;
		Assert.Equal("gallery", tab.ScrollPage);
		Assert.Equal(2, cards.Count);
		Assert.Equal(OnlineUiElementKind.PreviewButton, cards[0].Kind);
		Assert.True(cards[0].Width > 0);
		Assert.Null(cards[0].PreviewRgba);
		Assert.Same(pixels, cards[1].PreviewRgba);
		Assert.True(cards[1].Selected);
		Assert.Equal(0, loads);
		Send(new OnlineUiIntent(OnlineUiIntentKind.PreviewRequested, cards[0].Id));
		Send(new OnlineUiIntent(OnlineUiIntentKind.PreviewRequested, cards[1].Id));
		Assert.Equal(1, loads);
		Assert.Equal(0, selected);
		Send(new OnlineUiIntent(OnlineUiIntentKind.ControlInvoked, cards[1].Id));
		Assert.Equal(1, selected);
		_actions.Clear();
		page = "detail";
		tab.Build(_actions);
		Assert.Equal("detail", tab.ScrollPage);
		Assert.Null(Build(ui => ui.PreviewButton("bad", "", pixels, 3, false, () => { }, () => { })));
		Assert.Null(Build(ui => ui.PreviewButton("bad", "", null, 0, false, () => { }, () => { })));
		Assert.Null(Build(ui => ui.ScrollPage(" ")));
		Assert.Null(Build(ui => { ui.ScrollPage("gallery"); ui.ScrollPage("detail"); }));
	}

	[Fact]
	public void PictureCaptionUsesTheSpaceBesideThePreview()
	{
		var row = Assert.Single(Build(ui => ui.Row(line =>
		{
			line.Preview(new byte[16], 2);
			line.Label(new string('x', 120));
		}))!);
		Assert.False(row.Inline);
		Assert.Equal(2, row.Elements.Count);
		Assert.True(row.Elements[0].Width > 0);
		Assert.Equal(0, row.Elements[1].Width);
	}

	[Fact]
	public void RowsUseNativeElementsAndDoNotCallHandlersUntilInput()
	{
		var clicks = 0;
		var enabled = false;
		var mode = 1;
		var name = "seed";
		string[] choices = ["First", "Second"];
		var rows = Build(page =>
		{
			page.Row(row =>
			{
				row.Label("Status");
				row.Button("apply", "Apply", () => clicks++);
			});
			page.Toggle("active", "Enabled", enabled, value => enabled = value);
			page.Dropdown("mode", "Mode", choices, mode, value => mode = value);
			page.TextField("name", "Name", name, value => name = value, 8);
		})!;

		Assert.Equal(4, rows.Count);
		Assert.True(rows[0].Inline);
		Assert.False(rows[1].Inline);
		Assert.All(rows, row => Assert.Null(OnlineUiWindowLayout.RowShade(row)));
		Assert.Equal("Status", rows[0].Elements[0].Text);
		var button = rows[0].Elements[1];
		var toggle = Assert.Single(rows[1].Elements);
		var dropdown = Assert.Single(rows[2].Elements);
		var text = Assert.Single(rows[3].Elements);
		Assert.Equal(OnlineUiElementKind.Button, button.Kind);
		Assert.Equal(OnlineUiElementKind.Toggle, toggle.Kind);
		Assert.Equal(OnlineUiElementKind.Dropdown, dropdown.Kind);
		Assert.Equal(OnlineUiElementKind.TextField, text.Kind);
		Assert.False(toggle.Flag);
		Assert.Equal(mode, dropdown.OptionIndex);
		choices[0] = "Replaced";
		Assert.Equal("First", dropdown.Options![0]);
		Assert.Equal(8, text.MaxLength);
		Assert.Equal(name, text.Value);

		Send(new(OnlineUiIntentKind.ControlChanged, button.Id));
		Send(new(OnlineUiIntentKind.ControlSelected, dropdown.Id, Index: -1));
		Send(new(OnlineUiIntentKind.ControlSelected, dropdown.Id, Index: 2));
		Send(new(OnlineUiIntentKind.ControlEdited, text.Id, Text: "too long!"));
		Send(new(OnlineUiIntentKind.ControlEdited, text.Id, Text: "line\n"));
		Assert.Equal((0, false, 1, "seed"), (clicks, enabled, mode, name));

		Send(new(OnlineUiIntentKind.ControlInvoked, button.Id));
		Send(new(OnlineUiIntentKind.ControlToggled, toggle.Id, Flag: true));
		Send(new(OnlineUiIntentKind.ControlSelected, dropdown.Id, Index: 0));
		Send(new(OnlineUiIntentKind.ControlEdited, text.Id, Text: "updated"));
		Assert.Equal((1, true, 0, "updated"), (clicks, enabled, mode, name));
	}

	[Fact]
	public void DragAndNumericCommitShareOneRangeAndNeverCollideWithUserIds()
	{
		var values = new List<float>();
		var rows = Build(page =>
		{
			page.Slider("speed", "Speed", 0.125f, -1f, 2f, values.Add);
			page.Row(row => row.Slider("speed.field", "Scale", 1f, 0f, 1f, values.Add));
		})!;
		var slider = rows[0].Elements[1];
		var field = rows[0].Elements[2];
		var inline = Assert.Single(rows[1].Elements);
		Assert.Equal(OnlineUiElementKind.Slider, slider.Kind);
		Assert.True(slider.NewLine);
		Assert.False(inline.NewLine);
		Assert.Equal(OnlineUiElementKind.NumberField, field.Kind);
		Assert.Equal("0.125", field.Value);
		Assert.Equal(slider.Value, field.Value);
		Assert.Equal((slider.Number, slider.Minimum, slider.Maximum), (field.Number, field.Minimum, field.Maximum));
		Assert.NotEqual(field.Id, inline.Id);

		Send(new(OnlineUiIntentKind.ControlChanged, slider.Id, Number: float.NaN));
		Send(new(OnlineUiIntentKind.ControlChanged, slider.Id, Number: 2.5f));
		Send(new(OnlineUiIntentKind.ControlCommitted, field.Id, Text: "-1.1"));
		Send(new(OnlineUiIntentKind.ControlCommitted, field.Id, Text: "NaN"));
		Send(new(OnlineUiIntentKind.ControlEdited, field.Id, Text: "1"));
		Send(new(OnlineUiIntentKind.ControlChanged, slider.Id, Number: 2f));
		Send(new(OnlineUiIntentKind.ControlCommitted, field.Id, Text: "-0.75"));
		Send(new(OnlineUiIntentKind.ControlChanged, inline.Id, Number: 0.25f));
		Assert.Equal([2f, -0.75f, 0.25f], values);
	}

	[Fact]
	public void BadSectionsPublishNoActionsAndDoNotBreakOtherSections()
	{
		Assert.Null(Build(page =>
		{
			page.Button("key", "Push", () => { });
			page.Toggle("key", "Repeat", false, _ => { });
		}));
		Assert.Null(Build(page => page.Row(row => row.Row(_ => { }))));
		Assert.Null(Build(page => page.TextField("key", "Name", "", _ => { }, 0)));
		Assert.Null(Build(page => page.Dropdown("key", "Mode", [], 0, _ => { })));
		Assert.Null(Build(page => page.Dropdown("key", "Mode", ["A"], 1, _ => { })));
		Assert.Null(Build(page => page.Slider("key", "Size", 0, 1, 0, _ => { })));
		Assert.Null(Build(page => page.Slider("key", "Size", float.NaN, 0, 1, _ => { })));
		Assert.Null(Build(page => page.Slider("key", "Size", 1, 0, float.PositiveInfinity, _ => { })));
		Assert.Null(Build(page => page.Button(" ", "Push", () => { })));
		Assert.Null(Build(_ => throw new InvalidOperationException()));
		Assert.Empty(_actions);

		var clicked = false;
		var rows = Build(page =>
		{
			page.Button("fail", "Fail", () => throw new InvalidOperationException());
			page.Button("ok", "OK", () => clicked = true);
		})!;
		Send(new(OnlineUiIntentKind.ControlInvoked, rows[0].Elements[0].Id));
		Send(new(OnlineUiIntentKind.ControlInvoked, rows[1].Elements[0].Id));
		Assert.True(clicked);
	}

	[Fact]
	public void IdsStayStableAcrossFramesButNotAcrossModsOrReplacements()
	{
		var first = Registry("a");
		var second = Registry("a.b");
		var calls = new List<string>();
		string Register(ModUiAdapter registry, string section, string name)
		{
			Assert.True(registry.RegisterLayout(section, "Title", page => page.Button("click", "Button", () => calls.Add(name))));
			var registered = registry.Layouts[registry.Layouts.Count - 1];
			var id = registered.Build(_actions)![0].Elements[0].Id;
			Assert.Equal(id, registered.Build(new Dictionary<string, Action<OnlineUiIntent>>())![0].Elements[0].Id);
			return id;
		}

		var old = Register(first, "b.c", "old");
		var sibling = Register(first, "c", "sibling");
		var other = Register(second, "c", "other");
		Assert.True(first.Unregister("b.c"));
		var replacement = Register(first, "b.c", "replacement");
		Send(new(OnlineUiIntentKind.ControlInvoked, old));
		Send(new(OnlineUiIntentKind.ControlInvoked, sibling));
		Send(new(OnlineUiIntentKind.ControlInvoked, other));
		Send(new(OnlineUiIntentKind.ControlInvoked, replacement));
		Assert.Equal(["sibling", "other", "replacement"], calls);
	}

	[Fact]
	public void UnregisterDuringDrawAndLateWritesCannotChangeTheDisplayedFrame()
	{
		IModUiLayout? captured = null;
		var registry = Registry();
		Assert.True(registry.RegisterLayout("one", "Title", page =>
		{
			captured = page;
			page.Button("close", "Close", () => { });
			registry.Unregister("one");
		}));
		var section = Assert.Single(registry.Layouts);
		Assert.Empty(section.Build(_actions)!);
		Assert.Empty(_actions);
		Assert.Empty(registry.Layouts);
		Assert.Throws<InvalidOperationException>(() => captured!.Label("late"));
	}
}
