using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.GameAdapter;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>Local-only operations must never become host relay routes.</summary>
internal sealed class LocalConsoleCommands(INativeGameplay? game = null) : IConsoleCommandGroup
{
	[ConsoleCommand("dunemode", "Start Dune mode until restart.", CommandPermission.Cheat,
		"/dunemode")]
	private ConsoleAnswer DuneMode(IReadOnlyList<string> args) => args.Count == 1 && game?.TryApply("dunemode", []) == true
		? ConsoleAnswer.Ok("Started Dune mode.", "travel.applied", "dunemode")
		: ConsoleAnswer.Refused("Could not start Dune mode.", "native.failed", "dunemode");

	[ConsoleCommand("nukeplayerprefs", "Delete a local preference or all local progress.", CommandPermission.Cheat,
		"/nukeplayerprefs <key|*> --confirm")]
	private ConsoleAnswer NukePlayerPrefs(IReadOnlyList<string> args)
	{
		// Never accept an ambiguous empty argument list, including via an old bind or repeat.
		if (args.Count != 3 || string.IsNullOrWhiteSpace(args[1]) || args[2] != "--confirm")
		{
			return ConsoleAnswer.Refused("Specify a key or * for all local progress, followed by --confirm.", "native.confirm_preferences");
		}

		return game?.TryApply("nukeplayerprefs", args[1] == "*" ? [] : [args[1]]) == true
			? ConsoleAnswer.Ok("Deleted local preferences.", "native.deleted_preferences", args[1])
			: ConsoleAnswer.Refused("Could not clear local preferences.", "native.failed", "nukeplayerprefs");
	}
}
