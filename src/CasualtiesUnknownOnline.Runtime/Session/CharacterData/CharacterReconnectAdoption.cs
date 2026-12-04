using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.CharacterData;

/// <summary>
/// IP-direct reconnects allocate a new transport peer ID. The live character may
/// move from its previous peer only when the persistent client identity matches.
/// The display name remains a compatibility key for two identity-less peers;
/// it cannot override a known identity or disambiguate multiple matches.
/// </summary>
internal static class CharacterReconnectAdoption
{
	internal static ulong? FindSource(
		ReconnectCandidate returning,
		IReadOnlyList<ReconnectCandidate> members,
		IReadOnlyDictionary<ulong, ReconnectCandidate> saved)
	{
		bool Matches(ReconnectCandidate candidate) =>
			returning.ClientIdentity.Length > 0 || candidate.ClientIdentity.Length > 0
				? string.Equals(returning.ClientIdentity, candidate.ClientIdentity, StringComparison.Ordinal)
				: !string.IsNullOrWhiteSpace(returning.DisplayName)
					&& string.Equals(returning.DisplayName.Trim(), candidate.DisplayName.Trim(), StringComparison.OrdinalIgnoreCase);

		// An active owner precludes adoption, even if it has not reported a snapshot.
		if (members.Any(member => member.PeerId != returning.PeerId && member.InWorld && Matches(member)))
		{
			return null;
		}

		ulong? source = null;
		foreach (var row in saved.Values)
		{
			if (row.PeerId == returning.PeerId || !Matches(row))
			{
				continue;
			}

			var presence = members.FirstOrDefault(member => member.PeerId == row.PeerId);
			if (presence is not null && (!presence.Handshaken || presence.InWorld || !Matches(presence)))
			{
				return null;
			}

			if (source is not null)
			{
				return null;
			}

			source = row.PeerId;
		}

		return source;
	}

	/// <summary>
	/// The old transport is the same player's previous connection: it cannot answer anything on
	/// the new link, and leaving it in the presence table makes the start gate wait for an InWorld
	/// report that can never arrive. Remove it through the normal kick edge, and record the move.
	/// </summary>
	internal static void RemoveStalePresence(ISessionControl session, ILogger log, ulong oldPeer, ulong newPeer)
	{
		if (session.Role == SessionRole.Host && session.KickMember(oldPeer, "reconnected under a new transport id"))
		{
			log.LogInformation(
				"[Character] adopted the saved character from the previous transport id {OldPeer} for {Peer}; removed the stale presence.",
				oldPeer,
				newPeer);
			return;
		}

		log.LogInformation(
			"[Character] adopted the saved character from the previous transport id {OldPeer} for {Peer}.",
			oldPeer,
			newPeer);
	}
}
