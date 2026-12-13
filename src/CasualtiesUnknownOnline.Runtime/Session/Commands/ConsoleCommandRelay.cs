using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// The console's half of the host-relay seam: the HOST runs a definition a member declared <c>HostRelayed</c>, and the MEMBER prints the answer the host sent
/// back. Its own type because the console service is the line's editor and the panel's owner, and this is neither — it is the one place where a command crosses
/// from the player who typed it to the machine that may run it.
/// </summary>
internal sealed class ConsoleCommandRelay(
	CommandRelayHub hub,
	ConsoleCommandRegistry registry,
	IConsoleLineSink lines,
	Func<ulong, string, ConsoleAnswer?> refuseCheat,
	ILogger log)
{
	/// <summary>
	/// A MEMBER's side of the seam: when the definition declared <c>HostRelayed</c> and this process is not the host, the line goes to the host and the answer
	/// prints here when it arrives. Returns true when the relay took the line (sent, or refused because it could not be sent), false when the line is this side's
	/// to run — the host's own copy, or a local command that never declared the scope.
	/// </summary>
	internal bool TrySend(CommandDefinition command, IReadOnlyList<string> tokens, bool isHost)
	{
		if (isHost || command.Contract is not { Scope: CommandScope.HostRelayed })
		{
			return false;
		}

		var arguments = ArgumentsAfter(tokens);
		if (!ModCommandPolicy.AreArgumentsValid(arguments))
		{
			lines.AddKeyedLine("console.command.relay_arguments", "Too many or oversized arguments for a host command.", ConsoleLineKind.Error,
				ModCommandPolicy.MaxArgumentCount.ToString(CultureInfo.InvariantCulture), ModCommandPolicy.MaxArgumentLength.ToString(CultureInfo.InvariantCulture));
			return true;
		}

		var alias = string.Equals(tokens[0], command.Name, StringComparison.OrdinalIgnoreCase) ? null : tokens[0];
		if (command.OwnerModId is not { Length: > 0 } owner || !hub.Submit(new(owner, command.Name, alias), arguments))
		{
			lines.AddKeyedLine("console.command.relay_unavailable", "cannot reach the host", ConsoleLineKind.Error);
		}

		return true;
	}

	private static List<string> ArgumentsAfter(IReadOnlyList<string> tokens)
	{
		var arguments = new List<string>(Math.Max(0, tokens.Count - 1));
		for (var index = 1; index < tokens.Count; index++)
		{
			arguments.Add(tokens[index]);
		}

		return arguments;
	}

	/// <summary>
	/// Runs the definition on the host for the member who asked. The declared permission is the first gate (a host-only command is refused to a member) and then
	/// the definition's own relay answer runs with that member as the requester, so its handler says "you" about the player who typed. Null means this side has no
	/// such definition, and the caller answers with its own refusal.
	/// </summary>
	internal ConsoleAnswer? AnswerOnHost(CommandRelayHub.Route route, IReadOnlyList<string> arguments, ulong requester)
	{
		var name = route.Name;
		var command = registry.Find(name);
		if (command?.Contract is not { Scope: CommandScope.HostRelayed } || command.OwnerModId != route.ModId
			|| !string.Equals(command.Name, name, StringComparison.OrdinalIgnoreCase)
			|| (route.Alias is not null && (string.Equals(route.Alias, name, StringComparison.OrdinalIgnoreCase)
				|| !ReferenceEquals(registry.Find(route.Alias), command))))
		{
			log.LogWarning("[Console] relayed {ModId}/{Name} from {Requester} refused: no matching HostRelayed definition.", route.ModId, name, requester);
			return null;
		}

		if (command.Permission == CommandPermission.HostOnly)
		{
			return ConsoleAnswer.Refused(ConsoleCommandAuthority.HostOnlyRefusal, "console.command.host_only");
		}

		// The cheat family is judged about the MEMBER who asked, by the host that is acting for them: a switch that is off or a roster that does not name them refuses
		// here, and the handler never runs.
		if (command.Permission == CommandPermission.Cheat && refuseCheat(requester, command.Name) is { } cheatRefusal)
		{
			log.LogInformation("[Console] relayed /{Name} from {Requester} refused by the cheat family.", name, requester);
			return cheatRefusal;
		}

		if (command.RelayAnswer is not { } answer)
		{
			log.LogWarning("[Console] relayed /{Name} from {Requester} refused: the definition has no relay answer.", name, requester);
			return null;
		}

		// The sender has already captured any verbatim tail. A forged request must not split it into extra arguments.
		if (command.Syntax.Count > 0 && !command.Syntax.Any(path => path.Accepts(arguments, alreadyBound: true)))
		{
			return ConsoleAnswer.Refused($"Usage: {command.Usage}", "console.hint.usage", command.Usage);
		}

		try
		{
			return answer(requester, [route.Alias ?? name, .. arguments]);
		}
		catch (Exception exception)
		{
			log.LogError(exception, "[Console] relayed {ModId}/{Name} threw while executing.", route.ModId, name);
			return ConsoleAnswer.Refused($"Command /{name} failed. See the log for details.", "console.command.failed", name);
		}
	}

	/// <summary>
	/// Prints the host's answer on the member that asked: one line per part, each rendered by THIS client's catalogue, in the colour the answer says (a refusal is
	/// not a success). The text is the fallback when the catalogue has no entry for a part.
	/// </summary>
	internal void Print(CommandRelayOutcome outcome)
	{
		var kind = outcome.Refused ? ConsoleLineKind.Error : ConsoleLineKind.Success;
		if (outcome.Parts.Count == 0)
		{
			if (!string.IsNullOrWhiteSpace(outcome.Text))
			{
				lines.AddLine(outcome.Text!, kind, notifiable: true);
			}

			return;
		}

		foreach (var part in outcome.Parts)
		{
			var args = new string[part.Args.Count];
			for (var index = 0; index < args.Length; index++)
			{
				args[index] = part.Args[index];
			}

			lines.AddKeyedLine(part.Key, outcome.Text, kind, args);
		}
	}
}
