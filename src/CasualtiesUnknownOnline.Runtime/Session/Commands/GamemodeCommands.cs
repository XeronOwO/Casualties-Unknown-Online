using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// The mode switch: <c>/gamemode survivor|spectator</c>. It is a cheat verb (<see cref="ConsoleCommandGate.Cheat"/>),
/// so the host's own choice is the online switch and a member needs both the host's cheat-verb switch and its own
/// grant (<c>/op</c>) — the ruling the cheat family already enforces for <c>/give</c> and <c>/heal</c>.
///
/// <para>
/// The mode is LOCAL presentation: it changes this client's own camera and HUD, so nothing here crosses the wire.
/// The other entrance is the death screen's button (the same mode, reached by a dead player), and every revive
/// path leaves it; this verb is only the player's own way in and out. Every answer names its kind, so a refusal
/// prints as one instead of in the success colour.
/// </para>
/// </summary>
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
		if (!exiting && cheatVerbs.TryRefuse("gamemode", out var refusal))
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
			if (spectator.IsSpectator)
			{
				return ConsoleAnswer.Ok("Already in spectator mode.", "gamemode.answer.already_spectator");
			}

			if (!spectator.EnterSpectatorMode())
			{
				return ConsoleAnswer.Refused("Spectator mode is unavailable here: no active session, no world entered, or no local body.", "gamemode.answer.unavailable");
			}

			_log.LogInformation("[Command] /gamemode spectator: the local client is now a spectator.");
			return ConsoleAnswer.Ok("Spectator mode on. Right-click a member to watch them; /gamemode survivor returns to play.", "gamemode.answer.spectator");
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
