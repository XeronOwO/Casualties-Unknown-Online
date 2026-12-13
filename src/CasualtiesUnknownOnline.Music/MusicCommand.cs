using System;
using System.Globalization;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Music;

/// <summary>
/// The local console verbs: <c>/music play &lt;path&gt;</c> plays a WAV file on this client,
/// <c>/music share &lt;path&gt;</c> shares one with the session (the host in this stage),
/// <c>/music stop</c> stops both, and <c>/music status</c> answers what this client is doing. Local-only: the
/// verbs never travel, and the sharing itself rides the mod's declared packets.
/// </summary>
internal static class MusicCommand
{
	private static MusicShareService? _share;

	internal static MusicDevice Device { get; } = new();

	internal static void Bind(MusicShareService share) => _share = share;

	internal static ConsoleAnswer Execute(ICommandInvocation context)
	{
		var arguments = context.Arguments;
		if (arguments.Count == 0)
		{
			return ConsoleAnswer.Refused("usage: /music play <path> | share <path> | stop | status", "console.hint.usage");
		}

		switch (arguments[0].ToLowerInvariant())
		{
			case "play":
				if (arguments.Count < 2)
				{
					return ConsoleAnswer.Refused("usage: /music play <path>", "console.hint.usage");
				}

				var requested = string.Join(" ", arguments.Skip(1));
				var refused = Device.PlayFile(requested);
				if (refused is not null)
				{
					MusicGate.Log?.LogWarning($"[Music] refused {requested}: {refused}");
					return ConsoleAnswer.Refused($"refused: {refused}", "music.answer.refused", refused);
				}

				return ConsoleAnswer.Ok($"playing {requested} ({Device.Length:0.0}s).", "music.answer.playing", requested, Device.Length.ToString("0.0", CultureInfo.InvariantCulture));

			case "share":
				if (arguments.Count < 2)
				{
					return ConsoleAnswer.Refused("usage: /music share <path>", "console.hint.usage");
				}

				if (_share is not { } share)
				{
					return ConsoleAnswer.Refused("sharing is unavailable (the mod is not bound)", "cuo.music.unavailable");
				}

				var answer = share.Share(string.Join(" ", arguments.Skip(1)));
				return answer.StartsWith("refused", StringComparison.OrdinalIgnoreCase)
					? ConsoleAnswer.Refused(answer)
					: ConsoleAnswer.Ok(answer);

			case "stop":
				_share?.Stop();
				Device.Stop();
				return ConsoleAnswer.Ok("stopped.", "cuo.music.stopped");

			case "status":
				return _share is null ? ConsoleAnswer.Ok("not playing.", "cuo.music.idle") : ConsoleAnswer.Ok(_share.Status());

			default:
				return ConsoleAnswer.Refused($"unknown verb '{arguments[0]}' — usage: /music play <path> | share <path> | stop | status", "music.answer.unknown_verb", arguments[0]);
		}
	}
}
