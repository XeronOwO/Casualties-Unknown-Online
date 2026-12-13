using System;
using System.Collections.Generic;
using System.Globalization;
using CasualtiesUnknownOnline.Runtime.Data;
using CasualtiesUnknownOnline.Runtime.GameAdapter;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// The item-data verbs' grammar, after the verb word: the family's ONE target vocabulary
/// (<see cref="ItemDataQueryParser"/>) followed by the verb's own arguments. It is a static
/// seam so the read verb and the write verbs parse a target the same way, and so a malformed
/// line is refused before the session or the cheat gate is asked anything.
///
/// <para>
/// The state argument is exactly one command-line token: the console's tokenizer keeps a
/// braced group together (quotes and escapes included), so a state written with spaces is
/// still one token, and a second token after it is a usage error rather than a value silently
/// ignored.
/// </para>
/// </summary>
internal static class ItemDataVerbParser
{
	internal const string Usage =
		"/data get <target> [<path>] | /data merge <target> <snbt> | /data modify <target> <path> <set|merge|append|prepend|insert <n>> <snbt> | /data remove <target> <path> — target: [<selector>] slot <n> | cursor | id <n>";

	internal const string SetOperation = "set";

	internal const string MergeOperation = "merge";

	internal const string AppendOperation = "append";

	internal const string PrependOperation = "prepend";

	internal const string InsertOperation = "insert";

	internal const string ModifyOperation = "modify";

	internal const string RemoveOperation = "remove";

	/// <summary>
	/// Whether a verb word is one of the WRITE half — the half the cheat gate guards, and the half the
	/// console's completion withholds from a caller the gate refuses. It reads the same verb constants
	/// <c>ItemDataCommands</c> dispatches on, so the two call sites cannot disagree about the NAMES; a verb
	/// added to one side has to be classified on the other.
	/// </summary>
	internal static bool IsWriteVerb(string? verb) =>
		verb?.ToLowerInvariant() is MergeOperation or ModifyOperation or RemoveOperation;

	/// <summary>Only the state slot takes raw SNBT, never a quoted target, path, operation or insert index.</summary>
	internal static bool EndsWithState(IReadOnlyList<string> arguments)
	{
		if (arguments.Count < 3 || !ItemDataQueryParser.TryParseTarget(arguments, 1, out _, out var next, out _))
		{
			return false;
		}

		return arguments[0].ToLowerInvariant() switch
		{
			MergeOperation => arguments.Count == next + 1,
			ModifyOperation when arguments.Count >= next + 3 =>
				arguments.Count == next + (string.Equals(arguments[next + 1], InsertOperation, StringComparison.OrdinalIgnoreCase) ? 4 : 3),
			_ => false,
		};
	}

	/// <summary><c>get</c>: a target and an OPTIONAL path that ends the line.</summary>
	internal static bool TryParseGet(IReadOnlyList<string> tokens, out ItemDataGetRequest request, out GrantRefusal? error)
	{
		request = new ItemDataGetRequest(EmptyTarget, NbtPath.Root);
		if (!TryParseTargetAndPath(tokens, requirePath: false, endAfterPath: true, out var target, out var path, out _, out error))
		{
			return false;
		}

		request = new ItemDataGetRequest(target, path);
		return true;
	}

	/// <summary><c>merge</c>: a target and one compound; there is no path — the merge is into the state's root.</summary>
	internal static bool TryParseMerge(IReadOnlyList<string> tokens, out ItemDataMergeRequest request, out GrantRefusal? error)
	{
		request = new ItemDataMergeRequest(EmptyTarget, SnbtCompound.Empty);
		if (!TryTarget(tokens, writing: true, out var target, out var next, out error))
		{
			return false;
		}

		if (!TryParseOne(Tail(tokens, next), out var value, out error))
		{
			return false;
		}

		if (value is not SnbtCompound compound)
		{
			error = new GrantRefusal($"merge takes a compound, e.g. {{<key>:<value>}} — got {value.Kind}. Usage: {Usage}", "item.answer.expected_compound", "{Condition:0.5f}");
			return false;
		}

		request = new ItemDataMergeRequest(target, compound);
		return true;
	}

	/// <summary>
	/// <c>modify</c>: a target, a REQUIRED path, the operation (with <c>insert</c>'s index) and
	/// the value. <c>value</c> is not spelled — there is no second source in CUO — so the state
	/// follows the operation directly.
	/// </summary>
	internal static bool TryParseModify(IReadOnlyList<string> tokens, out ItemDataModifyRequest request, out GrantRefusal? error)
	{
		request = new ItemDataModifyRequest(EmptyTarget, NbtPath.Root, SetOperation, 0, SnbtCompound.Empty);
		if (!TryParseTargetAndPath(tokens, requirePath: true, endAfterPath: false, out var target, out var path, out var next, out error))
		{
			return false;
		}

		if (next >= tokens.Count)
		{
			error = MissingUsage();
			return false;
		}

		var operation = tokens[next++].ToLowerInvariant();
		var index = -1;
		if (operation == InsertOperation)
		{
			if (next >= tokens.Count
				|| !int.TryParse(tokens[next], NumberStyles.Integer, CultureInfo.InvariantCulture, out index)
				|| index < 0)
			{
				error = new GrantRefusal($"insert needs a list index (0 or more) before the value. Usage: {Usage}", "data.syntax.insert_index");
				return false;
			}

			next++;
		}
		else if (operation is not (SetOperation or MergeOperation or AppendOperation or PrependOperation))
		{
			error = new GrantRefusal($"'{operation}' is not a modify operation — the operations are set, merge, append, prepend and insert <n>. Usage: {Usage}", "data.syntax.operation", operation);
			return false;
		}

		if (!TryParseOne(Tail(tokens, next), out var value, out error))
		{
			return false;
		}

		request = new ItemDataModifyRequest(target, path, operation, index, value);
		return true;
	}

	/// <summary><c>remove</c>: a target and ONE required path, and nothing after it.</summary>
	internal static bool TryParseRemove(IReadOnlyList<string> tokens, out ItemDataRemoveRequest request, out GrantRefusal? error)
	{
		request = new ItemDataRemoveRequest(EmptyTarget, NbtPath.Root);
		if (!TryParseTargetAndPath(tokens, requirePath: true, endAfterPath: true, out var target, out var path, out _, out error))
		{
			return false;
		}

		request = new ItemDataRemoveRequest(target, path);
		return true;
	}

	private static bool TryParseTargetAndPath(
		IReadOnlyList<string> tokens,
		bool requirePath,
		bool endAfterPath,
		out ItemDataQuery target,
		out NbtPath path,
		out int next,
		out GrantRefusal? error)
	{
		target = EmptyTarget;
		path = NbtPath.Root;
		error = null;
		if (!TryTarget(tokens, writing: requirePath, out target, out next, out error))
		{
			return false;
		}

		if (next >= tokens.Count)
		{
			if (!requirePath)
			{
				return true;
			}

			error = new GrantRefusal($"This verb needs a path into the item's state. Usage: {Usage}", "data.syntax.missing_path");
			return false;
		}

		// An omitted path reads the root; an explicit empty quoted token is not a key.
		if (string.IsNullOrWhiteSpace(tokens[next]))
		{
			error = new GrantRefusal("The path is not an NBT path: an empty key is not accepted", "data.syntax.path_empty_key", tokens[next], "1");
			return false;
		}

		if (!NbtPathParser.TryParseDetailed(tokens[next], out path, out var pathError))
		{
			error = PathRefusal(tokens[next], pathError!);
			return false;
		}

		next++;
		if (endAfterPath && next < tokens.Count)
		{
			error = MissingUsage();
			return false;
		}

		return true;
	}

	private static GrantRefusal PathRefusal(string path, NbtPathParser.SyntaxError error)
	{
		var text = $"The path is not an NBT path: {error.Text}";
		var at = error.Position.ToString(CultureInfo.InvariantCulture);
		return error.Issue switch
		{
			NbtPathParser.SyntaxIssue.LeadingIndex => new GrantRefusal(text, "data.syntax.path_leading_index", path, at),
			NbtPathParser.SyntaxIssue.Key => new GrantRefusal(text, "data.syntax.path_key", path, at),
			NbtPathParser.SyntaxIssue.EmptyKey => new GrantRefusal(text, "data.syntax.path_empty_key", path, at),
			NbtPathParser.SyntaxIssue.QuotedKey => new GrantRefusal(text, "data.syntax.path_quoted_key", path, at),
			NbtPathParser.SyntaxIssue.TrailingDot => new GrantRefusal(text, "data.syntax.path_trailing_dot", path, at),
			NbtPathParser.SyntaxIssue.Separator => new GrantRefusal(text, "data.syntax.path_separator", path, at),
			NbtPathParser.SyntaxIssue.Wildcard => new GrantRefusal(text, "data.syntax.path_wildcard", path, at),
			NbtPathParser.SyntaxIssue.Filter => new GrantRefusal(text, "data.syntax.path_filter", path, at),
			NbtPathParser.SyntaxIssue.Index => new GrantRefusal(text, "data.syntax.path_index", path, at),
			NbtPathParser.SyntaxIssue.ClosingBracket => new GrantRefusal(text, "data.syntax.path_bracket", path, at),
			NbtPathParser.SyntaxIssue.IndexRange => new GrantRefusal(text, "data.syntax.path_index_range", path, at),
			_ => new GrantRefusal(text, "data.syntax.path", path, at),
		};
	}

	private static GrantRefusal MissingUsage() => new GrantRefusal($"Usage: {Usage}", "console.hint.usage");

	private static bool TryTarget(IReadOnlyList<string> tokens, bool writing, out ItemDataQuery target, out int next, out GrantRefusal? error)
	{
		if (ItemDataQueryParser.TryParseTarget(tokens, 0, out target, out next, out var reason))
		{
			error = null;
			return true;
		}

		error = writing
			? new GrantRefusal($"Invalid write target '{tokens[0]}'. Usage: {Usage}", "data.syntax.write_target", tokens[0])
			: new GrantRefusal(reason!, "data.syntax.target", tokens[0]);
		return false;
	}

	private static bool TryParseOne(IReadOnlyList<string> tokens, out SnbtValue value, out GrantRefusal? error)
	{
		value = SnbtCompound.Empty;
		error = null;
		if (tokens.Count == 0)
		{
			error = new GrantRefusal($"A state is missing. Usage: {Usage}", "data.syntax.missing_value");
			return false;
		}

		if (tokens.Count > 1)
		{
			error = MissingUsage();
			return false;
		}

		if (!SnbtParser.TryParse(tokens[0], out value, out var parseError, out var position, out var issue))
		{
			error = ItemStateText.SyntaxRefusal(parseError!, position, issue);
			return false;
		}

		return true;
	}

	private static List<string> Tail(IReadOnlyList<string> tokens, int start)
	{
		var tail = new List<string>(Math.Max(tokens.Count - start, 0));
		for (var i = start; i < tokens.Count; i++)
		{
			tail.Add(tokens[i]);
		}

		return tail;
	}

	private static ItemDataQuery EmptyTarget => new(ItemDataQueryKind.Bodies, null, -1, 0);
}
