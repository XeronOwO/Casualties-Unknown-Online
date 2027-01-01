using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session.Content;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>Offer the stock summon positions only after a valid definition.</summary>
internal sealed class ArgumentWordCompletion(ModContentResourceLocationSource items)
{
	/// <summary>The position vocabulary <c>/summon</c> accepts, in the order its own help names them.</summary>
	private static readonly string[] Positions = ["cursor", "player", "random"];

	/// <summary>Suggestions for the token under the caret, or false when the caret is not on a summon position.</summary>
	internal bool TrySuggest(
		string command,
		IReadOnlyList<CommandLineTokenizer.Token> tokens,
		CommandLineTokenizer.Token current,
		out IReadOnlyList<CommandSuggestion> suggestions)
	{
		suggestions = [];
		var prefix = current.Length == 0 ? "" : current.Unquoted;

		if (string.Equals(command, "summon", StringComparison.OrdinalIgnoreCase))
		{
			if (!IsPositionSlot(tokens, current))
			{
				return false;
			}

			suggestions = [.. Positions
				.Where(position => position.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
				.Select(position => new CommandSuggestion(position, CommandSuggestionHint.SummonPosition))];
			return suggestions.Count > 0;
		}

		return false;
	}

	/// <summary>
	/// The position argument: the second argument after a direct ID or the third in either explicit group. A token that starts with
	/// <c>{</c> is the state, not a position, which the parser states too.
	/// </summary>
	private bool IsPositionSlot(IReadOnlyList<CommandLineTokenizer.Token> tokens, CommandLineTokenizer.Token current)
	{
		var argument = tokens.Count > 1 && WorldSummonParser.Group(tokens[1].Unquoted) != null
			? 3
			: 2;
		return AtPosition(tokens, current, argument)
			&& !current.Unquoted.StartsWith("{", StringComparison.Ordinal)
			&& WorldSummonParser.TryParse([.. tokens.Skip(1).Take(argument - 1).Select(t => t.Unquoted)], out var request, out _)
			&& (request.Kind != WorldSummonKind.Item || ItemDefinitionId.TryResolve(request.PrefabId, items, out _));
	}

	private static bool AtPosition(IReadOnlyList<CommandLineTokenizer.Token> tokens, CommandLineTokenizer.Token current, int argument) =>
		tokens.Count == argument ? current.Length == 0
		: tokens.Count == argument + 1 && tokens[argument].Start == current.Start;
}
