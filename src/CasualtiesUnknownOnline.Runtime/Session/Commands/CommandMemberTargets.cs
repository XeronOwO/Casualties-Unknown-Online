using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// Resolving an operator's member token — a decimal SteamId, a <c>0x</c> hex id or a
/// display name — against the session's presence table. One owner for every command
/// group that names a member (<c>/kick</c>, <c>/ban</c>, <c>/op</c>, <c>/deop</c>), so
/// the three accepted spellings and the display-name fallback exist once.
///
/// <para>
/// A display name is a CLAIM rather than an identity: the session admits by SteamId,
/// and the name is only a convenience for the operator. The returned id is always the
/// transport's id, which is what every command acts on.
/// </para>
/// </summary>
internal static class CommandMemberTargets
{
	internal static bool TryParseSteamId(string text, out ulong steamId) =>
		text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
			? ulong.TryParse(text.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out steamId)
			: ulong.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out steamId);

	internal static IEnumerable<MemberPresenceTable.MemberPresence> Peers(ISessionControl session) =>
		session.Members.Where(p => p.Handshaken && p.SteamId != 0 && p.SteamId != session.LocalSteamId);

	internal static bool SameName(string name, string token) => !string.IsNullOrWhiteSpace(name)
		&& string.Equals(name.Trim(), token, StringComparison.OrdinalIgnoreCase);

	/// <summary>Explicit IDs are checked by the operation (a grant may outlive a connection).</summary>
	internal static ConsoleAnswer? Resolve(ISessionControl session, string text, out ulong steamId)
	{
		if (TryParseSteamId(text, out steamId))
		{
			return null;
		}

		foreach (var member in Peers(session))
		{
			if (!SameName(member.DisplayName, text))
			{
				continue;
			}

			if (steamId != 0)
			{
				steamId = 0;
				return ConsoleAnswer.Refused("Several players use that name. Use the ID from /players.", "console.chat.ambiguous");
			}

			steamId = member.SteamId;
		}

		return steamId != 0 ? null : ConsoleAnswer.Refused($"Unknown member '{text}'.", "admin.answer.unknown_member", text);
	}

	internal static string ChatLabel(ISessionControl session, ulong id)
	{
		if (session.TryGetMember(id, out var member) && !string.IsNullOrWhiteSpace(member.DisplayName)
			&& !TryParseSteamId(member.DisplayName.Trim(), out _)
			&& !Peers(session).Any(p => p.SteamId != id && SameName(p.DisplayName, member.DisplayName.Trim())))
		{
			return member.DisplayName.Trim();
		}

		return Label(session, id);
	}

	/// <summary>How an answer names one member: the id always, the display name beside it when the session carries one.</summary>
	internal static string Label(ISessionControl session, ulong steamId)
	{
		foreach (var member in session.Members)
		{
			if (member.SteamId == steamId && !string.IsNullOrWhiteSpace(member.DisplayName))
			{
				return $"{steamId.ToString(CultureInfo.InvariantCulture)} ({member.DisplayName})";
			}
		}

		return steamId.ToString(CultureInfo.InvariantCulture);
	}
}
