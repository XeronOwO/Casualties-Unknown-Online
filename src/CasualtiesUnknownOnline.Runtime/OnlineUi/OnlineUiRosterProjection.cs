using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Session;

namespace CasualtiesUnknownOnline.Runtime.OnlineUi;

/// <summary>Projects only identity and connection facts for the read-only Players page.</summary>
public static class OnlineUiRosterProjection
{
	public static IReadOnlyList<OnlineUiMemberRow> Build(
		ulong localSteamId,
		ulong lobbyOwner,
		IReadOnlyList<ulong> lobbyMembers,
		IEnumerable<MemberPresenceTable.MemberPresence> members,
		Func<ulong, string> displayName,
		Func<ulong, PlayerColorValue>? getColor = null,
		bool sessionActive = false,
		bool localInWorld = false)
	{
		var presence = members.ToDictionary(member => member.SteamId);
		var names = lobbyMembers.Select(displayName).ToArray();
		var duplicateNames = names
			.GroupBy(name => name, StringComparer.OrdinalIgnoreCase)
			.Where(group => group.Count() > 1)
			.Select(group => group.Key)
			.ToHashSet(StringComparer.OrdinalIgnoreCase);
		var rows = new List<OnlineUiMemberRow>(lobbyMembers.Count);

		for (var index = 0; index < lobbyMembers.Count; index++)
		{
			var steamId = lobbyMembers[index];
			var isLocal = steamId == localSteamId;
			presence.TryGetValue(steamId, out var member);
			var name = names[index];
			rows.Add(new OnlineUiMemberRow
			{
				SteamId = steamId,
				Name = name,
				PeerIdHex = duplicateNames.Contains(name) ? steamId.ToString("X") : null,
				Color = getColor?.Invoke(steamId) ?? PlayerColorResolver.Resolve(steamId),
				IsHost = steamId == lobbyOwner,
				IsLocal = isLocal,
				Handshaken = isLocal ? sessionActive : member?.Handshaken ?? false,
				InWorld = isLocal ? localInWorld : member?.InWorld ?? false,
				RttMs = isLocal ? -1f : member?.RttMs ?? -1f,
			});
		}

		return rows;
	}
}
