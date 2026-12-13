using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// One immutable path through a command's grammar. A command can offer several paths;
/// the same prefix check chooses the next candidates and validates a submitted line.
/// </summary>
internal sealed class ConsoleCommandTree(IReadOnlyList<CommandArgument> nodes)
{
	internal IReadOnlyList<CommandArgument> Nodes { get; } = nodes;

	internal CommandArgument? GetNode(int index) => index >= 0 && index < Nodes.Count ? Nodes[index] : null;

	internal static bool TryCompile(IReadOnlyList<CommandSyntax> syntax, out IReadOnlyList<ConsoleCommandTree> paths, out string? error)
	{
		paths = [];
		var result = new List<ConsoleCommandTree>(syntax.Count);
		foreach (var branch in syntax)
		{
			if (branch is null)
			{
				error = "a syntax alternative cannot be null";
				return false;
			}

			var arguments = branch.Arguments;
			for (var index = 0; index < arguments.Count; index++)
			{
				var argument = arguments[index];
				if (argument is null || string.IsNullOrWhiteSpace(argument.Name))
				{
					error = "every argument needs a name";
					return false;
				}

				if (index > 0 && (arguments[index - 1].ConsumesRemainder || (arguments[index - 1].IsOptional && !argument.IsOptional)))
				{
					error = "optional arguments must be trailing and remaining text must be last";
					return false;
				}

				var words = argument.Choices;
				if (argument.IsChoice && (words.Count == 0 || words.Any(string.IsNullOrWhiteSpace)
					|| words.Distinct(StringComparer.OrdinalIgnoreCase).Count() != words.Count))
				{
					error = "a choice needs distinct, nonempty words";
					return false;
				}
			}

			result.Add(new ConsoleCommandTree(arguments));
		}

		error = null;
		paths = result.Count == 0 ? [new ConsoleCommandTree([])] : result;
		return true;
	}

	/// <summary>The command name is not part of arguments. Only the final token may be partial.</summary>
	internal int MatchedCount(IReadOnlyList<string> arguments, bool partial = false)
	{
		for (var i = 0; i < arguments.Count; i++)
		{
			if (GetNode(i) is not { } node || (node.IsChoice && !node.Choices.Any(choice => partial && i == arguments.Count - 1
				? choice.StartsWith(arguments[i], StringComparison.OrdinalIgnoreCase)
				: choice.Equals(arguments[i], StringComparison.OrdinalIgnoreCase))))
			{
				return i;
			}

			if (node.ConsumesRemainder)
			{
				return arguments.Count;
			}
		}

		return arguments.Count;
	}

	internal bool Accepts(IReadOnlyList<string> arguments, bool alreadyBound) =>
		(!alreadyBound || arguments.Count <= Nodes.Count)
		&& GetNode(arguments.Count) is not { IsOptional: false }
		&& MatchedCount(arguments) == arguments.Count;
}
