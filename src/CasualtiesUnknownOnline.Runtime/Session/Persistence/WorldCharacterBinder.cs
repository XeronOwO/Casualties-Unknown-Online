using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Networking;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Persistence;

/// <summary>Use the same verified ownership test at Continue and at later entry.</summary>
internal sealed class WorldCharacterBinder(
	ISessionControl session,
	ICharacterDataControl characters,
	ITransportIdentity transport,
	ILogger<WorldCharacterBinder> log)
{
	internal WorldCharacterCutSet Collect(CharacterDataMsg? hostCharacter)
	{
		var collected = new List<SavedCharacter>();
		var notCarried = new List<string>();
		foreach (var peer in PresentPeers())
		{
			var data = peer.PeerId == LocalPeerId
				? hostCharacter ?? characters.GetHostCharacterData()
				: characters.GetSavedCharacter(peer.PeerId);
			if (data is null)
			{
				continue;
			}

			if (peer.OwnerKeys.FirstOrDefault() is not { } key || !PlayerKey.IsValid(key))
			{
				notCarried.Add($"player {peer.PeerId} has no verified character owner");
				continue;
			}

			collected.Add(new SavedCharacter(key, data, peer.DisplayName) { OwnerPeerId = peer.PeerId });
		}

		var conflicts = collected.GroupBy(row => row.PlayerKey).Where(group => group.Count() > 1).ToList();
		foreach (var conflict in conflicts)
		{
			notCarried.Add($"the {conflict.Count()} players sharing the character key {conflict.Key} are carried by no file");
			collected.RemoveAll(row => row.PlayerKey == conflict.Key);
		}

		var owners = collected.ToDictionary(row => row.PlayerKey, row => row.OwnerPeerId, StringComparer.Ordinal);
		return new WorldCharacterCutSet(collected, owners, notCarried);
	}

	internal WorldCharacterClaimPlan Plan(IReadOnlyList<SavedCharacter> stored) => Resolve(stored, PresentPeers());

	internal static WorldCharacterClaimPlan Resolve(
		IReadOnlyList<SavedCharacter> stored, IReadOnlyList<PlayerIdentity> peers)
	{
		var claimed = new List<(SavedCharacter Character, ulong PeerId)>();
		var pending = new List<SavedCharacter>();
		var refusals = new List<string>();
		foreach (var character in stored)
		{
			var matches = peers.Where(peer => peer.OwnerKeys.Contains(character.PlayerKey)).ToList();
			if (!PlayerKey.IsValid(character.PlayerKey))
			{
				refusals.Add("invalid character owner key");
			}
			else if (matches.Count == 0)
			{
				pending.Add(character);
			}
			else if (matches.Count > 1 || stored.Count(row => matches[0].OwnerKeys.Contains(row.PlayerKey)) != 1)
			{
				// Withhold the checkpoint's body and inventory too, even if the old peer ID is in use.
				pending.Add(character);
				refusals.Add($"ambiguous ownership for {character.PlayerKey}; no character was handed over");
			}
			else
			{
				claimed.Add((character, matches[0].PeerId));
			}
		}

		return new WorldCharacterClaimPlan(claimed, pending, refusals);
	}

	internal SavedCharacter? ClaimAfterTheCut(IReadOnlyList<SavedCharacter> pending, ulong peerId)
	{
		if (pending.Count == 0 || session.Role != SessionRole.Host || !session.TryGetMember(peerId, out var member)
			|| !Admitted(member) || characters.GetSavedCharacter(peerId) is not null)
		{
			return null;
		}

		return Resolve(pending, PresentPeers(includeAdmitted: true)).Claimed
			.FirstOrDefault(pair => pair.PeerId == peerId).Character;
	}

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

		log.LogInformation("Restored characters: {Applied} bound to present peers, {Unclaimed} unclaimed, {Refused} refused.",
			applied, plan.Unclaimed.Count, plan.Refusals.Count);
		return new WorldCharacterBindResult(local, boundKeys, plan.Refusals, boundCharacters);
	}

	internal WorldCharacterBindResult Apply(IReadOnlyList<SavedCharacter> stored) => Bind(Plan(stored));

	private List<PlayerIdentity> PresentPeers(bool includeAdmitted = false)
	{
		var peers = new List<PlayerIdentity> { new(LocalPeerId, transport.LocalDisplayName, transport.CharacterOwners(LocalPeerId)) };
		foreach (var member in session.Members)
		{
			if (member.SteamId != LocalPeerId && (includeAdmitted ? Admitted(member) : member.Handshaken))
			{
				peers.Add(new PlayerIdentity(member.SteamId, member.DisplayName, transport.CharacterOwners(member.SteamId)));
			}
		}

		return peers;
	}

	private static bool Admitted(MemberPresenceTable.MemberPresence member) =>
		member.Handshaken || member.SentHandshakeAck is not null;

	internal string[] LocalOwners => transport.CharacterOwners(LocalPeerId);

	private ulong LocalPeerId => session.LocalSteamId != 0 ? session.LocalSteamId : transport.LocalPeerId;
}
