using System;
using System.Collections.Generic;
using System.Globalization;

namespace CasualtiesUnknownOnline.Runtime.Persistence;

/// <summary>
/// Both halves of the transport-scoped key plumbing (§2, decision 162): what
/// key a peer writes under, and which peer — if any — claims a stored key at
/// load time.
///
/// The two key spaces are disjoint by construction. A Steam key carries the
/// account id and is claimed by that account; an IP-direct key carries the
/// sanitized display name and is claimed by whoever currently advertises that
/// name. A key nobody claims is not an error: decision 162 says that player
/// joins as a NEW player with a fresh character and starting supplies.
/// </summary>
public static class PlayerKeyResolution
{
	/// <summary>The key <paramref name="peerId"/> writes under in <paramref name="space"/>.</summary>
	public static string KeyOf(ulong peerId, string? displayName, PlayerKeySpace space) => space switch
	{
		PlayerKeySpace.IpDirect => PlayerKey.ForDisplayName(displayName),
		// Steam is the default: an empty/unknown space still has to produce one
		// stable key, and the account id is the identity the game itself uses.
		_ => PlayerKey.ForSteam(peerId),
	};

	/// <summary>
	/// The key each present peer writes and claims under, after the duplicate-name rule:
	/// a base key that two or more peers share gains a digest of each peer's client identity,
	/// so two players with one display name keep two characters. A peer whose identity is
	/// empty keeps the bare key — an old client cannot be told apart from another old client,
	/// and its duplicate stays the counted ambiguity decision 177 describes.
	/// </summary>
	public static IReadOnlyDictionary<ulong, string> EffectiveKeys(IReadOnlyList<PlayerIdentity> peers, PlayerKeySpace space) =>
		EffectiveKeys(peers, space, archive: null);

	private static IReadOnlyDictionary<ulong, string> EffectiveKeys(
		IReadOnlyList<PlayerIdentity> peers, PlayerKeySpace space, ArchivedIpCharacterKeys? archive)
	{
		var baseKeys = new Dictionary<ulong, string>(peers.Count);
		var counts = new Dictionary<string, int>(StringComparer.Ordinal);
		foreach (var peer in peers)
		{
			var key = space == PlayerKeySpace.IpDirect ? peer.KeyIn(PlayerKeySpace.IpDirect) : PlayerKey.ForSteam(peer.PeerId);
			baseKeys[peer.PeerId] = key;
			counts[key] = counts.TryGetValue(key, out var count) ? count + 1 : 1;
		}

		if (space != PlayerKeySpace.IpDirect)
		{
			return baseKeys;
		}

		var effective = new Dictionary<ulong, string>(peers.Count);
		foreach (var peer in peers)
		{
			var key = baseKeys[peer.PeerId];
			var useClientKey = counts[key] > 1 || archive?.RequiresClientKey(key) == true;
			effective[peer.PeerId] = useClientKey && !string.IsNullOrWhiteSpace(peer.ClientIdentity)
				? PlayerKey.WithClientIdentity(key, peer.ClientIdentity!)
				: key;
		}

		return effective;
	}

	/// <summary>The key space a single stored key belongs to. A key that matches neither grammar is not one of ours.</summary>
	public static bool TrySpaceOf(string? playerKey, out PlayerKeySpace space)
	{
		space = PlayerKeySpace.Unknown;
		if (string.IsNullOrEmpty(playerKey))
		{
			return false;
		}

		if (playerKey!.StartsWith(PlayerKey.SteamPrefix, StringComparison.Ordinal))
		{
			space = PlayerKeySpace.Steam;
			return true;
		}

		if (playerKey.StartsWith(PlayerKey.NamePrefix, StringComparison.Ordinal))
		{
			space = PlayerKeySpace.IpDirect;
			return true;
		}

		return false;
	}

	/// <summary>
	/// The key space a whole snapshot's character set belongs to. An empty set
	/// is <see cref="PlayerKeySpace.Unknown"/> (nothing to derive it from); a set
	/// that mixes the two spaces is refused, because a snapshot is written by one
	/// transport and a mixed set means the files did not come from one cut.
	/// </summary>
	public static bool TrySpaceOfSet(IEnumerable<string> playerKeys, out PlayerKeySpace space)
	{
		space = PlayerKeySpace.Unknown;
		foreach (var key in playerKeys)
		{
			if (!TrySpaceOf(key, out var keySpace))
			{
				space = PlayerKeySpace.Unknown;
				return false;
			}

			if (space == PlayerKeySpace.Unknown)
			{
				space = keySpace;
				continue;
			}

			if (space != keySpace)
			{
				space = PlayerKeySpace.Unknown;
				return false;
			}
		}

		return true;
	}

	/// <summary>The Steam account id of a <c>steam-</c> key, or null when the key is not a well-formed Steam key.</summary>
	public static ulong? SteamIdOf(string? playerKey) =>
		TrySpaceOf(playerKey, out var space) && space == PlayerKeySpace.Steam
			&& ulong.TryParse(playerKey!.Substring(PlayerKey.SteamPrefix.Length), NumberStyles.None,
				CultureInfo.InvariantCulture, out var steamId)
				? steamId
				: null;

	/// <summary>
	/// Which of <paramref name="peers"/> claims <paramref name="playerKey"/> — see
	/// <see cref="PlayerKeyClaim"/> for why the answer is three-valued. Steam mode claims by
	/// account id; IP-direct mode claims by recomputing every peer's name key, so a name that
	/// only differs in case, spacing or punctuation still resolves (the game's own name
	/// handling).
	///
	/// One rule serves both spaces on purpose: matches are COUNTED, never short-circuited, so
	/// two DIFFERENT peers can never resolve to one stored character. In the Steam space the
	/// match IS the account id, so ambiguity there needs a roster that lists two distinct peers
	/// under one id; in IP-direct it is ordinary, because duplicate display names are allowed
	/// (resolved ticket "IP-direct duplicate names") and the name is the whole key.
	/// </summary>
	public static PlayerKeyClaim Claim(string? playerKey, PlayerKeySpace space, IReadOnlyList<PlayerIdentity> peers, out ulong peerId) =>
		Claim(playerKey, space, peers, archive: null, out peerId);

	internal static PlayerKeyClaim Claim(
		string? playerKey, PlayerKeySpace space, IReadOnlyList<PlayerIdentity> peers, ArchivedIpCharacterKeys? archive, out ulong peerId)
	{
		peerId = 0;
		if (string.IsNullOrEmpty(playerKey))
		{
			return PlayerKeyClaim.Unclaimed;
		}

		var steamId = space == PlayerKeySpace.Steam ? SteamIdOf(playerKey) : null;
		if (space == PlayerKeySpace.Steam && steamId is null)
		{
			return PlayerKeyClaim.Unclaimed;
		}

		var claimedBy = ulong.MaxValue;
		var found = false;
		var ipKeys = space == PlayerKeySpace.IpDirect ? EffectiveKeys(peers, PlayerKeySpace.IpDirect, archive) : null;
		foreach (var peer in peers)
		{
			var matches = space == PlayerKeySpace.Steam
				? peer.PeerId == steamId!.Value
				: string.Equals(ipKeys![peer.PeerId], playerKey, StringComparison.Ordinal)
					&& archive?.MatchesBaseKey(playerKey!, peer.KeyIn(PlayerKeySpace.IpDirect)) != false;
			if (!matches)
			{
				continue;
			}

			if (found && peer.PeerId != claimedBy)
			{
				// Two DIFFERENT players claim one stored character. A repeated row for the
				// SAME peer is not a conflict — the refusal is about two players, not about
				// the shape of the roster — so only a different id turns the claim ambiguous.
				return PlayerKeyClaim.Ambiguous;
			}

			claimedBy = peer.PeerId;
			found = true;
		}

		if (!found)
		{
			return PlayerKeyClaim.Unclaimed;
		}

		peerId = claimedBy;
		return PlayerKeyClaim.Claimed;
	}
}
