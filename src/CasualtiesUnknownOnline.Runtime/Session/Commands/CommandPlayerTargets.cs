using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// The player rows a console command's selector expands against: the local body
/// plus every remote player the entity table knows, with the display names the
/// session carries. One expansion serves every command group that takes a
/// selector, so a new group cannot grow its own second vocabulary.
/// </summary>
internal static class CommandPlayerTargets
{
	/// <summary>Expands a selector token; an empty list means no player matched (the caller reports it).</summary>
	internal static IReadOnlyList<ulong> Resolve(ISessionControl session, IEntitySyncControl entities, string? selector, out bool ambiguous) =>
		CommandSelectorResolver.Resolve(selector, Read(session, entities), out ambiguous);

	/// <summary>Keep each keyed answer in selection order. Async member requests answer on their own channel.</summary>
	internal static ConsoleAnswer ApplyEach(IReadOnlyList<ulong> targets, Func<ulong, ConsoleAnswer> apply)
	{
		if (targets.Count == 1)
		{
			return apply(targets[0]);
		}

		var parts = new List<ConsoleAnswerPart>();
		var answers = new List<string>();
		var applied = false;
		foreach (var owner in targets.Distinct())
		{
			var result = apply(owner);
			if (!result.HasText)
			{
				continue;
			}
			answers.Add(result.Text!);
			applied |= result.Kind == ConsoleAnswerKind.Success;
			if (result.Parts is not null)
			{
				parts.AddRange(result.Parts);
			}
			else if (result.Key is not null)
			{
				parts.Add(new ConsoleAnswerPart(result.Key, [.. result.Args ?? []]));
			}
		}
		if (answers.Count == 0)
		{
			return ConsoleAnswer.Silent;
		}
		var detail = string.Join("\n", answers);
		return applied ? ConsoleAnswer.Ok(detail, parts) : ConsoleAnswer.Refused(detail, parts);
	}

	internal static IReadOnlyList<CommandSelectorResolver.Target> Read(ISessionControl session, IEntitySyncControl entities,
		ulong? requester = null)
	{
		var executor = requester ?? session.LocalSteamId;
		var targets = new List<CommandSelectorResolver.Target>();
		if (session.LocalInWorld)
		{
			targets.Add(new(session.LocalSteamId, executor == session.LocalSteamId, entities.LocalPlayer.Position, session.LocalDisplayName, entities.LocalPlayer.SubjectIndex));
		}

		var remotePlayers = entities.RemotePlayers;
		for (var i = 0; i < remotePlayers.Count; i++)
		{
			var remote = remotePlayers[i];
			if (!session.TryGetMember(remote.SteamId, out var member) || !member.InWorld)
			{
				continue;
			}

			var self = remote.SteamId == executor;
			// Keep the requester first when two bodies occupy the same position.
			targets.Insert(self ? 0 : targets.Count, new(remote.SteamId, self, remote.Position, member.DisplayName, remote.SubjectIndex));
		}

		return targets.Count > 0 && targets[0].IsExecutor ? targets : [];
	}
}
