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
	internal static IReadOnlyList<CommandSuggestion> Members(ISessionControl session, string prefix) =>
		Players(CommandMemberTargets.Peers(session).Select(p => (p.SteamId, (string?)p.DisplayName)), prefix, localName: session.LocalDisplayName);

	internal static List<CommandSuggestion> Players(IEnumerable<(ulong Id, string? Name)> players, string prefix,
		string key = "", string beforeKey = "", string beforeValue = "", string? localName = null)
	{
		var quoted = prefix.Length > 0 && prefix[0] is '"' or '\'';
		var query = new CommandLineTokenizer.Token(prefix, 0, prefix.Length, quoted).CompletionValue;
		var result = new List<CommandSuggestion>();
		var roster = players.ToArray();
		var filter = key.Length > 0;
		foreach (var (id, displayName) in roster)
		{
			var name = displayName?.Trim() ?? "";
			var number = id.ToString(CultureInfo.InvariantCulture);
			var hex = "0x" + id.ToString("X", CultureInfo.InvariantCulture);
			var byName = name.Length > 0 && name.StartsWith(query, StringComparison.OrdinalIgnoreCase);
			var byHex = !quoted && query.Length > 0 && hex.StartsWith(query, StringComparison.OrdinalIgnoreCase);
			if (!byName && (quoted || (!byHex && !number.StartsWith(query, StringComparison.Ordinal))))
			{
				continue;
			}

			var useName = byName && key != "id" && !name.Any(char.IsControl)
				&& !CommandMemberTargets.SameName(localName ?? "", name)
				&& !roster.Any(other => other.Id != id && CommandMemberTargets.SameName(other.Name ?? "", name));
			var quote = useName && (filter || quoted || name[0] == '@' || CommandMemberTargets.TryParseSteamId(name, out _)
				|| name.ToLowerInvariant() is "id" or "cursor" or "slot" or "off" or "freefly");
			var value = useName ? quote ? CommandLineTokenizer.Quote(name) : name : byHex ? hex : number;
			var start = filter && !useName && key == "name" ? beforeKey + "id=" : beforeValue;
			if (filter && start == beforeValue && value.Equals(prefix, StringComparison.OrdinalIgnoreCase))
			{
				return [];
			}

			var hint = useName ? CommandSuggestionHint.MemberName : byHex ? CommandSuggestionHint.SteamIdHex : CommandSuggestionHint.SteamId;
			result.Add(new CommandSuggestion(start + value, hint, filter || quote)
			{
				DisplayText = name.Length == 0 || name == number ? number : $"{name} ({number})",
				PlayerId = id,
				PlayerName = name == number ? null : name,
				ResetCycle = filter,
			});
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
