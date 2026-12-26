using System;
using System.Collections.Generic;
using System.Globalization;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>HUD actions and commands share eligibility, target checks and camera limits.
/// Using the original free camera independently requires a cheat grant.</summary>
internal sealed class SpectatorCommands(
	ISessionControl session,
	IEntitySyncControl entities,
	ISpectatorControl? spectator,
	CheatVerbGate cheatVerbs,
	ILogger log) : IConsoleCommandGroup
{
	private readonly ISessionControl _session = session;
	private readonly IEntitySyncControl _entities = entities;
	private readonly ISpectatorControl? _spectator = spectator;
	private readonly ILogger _log = log;

	private static IReadOnlyList<CommandSyntax> WatchSyntax { get; } =
	[
		new(CommandArgument.Literal("off")),
		new(CommandArgument.Literal("freefly"), CommandArgument.Choice("state", "on", "off")),
		new(CommandArgument.Value("target", CommandArgumentKind.Selector)),
	];

	[ConsoleCommand("spectate", "Watch a teammate while incapacitated or in spectator mode.", CommandPermission.Anyone, "/spectate <selector> | /spectate off | /spectate freefly on|off", Syntax = nameof(WatchSyntax))]
	internal ConsoleAnswer Spectate(IReadOnlyList<string> args)
	{
		if (_spectator is not { } spectator)
		{
			// The camera lives in the game adapter: a process without one has nothing to point, and saying so
			// beats a command that looks like it worked.
			return ConsoleAnswer.Refused("Watching is not available on this client: no game adapter is attached.", "spectator.answer.no_adapter");
		}

		if (string.Equals(args[1], "freefly", StringComparison.OrdinalIgnoreCase))
		{
			var wanted = args.Count >= 3 && string.Equals(args[2], "on", StringComparison.OrdinalIgnoreCase);
			if (args.Count < 3 || (!wanted && !string.Equals(args[2], "off", StringComparison.OrdinalIgnoreCase)))
			{
				return ConsoleAnswer.Refused("Usage: /spectate freefly on | /spectate freefly off", "spectator.answer.usage_freefly");
			}

			return SwitchCamera(spectator, wanted);
		}

		if (string.Equals(args[1], "off", StringComparison.OrdinalIgnoreCase))
		{
			if (!spectator.IsWatching)
			{
				return ConsoleAnswer.Ok("Not watching anyone.", "spectator.answer.not_watching");
			}

			spectator.StopWatching();
			_log.LogInformation("[Command] /spectate off: released the camera.");
			return ConsoleAnswer.Ok("Stopped watching.", "spectator.answer.stopped");
		}

		var targets = CommandPlayerTargets.Resolve(_session, _entities, args[1], out var ambiguous);
		if (targets.Count == 0)
		{
			return ambiguous ? CommandMemberTargets.Ambiguous() : ConsoleAnswer.Refused($"No players match selector '{args[1]}'.", "selector.answer.no_match", args[1]);
		}

		if (targets.Count > 1)
		{
			// One camera, one body: following several is not a thing the game's camera can do, and picking the
			// first match for the player would be the fallback the entry-mapping rule forbids.
			return ConsoleAnswer.Refused($"Selector '{args[1]}' matches {targets.Count} players; name one of them.", "selector.answer.matches_many", args[1], Count(targets.Count));
		}

		if (!spectator.TryWatch(targets[0]))
		{
			_log.LogInformation("[Command] /spectate {Selector} was refused: nothing to watch from this client's state.", args[1]);
			return ConsoleAnswer.Refused("Cannot watch that teammate. Check your condition, the host’s rules and whether the teammate is still in play.", "spectator.answer.refused");
		}

		_log.LogInformation("[Command] /spectate is now following {SteamId}.", targets[0]);
		return ConsoleAnswer.Ok($"Watching {targets[0]}.", "spectator.answer.watching", targets[0].ToString(CultureInfo.InvariantCulture));
	}

	/// <summary>A count as the catalogue's argument form (invariant digits, so the sentence reads the same on every machine).</summary>
	[ConsoleCommand("freecam", "Toggle free camera. Independent use requires cheats.", CommandPermission.Anyone, "/freecam")]
	internal ConsoleAnswer FreeCamera(IReadOnlyList<string> args)
	{
		if (_spectator is not { } spectator)
		{
			return ConsoleAnswer.Refused("Watching is not available on this client: no game adapter is attached.", "spectator.answer.no_adapter");
		}

		if (spectator.IsWatching)
		{
			return SwitchCamera(spectator, !spectator.IsFreeFly);
		}

		if (!spectator.IsCommandSpectator && cheatVerbs.TryRefuseCamera("freecam", out var refusal))
		{
			return refusal;
		}

		return spectator.TryToggleIndependentCamera(out var enabled)
			? CameraAnswer(enabled)
			: ConsoleAnswer.Refused("Enter a world before switching the camera.", "gamemode.answer.unavailable");
	}

	private static ConsoleAnswer SwitchCamera(ISpectatorControl spectator, bool wanted)
	{
		if (wanted && spectator.IsWatching && !spectator.CanFreeFly)
		{
			return ConsoleAnswer.Refused("The host has disabled free camera.", "spectator.answer.freefly_disabled");
		}

		return spectator.TrySetFreeFly(wanted)
			? CameraAnswer(wanted)
			: ConsoleAnswer.Refused("This client is not watching anyone, so there is no camera to switch.", "spectator.answer.no_camera");
	}

	private static ConsoleAnswer CameraAnswer(bool enabled) => enabled
		? ConsoleAnswer.Ok("Free camera on.", "spectator.answer.freefly_on")
		: ConsoleAnswer.Ok("Free camera off.", "spectator.answer.freefly_off");

	private static string Count(int value) => value.ToString(CultureInfo.InvariantCulture);
}
