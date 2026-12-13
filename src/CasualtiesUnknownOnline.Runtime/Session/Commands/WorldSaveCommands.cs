using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Session.Persistence;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// The save command group: <c>/save</c> — the local save authority's mid-run cut.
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
	ILogger log) : IConsoleCommandGroup
{
	private readonly IWorldSaveControl _saves = saves;
	private readonly ILogger _log = log;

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
