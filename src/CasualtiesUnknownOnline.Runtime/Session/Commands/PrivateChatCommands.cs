using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
		if (!Resolve(session, args[1], out var recipient))
		{
			return ConsoleAnswer.Refused("Several players use that name. Use the ID from /players.", "console.chat.ambiguous");
		}

		var text = args[2];
		if (recipient == session.LocalSteamId && recipient != 0)
		{
			return ConsoleAnswer.Refused("You cannot send a private message to yourself.", "console.chat.to_self");
		}

		if (!ChatPolicy.IsValid(ChatPolicy.Normalize(text)))
		{
			return ConsoleAnswer.Refused($"Enter a message of 1 to {ChatPolicy.MaxLength} characters.", "console.chat.length",
				ChatPolicy.MaxLength.ToString(CultureInfo.InvariantCulture));
		}

		if (!chat.TrySendPrivate(recipient, text))
		{
			return ConsoleAnswer.Refused("Private message not sent. Check the player name or connection.", "console.chat.unavailable");
		}

		return ConsoleAnswer.Silent;
	}

	internal static bool Resolve(ISessionControl session, string token, out ulong id)
	{
		if (CommandMemberTargets.TryParseSteamId(token, out id))
		{
			return true;
		}

		var matches = Peers(session).Where(peer => SameName(peer.DisplayName, token)).Take(2).ToArray();
		id = matches.Length == 1 ? matches[0].SteamId : 0;
		return matches.Length <= 1;
	}

	internal static IReadOnlyList<CommandSuggestion> Recipients(ISessionControl session, string prefix)
	{
		var peers = Peers(session).ToArray();
		var result = new List<CommandSuggestion>();
		foreach (var peer in peers)
		{
			var name = peer.DisplayName.Trim();
			var id = peer.SteamId.ToString(CultureInfo.InvariantCulture);
			var hex = "0x" + peer.SteamId.ToString("X", CultureInfo.InvariantCulture);
			var match = name.Length > 0 && name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
			var useName = match && !CommandMemberTargets.TryParseSteamId(name, out _)
				&& name.IndexOfAny(['[', ']', '{', '}', '(', ')']) < 0
				&& !peers.Any(p => p != peer && SameName(p.DisplayName, name));
			if (useName)
			{
				result.Add(new CommandSuggestion(name, CommandSuggestionHint.MemberName));
			}
			else if (match || id.StartsWith(prefix, StringComparison.Ordinal))
			{
				result.Add(new CommandSuggestion(id, CommandSuggestionHint.SteamId) { DisplayText = name.Length == 0 ? id : $"{name} ({id})" });
			}
			else if (hex.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			{
				result.Add(new CommandSuggestion(hex, CommandSuggestionHint.SteamIdHex));
			}
		}

		return result;
	}

	internal static string Label(ISessionControl session, ulong id)
	{
		if (session.TryGetMember(id, out var member) && !string.IsNullOrWhiteSpace(member.DisplayName)
			&& !CommandMemberTargets.TryParseSteamId(member.DisplayName, out _)
			&& !Peers(session).Any(p => p.SteamId != id && SameName(p.DisplayName, member.DisplayName.Trim())))
		{
			return member.DisplayName.Trim();
		}

		return CommandMemberTargets.Label(session, id);
	}

	private static IEnumerable<MemberPresenceTable.MemberPresence> Peers(ISessionControl session) =>
		session.Members.Where(p => p.Handshaken && p.SteamId != 0 && p.SteamId != session.LocalSteamId);

	private static bool SameName(string name, string token) => !string.IsNullOrWhiteSpace(name)
		&& string.Equals(name.Trim(), token, StringComparison.OrdinalIgnoreCase);
}
