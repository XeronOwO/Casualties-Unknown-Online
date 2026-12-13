using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>One position in a command syntax. The command still owns game-specific validation and permissions.</summary>
[ApiStability(ApiStabilityLevel.Experimental)]
public sealed class CommandArgument
{
	private CommandArgument(string name, CommandArgumentKind kind = CommandArgumentKind.Text,
		IArgumentCompleter? completer = null, string? hintKey = null, IReadOnlyList<string>? choices = null,
		bool remaining = false, bool optional = false)
	{
		Name = name;
		Kind = kind;
		Completer = completer;
		HintKey = hintKey;
		IsChoice = choices is not null;
		Choices = choices is null ? [] : [.. choices];
		ConsumesRemainder = remaining;
		IsOptional = optional;
	}

	/// <summary>Name of this position, or the spelling of a literal.</summary>
	public string Name { get; }

	/// <summary>The framework suggestion source to use when no custom completer is supplied.</summary>
	public CommandArgumentKind Kind { get; }

	/// <summary>An optional suggestion source. Suggestions do not restrict execution.</summary>
	public IArgumentCompleter? Completer { get; }

	/// <summary>Catalogue key beside a custom candidate without its own hint.</summary>
	public string? HintKey { get; }

	/// <summary>True for literals and closed word sets. Unlike a completer, this restricts execution.</summary>
	public bool IsChoice { get; }

	/// <summary>The allowed words in completion order, or an empty list for an open value.</summary>
	public IReadOnlyList<string> Choices { get; }

	/// <summary>True when this position captures the original text from its first token to the end of the line.</summary>
	public bool ConsumesRemainder { get; }

	/// <summary>True when the command may end before this argument.</summary>
	public bool IsOptional { get; }

	/// <summary>One required subcommand word. The word is included in the handler's arguments.</summary>
	public static CommandArgument Literal(string word) => Choice(word, word);

	/// <summary>One of the given nonempty words, compared case-insensitively. The handler receives the spelling typed.</summary>
	public static CommandArgument Choice(string name, params string[] words) => new(name, choices: words ?? []);

	/// <summary>One unquoted argument. The kind selects a suggestion source, not a game-state validator.</summary>
	public static CommandArgument Value(string name, CommandArgumentKind kind = CommandArgumentKind.Text,
		IArgumentCompleter? completer = null, string? hintKey = null) => new(name, kind, completer, hintKey);

	/// <summary>One final argument containing the raw remainder, including quotes and interior whitespace.</summary>
	public static CommandArgument RemainingText(string name) => new(name, remaining: true);

	/// <summary>Returns an optional copy. Only a trailing sequence of arguments can be optional.</summary>
	public CommandArgument Optional() => new(Name, Kind, Completer, HintKey, IsChoice ? Choices : null, ConsumesRemainder, optional: true);
}
