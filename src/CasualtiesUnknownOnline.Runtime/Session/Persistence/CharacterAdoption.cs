using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Persistence;

namespace CasualtiesUnknownOnline.Runtime.Session.Persistence;

/// <summary>
/// Resolves a cross-transport claim by client identity, with a unique display-name
/// match available for older archives. A peer with a character cannot adopt another.
/// </summary>
internal static class CharacterAdoption
{
	/// <summary>The adopted pairs and any peers with multiple matches at the strongest available level.</summary>
	internal static (List<(SavedCharacter Character, ulong PeerId)> Adopted, List<ulong> Ambiguous) Resolve(
		IReadOnlyList<SavedCharacter> unclaimed,
		IReadOnlyList<PlayerIdentity> peers,
		ICollection<ulong> peersWithCharacter)
	{
		var peersByDigest = peers.ToLookup(peer => PlayerKey.ClientIdentityDigest(peer.ClientIdentity), StringComparer.Ordinal);
		var byPeer = new Dictionary<ulong, List<SavedCharacter>>();
		foreach (var character in unclaimed)
		{
			var matches = (character.ClientIdentityDigest is { } digest
				? peersByDigest[digest]
				: LegacyMatches(character, peers, peersWithCharacter)).Take(2).ToList();
			if (matches.Count != 1 || peersWithCharacter.Contains(matches[0].PeerId))
			{
				continue;
			}

			if (!byPeer.TryGetValue(matches[0].PeerId, out var candidates))
			{
				candidates = [];
				byPeer[matches[0].PeerId] = candidates;
			}

			candidates.Add(character);
		}

		var adopted = new List<(SavedCharacter Character, ulong PeerId)>(byPeer.Count);
		var ambiguous = new List<ulong>();
		foreach (var entry in byPeer)
		{
			var linked = entry.Value.Where(character => character.ClientIdentityDigest is not null).ToList();
			var candidates = linked.Count > 0 ? linked : entry.Value;
			if (candidates.Count == 1)
			{
				adopted.Add((candidates[0], entry.Key));
			}
			else
			{
				ambiguous.Add(entry.Key);
			}
		}

		return (adopted, ambiguous);
	}

	private static IEnumerable<PlayerIdentity> LegacyMatches(
		SavedCharacter character, IReadOnlyList<PlayerIdentity> peers, ICollection<ulong> peersWithCharacter)
	{
		var name = !string.IsNullOrWhiteSpace(character.DisplayName)
			? PlayerKey.Normalize(character.DisplayName)
			: NameFromKey(character.PlayerKey);
		return name is null ? [] : peers.Where(peer => !peersWithCharacter.Contains(peer.PeerId)
			&& string.Equals(PlayerKey.Normalize(peer.DisplayName), name, StringComparison.Ordinal));
	}

	/// <summary>The normalized display name an IP-direct key carries, or null for any other key.</summary>
	private static string? NameFromKey(string playerKey)
	{
		const string prefix = PlayerKey.NamePrefix;
		return playerKey.StartsWith(prefix, StringComparison.Ordinal) && playerKey.Length > prefix.Length
			? playerKey.Substring(prefix.Length)
			: null;
	}
}
