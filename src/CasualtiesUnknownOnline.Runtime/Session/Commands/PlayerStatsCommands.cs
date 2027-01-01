using System;
using System.Collections.Generic;
using System.Globalization;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// The <c>/deaths</c> verb: how many times a character has died in this run. The count is a durable fact of
/// the character — it rides the character snapshot across a save, a continue and a reconnect — so the answer
/// is a reading rather than a live computation: a player asks its own captured count, and the host may ask
/// about any member by reading the row that member's own client reported.
///
/// <para>
/// The console is the diagnostic surface for a run statistic (docs/design/cross-cutting/observability.md:
/// a log is never the place a player's answer lives, and an administrative readout is a console verb); a HUD
/// readout would be a separate product decision and stays a residual on the ticket. The verb takes no
/// cheat gate: reading a death count changes nothing.
/// </para>
/// </summary>
internal sealed class PlayerStatsCommands(
	ISessionControl session,
	ILocalizationService language,
	CharacterDataStore characterData,
	IEntitySyncControl entities,
	ILocalCharacterCapture localCapture) : IConsoleCommandGroup
{
	private readonly ISessionControl _session = session;
	private readonly CharacterDataStore _characterData = characterData;
	private readonly ILocalCharacterCapture _localCapture = localCapture;

	private static IReadOnlyList<CommandSyntax> StatsSyntax { get; } = [new(CommandArgument.Value("member", CommandArgumentKind.PlayerOrSteamId).Optional())];

	[ConsoleCommand("deaths", "Check your death count. The host can also check several players.", CommandPermission.Anyone, "/deaths [<players>]", Syntax = nameof(StatsSyntax))]
	internal ConsoleAnswer Deaths(IReadOnlyList<string> args)
	{
		if (args.Count < 2 || args[1] == "@s")
		{
			var own = _localCapture.CaptureLocal()?.Deaths ?? 0;
			return ConsoleAnswer.Ok(
				$"You have died {own} time(s) in this run.",
				"console.answer.deaths.self",
				own.ToString(CultureInfo.InvariantCulture));
		}

		if (_session.Role != SessionRole.Host)
		{
			return ConsoleAnswer.Refused(
				"Only the host may ask about another player's deaths.",
				"console.answer.deaths.host_only");
		}

		if (args[1].StartsWith("@", StringComparison.Ordinal))
		{
			var targets = CommandPlayerTargets.Resolve(_session, entities, args[1], out _);
			if (targets.Count == 0)
			{
				return ConsoleAnswer.Refused($"No player matches {args[1]}.", "selector.answer.no_match", args[1]);
			}
			return CommandPlayerTargets.ApplyEach(targets, Read);
		}

		if (CommandMemberTargets.Resolve(_session, args[1], out var steamId) is { } refusal)
		{
			return refusal;
		}

		return Read(steamId);
	}

	private ConsoleAnswer Read(ulong steamId)
	{
		var displayName = ConsolePlayerName.Capture(_session, steamId).Label(language);
		var deaths = 0;
		if (steamId == _session.LocalSteamId)
		{
			deaths = _localCapture.CaptureLocal()?.Deaths ?? 0;
		}
		else if (!_characterData.TryGetDeaths(steamId, out deaths))
		{
			return ConsoleAnswer.Refused(
				$"{displayName} has not reported a character yet.",
				"console.answer.deaths.no_report",
				displayName);
		}

		return ConsoleAnswer.Ok(
			$"{displayName} has died {deaths} time(s) in this run.",
			"console.answer.deaths.other",
			displayName,
			deaths.ToString(CultureInfo.InvariantCulture));
	}
}
