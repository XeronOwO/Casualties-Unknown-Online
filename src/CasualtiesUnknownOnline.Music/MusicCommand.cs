using System;
using System.Globalization;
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
		switch (arguments[0].ToLowerInvariant())
		{
			case "play":
				var requested = FilePath(arguments[1]);
				var refused = Device.PlayFile(requested);
				if (refused is not null)
				{
					MusicGate.Log?.LogWarning($"[Music] refused {requested}: {refused}");
					return ConsoleAnswer.Refused($"refused: {refused}", "music.answer.refused", refused);
				}

				return ConsoleAnswer.Ok($"playing {requested} ({Device.Length:0.0}s).", "music.answer.playing", requested, Device.Length.ToString("0.0", CultureInfo.InvariantCulture));

			case "share":
				if (_share is not { } share)
				{
					return ConsoleAnswer.Refused("sharing is unavailable (the mod is not bound)", "cuo.music.unavailable");
				}

				var answer = share.Share(FilePath(arguments[1]));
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

	// Preserve path separators and repeated spaces when pasting a quoted path from Explorer.
	private static string FilePath(string raw)
	{
		var text = raw.Trim();
		return text.Length >= 2 && text[0] is '"' or '\'' && text[^1] == text[0] ? text.Substring(1, text.Length - 2) : text;
	}
}
