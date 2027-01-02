using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using CasualtiesUnknownOnline.Runtime.Localization;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.OnlineUi;

/// <summary>
/// The pin for the Online UI window's console-page removal. The user ruled (2026-09-21) that the
/// window's console page is deleted: the in-game <c>/</c> overlay is the same command and chat
/// surface with more capability (completion, history, suggestions, the notification lines), so the
/// page was a second place to keep in sync and nothing else. The ticket is
/// <c>docs/backlog/done/remove-the-online-ui-console-page.md</c>.
///
/// It reads the page shell, the page enum, the window state and the localisation catalogue as text
/// (the both-language half also reads the compiled catalogue) and lives in its own class on purpose:
/// a re-added page must fail here for its own reason, not as a missing-type compile error in some
/// other test.
///
/// What the matchers prove: the page enum contains six built-ins and the optional Mods page, in order; the tab row
/// BUILDS exactly one tab per page with a <c>tab.&lt;page&gt;</c> label, in the same order, and the whole
/// window file has exactly seven tab sites; the page dispatch is exactly one case per page, each calling that
/// page's builder; the console drawer file is deleted, its type is referenced nowhere in the plugin
/// source, and no plugin file but the overlay names <c>ctx.Commands</c>; the window state no longer
/// carries the page's input field; and the catalogue's <c>tab.</c>/<c>console.</c> keys are exactly the
/// keys some source file READS through <c>T(...)</c>, in both languages — an orphan key, a dangling
/// reference, and a key that survives only inside a comment or a log literal all fail, and the overlay's
/// own key staying read is part of that census.
///
/// The tab row and the page dispatch moved from IMGUI drawing to model building in S2b of the art and
/// controls overhaul, and the anchors moved with them: the contract is the same one — one tab per
/// surviving page, one case per page — expressed where the window is built now.
///
/// What the matchers cannot see: a rendering. "No Console tab in the window" and "<c>/</c> still opens
/// the overlay with completion, history and suggestions" are the user's real-session rows; no test in
/// this tree can draw a frame.
/// </summary>
public sealed class OnlineUiConsolePageRemovalPinTests
{
	[Fact]
	public void ThePageEnumIsExactlyTheSixBuiltInsAndTheOptionalModsPageInOrder() =>
		Assert.True(
			PageEnumHolds(ReadPageEnumSource()),
			$"unexpected Online UI page enum: {PageEnum(ReadPageEnumSource())}");

	[Fact]
	public void TheTabRowIsExactlyOneTabPerPageInPageOrder() =>
		Assert.True(
			TabRowHolds(ReadWindowSource()),
			$"the Online UI tab row is not exactly one tab per surviving page, in page order, each labelled tab.<page>: {Flatten(ExtractMember(ReadWindowSource(), TabRowAnchor))}");

	[Fact]
	public void ThePageSwitchIsExactlyOneCasePerPage() =>
		Assert.True(
			PageSwitchHolds(ReadWindowSource()),
			$"the Online UI page switch is not exactly one case per surviving page: {Flatten(SwitchBlock(ReadWindowSource()))}");

	[Fact]
	public void TheConsolePageLeavesNoTraceInThePluginSource()
	{
		Assert.False(
			File.Exists(ConsoleDrawerPath()),
			"OnlineUiConsoleDrawer.cs must be deleted with the page, not kept as a dead drawer");
		Assert.True(
			NoConsoleDrawerReference(ReadPluginSource()),
			"the console page's drawer type is still referenced from the plugin source");
	}

	[Fact]
	public void TheConsoleIsRenderedByTheOverlayAlone()
	{
		var files = PluginFilesReadingTheCommandBuffer();
		Assert.True(
			files.Count == 1 && files[0] == "CommandConsoleOverlay.cs",
			$"the in-game command buffer must be read by the overlay alone; these plugin files read it: {string.Join(", ", files)}");
	}

	[Fact]
	public void TheWindowStateNoLongerCarriesTheConsoleInputField() =>
		Assert.True(
			WindowStateHolds(ReadWindowStateSource()),
			"OnlineUiWindowState must not carry the console page's input field");

	[Fact]
	public void EveryConsoleKeyTheCatalogueDeclaresIsResolvedByTheOverlay()
	{
		// A console key the catalogue declares but nothing reads would print its English text forever, which is the exact defect this
		// ticket is about. The console's resolver is GENERIC since 2026-10-27: it once carried a switch over the six console.* literals the
		// overlay itself used, and every OTHER keyed answer (the /op, /kick, /ban and /gamerule family) printed its English text on a
		// Chinese client because of it — measured in a captured frame. The pin therefore holds the generic path: the resolver must resolve
		// ANY key, and it must not grow a key whitelist again.
		var resolver = File.ReadAllText(Path.Combine(PluginDirectory(), "ConsoleLineText.cs"));

		Assert.Contains("lookup(line.Key)", resolver, StringComparison.Ordinal);
		Assert.DoesNotContain("line.Key switch", resolver, StringComparison.Ordinal);
	}

	[Fact]
	public void TheCatalogueDeclaresExactlyTheTabAndConsoleKeysTheSourceReferences()
	{
		var declared = DeclaredUiKeys(ReadCatalogueSource());
		var referenced = ReferencedUiKeys(ReadReferencedSource());

		Assert.True(
			declared.SequenceEqual(ExpectedUiKeys),
			$"the catalogue's tab./console. keys are not the surviving set: {string.Join(", ", declared)}");
		Assert.True(
			referenced.SequenceEqual(ExpectedUiKeys),
			$"the source references a different tab./console. key set than the catalogue declares: {string.Join(", ", referenced)}");
	}

	[Fact]
	public void AnswerPartsCountAsKeyReferencesButUnrelatedStringsDoNot() =>
		Assert.Equal(["console.command.relay_timeout"], ReferencedUiKeys(
			"""new ConsoleAnswerPart("console.command.relay_timeout", name); Other("console.fake");"""));

	[Fact]
	public void BothLanguagesCarryEverySurvivingKey()
	{
		foreach (var key in ExpectedUiKeys)
		{
			Assert.True(LocalizationCatalog.English.ContainsKey(key), $"the English catalogue lost {key}");
			Assert.True(LocalizationCatalog.Chinese.ContainsKey(key), $"the Chinese catalogue lost {key}");
		}
	}

	// --- the matchers' negative samples: each rejected shape is a re-added half of the page this
	// cycle deletes, and every sample proves it really differs from the live text, so a text drift
	// cannot silently turn a sample into a tautology ---

	[Fact]
	public void ThePinRejectsAReAddedConsoleEnumMember()
	{
		var source = ReadPageEnumSource();
		var mutated = Mutate(source, "Preferences,", "Console, Preferences,");
		Assert.False(PageEnumHolds(mutated));
	}

	[Fact]
	public void ThePinRejectsAReAddedConsoleTabCall()
	{
		// the tab row back in front of Preferences, in the shape the model build spells it
		var mutated = Mutate(
			ReadWindowSource(),
			"""BuildTab(page, OnlineUiPage.Preferences, "tab.preferences", page.T("tab.preferences"));""",
			"""BuildTab(page, OnlineUiPage.Console, "tab.console", page.T("tab.console")); BuildTab(page, OnlineUiPage.Preferences, "tab.preferences", page.T("tab.preferences"));""");
		Assert.False(TabRowHolds(mutated));
	}

	[Fact]
	public void ThePinRejectsATabRowMissingAPage()
	{
		// the census is a ceiling too: a dropped tab leaves the remaining ones intact
		var mutated = Mutate(ReadWindowSource(), """BuildTab(page, OnlineUiPage.Preferences, "tab.preferences", page.T("tab.preferences"));""", string.Empty);
		Assert.False(TabRowHolds(mutated));
	}

	[Fact]
	public void ThePinRejectsAReAddedConsoleSwitchCase()
	{
		// the switch would then dispatch a page the enum no longer declares
		var mutated = Mutate(
			ReadWindowSource(),
			"case OnlineUiPage.Preferences:",
			"case OnlineUiPage.Console: OnlineUiConsoleDrawer.Draw(ctx); break; case OnlineUiPage.Preferences:");
		Assert.False(PageSwitchHolds(mutated));
	}

	[Fact]
	public void ThePinRejectsAConsoleDrawerStillReferenced()
	{
		var mutated = Mutate(
			ReadWindowSource(),
			"OnlineUiHomeDrawer.Build(ctx, page);",
			"OnlineUiConsoleDrawer.Build(ctx, page);");
		Assert.False(NoConsoleDrawerReference(mutated));
	}

	[Fact]
	public void ThePinRejectsAKeyThatSurvivesOnlyInABlockComment()
	{
		// the census counts READS: deleting the overlay's read and hiding the key text in a block
		// comment (or a log literal, below) must not satisfy it
		var mutated = Mutate(
			ReadReferencedSource(),
			"""ctx.T("console.overlay.empty")""",
			"""/* ctx.T("console.overlay.empty") */""");
		Assert.False(CatalogueAndReferencesAgree(ReadCatalogueSource(), mutated));
	}

	[Fact]
	public void ThePinRejectsMissingCanonicalCommandDescriptionLookups()
	{
		var mutated = Mutate(ReadReferencedSource(), """language.T($"console.cmd.{name}.desc")""", """language.T($"wrong.{name}.desc")""");
		Assert.False(CatalogueAndReferencesAgree(ReadCatalogueSource(), mutated));
	}

	[Fact]
	public void ThePinRejectsAKeyThatSurvivesOnlyInALogLiteral()
	{
		var mutated = Mutate(
			ReadReferencedSource(),
			"""ctx.T("console.overlay.empty")""",
			"""Logger.Info("console.overlay.empty");""");
		Assert.False(CatalogueAndReferencesAgree(ReadCatalogueSource(), mutated));
	}

	[Fact]
	public void ThePinRejectsAnExtraTabDrawnOutsideTheTabRow()
	{
		// the tab row's own body stays byte-perfect; the extra tab is built by the page pass
		var mutated = Mutate(
			ReadWindowSource(),
			TabRowCallAnchor,
			TabRowCallAnchor + "\n\t\tBuildTab(page, OnlineUiPage.Home, \"tab.home\", page.T(\"tab.home\"));");
		Assert.False(TabRowHolds(mutated));
	}

	[Fact]
	public void AnEmptyRegistryCannotLeaveAnEmptyModsPageSelected()
	{
		var source = Flatten(ReadWindowSource());
		Assert.Contains("if (selected is null && layouts.Length == 0 && _state.Page == OnlineUiPage.Mods) { _state.Page = OnlineUiPage.Preferences; }", source, StringComparison.Ordinal);
		Assert.False(TabRowHolds(Mutate(ReadWindowSource(), "if (hasLayouts)", "if (true)")));
		Assert.False(TabRowHolds(Mutate(ReadWindowSource(), TabRowCallAnchor, "BuildTabs(page, true, registered, selected);")));
	}

	[Fact]
	public void ThePinRejectsAnInlineConsolePanel()
	{
		// no drawer type name and no tab./console. key: only the command-buffer census can see it
		var mutated = Mutate(
			ReadWindowSource(),
			"OnlineUiPreferencesDrawer.Build(ctx, page);",
			"OnlineUiPreferencesDrawer.Build(ctx, page); Logger.Info(ctx.Commands.Lines.Count);");
		Assert.False(LeavesTheCommandBufferAlone(mutated));
	}

	[Fact]
	public void ThePinToleratesASessionReferenceInTheWindowState()
	{
		// the field match is word-bounded: the console input SESSION is not the deleted buffer
		var mutated = Mutate(
			ReadWindowStateSource(),
			"internal OnlineUiRuleTemplates? Templates;",
			"internal ConsoleInputSession Session = null!;\n\n\tinternal OnlineUiRuleTemplates? Templates;");
		Assert.True(WindowStateHolds(mutated));
	}

	[Fact]
	public void ThePinRejectsAReAddedConsoleInputField()
	{
		var mutated = Mutate(
			ReadWindowStateSource(),
			"internal string LobbyIdInput = \"\";",
			"internal string LobbyIdInput = \"\";\n\n\tinternal string ConsoleInput = \"\";");
		Assert.False(WindowStateHolds(mutated));
	}

	[Fact]
	public void ThePinRejectsAReAddedConsolePageKey()
	{
		// an orphan key: declared with nothing referencing it (this is how tab.console and the four
		// console.* page keys read at HEAD once the drawer is gone)
		var mutated = Mutate(
			ReadCatalogueSource(),
			"\"tab.preferences\": \"Preferences\",",
			"\"tab.preferences\": \"Preferences\",\n  \"tab.console\": \"Console\",");
		Assert.False(CatalogueAndReferencesAgree(mutated, ReadReferencedSource()));
	}

	[Fact]
	public void ThePinRejectsAReferenceWithoutAKey()
	{
		// the dangling direction: a source reference whose key the catalogue does not declare
		var mutated = Mutate(
			ReadWindowSource(),
			"ctx.T(\"window.title\")",
			"ctx.T(\"window.title\") + ctx.T(\"console.hint\")");
		Assert.False(CatalogueAndReferencesAgree(ReadCatalogueSource(), ReadReferencedSource() + mutated));
	}

	private const string TabRowAnchor = "private void BuildTabs(OnlineUiPageBuilder page, bool hasLayouts, IReadOnlyList<ModUiSection> registered, ModUiSection? selected)";
	private const string PageSwitchAnchor = "switch (_state.Page)";
	private const string ConsoleDrawerType = "OnlineUiConsoleDrawer";
	private const string CommandBufferAnchor = "ctx.Commands";
	private const string TabCallAnchor = "BuildTab(";
	private const string TabRowCallAnchor = "BuildTabs(page, layouts.Length > 0, registered, selected);";
	private const string UiKeyPattern = "(?:tab|console)\\.[a-zA-Z_.]+";

	private static readonly Regex DeclaredKeyPattern = new($@"\""({UiKeyPattern})\""\s*:", RegexOptions.Compiled);
	// A key is "referenced" by the UI when it is read through the localization accessor (`T("…")`), through the console resolver's own
	// lookup parameter (`lookup("…")`, the same read one indirection later), or when the RUNTIME authors a hint as a key (`new CommandHint("…")`)
	// that the overlay then renders — the hint must be a key + arguments, never a finished sentence (2026-10-31).
	private static readonly Regex ReferencedKeyPattern = new($@"\b(?:T|F|lookup|AddReply|AddKeyedLine|Ok|Refused|CommandHint|ConsoleAnswerPart)\(""({UiKeyPattern})""", RegexOptions.Compiled);
	private static readonly Regex ConsoleInputFieldPattern = new(@"\bConsoleInput\b", RegexOptions.Compiled);

	/// <summary>
	/// Every <c>tab.</c>/<c>console.</c> key the tree still needs: one per surviving page plus the
	/// in-game overlay's own empty-buffer line. A key outside this set is an orphan, a missing key is
	/// a dangling reference, and the in-game console's remaining keys are the overlay's.
	/// </summary>
	private static readonly string[] ExpectedUiKeys =
	[
		"console.activity.draw",
		"console.activity.drink",
		"console.activity.empty",
		"console.activity.heal",
		"console.activity.returned",
		"console.activity.topical",
		"console.activity.transfer",
		"console.activity.wear",
		"console.answer.deaths.host_only",
		"console.answer.deaths.no_report",
		"console.answer.deaths.other",
		"console.answer.deaths.self",
		"console.answer.session_facts",
		"console.chat.ambiguous",
		"console.chat.failed",
		"console.chat.incoming",
		"console.chat.length",
		"console.chat.not_sent",
		"console.chat.outgoing",
		"console.chat.partial",
		"console.chat.public",
		"console.chat.self",
		"console.chat.to_self",
		"console.chat.unavailable",
		"console.cmd.addliquid.desc",
		"console.cmd.addliquid.usage",
		"console.cmd.addxp.desc",
		"console.cmd.addxp.usage",
		"console.cmd.amputate.desc",
		"console.cmd.amputate.usage",
		"console.cmd.applylayermodifier.desc",
		"console.cmd.applylayermodifier.usage",
		"console.cmd.ban.desc",
		"console.cmd.ban.usage",
		"console.cmd.clear.desc",
		"console.cmd.clear.usage",
		"console.cmd.clone.desc",
		"console.cmd.clone.usage",
		"console.cmd.clonebg.desc",
		"console.cmd.clonebg.usage",
		"console.cmd.coagulate.desc",
		"console.cmd.coagulate.usage",
		"console.cmd.data.desc",
		"console.cmd.data.usage",
		"console.cmd.deaths.desc",
		"console.cmd.deaths.usage",
		"console.cmd.deop.desc",
		"console.cmd.deop.usage",
		"console.cmd.explode.desc",
		"console.cmd.explode.usage",
		"console.cmd.fill.desc",
		"console.cmd.fill.usage",
		"console.cmd.fillbg.desc",
		"console.cmd.fillbg.usage",
		"console.cmd.floodfill.desc",
		"console.cmd.floodfill.usage",
		"console.cmd.freecam.desc",
		"console.cmd.freecam.usage",
		"console.cmd.fullbright.desc",
		"console.cmd.fullbright.usage",
		"console.cmd.gamemode.desc",
		"console.cmd.gamemode.usage",
		"console.cmd.gamerule.desc",
		"console.cmd.gamerule.usage",
		"console.cmd.give.desc",
		"console.cmd.give.usage",
		"console.cmd.heal.desc",
		"console.cmd.heal.usage",
		"console.cmd.help.desc",
		"console.cmd.help.usage",
		"console.cmd.history.desc",
		"console.cmd.history.usage",
		"console.cmd.kick.desc",
		"console.cmd.kick.usage",
		"console.cmd.kill.desc",
		"console.cmd.kill.usage",
		"console.cmd.locate.desc",
		"console.cmd.locate.usage",
		"console.cmd.msg.desc",
		"console.cmd.msg.usage",
		"console.cmd.noclip.desc",
		"console.cmd.noclip.usage",
		"console.cmd.nukeplayerprefs.desc",
		"console.cmd.nukeplayerprefs.usage",
		"console.cmd.op.desc",
		"console.cmd.op.usage",
		"console.cmd.place.desc",
		"console.cmd.place.usage",
		"console.cmd.players.desc",
		"console.cmd.players.usage",
		"console.cmd.plushies.desc",
		"console.cmd.plushies.usage",
		"console.cmd.reattach.desc",
		"console.cmd.reattach.usage",
		"console.cmd.resetskills.desc",
		"console.cmd.resetskills.usage",
		"console.cmd.rtt.desc",
		"console.cmd.rtt.usage",
		"console.cmd.save.desc",
		"console.cmd.save.usage",
		"console.cmd.saveandquit.desc",
		"console.cmd.saveandquit.usage",
		"console.cmd.seed.desc",
		"console.cmd.seed.usage",
		"console.cmd.setblock.desc",
		"console.cmd.setblock.usage",
		"console.cmd.setblockbg.desc",
		"console.cmd.setblockbg.usage",
		"console.cmd.setbodyfield.desc",
		"console.cmd.setbodyfield.usage",
		"console.cmd.setlimbfield.desc",
		"console.cmd.setlimbfield.usage",
		"console.cmd.skiplayer.desc",
		"console.cmd.skiplayer.usage",
		"console.cmd.spawn.desc",
		"console.cmd.spawn.usage",
		"console.cmd.spawncategory.desc",
		"console.cmd.spawncategory.usage",
		"console.cmd.spectate.desc",
		"console.cmd.spectate.usage",
		"console.cmd.starterkit.desc",
		"console.cmd.starterkit.usage",
		"console.cmd.summon.desc",
		"console.cmd.summon.usage",
		"console.cmd.talk.desc",
		"console.cmd.talk.usage",
		"console.cmd.timescale.desc",
		"console.cmd.timescale.usage",
		"console.cmd.tp.desc",
		"console.cmd.tp.usage",
		"console.cmd.unban.desc",
		"console.cmd.unban.usage",
		"console.cmd.unchipped.desc",
		"console.cmd.unchipped.usage",
		"console.cmd.whoami.desc",
		"console.cmd.whoami.usage",
		"console.command.empty",
		"console.command.failed",
		"console.command.host_only",
		"console.command.relay_arguments",
		"console.command.relay_not_hosted",
		"console.command.relay_timeout",
		"console.command.relay_unavailable",
		"console.command.unknown",
		"console.help.command",
		"console.hint.length",
		"console.hint.no_match",
		"console.hint.private_to",
		"console.hint.too_long",
		"console.hint.unknown_command",
		"console.hint.usage",
		"console.history.cleared",
		"console.history.empty",
		"console.history.write_failed",
		"console.native_hint",
		"console.overlay.empty",
		"console.ready",
		"console.session_ended",
		"console.suggest.banned_steamid",
		"console.suggest.banned_steamid_hex",
		"console.suggest.data.append",
		"console.suggest.data.cursor",
		"console.suggest.data.get",
		"console.suggest.data.id",
		"console.suggest.data.insert",
		"console.suggest.data.insert_before",
		"console.suggest.data.merge",
		"console.suggest.data.merge_fields",
		"console.suggest.data.modify",
		"console.suggest.data.prepend",
		"console.suggest.data.remove",
		"console.suggest.data.set",
		"console.suggest.data.slot",
		"console.suggest.filter.distance",
		"console.suggest.filter.id",
		"console.suggest.filter.kind",
		"console.suggest.filter.limit",
		"console.suggest.filter.name",
		"console.suggest.filter.one",
		"console.suggest.filter.player",
		"console.suggest.filter.sort",
		"console.suggest.filter.type",
		"console.suggest.gamemode_spectator",
		"console.suggest.gamemode_survivor",
		"console.suggest.item_state",
		"console.suggest.json_empty",
		"console.suggest.json_template",
		"console.suggest.kind.building",
		"console.suggest.kind.dune",
		"console.suggest.kind.exp",
		"console.suggest.kind.item",
		"console.suggest.kind.liquid",
		"console.suggest.kind.liquidtile",
		"console.suggest.kind.milky",
		"console.suggest.kind.moodle",
		"console.suggest.kind.recipe",
		"console.suggest.kind.status",
		"console.suggest.kind.structure",
		"console.suggest.kind.tile",
		"console.suggest.member_name",
		"console.suggest.resource",
		"console.suggest.rule_current",
		"console.suggest.rule_value",
		"console.suggest.selector.all",
		"console.suggest.selector.close",
		"console.suggest.selector.entities",
		"console.suggest.selector.nearest",
		"console.suggest.selector.next",
		"console.suggest.selector.open",
		"console.suggest.selector.random",
		"console.suggest.selector.self",
		"console.suggest.sort.arbitrary",
		"console.suggest.sort.furthest",
		"console.suggest.sort.nearest",
		"console.suggest.sort.random",
		"console.suggest.steamid",
		"console.suggest.steamid_hex",
		"console.suggest.summon.cursor",
		"console.suggest.summon.player",
		"console.suggest.summon.random",
		"console.tab.activity",
		"console.tab.chat",
		"tab.admin",
		"tab.home",
		"tab.mods",
		"tab.network",
		"tab.players",
		"tab.preferences",
		"tab.worlds",
	];

	/// <summary>The surviving page set, in enum order: the tab row and the switch both follow it.</summary>
	private const string ExpectedPageBody = "Home, Players, Network, Admin, Worlds, Preferences, Mods,";

	private const string ExpectedTabRow = """private void BuildTabs(OnlineUiPageBuilder page, bool hasLayouts, IReadOnlyList<ModUiSection> registered, ModUiSection? selected) { BuildTab(page, OnlineUiPage.Home, "tab.home", page.T("tab.home")); BuildTab(page, OnlineUiPage.Players, "tab.players", page.T("tab.players")); BuildTab(page, OnlineUiPage.Network, "tab.network", page.T("tab.network")); BuildTab(page, OnlineUiPage.Admin, "tab.admin", page.T("tab.admin")); BuildTab(page, OnlineUiPage.Worlds, "tab.worlds", page.T("tab.worlds")); BuildTab(page, OnlineUiPage.Preferences, "tab.preferences", page.T("tab.preferences")); if (hasLayouts) { BuildTab(page, OnlineUiPage.Mods, "tab.mods", page.T("tab.mods")); } foreach (var tab in registered) { if (tab.IsTab) { page.Tab(tab.TabKey, page.T(tab.Title), _state.Page == OnlineUiPage.Mods && selected == tab, () => SelectTab(tab)); } } }""";

	private const string ExpectedPageSwitch = """switch (_state.Page) { case OnlineUiPage.Home: OnlineUiHomeDrawer.Build(ctx, page); break; case OnlineUiPage.Players: OnlineUiPlayersDrawer.Build(ctx, page); break; case OnlineUiPage.Network: OnlineUiNetworkDrawer.Build(ctx, page); break; case OnlineUiPage.Admin: OnlineUiAdminDrawer.Build(ctx, page); break; case OnlineUiPage.Worlds: OnlineUiWorldsDrawer.Build(ctx, page); break; case OnlineUiPage.Preferences: OnlineUiPreferencesDrawer.Build(ctx, page); break; case OnlineUiPage.Mods: page.ModSections(selected is null ? layouts : [selected]); break; }""";

	private static bool PageEnumHolds(string source) => PageEnum(source) == ExpectedPageBody;

	private static string PageEnum(string source) => BlockBetween(Flatten(source), '{', '}').Trim();

	private static bool TabRowHolds(string source) =>
		Flatten(ExtractMember(source, TabRowAnchor)) == ExpectedTabRow
		// The whole file, not just this member: an extra tab drawn anywhere else — the window's
		// content pass included — would render a page the rest of the pin has already deleted.
		&& CountOf(Flatten(source), TabCallAnchor) == 8
		&& CountOf(Flatten(source), "page.Tab(") == 2
		&& CountOf(Flatten(source), TabRowCallAnchor) == 1;

	private static bool PageSwitchHolds(string source) => Flatten(SwitchBlock(source)) == ExpectedPageSwitch;

	private static bool NoConsoleDrawerReference(string source) =>
		!Flatten(source).Contains(ConsoleDrawerType, StringComparison.Ordinal);

	/// <summary>
	/// The page's own input buffer must be gone. The match is word-bounded on purpose: a legitimate
	/// <c>ConsoleInputSession</c> reference in this file is not the deleted buffer, and a plain
	/// substring test failed such a reference spuriously.
	/// </summary>
	private static bool WindowStateHolds(string source) => !ConsoleInputFieldPattern.IsMatch(Flatten(source));

	private static bool CatalogueAndReferencesAgree(string catalogueSource, string referencedSource) =>
		DeclaredUiKeys(catalogueSource).SequenceEqual(ExpectedUiKeys)
		&& ReferencedUiKeys(referencedSource).SequenceEqual(ExpectedUiKeys);

	/// <summary>The keys the catalogue declares, both languages folded into one set, sorted.</summary>
	private static string[] DeclaredUiKeys(string catalogueSource) =>
		DeclaredKeyPattern.Matches(catalogueSource)
			.Cast<Match>()
			.Select(match => match.Groups[1].Value)
			.Distinct()
			.OrderBy(key => key, StringComparer.Ordinal)
			.ToArray();

	/// <summary>
	/// The keys some source file actually names, comments dropped so a comment naming a key can
	/// neither satisfy nor break the census. The catalogue itself is excluded: it declares them. A console ANSWER names its key after its sentence
	/// (`ConsoleAnswer.Ok($"…", "console.help.command", …)`, which the accessor pattern cannot see) and the console renders that key, so the answer
	/// shape counts as a reference too.
	/// </summary>
	private static string[] ReferencedUiKeys(string referencedSource)
	{
		var flattened = Flatten(referencedSource);
		var activity = Regex.Match(flattened, @"\bstring ActivityKey\(GameEvent entry\)\s*\{(?<body>.*?)\};", RegexOptions.Singleline);
		var commands = Regex.Matches(flattened, """\[ConsoleCommand\(\s*"(\w+)"\s*,""").Cast<Match>().Select(m => m.Groups[1].Value);
		var metadata = Regex.Matches(flattened, """\bT\(\$"console\.cmd\.\{name\}\.(desc|usage)"\)""").Cast<Match>()
			.SelectMany(m => commands.Select(name => $"console.cmd.{name}.{m.Groups[1].Value}"));
		return
		[
			.. AnswerWithKeyPattern.Matches(flattened).Cast<Match>().Select(match => match.Groups[1].Value)
				.Concat(ReferencedKeyPattern.Matches(flattened).Cast<Match>().Select(match => match.Groups[1].Value))
				.Concat(metadata)
				.Concat(Regex.Matches(activity.Groups["body"].Value, @"""(console\.activity\.\w+)""").Cast<Match>().Select(match => match.Groups[1].Value))
				.Distinct()
				.OrderBy(key => key, StringComparer.Ordinal),
		];
	}

	/// <summary>A console answer's dotted key, after its interpolated sentence.</summary>
	private static readonly Regex AnswerWithKeyPattern = new($@"(?:Ok|Refused)\([^;]*?""({UiKeyPattern})""", RegexOptions.Compiled);

	private static string BlockBetween(string text, char open, char close)
	{
		var start = text.IndexOf(open);
		Assert.True(start >= 0, $"the block opener `{open}` was not found");
		var end = text.IndexOf(close, start + 1);
		Assert.True(end > start, $"the block closer `{close}` was not found");
		return text.Substring(start + 1, end - start - 1);
	}

	/// <summary>The page switch's own block: the anchor through its closing brace at two tabs.</summary>
	private static string SwitchBlock(string source)
	{
		var start = source.IndexOf(PageSwitchAnchor, StringComparison.Ordinal);
		Assert.True(start >= 0, $"the page switch `{PageSwitchAnchor}` was not found in OnlineUiWindow.cs");
		var end = source.IndexOf("\n\t\t}", start, StringComparison.Ordinal);
		Assert.True(end > start, "the page switch has no closing brace at two tabs");
		return source.Substring(start, end - start + "\n\t\t}".Length);
	}

	/// <summary>The member's declaration line and its body, up to the next member (a line that starts at
	/// one tab with a declaration or with its doc comment).</summary>
	private static string ExtractMember(string source, string marker)
	{
		var start = source.IndexOf(marker, StringComparison.Ordinal);
		Assert.True(start >= 0, $"{marker} not found");
		var lines = source.Substring(start).Split('\n');
		var kept = new List<string> { lines[0] };
		for (var i = 1; i < lines.Length; i++)
		{
			var line = lines[i];
			if (line.StartsWith("\tprivate ", StringComparison.Ordinal)
				|| line.StartsWith("\tinternal ", StringComparison.Ordinal)
				|| line.StartsWith("\t/// ", StringComparison.Ordinal))
			{
				break;
			}

			kept.Add(line);
		}

		return string.Join("\n", kept);
	}

	private static string Mutate(string body, string from, string to)
	{
		Assert.True(body.Contains(from, StringComparison.Ordinal), $"the mutation anchor `{from}` is not in the live body — the sample would silently no-op");
		var mutated = body.Replace(from, to);
		Assert.NotEqual(body, mutated);
		return mutated;
	}

	private static int CountOf(string text, string needle)
	{
		var count = 0;
		for (var index = text.IndexOf(needle, StringComparison.Ordinal);
			index >= 0;
			index = text.IndexOf(needle, index + needle.Length, StringComparison.Ordinal))
		{
			count++;
		}

		return count;
	}

	private static bool LeavesTheCommandBufferAlone(string source) =>
		!Flatten(source).Contains(CommandBufferAnchor, StringComparison.Ordinal);

	/// <summary>The plugin files whose code reads the in-game command buffer — the overlay alone, today.</summary>
	private static List<string> PluginFilesReadingTheCommandBuffer() =>
		Directory.GetFiles(PluginDirectory(), "*.cs", SearchOption.AllDirectories)
			.Where(path => !IsBuildOutput(path))
			.Where(path => !LeavesTheCommandBufferAlone(File.ReadAllText(path)))
			.Select(path => Path.GetFileName(path)!)
			.OrderBy(name => name, StringComparer.Ordinal)
			.ToList();

	/// <summary>
	/// Flattens text to one whitespace-normalised line with its comments removed — line comments AND
	/// block comments, so a key hidden in either can neither satisfy a pin nor break one — while string
	/// and character literals survive verbatim.
	/// </summary>
	private static string Flatten(string text)
	{
		var kept = new StringBuilder(text.Length);
		for (var i = 0; i < text.Length; i++)
		{
			var current = text[i];

			if (current == '"' || current == '\'')
			{
				kept.Append(current);
				for (i++; i < text.Length; i++)
				{
					kept.Append(text[i]);
					if (text[i] == '\\')
					{
						i++;
						if (i < text.Length)
						{
							kept.Append(text[i]);
						}

						continue;
					}

					if (text[i] == current)
					{
						break;
					}
				}

				continue;
			}

			if (current == '/' && i + 1 < text.Length && text[i + 1] == '/')
			{
				while (i < text.Length && text[i] != '\n')
				{
					i++;
				}

				kept.Append(' ');
				continue;
			}

			if (current == '/' && i + 1 < text.Length && text[i + 1] == '*')
			{
				for (i += 2; i + 1 < text.Length && !(text[i] == '*' && text[i + 1] == '/'); i++)
				{
				}

				i++;
				kept.Append(' ');
				continue;
			}

			kept.Append(current);
		}

		return string.Join(" ", kept.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
	}

	private static string ReadPageEnumSource() => File.ReadAllText(Path.Combine(PluginDirectory(), "OnlineUiPage.cs"));

	private static string ReadWindowSource() => File.ReadAllText(Path.Combine(PluginDirectory(), "OnlineUiWindow.cs"));

	private static string ReadWindowStateSource() => File.ReadAllText(Path.Combine(PluginDirectory(), "OnlineUiWindowState.cs"));

	private static string ReadCatalogueSource()
	{
		// The catalogue is data now: both embedded JSON files are folded into one text, so the pin's key census sees the same
		// set the loader reads.
		var directory = Path.Combine(SourceRoot(), "CasualtiesUnknownOnline.Runtime", "Localization");
		return File.ReadAllText(Path.Combine(directory, "en.json")) + File.ReadAllText(Path.Combine(directory, "zh.json"));
	}

	private static string ConsoleDrawerPath() => Path.Combine(PluginDirectory(), "OnlineUiConsoleDrawer.cs");

	private static string ReadPluginSource() => string.Join(
		"\n",
		Directory.GetFiles(PluginDirectory(), "*.cs", SearchOption.AllDirectories)
			.Where(path => !IsBuildOutput(path))
			.OrderBy(path => path, StringComparer.Ordinal)
			.Select(File.ReadAllText));

	/// <summary>Every source file but the catalogue that declares the keys, and without build output.</summary>
	private static string ReadReferencedSource() => string.Join(
		"\n",
		Directory.GetFiles(SourceRoot(), "*.cs", SearchOption.AllDirectories)
			.Where(path => !path.EndsWith("LocalizationCatalog.cs", StringComparison.Ordinal))
			.Where(path => !IsBuildOutput(path))
			.OrderBy(path => path, StringComparer.Ordinal)
			.Select(File.ReadAllText));

	private static bool IsBuildOutput(string path) =>
		path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
		|| path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal);

	private static string SourceRoot() => Path.Combine(FindRepositoryRoot(), "src");

	private static string PluginDirectory() => Path.Combine(SourceRoot(), "CasualtiesUnknownOnline.Plugin");

	private static string FindRepositoryRoot()
	{
		var directory = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
		while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "CasualtiesUnknownOnline.slnx")))
		{
			directory = directory.Parent;
		}

		if (directory is null)
		{
			throw new InvalidOperationException("could not locate repository root (CasualtiesUnknownOnline.slnx)");
		}

		return directory.FullName;
	}
}
