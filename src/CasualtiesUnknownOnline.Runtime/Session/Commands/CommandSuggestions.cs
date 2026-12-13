using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Localization;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// The completion vocabulary the command console offers beyond the argument kinds the
/// registry knows by itself: the session's members (a display name, a decimal id or a
/// hex id) and the host's ban list, plus the command names a bare <c>/</c> prefix
/// completes to. Split out of <see cref="CommandConsoleService"/> at the aggregate-size
/// gate, not to decorate it: completing a token asks what the SESSION holds, while the
/// console scripts input, gates permissions and renders answers.
/// </summary>
internal static class CommandSuggestions
{
	/// <summary>One row per connected peer. A display name is useful only when typing it would select this peer.</summary>
	internal static IReadOnlyList<CommandSuggestion> Members(ISessionControl session, string prefix)
	{
		var peers = CommandMemberTargets.Peers(session).ToArray();
		var result = new List<CommandSuggestion>();
		foreach (var member in peers)
		{
			var name = member.DisplayName.Trim();
			var byName = name.Length > 0 && name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
			var decimalId = member.SteamId.ToString(CultureInfo.InvariantCulture);
			var hexId = "0x" + member.SteamId.ToString("X", CultureInfo.InvariantCulture);
			if (byName && !CommandMemberTargets.TryParseSteamId(name, out _)
				&& !name.Any(char.IsControl) && !peers.Any(p => p != member && CommandMemberTargets.SameName(p.DisplayName, name)))
			{
				result.Add(new CommandSuggestion(name, CommandSuggestionHint.MemberName));
			}
			else if (byName || decimalId.StartsWith(prefix, StringComparison.Ordinal))
			{
				result.Add(new CommandSuggestion(decimalId, CommandSuggestionHint.SteamId)
				{
					DisplayText = name.Length == 0 ? decimalId : $"{decimalId} ({name})",
				});
			}
			else if (hexId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			{
				result.Add(new CommandSuggestion(hexId, CommandSuggestionHint.SteamIdHex));
			}
		}

		return result;
	}

	/// <summary>The host's ban list, in the two forms <c>/unban</c> accepts.</summary>
	internal static IReadOnlyList<CommandSuggestion> BannedSteamIds(IHostBanService bans, string prefix)
	{
		var result = new List<CommandSuggestion>();
		foreach (var steamId in bans.BannedSteamIds)
		{
			var decimalId = steamId.ToString(CultureInfo.InvariantCulture);
			if (decimalId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			{
				result.Add(new CommandSuggestion(decimalId, CommandSuggestionHint.BannedSteamId));
			}

			var hexId = "0x" + steamId.ToString("X", CultureInfo.InvariantCulture);
			if (hexId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			{
				result.Add(new CommandSuggestion(hexId, CommandSuggestionHint.BannedSteamIdHex));
			}
		}

		return result;
	}

	/// <summary>The command names a bare <c>/</c> prefix completes to, ordered as the help list renders them.</summary>
	internal static IReadOnlyList<CommandSuggestion> CommandNames(IEnumerable<CommandDefinition> commands, string prefix, ILocalizationService? language) =>
		[.. commands
			.SelectMany(c => c.Aliases.Prepend(c.Name).Select(word => (Word: word, Command: c)))
			.Where(c => c.Word.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			.Select(c => new CommandSuggestion(c.Word, CommandSuggestionHint.Command, Args: [c.Command.Name])
			{
				Description = CommandDescriptions.Of(language, c.Command),
				DescriptionKey = c.Command.Contract?.DescriptionKey,
			})
			.OrderBy(c => c.Text, StringComparer.OrdinalIgnoreCase)];
}
