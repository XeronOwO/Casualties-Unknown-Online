using System;
using System.Collections.Generic;
using System.Globalization;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Chat;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

internal sealed class PrivateChatCommands(ISessionControl session, IChatControl chat) : IConsoleCommandGroup
{
	private static IReadOnlyList<CommandSyntax> MessageSyntax { get; } =
		[new(CommandArgument.Value("recipient", CommandArgumentKind.PlayerOrSteamId), CommandArgument.RemainingText("message"))];

	internal static bool IsPrivateInput(string line)
	{
		var text = line.TrimStart();
		if (!text.StartsWith("/", StringComparison.Ordinal))
		{
			return false;
		}

		var tokens = CommandLineTokenizer.Tokenize(text.Substring(1));
		return tokens.Count > 0 && tokens[0].Unquoted.TrimStart('/').ToLowerInvariant() is "msg" or "tell" or "w";
	}

	[ConsoleCommand("msg", "Send a private message to one player.", CommandPermission.Anyone, "/msg <player> <message>",
		Aliases = new[] { "tell", "w" }, Syntax = nameof(MessageSyntax))]
	private ConsoleAnswer Message(IReadOnlyList<string> args)
	{
		if (RecipientRefusal(session, args[1], out var recipient) is { } refusal)
		{
			return refusal;
		}

		var text = args[2];
		if (!ChatPolicy.IsValid(ChatPolicy.Normalize(text)))
		{
			return InvalidMessage();
		}

		if (!chat.TrySendPrivate(recipient, text))
		{
			return Unavailable();
		}

		return ConsoleAnswer.Silent;
	}

	internal static ConsoleAnswer InvalidMessage() =>
		ConsoleAnswer.Refused($"Enter one line of 1 to {ChatPolicy.MaxLength} characters.", "console.chat.length",
			ChatPolicy.MaxLength.ToString(CultureInfo.InvariantCulture));

	internal static ConsoleAnswer? RecipientRefusal(ISessionControl session, string token, out ulong id)
	{
		if (CommandMemberTargets.Resolve(session, token, out id) is { } refusal)
		{
			return refusal.Key == "console.chat.ambiguous" ? refusal : Unavailable();
		}

		if (id == session.LocalSteamId && id != 0)
		{
			return ConsoleAnswer.Refused("You cannot send a private message to yourself.", "console.chat.to_self");
		}

		return ChatPolicy.IsPeer(session, id) ? null : Unavailable();
	}

	private static ConsoleAnswer Unavailable() =>
		ConsoleAnswer.Refused("Private message not sent. Check the player name or connection.", "console.chat.unavailable");
}
