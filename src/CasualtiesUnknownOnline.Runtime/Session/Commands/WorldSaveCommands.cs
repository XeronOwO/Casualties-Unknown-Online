using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Session.Persistence;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// Both commands read the current world. Anyone can read the replay code with
/// <c>/seed</c>. The local save authority can also request a cut with <c>/save</c>.
///
/// It only ARMS the cut. The command console runs inside the game's input
/// handling, and a cut taken there could read a half-applied frame (a command
/// batch mid-commit, a frame flush mid-send); the cut therefore happens at the
/// host pump's last step, and the console answers with what that seam resolved to
/// (<see cref="CommandConsoleService"/> renders the report).
///
/// The command's permission is Anyone on purpose: solo play has no session role,
/// so a HostOnly gate would leave the one player-facing trigger unreachable there.
/// The save layer owns the authority rule (a guest never writes a world archive)
/// and answers with the reason, which this command shows.
/// </summary>
internal sealed class WorldSaveCommands(
	IWorldSaveControl saves,
	IWorldControl world,
	ILogger log) : IConsoleCommandGroup
{
	private readonly IWorldSaveControl _saves = saves;
	private readonly ILogger _log = log;

	[ConsoleCommand("seed", "Show the current world's replay code.", CommandPermission.Anyone, "/seed")]
	private ConsoleAnswer Seed(IReadOnlyList<string> args)
	{
		if (args.Count != 1)
		{
			return ConsoleAnswer.Refused("Usage: /seed", "console.hint.usage");
		}
		if (world.WorldParams is not { } parameters)
		{
			return ConsoleAnswer.Refused("Enter a world to see its seed.", "world.seed.unavailable");
		}
		var code = parameters.Seed.ToString();
		return ConsoleAnswer.Ok($"World seed {code}. Match the original settings, mods and route.", "world.seed.answer", code);
	}

	[ConsoleCommand("save", "Save the world now: a CUO world-archive cut at the next pump boundary.", CommandPermission.Anyone, "/save")]
	internal ConsoleAnswer Save(IReadOnlyList<string> _)
	{
		if (!_saves.TryRequestCut(WorldCutReason.Command, out var refusal, out var explanation))
		{
			_log.LogWarning("[Command] /save refused: {Refusal}", refusal);
			var message = $"Cannot save: {refusal}.";
			return explanation is null
				? ConsoleAnswer.Refused(message, "save.answer.refused", refusal ?? string.Empty)
				: ConsoleAnswer.Refused(message, explanation.Key, [.. explanation.Args]);
		}

		_log.LogInformation("[Command] /save armed a cut for the pump's last step.");
		return ConsoleAnswer.Ok("Save queued. The world will be saved at the end of a frame once pending operations finish.", "save.answer.queued");
	}
}
