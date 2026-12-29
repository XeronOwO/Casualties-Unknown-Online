using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Localization;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// One runtime command-registry entry: the presentation metadata plus the
/// executable handler. Built-in entries are produced by attribute discovery;
/// mod entries are produced by the Abstractions-backed console command adapter.
/// The handler answers with a <see cref="ConsoleAnswer"/>, so the console knows
/// whether the line is a success or a refusal without reading the text.
/// </summary>
internal sealed record CommandDefinition(
	string Name,
	string Description,
	CommandPermission Permission,
	ConsoleCommandGate Gate,
	string Usage,
	IReadOnlyList<CommandArgumentKind> ArgumentKinds,
	Func<IReadOnlyList<string>, ConsoleAnswer> Answer,
	IReadOnlyList<string>? Aliases = null,
	ICommandDefinition? Contract = null,
	string? OwnerModId = null,
	Func<ulong, IReadOnlyList<string>, ConsoleAnswer>? RelayAnswer = null)
{
	public IReadOnlyList<string> Aliases { get; } = Aliases ?? [];

	internal string? RelayOwner => Contract?.Scope == CommandScope.HostRelayed ? OwnerModId
		: Contract is null && OwnerModId is null && RelayAnswer is not null ? "cuo" : null;

	internal IReadOnlyList<ConsoleCommandTree> Syntax { get; init; } = [];

	internal bool TryBind(string line, IReadOnlyList<CommandLineTokenizer.Token> tokens, out IReadOnlyList<string> values)
		=> TryBind(line, tokens, out values, out _);

	internal bool TryBind(string line, IReadOnlyList<CommandLineTokenizer.Token> tokens, out IReadOnlyList<string> values,
		out ConsoleCommandTree? path)
	{
		var arguments = tokens.Skip(1).Select(token => token.Unquoted).ToList();
		var accepted = Syntax.Where(branch => branch.Accepts(arguments, alreadyBound: false)).ToArray();
		var quotedSelectorPositions = Enumerable.Range(0, arguments.Count)
			.Where(index => tokens[index + 1].Quoted
				&& accepted.Any(branch => branch.GetNode(index)?.Kind is CommandArgumentKind.Selector or CommandArgumentKind.PlayerOrSteamId))
			.ToArray();
		path = accepted.FirstOrDefault(branch => quotedSelectorPositions.Length > 0
			&& quotedSelectorPositions.All(index => branch.GetNode(index)?.Kind is CommandArgumentKind.Selector or CommandArgumentKind.PlayerOrSteamId))
			?? accepted.FirstOrDefault();
		if (Syntax.Count > 0 && path is null)
		{
			values = [];
			return false;
		}

		// Only the selected branch owns quoting. A sibling's selector must not quote a text argument.
		for (var i = 0; i < arguments.Count; i++)
		{
			var kind = path is null ? ArgumentKinds.ElementAtOrDefault(i) : path.GetNode(i)?.Kind;
			if (kind is CommandArgumentKind.Selector or CommandArgumentKind.PlayerOrSteamId
				// The built-in data and spectate parsers handle their own raw target.
				|| (OwnerModId is null && ((Name == "data" && i == 1) || (i == 0 && Name == "spectate"))))
			{
				arguments[i] = tokens[i + 1].Text;
			}
		}

		if (path is not null)
		{
			// The last argument's raw token index includes the command word. Never rejoin unquoted tokens.
			var index = path.Nodes.Count;
			if (index > 0 && path.Nodes[^1].ConsumesRemainder && tokens.Count > index)
			{
				values = [tokens[0].Unquoted, .. arguments.Take(index - 1), line.Substring(tokens[index].Start)];
				return true;
			}
		}

		// SNBT owns the value's quotes and escapes. Ordinary command arguments still use shell quoting.
		if (OwnerModId is null && Name == "data" && tokens[^1].Quoted && ItemDataVerbParser.EndsWithState(arguments))
		{
			arguments[^1] = tokens[^1].Text;
		}

		values = [tokens[0].Unquoted, .. arguments];
		return true;
	}

	public CommandSpec ToSpec(ILocalizationService? language) => new(Name, CommandDescriptions.Of(language, this),
		CommandDescriptions.UsageOf(language, this), Permission, Gate, ArgumentKinds, Aliases);
}
