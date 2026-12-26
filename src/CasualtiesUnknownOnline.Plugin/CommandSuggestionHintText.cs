using System;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;

namespace CasualtiesUnknownOnline;

/// <summary>
/// The grey half of a completion row: what the candidate IS, in the reader's language. Every key is a literal handed straight to <c>ctx.T</c>/<c>ctx.F</c>, which
/// is the shape the localisation census and the console page pin read, so each catalogue entry is provably read; a hint the catalogue cannot hold answers null and
/// the row shows nothing rather than English.
/// </summary>
/// <remarks>
/// Its own type because the overlay is the drawing surface and was already at the aggregate line limit: a switch over the hint vocabulary is content, not layout,
/// and it changes for reasons the overlay's panel work does not (a mod adds a hint kind, a catalogue gains a key).
/// </remarks>
internal static class CommandSuggestionHintText
{
	internal static string? Of(OnlineUiContext ctx, CommandSuggestion suggestion) => suggestion.Hint switch
	{
		CommandSuggestionHint.None => null,
		CommandSuggestionHint.Command => suggestion.Description,
		CommandSuggestionHint.DataGet => ctx.T("console.suggest.data.get"),
		CommandSuggestionHint.DataMerge => ctx.T("console.suggest.data.merge"),
		CommandSuggestionHint.DataModify => ctx.T("console.suggest.data.modify"),
		CommandSuggestionHint.DataRemove => ctx.T("console.suggest.data.remove"),
		CommandSuggestionHint.DataWord => suggestion.Text switch
		{
			"cursor" => ctx.T("console.suggest.data.cursor"),
			"slot" => ctx.T("console.suggest.data.slot"),
			"id" => ctx.T("console.suggest.data.id"),
			"set" => ctx.T("console.suggest.data.set"),
			"merge" => ctx.T("console.suggest.data.merge_fields"),
			"append" => ctx.T("console.suggest.data.append"),
			"prepend" => ctx.T("console.suggest.data.prepend"),
			"insert" => ctx.T("console.suggest.data.insert"),
			_ => null,
		},
		CommandSuggestionHint.DataInsertBefore => ctx.T("console.suggest.data.insert_before"),
		CommandSuggestionHint.DataInsertEnd => ctx.T("console.suggest.data.append"),
		CommandSuggestionHint.SelectorAllPlayers => ctx.T("console.suggest.selector.all"),
		CommandSuggestionHint.SelectorAllEntities => ctx.T("console.suggest.selector.entities"),
		CommandSuggestionHint.SelectorNearestPlayer => ctx.T("console.suggest.selector.nearest"),
		CommandSuggestionHint.SelectorRandomPlayer => ctx.T("console.suggest.selector.random"),
		CommandSuggestionHint.SelectorSelf => ctx.T("console.suggest.selector.self"),
		CommandSuggestionHint.MemberName => ctx.T("console.suggest.member_name"),
		CommandSuggestionHint.SteamId => ctx.T("console.suggest.steamid"),
		CommandSuggestionHint.SteamIdHex => ctx.T("console.suggest.steamid_hex"),
		CommandSuggestionHint.BannedSteamId => ctx.T("console.suggest.banned_steamid"),
		CommandSuggestionHint.BannedSteamIdHex => ctx.T("console.suggest.banned_steamid_hex"),
		CommandSuggestionHint.FilterBy or CommandSuggestionHint.FilterValue => SelectorHint(ctx, suggestion.Args),
		CommandSuggestionHint.SelectorOpen => ctx.T("console.suggest.selector.open"),
		CommandSuggestionHint.SelectorClose => ctx.T("console.suggest.selector.close"),
		CommandSuggestionHint.SelectorNext => ctx.T("console.suggest.selector.next"),
		CommandSuggestionHint.JsonEmpty => ctx.T("console.suggest.json_empty"),
		CommandSuggestionHint.JsonTemplate => ctx.T("console.suggest.json_template"),
		CommandSuggestionHint.SummonPosition => suggestion.Text switch
		{
			"cursor" => ctx.T("console.suggest.summon.cursor"),
			"player" => ctx.T("console.suggest.summon.player"),
			"random" => ctx.T("console.suggest.summon.random"),
			_ => null,
		},
		CommandSuggestionHint.BodySlot => ctx.T("console.suggest.body_slot"),
		CommandSuggestionHint.GamemodeValue => suggestion.Text switch
		{
			"survivor" => ctx.T("console.suggest.gamemode_survivor"),
			"spectator" => ctx.T("console.suggest.gamemode_spectator"),
			_ => null,
		},
		CommandSuggestionHint.HostRuleCurrent or CommandSuggestionHint.HostRuleValue => Rule(ctx, suggestion),
		CommandSuggestionHint.ResourceLocation => ResourceLocation(ctx, suggestion),
		CommandSuggestionHint.ItemState => ctx.T("console.suggest.item_state"),
		CommandSuggestionHint.KeyedText => Keyed(ctx, suggestion),
		CommandSuggestionHint.ChipState => suggestion.Text == "true" ? ctx.T("travel.chip.true") : ctx.T("travel.chip.false"),
		CommandSuggestionHint.PointerCell => ctx.T("travel.cell"),
		CommandSuggestionHint.PointerDestination => ctx.T("travel.cursor"),
		_ => null,
	};

	private static string? Rule(OnlineUiContext ctx, CommandSuggestion suggestion)
	{
		var current = suggestion.Hint == CommandSuggestionHint.HostRuleCurrent;
		if (suggestion.Args is not [string other] || HostRuleCensus.Find(current ? suggestion.Text : other) is not { } row)
		{
			return null;
		}

		var label = ctx.T(row.LabelKey);
		var value = OnlineUiHostRules.ValueLabel(ctx.Localization, row, current ? other : suggestion.Text);
		return current ? ctx.F("console.suggest.rule_current", label, value) : ctx.F("console.suggest.rule_value", label, value);
	}

	/// <summary>
	/// A content-id candidate's row: the reader's own name for the content, and what kind it is (`casualties_unknown:waterbottle` + "bottled water (item)"). The id itself is the
	/// button's text; this is the grey half that makes a transliterated match readable (user's 2026-10-30 report: a pinyin hit listed a bare id with nothing else).
	/// </summary>
	private static string? ResourceLocation(OnlineUiContext ctx, CommandSuggestion suggestion)
	{
		var kind = suggestion.Args.Length > 1 ? suggestion.Args[0] as string : null;
		var name = suggestion.Args.Length > 1 ? suggestion.Args[1] as string : null;
		if (string.IsNullOrWhiteSpace(name))
		{
			return null;
		}

		var kindLabel = KindLabel(ctx, kind);
		return string.IsNullOrWhiteSpace(kindLabel) ? name : ctx.F("console.suggest.resource", name, kindLabel);
	}

	private static string? SelectorHint(OnlineUiContext ctx, object?[] args) => args switch
	{
		["type"] => ctx.T("console.suggest.filter.type"),
		["kind"] => ctx.T("console.suggest.filter.kind"),
		["kind", "exp"] => ctx.T("console.suggest.kind.exp"),
		["kind", "milky"] => ctx.T("console.suggest.kind.milky"),
		["kind", "dune"] => ctx.T("console.suggest.kind.dune"),
		["id"] => ctx.T("console.suggest.filter.id"),
		["name"] => ctx.T("console.suggest.filter.name"),
		["distance"] => ctx.T("console.suggest.filter.distance"),
		["limit"] => ctx.T("console.suggest.filter.limit"),
		["sort"] => ctx.T("console.suggest.filter.sort"),
		["type", string type] when CommandSelectorFilter.IsTypeMatch(type) => ctx.T("console.suggest.filter.player"),
		["limit", "1"] => ctx.T("console.suggest.filter.one"),
		["sort", "nearest"] => ctx.T("console.suggest.sort.nearest"),
		["sort", "furthest"] => ctx.T("console.suggest.sort.furthest"),
		["sort", "random"] => ctx.T("console.suggest.sort.random"),
		["sort", "arbitrary"] => ctx.T("console.suggest.sort.arbitrary"),
		_ => null,
	};

	/// <summary>
	/// One content kind in the reader's language. A kind a mod invented has no catalogue entry, and then the raw tag is shown — the row says what it can, and
	/// never prints a key.
	/// </summary>
	private static string KindLabel(OnlineUiContext ctx, string? kind) => kind switch
	{
		"item" => ctx.T("console.suggest.kind.item"),
		"recipe" => ctx.T("console.suggest.kind.recipe"),
		"liquid" => ctx.T("console.suggest.kind.liquid"),
		"liquidtile" => ctx.T("console.suggest.kind.liquidtile"),
		"tile" => ctx.T("console.suggest.kind.tile"),
		"building" => ctx.T("console.suggest.kind.building"),
		"structure" => ctx.T("console.suggest.kind.structure"),
		"status" => ctx.T("console.suggest.kind.status"),
		"moodle" => ctx.T("console.suggest.kind.moodle"),
		null or "" => string.Empty,
		_ => kind,
	};

	/// <summary>
	/// A field or mod hint: <c>Args[0]</c> is its catalogue key and the rest are its format arguments.
	/// </summary>
	private static string? Keyed(OnlineUiContext ctx, CommandSuggestion suggestion)
	{
		if (suggestion.Args.Length == 0 || suggestion.Args[0] is not string key || key.Length == 0)
		{
			return null;
		}

		var arguments = new object?[suggestion.Args.Length - 1];
		for (var index = 1; index < suggestion.Args.Length; index++)
		{
			arguments[index - 1] = suggestion.Args[index];
		}

		try
		{
			var text = ctx.F(key, arguments);
			return string.Equals(text, key, StringComparison.Ordinal) ? null : text;
		}
		catch (FormatException)
		{
			// A broken mod translation must not interrupt the IMGUI pass.
			return null;
		}
	}
}
