using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>Make one routing decision per outcome. The issuer normally has a direct reply.
/// A deferred instruction has no direct reply and includes its issuer on completion.</summary>
internal sealed class CommandFeedback(ISessionControl session)
{
	internal event Action<CommandFeedbackMsg>? Received;

	internal void Observe(ulong actor, CommandDefinition command, ConsoleAnswer answer)
	{
		if (command.Gate != ConsoleCommandGate.Cheat && command.Permission != CommandPermission.Cheat
			|| command.Contract is not null && command.RelayOwner is null
			|| command.Name is "gamemode" or "nukeplayerprefs" || answer.Key == "rules.answer.current")
		{
			return;
		}

		Observe(actor, answer);
	}

	internal void Observe(ulong actor, ConsoleAnswer answer)
	{
		if (session.Role == SessionRole.Host && answer.Kind == ConsoleAnswerKind.Success && answer.HasText)
		{
			var result = new ModCommandResultMsg();
			CommandRelayOutcome.WriteInto(result, answer);
			Observe(actor, result.Output, result.AnswerParts);
		}
	}

	internal void Observe(ulong actor, string text, List<ConsoleAnswerPartMsg> parts) =>
		Publish(new CommandFeedbackMsg { Actor = actor, Text = text, Parts = parts }, includeActor: false);

	internal void Complete(ulong actor, ConsoleAnswer answer)
	{
		var result = new ModCommandResultMsg();
		CommandRelayOutcome.WriteInto(result, answer);
		Publish(new CommandFeedbackMsg { Actor = actor, Text = result.Output, Parts = result.AnswerParts, Refused = result.Refused }, includeActor: true);
	}

	private void Publish(CommandFeedbackMsg result, bool includeActor)
	{
		if (session.Role != SessionRole.Host || !session.SessionActive || result.Actor == 0
			|| (result.Parts.Count == 0 && string.IsNullOrWhiteSpace(result.Text)))
		{
			return;
		}

		bool Reads(ulong id) => id == result.Actor ? includeActor : !result.Refused;
		if (Reads(session.LocalSteamId))
		{
			Received?.Invoke(result);
		}

		foreach (var id in session.InWorldRemoteSteamIds())
		{
			if (Reads(id))
			{
				session.SendTo(id, NetMsg.CommandFeedback, result);
			}
		}
	}

	internal void Deliver(ulong sender, CommandFeedbackMsg result)
	{
		if (session is not { Role: SessionRole.Guest, SessionActive: true } || sender != session.HostSteamId
			|| result.Actor == 0 || (result.Refused && result.Actor != session.LocalSteamId))
		{
			return;
		}

		Received?.Invoke(result);
	}
}
