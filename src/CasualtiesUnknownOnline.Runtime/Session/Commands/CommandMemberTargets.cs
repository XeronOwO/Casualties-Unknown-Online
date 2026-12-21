using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// Resolving an operator's member token — a decimal player ID, a <c>0x</c> hex id or a
/// display name — against the session's presence table. One owner for every command
/// group that names a member (<c>/kick</c>, <c>/ban</c>, <c>/op</c>, <c>/deop</c>), so
/// the three accepted spellings and the display-name fallback exist once.
///
/// <para>
/// A display name is a CLAIM rather than an identity: the session admits by verified identity,
/// and the name is only a convenience for the operator. The returned id is always the
/// transport's id, which is what every command acts on.
/// </para>
/// </summary>
internal static class CommandMemberTargets
{
	internal static bool TryParseSteamId(string text, out ulong steamId) =>
		text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
			? ulong.TryParse(text.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out steamId)
			: ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out steamId);

	internal static IEnumerable<MemberPresenceTable.MemberPresence> Peers(ISessionControl session) =>
		session.Members.Where(p => p.Handshaken && p.SteamId != 0 && p.SteamId != session.LocalSteamId);

	internal static ConsoleAnswer Ambiguous() => ConsoleAnswer.Refused(
		"Several players use that name. Select a player from the suggestions or enter their ID.", "console.chat.ambiguous");

	internal static bool SameName(string name, string token) => !string.IsNullOrWhiteSpace(name)
		&& string.Equals(name.Trim(), token, StringComparison.OrdinalIgnoreCase);

	/// <summary>Explicit IDs are checked by the operation (a grant may outlive a connection).</summary>
	internal static ConsoleAnswer? Resolve(ISessionControl session, string text, out ulong steamId)
	{
		if (TryParseSteamId(text, out steamId))
		{
			return null;
		}

		text = CommandLineTokenizer.Unquote(text);
		foreach (var member in Peers(session))
		{
			if (!SameName(member.DisplayName, text))
			{
				continue;
			}

			if (steamId != 0 || SameName(session.LocalDisplayName, text))
			{
				steamId = 0;
				return Ambiguous();
			}

			steamId = member.SteamId;
		}

		return steamId != 0 ? null : ConsoleAnswer.Refused($"Unknown member '{text}'.", "admin.answer.unknown_member", text);
	}
}
