using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Session.Chat;
using CasualtiesUnknownOnline.Runtime.Session.Content;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// The console's completion side: which commands are offered, what the token under the caret completes to,
/// and the usage hint. It was split out of <see cref="CommandConsoleService"/> (which was at the
/// class-size gate) along the responsibility line the console already had — this class asks what the
/// registry and the session HOLD, while the service scripts input, gates permissions and renders answers.
///
/// <para>
/// One authority predicate filters everything here: <see cref="ConsoleCommandAuthority"/>. A command the
/// caller may not run is not offered by name, its arguments do not complete when the line is typed anyway,
/// and <c>/help</c> uses the same predicate. Hiding is a courtesy, not the enforcement — the handler still
/// refuses the typed line.
/// </para>
///
/// <para>
/// Contextual sources run before the per-argument-kind fallback, in a fixed order: the item-data verb word,
/// the host-rule vocabulary, then the target, path and SNBT state. The
/// cheat gate is asked once per suggestion call for the item-data write half, in its QUIET form, so a
/// keystroke never writes a refusal line to the log.
/// </para>
/// </summary>
internal sealed class CommandConsoleCompletion(
	ConsoleCommandRegistry commands,
	ISessionControl session,
	IHostBanService bans,
	IResourceLocationCatalog resourceLocations,
	ModContentResourceLocationSource modContent,
	ConsoleCommandAuthority authority,
	CheatVerbGate cheatVerbs,
	IKernelItemFacts kernelItems,
	IItemStateLanguage itemStateLanguage,
	ItemDataTargets targets,
	CommandSelectorSuggestions selectors,
	IHostRules hostRules,
	ILogger log,
	ILocalizationService? language,
	WorldCommandCompletion worldInput,
	INativeStructurePlacement? nativeStructures = null)
{
	private static readonly CommandSuggestion[] JsonSuggestions =
	[
		new("{}", CommandSuggestionHint.JsonEmpty, Verbatim: true),
		new("{\"key\": \"value\"}", CommandSuggestionHint.JsonTemplate, Verbatim: true),
	];

	private readonly ConsoleCommandRegistry _commands = commands;
	private readonly ISessionControl _session = session;
	private readonly IHostBanService _bans = bans;
	private readonly IResourceLocationCatalog _resourceLocations = resourceLocations;
	private readonly ConsoleCommandAuthority _authority = authority;
	private readonly CheatVerbGate _cheatVerbs = cheatVerbs;
	private readonly ItemStateCompletion _itemState = new(kernelItems, itemStateLanguage, targets, modContent, selectors);
	private readonly ArgumentWordCompletion _argumentWords = new(modContent);
	private readonly HostRuleCompletion _hostRules = new(hostRules);
	private readonly INativeStructurePlacement? _nativeStructures = nativeStructures;
	private readonly ILogger _log = log;

	internal IReadOnlyList<CommandSuggestion> Suggest(string input)
	{
		input = input.TrimStart();
		if (!input.StartsWith("/", StringComparison.Ordinal))
		{
			return [];
		}

		var tokens = CommandLineTokenizer.Tokenize(input);
		if (tokens.Count == 0)
		{
			return [];
		}

		if (tokens.Count == 1 && IsCommandTokenAtEnd(input, tokens[0]))
		{
			var partial = tokens[0].Unquoted;
			if (partial.StartsWith("/", StringComparison.Ordinal))
			{
				partial = partial.Substring(1);
			}

			return CommandSuggestions.CommandNames(_commands.All.Where(_authority.MayRun), partial, language);
		}

		var command = FindCommand(tokens[0].Unquoted);
		if (command is null || !_authority.MayRun(command))
		{
			return [];
		}

		var current = CommandLineTokenizer.CurrentToken(input);
		var argumentIndex = current.Length == 0 ? tokens.Count : tokens.Count - 1;
		if (argumentIndex < 1)
		{
			return [];
		}

		if (worldInput.Native(command.Name, argumentIndex, tokens, current, selectors) is { } native)
		{
			return native;
		}

		var pairs = BlockEditPlan.CoordinatePairs(command.Name);
		if (pairs > 0)
		{
			return worldInput.Blocks(pairs, argumentIndex, current.CompletionValue, _resourceLocations);
		}

		if (command.Name == "tp")
		{
			// A position already started with X needs just Y. Quoted player names and
			// selectors still take a complete destination, including the name "cursor".
			if (argumentIndex == 2 && !tokens[1].Quoted
				&& (tokens[1].Text.Equals("cursor", StringComparison.OrdinalIgnoreCase)
					|| (WorldCoordinates.TryAxis(tokens[1].Text, 0, out _) && !ulong.TryParse(tokens[1].Text, out _))))
			{
				return [];
			}

			return worldInput.Travel(argumentIndex, current.Text, selectors);
		}

		if (command.Name == "place" && argumentIndex == 2 && tokens.Count > 1
			&& string.Equals(tokens[1].Unquoted, "structure", StringComparison.OrdinalIgnoreCase))
		{
			var structurePrefix = current.CompletionValue;
			return [.. (_nativeStructures?.StructureIds ?? []).Where(id =>
				id.StartsWith(structurePrefix, StringComparison.OrdinalIgnoreCase)).Select(id => new CommandSuggestion(id))];
		}

		if (command.Syntax.Count > 0)
		{
			return FromSyntax(command, [.. tokens.Skip(1).Take(argumentIndex - 1).Select(token => token.Unquoted)], current);
		}

		var isData = string.Equals(command.Name, "data", StringComparison.OrdinalIgnoreCase);
		var mayRunCheatVerbs = isData && _cheatVerbs.MayRun("data");
		if (ItemDataVerbCompletion.TrySuggest(command.Name, tokens, current, mayRunCheatVerbs, out var dataVerbs))
		{
			return dataVerbs;
		}

		if (_hostRules.TrySuggest(command.Name, tokens, current, out var ruleSuggestions))
		{
			return ruleSuggestions;
		}

		// A verb whose argument is a closed word set answers here, from the same values its handler accepts.
		if (GamemodeCompletion.TrySuggest(command.Name, tokens, current, out var modeSuggestions))
		{
			return modeSuggestions;
		}

		// The write half's SNBT state is the same cheat verb's argument: a caller the gate refuses gets no
		// state vocabulary either, while /data get's own completion is unaffected.
		var dataWriteLocked = isData
			&& tokens.Count > 1
			&& ItemDataVerbParser.IsWriteVerb(tokens[1].Unquoted)
			&& !mayRunCheatVerbs;

		// A summoned item accepts either a position or a state after its id; offer both in the same list.
		if (!dataWriteLocked && _itemState.TrySuggest(command.Name, tokens, current, out var stateSuggestions))
		{
			return _argumentWords.TrySuggest(command.Name, tokens, current, out var alsoWords)
				? [.. stateSuggestions, .. alsoWords]
				: stateSuggestions;
		}

		// …and so does an argument whose legal words come from the parser the verb reads (a summon position).
		if (_argumentWords.TrySuggest(command.Name, tokens, current, out var wordSuggestions))
		{
			return wordSuggestions;
		}

		if (argumentIndex > command.ArgumentKinds.Count)
		{
			return [];
		}

		var prefix = current.CompletionValue;
		if (string.Equals(command.Name, "give", StringComparison.OrdinalIgnoreCase))
		{
			if (argumentIndex == 1)
			{
				return selectors.Suggest(current.Text);
			}

			return argumentIndex == 2 && prefix.IndexOf('{') < 0
				? SuggestResourceLocations(prefix, entry => entry.Kind == ModContentKind.Item
					&& !ItemGiveParser.IsItemTargetKeyword(entry.Id.Path, entry.Id))
				: [];
		}

		if (command.Name == "spawn")
		{
			return SuggestSpawnables(prefix, includeItems: true);
		}

		if (command.Name == "summon")
		{
			if (argumentIndex == 1)
			{
				string[] groups = [WorldSummonParser.ItemKeyword, WorldSummonParser.EntityKeyword];
				var words = groups.Where(word => word.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
					.Select(word => new CommandSuggestion(word)).ToArray();
				if (words.Length > 0)
				{
					return words;
				}

				return SuggestSpawnables(prefix, direct: true);
			}

			return WorldSummonParser.Group(tokens[1].Unquoted) switch
			{
				WorldSummonKind.Item => SuggestResourceLocations(prefix, entry => entry.Kind == ModContentKind.Item),
				WorldSummonKind.Entity => SuggestSpawnables(prefix),
				_ => [],
			};
		}

		var kind = command.ArgumentKinds[argumentIndex - 1];
		return SuggestFor(kind, kind is CommandArgumentKind.Selector or CommandArgumentKind.PlayerOrSteamId ? current.Text : prefix, command);
	}

	/// <summary>One argument kind's candidates, the narrow surface the UI can also ask directly.</summary>
	internal IReadOnlyList<CommandSuggestion> Suggest(CommandArgumentKind kind, string prefix) => SuggestFor(kind, prefix, null);

	/// <summary>
	/// The hint about the line as typed, or null when there is nothing to explain. A hint is not a completion: rows offer what COULD be typed, this explains what WAS
	/// typed while the player can still fix it (user direction 2026-10-30: the console used to stay silent until Enter, and a refused token only got an answer after
	/// the line had been sent). Two cases are worth a line — an unknown verb, and a token nothing matches at a position the grammar expects something in; a line the
	/// list already explains stays quiet, so the hint never competes with the candidates.
	/// </summary>
	internal CommandHint? GetHint(string line, int? cursor)
	{
		var fullLine = line.TrimStart();
		if (!fullLine.StartsWith("/", StringComparison.Ordinal))
		{
			return LengthHint(fullLine);
		}

		var input = cursor is { } end && end < line.Length ? line.Substring(0, Math.Max(0, end)).TrimStart() : fullLine;
		var tokens = CommandLineTokenizer.Tokenize(input);
		if (tokens.Count == 0)
		{
			return null;
		}

		// A lone "/" is the console just opened, not a wrong command: nothing has been typed yet.
		if (string.Equals(tokens[0].Unquoted, "/", StringComparison.Ordinal))
		{
			return null;
		}

		var command = FindCommand(tokens[0].Unquoted);
		if (command is null || !_authority.MayRun(command))
		{
			return tokens.Count == 1 && Suggest(input).Count > 0
				? null : new CommandHint("console.hint.unknown_command", tokens[0].Unquoted);
		}

		if (command.Name == "msg" && tokens.Count > 1 && tokens[1].Start + tokens[1].Length < input.Length)
		{
			if (PrivateChatCommands.RecipientRefusal(_session, tokens[1].Text, out var target) is { } refusal)
			{
				return new CommandHint(refusal.Key!);
			}

			var body = fullLine.Substring(tokens[1].Start + tokens[1].Length).TrimStart();
			var label = ConsolePlayerName.Capture(_session, target).Label(language);
			return LengthHint(body, label) ?? new CommandHint("console.hint.private_to", label);
		}

		var current = CommandLineTokenizer.CurrentToken(input);
		if (command.Syntax.Count > 0 && tokens.Count > 1)
		{
			var arguments = tokens.Skip(1).Select(token => token.Unquoted).ToList();
			var matched = command.Syntax.Max(path => path.MatchedCount(arguments, partial: current.Length > 0));
			if (matched < arguments.Count)
			{
				return new CommandHint("console.hint.no_match", arguments[matched], CommandDescriptions.UsageOf(language, command));
			}
		}

		if (tokens.Count <= 1 || current.Length == 0)
		{
			return new CommandHint("console.hint.usage", CommandDescriptions.UsageOf(language, command));
		}

		// Only a closed vocabulary can diagnose a miss. A number, name or mod argument may be
		// perfectly valid even when a completer has no proposals for it.
		if (tokens.Count == 2 && command.Name is "help" or "gamemode" or "gamerule" or "data" && Suggest(input).Count == 0)
		{
			return new CommandHint("console.hint.no_match", current.Unquoted, CommandDescriptions.UsageOf(language, command));
		}

		return null;
	}

	private static CommandHint? LengthHint(string text, string? recipient = null)
	{
		var length = text.TrimEnd().Length;
		if (length < ChatPolicy.MaxLength - 20)
		{
			return null;
		}

		var prefix = recipient is null ? "" : $"{recipient}  ";
		return length > ChatPolicy.MaxLength
			? new CommandHint("console.hint.too_long", prefix, length, ChatPolicy.MaxLength)
			: new CommandHint("console.hint.length", prefix, length, ChatPolicy.MaxLength);
	}

	private CommandDefinition? FindCommand(string name)
	{
		if (name.StartsWith("/", StringComparison.Ordinal))
		{
			name = name.Substring(1);
		}

		return _commands.Find(name);
	}

	private static bool IsCommandTokenAtEnd(string input, CommandLineTokenizer.Token token)
	{
		var current = CommandLineTokenizer.CurrentToken(input);
		return current.Length == token.Length && current.Start == token.Start;
	}

	private IReadOnlyList<CommandSuggestion> SuggestFor(CommandArgumentKind kind, string prefix, CommandDefinition? command) => kind switch
	{
		// The one argument kind that names commands is /help's: completing a hidden name there would leak the
		// word the list just hid, so the authority filter applies to it too.
		CommandArgumentKind.CommandName => CommandSuggestions.CommandNames(_commands.All.Where(_authority.MayRun), prefix, language),
		CommandArgumentKind.PlayerOrSteamId when command?.Name == "deaths" && _session.Role != SessionRole.Host => [],
		CommandArgumentKind.PlayerOrSteamId when command?.Name == "deaths" && (prefix.Length == 0 || prefix[0] == '@') =>
			selectors.Suggest(prefix),
		CommandArgumentKind.PlayerOrSteamId => CommandSuggestions.Members(_session, prefix),
		CommandArgumentKind.SteamId => CommandSuggestions.BannedSteamIds(_bans, prefix),
		CommandArgumentKind.Selector => selectors.Suggest(prefix),
		CommandArgumentKind.Json => [.. JsonSuggestions.Where(s => s.Text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))],
		CommandArgumentKind.ResourceLocation => SuggestResourceLocations(prefix),
		CommandArgumentKind.WorldPosition => [.. new[] { "cursor", "player", "random" }
			.Where(word => word.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).Select(word => new CommandSuggestion(word))],
		_ => [],
	};

	/// <summary>
	/// The catalog owns matching and ranking.
	/// </summary>
	private IReadOnlyList<CommandSuggestion> SuggestSpawnables(string prefix, bool includeItems = false, bool direct = false)
	{
		bool Allowed(ResourceLocationEntry entry) => (includeItems && entry.Kind == ModContentKind.Item)
			|| (entry.Kind == ModContentKind.Building && (!direct || WorldSummonParser.Group(entry.Id.Path) == null));
		var entries = _resourceLocations is ResourceLocationCatalog catalog
			? catalog.SuggestFrom(prefix, modContent.NativeEntities.Where(Allowed).Concat(catalog.Candidates(Allowed)).OrderBy(entry => entry.Id))
			: _resourceLocations.Suggest(prefix).Where(Allowed);
		// Rank both display names first, then offer each insertion only once.
		return [.. entries.GroupBy(entry => entry.Id).Select(group =>
		{
			var entry = group.First();
			var text = direct ? entry.Id.Path : entry.Id.ToString();
			return group.Any(other => other.Kind != entry.Kind)
				? new CommandSuggestion(text)
				: new CommandSuggestion(text, CommandSuggestionHint.ResourceLocation, Args: [entry.Kind, entry.DisplayName]);
		})];
	}

	private IReadOnlyList<CommandSuggestion> SuggestResourceLocations(string prefix, Func<ResourceLocationEntry, bool>? eligible = null)
	{
		var entries = eligible is null ? _resourceLocations.Suggest(prefix)
			: _resourceLocations is ResourceLocationCatalog catalog ? catalog.Suggest(prefix, eligible)
			: _resourceLocations.Suggest(prefix).Where(eligible);
		return [.. entries.Select(entry => new CommandSuggestion(
			entry.Id.ToString(),
			CommandSuggestionHint.ResourceLocation, Args: [entry.Kind, entry.DisplayName]))];
	}

	private IReadOnlyList<CommandSuggestion> FromSyntax(CommandDefinition command, IReadOnlyList<string> previous, CommandLineTokenizer.Token current)
	{
		var result = new List<CommandSuggestion>();
		var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var path in command.Syntax)
		{
			if (path.GetNode(previous.Count) is not { } node || path.MatchedCount(previous) != previous.Count)
			{
				continue;
			}

			var prefix = node.Kind is CommandArgumentKind.Selector or CommandArgumentKind.PlayerOrSteamId
				|| (node.IsChoice && command.Name == "spectate") ? current.Text : current.CompletionValue;
			var suggestions = node.Choices.Count > 0
				? node.Choices.Where(word => word.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
					.Select(word => command.Name == "unchipped" && command.OwnerModId is null
						? new CommandSuggestion(word, CommandSuggestionHint.ChipState)
						: new CommandSuggestion(word))
				: FromTheParameter(command.Name, node, previous, prefix) ?? SuggestFor(node.Kind, prefix, command);
			result.AddRange(suggestions.Where(candidate => seen.Add(candidate.Text)));
		}

		return result;
	}

	/// <summary>A custom completer proposes candidates; only the absence of one delegates to the framework's own source.</summary>
	private IReadOnlyList<CommandSuggestion>? FromTheParameter(
		string name,
		CommandArgument parameter,
		IReadOnlyList<string> previous,
		string prefix)
	{
		if (parameter.Completer is not { } completer)
		{
			return null;
		}

		var context = new ParameterCompletionContext(name, previous.Count, previous, prefix, ModSessionSnapshot.Capture(_session));
		try
		{
			var candidates = completer.Complete(context) ?? [];
			return [.. candidates.Select(candidate => ToSuggestion(candidate, parameter.HintKey))];
		}
		catch (Exception exception)
		{
			// A mod's completer runs inside a frame; a throw must not take the overlay down, and a silent empty list would hide the cause.
			_log.LogWarning(
				"[Console] /{Command} parameter {Index}'s completer threw {Exception}: the argument offers nothing this keystroke.",
				name, previous.Count, exception.GetType().Name);
			return [];
		}
	}

	/// <summary>One proposed candidate, as the list draws it: its text, its insertion rule, and the hint the row shows (the parameter's key when it has one).</summary>
	private static CommandSuggestion ToSuggestion(CommandCompletion candidate, string? parameterHintKey)
	{
		object?[] args = [];
		if (!string.IsNullOrEmpty(candidate.HintKey))
		{
			args = [candidate.HintKey, .. candidate.HintArgs];
		}
		else if (!string.IsNullOrEmpty(parameterHintKey))
		{
			args = [parameterHintKey];
		}

		var hint = args.Length == 0 ? CommandSuggestionHint.None : CommandSuggestionHint.KeyedText;
		return new CommandSuggestion(candidate.Text, hint, candidate.Verbatim, args) { ResetCycle = candidate.ResetCycle };
	}

	/// <summary>The context one parameter's completer reads: the command, which parameter, the arguments before it, the partial token and the session.</summary>
	private sealed class ParameterCompletionContext(
		string commandName,
		int parameterIndex,
		IReadOnlyList<string> arguments,
		string partial,
		ISessionInfo session) : ICompletionContext
	{
		public string CommandName { get; } = commandName;

		public int ParameterIndex { get; } = parameterIndex;

		public IReadOnlyList<string> Arguments { get; } = arguments;

		public string Partial { get; } = partial;

		public ISessionInfo Session { get; } = session;
	}
}
