using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>The explicit mode overrides ordinary eligibility until the player chooses survivor.
/// Leaving still works after losing a grant.</summary>
internal sealed class GamemodeCommands(
	ISpectatorControl? spectator,
	CheatVerbGate cheatVerbs,
	ILogger log) : IConsoleCommandGroup
{
	private readonly ISpectatorControl? _spectator = spectator;
	private readonly ILogger _log = log;

	[ConsoleCommand("gamemode", "Cheat verb: switch between normal play and spectator mode.", CommandPermission.Anyone, "/gamemode survivor|spectator", Gate = ConsoleCommandGate.Cheat)]
	internal ConsoleAnswer Gamemode(IReadOnlyList<string> args)
	{
		// A spectator must still be able to leave after a revoke or entry via the death screen.
		var exiting = _spectator is { IsSpectator: true } && args.Count >= 2 && string.Equals(args[1], "survivor", StringComparison.OrdinalIgnoreCase);
		if (!exiting && cheatVerbs.TryRefuseCamera("gamemode", out var refusal))
		{
			return refusal;
		}

		if (_spectator is not { } spectator)
		{
			return ConsoleAnswer.Refused("The spectator mode is not available on this client: no game adapter is attached.", "gamemode.answer.no_adapter");
		}

		if (args.Count < 2)
		{
			return spectator.IsSpectator
				? ConsoleAnswer.Refused("Usage: /gamemode survivor|spectator (currently spectator).", "gamemode.answer.usage_spectator")
				: ConsoleAnswer.Refused("Usage: /gamemode survivor|spectator (currently survivor).", "gamemode.answer.usage_survivor");
		}

		if (string.Equals(args[1], "spectator", StringComparison.OrdinalIgnoreCase))
		{
			if (spectator.IsCommandSpectator)
			{
				return ConsoleAnswer.Ok("Already in spectator mode.", "gamemode.answer.already_spectator");
			}

			if (!spectator.EnterSpectatorMode())
			{
				return ConsoleAnswer.Refused("Spectator mode is unavailable here: no active session, no world entered, or no local body.", "gamemode.answer.unavailable");
			}

			_log.LogInformation("[Command] /gamemode spectator: the local client is now a spectator.");
			return ConsoleAnswer.Ok("Spectator mode on. Select Watch teammate to follow someone. Use /gamemode survivor to return to play.", "gamemode.answer.spectator");
		}

		if (string.Equals(args[1], "survivor", StringComparison.OrdinalIgnoreCase))
		{
			if (!spectator.IsSpectator)
			{
				return ConsoleAnswer.Ok("Already playing as a survivor.", "gamemode.answer.already_survivor");
			}

			spectator.ExitSpectatorMode();
			_log.LogInformation("[Command] /gamemode survivor: the local client is back to normal play.");
			return ConsoleAnswer.Ok("Normal play.", "gamemode.answer.survivor");
		}

		return ConsoleAnswer.Refused($"Unknown mode '{args[1]}'. Usage: /gamemode survivor|spectator", "gamemode.answer.unknown", args[1]);
	}
}
