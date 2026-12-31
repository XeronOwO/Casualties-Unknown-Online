using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using UnityEngine;
using Random = System.Random;

namespace CasualtiesUnknownOnline;

/// <summary>
/// Preferences page: local CUO multiplayer personal settings, deliberately
/// separate from the game's own options — the world palette, UI language, CUO log level,
/// and the local player colour. All of them are
/// BepInEx-config-backed and apply immediately without a restart.
///
/// <para>
/// Since ticket online-ui-art-and-controls-overhaul (S2b) each choice is the game's own control: a
/// dropdown (<c>TMP_Dropdown</c>) that opens on click, tracks the pointer and closes on click-away,
/// Escape and selection. The hand-rolled "a button that lists buttons" shape — and the three
/// open/closed booleans it needed on the window state — are gone with the IMGUI path. The player colour
/// stopped being a choice among presets in S3: it is a hex field plus a palette of blocks, so any colour
/// the game's own hex idiom can name is available.
/// </para>
/// </summary>
internal static class OnlineUiPreferencesDrawer
{
	private const float ChoiceWidth = 150f;
	private const float LogLevelChoiceWidth = 200f;

	/// <summary>The width of one palette swatch in the colour picker's grid.</summary>
	private const float SwatchWidth = 78f;

	/// <summary>The width of the live block that shows the colour the player carries now.</summary>
	private const float PreviewWidth = 64f;

	/// <summary>The id of the free colour's hex field.</summary>
	private const string ColorHexControlId = "prefs.player_color.hex";

	private const string ColorRandomControlId = "prefs.player_color.random";
	private const string ColorPickerControlId = "prefs.player_color.current";
	private static readonly Random ColorRandom = new();

	/// <summary>The prefix of one palette swatch's id; the palette entry's own name follows it.</summary>
	private const string ColorSwatchControlPrefix = "prefs.player_color.swatch.";

	private static readonly string[] LogLevels =
	[
		"Trace",
		"Debug",
		"Information",
		"Warning",
		"Error",
		"Critical",
		"None",
	];

	/// <summary>
	/// The languages the picker offers: the built-in two first, then whatever a mod registered through
	/// <see cref="ILocalizationService.RegisterCatalog"/>, in registration order. A mod's language therefore appears without a
	/// code change here — this list is a view of the service, never a second source of truth.
	/// </summary>
	private static (string Code, string Label)[] LanguageChoices(OnlineUiContext ctx)
	{
		var supported = ctx.Localization.SupportedLanguages;
		var choices = new List<(string Code, string Label)>(supported.Count);
		foreach (var code in supported)
		{
			var label = code.ToLowerInvariant() switch
			{
				"en" => "English",
				"zh" => "简体中文",
				_ => code.ToUpperInvariant(),
			};
			choices.Add((code, label));
		}

		return [.. choices];
	}

	internal static void Build(OnlineUiContext ctx, OnlineUiPageBuilder page)
	{
		page.Section(ctx.T("prefs.title"));
		page.Muted(ctx.T("prefs.local_note"));

		BuildLanguage(ctx, page);

		BuildWorldPalette(ctx, page);

		BuildLogLevel(ctx, page);

		BuildColor(ctx, page);

		BuildProfiling(ctx, page);
	}

	private static void BuildProfiling(OnlineUiContext ctx, OnlineUiPageBuilder page)
	{
		if (ctx.Profiling is not { } settings)
		{
			return;
		}

		page.Section(ctx.T("prefs.profiling"));
		const float buttonWidth = 350f;
		var recorder = settings.Recorder;
		if (recorder.Active is { } segment)
		{
			page.Button("prefs.profile_stop", ctx.T("prefs.profile_stop"), () => recorder.Stop(segment), buttonWidth,
				hoverText: ctx.T("prefs.profile_stop_hint"));
		}
		else
		{
			var manual = recorder.IsManual;
			page.Button("prefs.profile_manual", manual ? ctx.T("prefs.profile_stop") : ctx.T("prefs.profile_start"),
				() => recorder.Manual(!manual), buttonWidth, hoverText: ctx.T(manual ? "prefs.profile_stop_hint" : "prefs.profile_manual_hint"));
		}
		page.Toggle("prefs.profile_auto", ctx.T("prefs.profile_auto"), settings.Automatic,
			value => settings.Automatic = value, hoverText: ctx.T("prefs.profile_auto_hint"));
		page.NumberRule("prefs.profile_threshold", ctx.T("prefs.profile_threshold"), settings.Threshold,
			ProfileSettings.Minimum, ProfileSettings.Maximum, value => settings.Threshold = (int)Math.Round(value),
			hoverText: ctx.T("prefs.profile_threshold_hint"));
		page.NumberRule("prefs.profile_minimum", ctx.T("prefs.profile_minimum"), settings.MinimumFps,
			0, ProfileSettings.MaximumFps, value => settings.MinimumFps = (int)Math.Round(value),
			hoverText: ctx.T("prefs.profile_minimum_hint"));
		page.NumberRule("prefs.profile_drop", ctx.T("prefs.profile_drop"), settings.DropPercent,
			0, ProfileSettings.MaximumDrop, value => settings.DropPercent = (int)Math.Round(value),
			hoverText: ctx.T("prefs.profile_drop_hint"));
		page.Muted(ctx.T("prefs.profile_path"));
	}

	private static void BuildWorldPalette(OnlineUiContext ctx, OnlineUiPageBuilder page)
	{
		if (ctx.WorldPalette is not { } preference)
		{
			return;
		}

		page.Section(ctx.T("prefs.vision"));
		var palette = preference.Current;
		page.Dropdown(
			"prefs.world_palette",
			ctx.T("prefs.world_palette"),
			[ctx.T("prefs.palette_original"), ctx.T("prefs.palette_violet"), ctx.T("prefs.palette_teal")],
			(int)palette,
			index =>
			{
				if (index is >= 0 and <= (int)WorldPalette.Teal)
				{
					preference.Current = (WorldPalette)index;
				}
			},
			width: 220f);
		if (preference.Unavailable)
		{
			page.Status(ctx.T("prefs.palette_unavailable"), OnlineUiTheme.Error);
			return;
		}

		// Two pairs at nearly equal luminance, then a neutral reference. The menu is outside the
		// world camera, so the preview applies the same linear transform exactly once.
		OnlineUiElementModel Sample(float r, float g, float b)
		{
			var mapped = WorldColors.Map(palette, r, g, b);
			var color = new Color(mapped.R, mapped.G, mapped.B).gamma;
			return page.ColorSwatchElement("", new PlayerColorValue(color.r, color.g, color.b), width: 52f);
		}

		page.Row(
			page.LabelElement(ctx.T("prefs.palette_preview"), color: OnlineUiTheme.Muted),
			Sample(0.22f, 0.035f, 0.025f), Sample(0.03f, 0.09145f, 0.025f),
			Sample(0.035f, 0.1f, 0.255f), Sample(0.035f, 0.12f, 0.057f),
			Sample(0.25f, 0.25f, 0.25f));
		page.Muted(ctx.T("prefs.palette_hint"));
	}

	private static void BuildLogLevel(OnlineUiContext ctx, OnlineUiPageBuilder page)
	{
		if (ctx.Logging is not { } logging)
		{
			return;
		}

		page.Section(ctx.T("prefs.log_level"));
		var current = Array.IndexOf(LogLevels, logging.Current);
		page.Dropdown(
			"prefs.log_level",
			ctx.T("prefs.log_level_current"),
			LogLevels,
			current < 0 ? 0 : current,
			index => logging.Set(LogLevels[index]),
			width: LogLevelChoiceWidth);
		page.Muted(ctx.T("prefs.log_level_hint"));
	}

	private static void BuildLanguage(OnlineUiContext ctx, OnlineUiPageBuilder page)
	{
		if (ctx.Language is not { } language)
		{
			return;
		}

		page.Section(ctx.T("prefs.language"));
		var languages = LanguageChoices(ctx);
		var labels = new string[languages.Length];
		var current = 0;
		for (var index = 0; index < languages.Length; index++)
		{
			labels[index] = languages[index].Label;
			if (language.Current.StartsWith(languages[index].Code, StringComparison.OrdinalIgnoreCase))
			{
				current = index;
			}
		}

		page.Dropdown(
			"prefs.language",
			ctx.T("prefs.language_current"),
			labels,
			current,
			index => language.Set(languages[index].Code),
			width: ChoiceWidth);
		page.Muted(ctx.T("prefs.language_hint"));
	}

	/// <summary>
	/// The free colour picker (ticket online-ui-art-and-controls-overhaul, S3). The player's colour is no
	/// longer an index into a fixed row: the hex field accepts any colour the game's own idiom names, and
	/// the palette is offered beside it as blocks for speed. The block beside the current colour is the
	/// live swatch — it is built from the colour the player carries now, so it follows a pick at once.
	/// </summary>
	private static void BuildColor(OnlineUiContext ctx, OnlineUiPageBuilder page)
	{
		if (ctx.ColorConfig is null)
		{
			return;
		}

		page.Section(ctx.T("prefs.player_color"));
		page.Muted(ctx.T("prefs.player_color_hint"));

		// The colour the player carries now, as a block beside its name. It is read from the same fact the
		// markers are drawn from, so a pick moves the block in the frame it lands.
		var current = ctx.PlayerColor(ctx.Session.LocalSteamId);
		current = ctx.State.PlayerColorPreview ?? current;
		page.Row(
			page.LabelElement(ctx.T("prefs.player_color_current"), color: OnlineUiTheme.Muted),
			page.LabelElement(ColorName(ctx, current), alignment: OnlineUiTextAlignment.Trailing),
			page.ColorPickerElement(ColorPickerControlId, current, edit => EditPicker(ctx, edit), PreviewWidth));

		// Keep incomplete typed text until a new colour is chosen or the window closes.
		var hexText = ctx.State.PlayerColorInput ?? current.ToHexString();
		page.Row(
			page.LabelElement(ctx.T("prefs.player_color_hex"), color: OnlineUiTheme.Muted),
			page.TextFieldElement(
				ColorHexControlId,
				"",
				hexText,
				maxLength: PlayerColorValue.HexAlphaLength,
				edited: text => ApplyHex(ctx, text),
				width: ChoiceWidth));

		if (PlayerColorInputIsInvalid(ctx))
		{
			page.Status(ctx.T("prefs.player_color_invalid"), OnlineUiTheme.Error);
		}

		var palette = PlayerColorResolver.PaletteValues;
		var names = PlayerColorResolver.PaletteNames;
		var swatches = new OnlineUiElementModel[palette.Count + 1];
		for (var index = 0; index < palette.Count; index++)
		{
			var value = palette[index];
			swatches[index] = page.ColorSwatchElement(
				ColorSwatchControlPrefix + names[index],
				value,
				() => Choose(ctx, value),
				width: SwatchWidth);
		}

		swatches[palette.Count] = page.ButtonElement(
			ColorRandomControlId,
			ctx.T("prefs.player_color_random"),
			() => Choose(ctx, PlayerColorResolver.RandomColor(current, ColorRandom)),
			width: 126f);
		page.Row(swatches);
	}

	private static void EditPicker(OnlineUiContext ctx, OnlineUiIntent edit)
	{
		if (!PlayerColorValue.TryParseHex(edit.Text, out var color))
		{
			ctx.State.PlayerColorPreview = null;
			return;
		}

		if (edit.Kind == OnlineUiIntentKind.ControlCommitted)
		{
			Choose(ctx, color);
			return;
		}

		ctx.State.PlayerColorInput = null;
		ctx.State.PlayerColorPreview = color;
	}

	private static void ApplyHex(OnlineUiContext ctx, string text)
	{
		ctx.State.PlayerColorInput = text;
		if (PlayerColorValue.TryParseHex(text, out var color))
		{
			Choose(ctx, color);
		}
	}

	private static void Choose(OnlineUiContext ctx, PlayerColorValue color)
	{
		ctx.State.PlayerColorPreview = null;
		ctx.State.PlayerColorInput = null;
		ctx.ChangePlayerColor?.Invoke(color);
	}

	/// <summary>Allow an empty edit while replacing a hex value. Keep the last saved colour.</summary>
	private static bool PlayerColorInputIsInvalid(OnlineUiContext ctx) =>
		ctx.State.PlayerColorInput is { Length: > 0 } text && !PlayerColorValue.TryParseHex(text, out _);

	private static string ColorName(OnlineUiContext ctx, PlayerColorValue current)
	{
		var index = PaletteIndexOf(current.ToHexString());
		return index >= 0
			? ctx.T($"prefs.color.{PlayerColorResolver.PaletteNames[index]}")
			: current.ToHexString();
	}

	/// <summary>The palette entry the stored text came from, or -1 when it is a free colour.</summary>
	private static int PaletteIndexOf(string storedHex)
	{
		var palette = PlayerColorResolver.PaletteValues;
		for (var index = 0; index < palette.Count; index++)
		{
			if (string.Equals(palette[index].ToHexString(), storedHex, StringComparison.OrdinalIgnoreCase))
			{
				return index;
			}
		}

		return -1;
	}
}
