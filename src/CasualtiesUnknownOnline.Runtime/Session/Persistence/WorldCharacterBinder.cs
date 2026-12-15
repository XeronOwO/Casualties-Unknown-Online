using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Networking;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Persistence;

/// <summary>
/// Which character belongs to which member at a cut, and which member claims a
/// stored one at a restore. Identity is transport-scoped (decision 162): Steam
/// keys are <c>steam-&lt;steamId64&gt;</c>, IP-direct keys are
/// <c>name-&lt;sanitized display name&gt;</c>, and the two spaces never silently
/// collide.
///
/// It is separate from the save service because it is about identity, not about
/// the archive: the save service asks for the list a cut carries and hands the
/// list a restore produced back, and this type owns the resolution rules —
/// membership, not the "in world" flag, decides who is present. An unclaimed
/// character can be handed over when a matching member later joins.
/// </summary>
internal sealed class WorldCharacterBinder(
	ISessionControl session,
	ICharacterDataControl characters,
	ITransportIdentity transport,
	ILogger<WorldCharacterBinder> log)
{
	/// <summary>
	/// The characters one cut carries: every peer present at the cut whose
	/// character snapshot exists. Membership — not the "in world" flag — is the
	/// predicate: a layer boundary is a LOADING moment, where every peer's scene
	/// state reads as "not in the world".
	///
	/// A key TWO present players WITH A SNAPSHOT map to is carried by NEITHER, and named: the
	/// archive holds one file per key, so writing one of the two would leave a file
	/// a later restore could hand to the wrong player — the collision the claim side
	/// refuses (decision 177) is refused on the way IN as well. A roster that lists
	/// one peer twice is not a collision: the claimants are counted per PEER ID. (A
	/// key only ONE of two same-named present players has a snapshot for is written
	/// for that peer — the pair is not a collision the write side can see, and the
	/// restore's claim still refuses the ambiguous key rather than guess.)
	/// </summary>
	internal WorldCharacterCutSet Collect(CharacterDataMsg? hostCharacter)
	{
		var peers = PresentPeers();
		var space = LiveKeySpace();
		var keys = PlayerKeyResolution.EffectiveKeys(peers, space);
		var localPeerId = LocalPeerId;
		var collected = new List<SavedCharacter>(peers.Count);
		var ownerByKey = new Dictionary<string, ulong>(StringComparer.Ordinal);
		var claimants = new Dictionary<string, List<ulong>>(StringComparer.Ordinal);
		var keysInOrder = new List<string>(peers.Count);
		foreach (var peer in peers)
		{
			var data = peer.PeerId == localPeerId
				? hostCharacter ?? characters.GetHostCharacterData()
				: characters.GetSavedCharacter(peer.PeerId);
			if (data is null)
			{
				// Decisions 162/166: the save holds every member PRESENT at the cut,
				// and a member with no snapshot simply adds no file.
				log.LogDebug("No character snapshot for peer {Peer} at this cut; it is not written (decisions 162/166: the save holds every member PRESENT at the cut).", peer.PeerId);
				continue;
			}

			var key = keys[peer.PeerId];
			ownerByKey[key] = peer.PeerId;
			if (!claimants.TryGetValue(key, out var sharers))
			{
				sharers = [];
				claimants[key] = sharers;
				keysInOrder.Add(key);
			}

			if (!sharers.Contains(peer.PeerId))
			{
				sharers.Add(peer.PeerId);
			}

			collected.Add(new SavedCharacter(key, data, peer.DisplayName)
			{
				OwnerPeerId = peer.PeerId,
				ClientIdentityDigest = PlayerKey.ClientIdentityDigest(peer.ClientIdentity)
			});
		}

		var notCarried = new List<string>();
		foreach (var key in keysInOrder)
		{
			var sharers = claimants[key];
			if (sharers.Count < 2)
			{
				continue;
			}

			notCarried.Add($"the {sharers.Count} players sharing the character key {key} ({string.Join(", ", sharers)}) are carried by no file: the archive holds one character per key");
			log.LogWarning("Character key {PlayerKey} is shared by {Count} present players ({Peers}); no character is written for it — the archive holds one character per key, and a file under a shared key could be claimed by the wrong player at a restore.", key, sharers.Count, string.Join(", ", sharers));
		}

		if (notCarried.Count > 0)
		{
			collected.RemoveAll(character => claimants[character.PlayerKey].Count > 1);
		}

		// Only the files this cut actually writes carry an owner: a shared key was carried by
		// neither claimant, so the reconcile must not be handed one of them.
		var owners = new Dictionary<string, ulong>(collected.Count, StringComparer.Ordinal);
		foreach (var character in collected)
		{
			owners[character.PlayerKey] = ownerByKey[character.PlayerKey];
		}

		return new WorldCharacterCutSet(collected, owners, notCarried);
	}

	/// <summary>
	/// Resolves the stored characters' claims against the PRESENT peers WITHOUT touching the
	/// character table: the restore needs the decision before it writes the kernel (a character
	/// no present peer claims is carried by no body, so its item rows must not enter this
	/// session's world).
	/// </summary>
	internal WorldCharacterClaimPlan Plan(IReadOnlyList<SavedCharacter> stored, ArchivedIpCharacterKeys? archive = null)
	{
		if (stored.Count == 0)
		{
			return new WorldCharacterClaimPlan(PlayerKeySpace.Unknown, [], [], []);
		}

		var keys = stored.Select(character => character.PlayerKey).ToList();
		if (!PlayerKeyResolution.TrySpaceOfSet(keys, out var space))
		{
			log.LogError("The snapshot's character files mix transport key spaces ({Keys}); no character was applied.", string.Join(", ", keys));
			return new WorldCharacterClaimPlan(PlayerKeySpace.Unknown, [], stored, [$"the snapshot's character files mix transport key spaces ({string.Join(", ", keys)}), so not one of them was applied"]);
		}

		var live = LiveKeySpace();
		if (space == PlayerKeySpace.Unknown)
		{
			space = live;
		}
		else if (space != live)
		{
			// A transport handover (2026-11-11): the snapshot was written in one key
			// space and this session runs the other. Keys do not cross spaces (§2), so
			// no key claims its file — but a player who switched transports keeps their
			// character when the archive can identify them unambiguously.
			log.LogInformation("The snapshot's key space {Stored} differs from the live transport {Live}; checking transport handover claims.", space, live);
		}

		var peers = PresentPeers();
		var keyClaimants = space == live ? (IReadOnlyList<PlayerIdentity>)peers : [];
		if (space == PlayerKeySpace.IpDirect && live != PlayerKeySpace.IpDirect)
		{
			// The snapshot was written over IP-direct, where the key IS the display name, but
			// this continue runs before an IP session exists: the active transport is Steam
			// and advertises the Steam persona. The local player's key in the stored space is
			// the configured IP name, and it outlives the session (2026-11-27).
			var ipName = transport.LocalIpDirectDisplayName;
			var localDigest = PlayerKey.ClientIdentityDigest(peers[0].ClientIdentity);
			var hasLinkedCharacter = localDigest is not null && stored.Any(character => character.ClientIdentityDigest == localDigest);
			if (!hasLinkedCharacter && !string.IsNullOrWhiteSpace(ipName))
			{
				keyClaimants = [peers[0] with { DisplayName = ipName }];
				log.LogInformation(
					"The snapshot's IP-direct keys are claimed under the configured IP name {IpName}; the active transport advertises {LiveName}.",
					ipName, transport.LocalDisplayName);
			}
		}

		var claimed = new List<(SavedCharacter Character, ulong PeerId)>(stored.Count);
		var unclaimed = new List<SavedCharacter>();
		var refusals = new List<string>();
		archive ??= new ArchivedIpCharacterKeys(stored);
		foreach (var character in stored)
		{
			// A linked record from the other transport must match the archived client
			// identity. The configured IP name can still recover a legacy local row.
			var mayClaimByKey = space == live || character.ClientIdentityDigest is null;
			var peerId = 0UL;
			var claim = mayClaimByKey
				? PlayerKeyResolution.Claim(character.PlayerKey, space, keyClaimants, archive, out peerId)
				: PlayerKeyClaim.Unclaimed;
			if (claim == PlayerKeyClaim.Claimed)
			{
				claimed.Add((character, peerId));
				continue;
			}

			if (claim == PlayerKeyClaim.Ambiguous)
			{
				// Two present players claim one stored character. IP-direct allows
				// duplicate display names by design, so this is a real possibility and
				// NOT a reason to pick one: whichever we picked could be handed another
				// player's character. Nobody gets it, and the loss is named.
				refusals.Add($"the stored character {character.PlayerKey} is claimed by more than one player present (duplicate display name in an IP-direct session), so it was handed to none of them");
				log.LogWarning("Character {PlayerKey} has more than one claimant in this session; it was handed to nobody (IP-direct duplicate display name). The file stays in the archive for a later claim.", character.PlayerKey);
				continue;
			}

			unclaimed.Add(character);
			log.LogInformation("Character {PlayerKey} has no claimant at Continue; it remains available for a later entry.", character.PlayerKey);
		}

		// Cross-transport claims prefer the saved client identity. Older cuts can
		// still match by display name when there is exactly one candidate.
		if (space == live)
		{
			return new WorldCharacterClaimPlan(space, claimed, unclaimed, refusals);
		}

		var peersWithCharacter = new HashSet<ulong>(claimed.Select(row => row.PeerId));
		var (adopted, ambiguous) = CharacterAdoption.Resolve(unclaimed, peers, peersWithCharacter);
		foreach (var peerId in ambiguous)
		{
			log.LogWarning("Player {Peer} matches more than one unclaimed character across transports; none is adopted.", peerId);
		}

		foreach (var (character, peerId) in adopted)
		{
			claimed.Add((character, peerId));
			unclaimed.Remove(character);
			log.LogInformation("Character {PlayerKey} was adopted by player {Peer} across the transport key space ({Match}).",
				character.PlayerKey, peerId, character.ClientIdentityDigest is null ? "legacy display name" : "client identity");
		}

		return new WorldCharacterClaimPlan(space, claimed, unclaimed, refusals);
	}

	/// <summary>
	/// A stored character the cut could not bind, claimed now by the peer that has just
	/// arrived. The cut binds against the peers present at the cut; a member who was out
	/// of the session then (or whose file arrived under a key nobody held) is answered by
	/// nothing until someone asks for it, and its rows were dropped from the checkpoint.
	/// This applies the same two rules the cut uses — the stored key's own claimant, then
	/// transport handover — against the peers present NOW, and answers
	/// only for the peer that asked: a claim that would belong to someone else is left
	/// alone so that peer can make it when it arrives.
	/// </summary>
	internal SavedCharacter? ClaimAfterTheCut(
		IReadOnlyList<SavedCharacter> unclaimed,
		ulong peerId,
		ICollection<ulong> peersWithCharacter,
		ArchivedIpCharacterKeys? archive)
	{
		if (unclaimed.Count == 0 || session.Role != SessionRole.Host
			|| !session.TryGetMember(peerId, out var member) || !Admitted(member))
		{
			return null;
		}

		var claimed = ClaimFor(unclaimed, peerId, PresentPeers(includeAdmitted: true), LiveKeySpace(), peersWithCharacter, archive);
		if (claimed is not null)
		{
			log.LogInformation(
				"Character {PlayerKey} is claimed by {Peer} after the cut.",
				claimed.PlayerKey,
				peerId);
		}

		return claimed;
	}

	/// <summary>
	/// The rule itself, free of the live session: the stored key's own claimant first, then
	/// transport handover, and only ever an answer for the peer that asked.
	/// </summary>
	internal static SavedCharacter? ClaimFor(
		IReadOnlyList<SavedCharacter> unclaimed,
		ulong peerId,
		IReadOnlyList<PlayerIdentity> peers,
		PlayerKeySpace space,
		ICollection<ulong> peersWithCharacter,
		ArchivedIpCharacterKeys? archive = null)
	{
		if (peersWithCharacter.Contains(peerId))
		{
			return null;
		}

		archive ??= new ArchivedIpCharacterKeys(unclaimed);
		foreach (var character in unclaimed)
		{
			if (PlayerKeyResolution.Claim(character.PlayerKey, space, peers, archive, out var owner) == PlayerKeyClaim.Claimed && owner == peerId)
			{
				return character;
			}
		}

		var otherTransport = unclaimed.Where(character =>
			PlayerKeyResolution.TrySpaceOf(character.PlayerKey, out var storedSpace) && storedSpace != space).ToList();
		var (adopted, _) = CharacterAdoption.Resolve(otherTransport, peers, peersWithCharacter);
		foreach (var (character, adoptedBy) in adopted)
		{
			if (adoptedBy == peerId)
			{
				return character;
			}
		}

		return null;
	}

	/// <summary>Binds a plan's claimed characters onto their peers (the host's own through the host slot, everyone else through the saved-character table the existing restore path reads).</summary>
	internal WorldCharacterBindResult Bind(WorldCharacterClaimPlan plan)
	{
		if (plan.Claimed.Count == 0 && plan.Unclaimed.Count == 0 && plan.Refusals.Count == 0)
		{
			return new WorldCharacterBindResult(null, [], [], new Dictionary<ulong, CharacterDataMsg>());
		}

		var localPeerId = LocalPeerId;
		var applied = 0;
		CharacterDataMsg? local = null;
		var boundKeys = new List<string>(plan.Claimed.Count);
		var boundCharacters = new Dictionary<ulong, CharacterDataMsg>();
		foreach (var (character, peerId) in plan.Claimed)
		{
			if (peerId == localPeerId)
			{
				characters.SaveHostCharacterData(character.Character);
				local = character.Character;
			}
			else
			{
				characters.SaveCharacterData(peerId, character.Character);
			}

			boundKeys.Add(character.PlayerKey);
			boundCharacters[peerId] = character.Character;
			applied++;
		}

		log.LogInformation("Restored characters: {Applied} bound to present peers, {Unclaimed} left unclaimed, {Refused} refused (key space {Space}).",
			applied, plan.Unclaimed.Count, plan.Refusals.Count, plan.Space);
		return new WorldCharacterBindResult(local, boundKeys, plan.Refusals, boundCharacters);
	}

	/// <summary>Resolve and bind in one call — the seam's pre-split form, kept for the callers that do not act on the rows.</summary>
	internal WorldCharacterBindResult Apply(IReadOnlyList<SavedCharacter> stored) => Bind(Plan(stored));

	/// <summary>
	/// Every peer whose character a cut can carry: the local player plus every
	/// handshaken member. Whoever has no character snapshot is skipped by
	/// <see cref="Collect"/>, so a lobby-sitting member cannot add a file.
	/// </summary>
	private List<PlayerIdentity> PresentPeers(bool includeAdmitted = false)
	{
		var localPeerId = LocalPeerId;
		var peers = new List<PlayerIdentity> { new(localPeerId, transport.LocalDisplayName, transport.LocalClientIdentity) };
		foreach (var member in session.Members)
		{
			if (member.SteamId == localPeerId || !(includeAdmitted ? Admitted(member) : member.Handshaken))
			{
				continue;
			}

			peers.Add(new PlayerIdentity(member.SteamId, member.DisplayName, member.ClientIdentity));
		}

		return peers;
	}

	// The first hand-over precedes the ack frame, once admission has built the ack.
	private static bool Admitted(MemberPresenceTable.MemberPresence member) =>
		member.Handshaken || member.SentHandshakeAck is not null;

	/// <summary>The local peer's id — the session's when a session exists, the transport's otherwise (solo play has no session but still has an account).</summary>
	private ulong LocalPeerId => session.LocalSteamId != 0 ? session.LocalSteamId : transport.LocalPeerId;

	/// <summary>The key space the LIVE transport writes in (§2).</summary>
	private PlayerKeySpace LiveKeySpace() => transport.IsIpDirect ? PlayerKeySpace.IpDirect : PlayerKeySpace.Steam;
}
