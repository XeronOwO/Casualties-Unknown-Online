using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Networking;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.CharacterData;

/// <summary>
/// Holds the host's member snapshots for one run and prepares their handover.
/// The save service supplies pending archive claims on a lookup miss.
/// </summary>
internal sealed class CharacterSnapshotArchive(
	ISessionControl session,
	PacketSender sender,
	CharacterReconnectRestore restore,
	ITransportIdentity transport,
	ILogger log,
	PendingRebuilderReports rebuilderReports)
{
	private readonly Dictionary<ulong, CharacterDataMsg> _savedCharacters = [];
	private readonly Dictionary<ulong, ReconnectCandidate> _savedClaimants = [];
	private readonly Dictionary<ulong, ulong> _adoptedFrom = [];
	private readonly CharacterEntryHandover _entryHandovers = new();

	internal event Action<ulong>? CharacterDataMissing;

	internal void Store(ulong steamId, CharacterDataMsg msg)
	{
		if (transport.IsIpDirect && session.TryGetMember(steamId, out var member))
		{
			_savedClaimants[steamId] = Candidate(member, inWorld: false);
		}

		_savedCharacters[steamId] = msg;
	}

	internal void Seed(ulong steamId, CharacterDataMsg msg, string? displayName)
	{
		// An archive claim already resolved to this admitted peer. Remember its
		// current identity, not the display name recorded by a previous cut.
		Store(steamId, msg);

		log.LogInformation(
			"Character data for {Peer} was seeded from the archive (display name {Name}) — the cut could not bind it because that peer was not in the session then.",
			steamId, displayName ?? "(none)");
	}

	internal CharacterDataMsg? Find(ulong steamId) =>
		_savedCharacters.TryGetValue(steamId, out var data) ? data : null;

	internal CharacterDataMsg? FindOrClaim(ulong steamId)
	{
		if (Find(steamId) is { } data)
		{
			return data;
		}

		CharacterDataMissing?.Invoke(steamId);
		return Find(steamId);
	}

	internal void Clear()
	{
		_savedCharacters.Clear();
		_savedClaimants.Clear();
		_adoptedFrom.Clear();
		_entryHandovers.Clear();
	}

	internal void BeginRunEntry() => _entryHandovers.BeginEntry();

	/// <summary>
	/// The host may announce a run entry while generating. The invitation pump
	/// may retry a failed send and hands the snapshot over once per entry.
	/// </summary>
	internal void SendSavedCharacter(ulong steamId, bool runEntry = false)
	{
		if (runEntry ? !_entryHandovers.IsDue(steamId) : !session.LocalInWorld)
		{
			if (!runEntry)
			{
				log.LogDebug("Not sending saved character data to {Peer}: the host is not in a world.", steamId);
			}

			return;
		}

		var data = Find(steamId);
		ulong? adoptedFrom = null;
		// A new body can report a starting kit before it receives the handover.
		if (data is null || data.Items.Count == 0 || !_adoptedFrom.ContainsKey(steamId))
		{
			data = AdoptPreviousPresence(steamId, out adoptedFrom) ?? data;
		}

		data ??= FindOrClaim(steamId);
		if (data is null)
		{
			return;
		}

		restore.Prepare(steamId, data, adoptedFrom);
		data.OwnerSteamId = steamId;
		if (!sender.TrySend(steamId, NetMsg.CharacterData, data))
		{
			return;
		}

		if (runEntry)
		{
			_entryHandovers.MarkHanded(steamId);
		}

		log.LogInformation("Sent saved character data to {Peer} ({Items} items, {Deaths} death(s)).", steamId, data.Items.Count, data.Deaths);
	}

	private CharacterDataMsg? AdoptPreviousPresence(ulong steamId, out ulong? adoptedFrom)
	{
		adoptedFrom = null;
		// Steam returns on the same account ID. A different Steam ID is not a
		// reconnect; cross-transport archive claims go through FindOrClaim.
		if (!transport.IsIpDirect || !session.TryGetMember(steamId, out var member))
		{
			return null;
		}

		ReconnectCandidate[] candidates = [.. session.Members.Select(m =>
			Candidate(m, m.InWorld && !IsDisconnectedIpPresence(m, member)))];
		var source = CharacterReconnectAdoption.FindSource(Candidate(member, member.InWorld), candidates, _savedClaimants);
		if (source is not { } oldPeer || !_savedCharacters.TryGetValue(oldPeer, out var adopted))
		{
			return null;
		}

		_savedCharacters.Remove(oldPeer);
		_savedClaimants.Remove(oldPeer);
		_adoptedFrom.Remove(oldPeer);
		Store(steamId, adopted);
		rebuilderReports.Adopt(oldPeer, steamId);
		_adoptedFrom[steamId] = oldPeer;
		adoptedFrom = oldPeer;
		CharacterReconnectAdoption.RemoveStalePresence(session, log, oldPeer, steamId);
		return adopted;
	}

	private static ReconnectCandidate Candidate(MemberPresenceTable.MemberPresence member, bool inWorld) =>
		new(member.SteamId, member.DisplayName, member.Handshaken, inWorld, member.ClientIdentity);

	private bool IsDisconnectedIpPresence(MemberPresenceTable.MemberPresence previous, MemberPresenceTable.MemberPresence current) =>
		// The IP roster reads active sockets. It can remove the old connection before the session retires its presence.
		!string.IsNullOrEmpty(current.ClientIdentity)
		&& string.Equals(previous.ClientIdentity, current.ClientIdentity, StringComparison.Ordinal)
		&& !session.IsLobbyMember(previous.SteamId);

	/// <summary>
	/// A restored checkpoint can put rows back under the old transport ID.
	/// Restore orders the current player row ahead of that player's item re-key.
	/// </summary>
	internal void ReestablishAdoptions()
	{
		if (session.Role != SessionRole.Host)
		{
			return;
		}

		var reestablished = 0;
		foreach (var member in session.Members)
		{
			if (!member.InWorld || FindOrClaim(member.SteamId) is not { } data)
			{
				continue;
			}

			ulong? oldPeer = _adoptedFrom.TryGetValue(member.SteamId, out var from) ? from : null;
			restore.Prepare(member.SteamId, data, oldPeer);
			reestablished++;
		}

		if (reestablished > 0)
		{
			log.LogInformation("Re-established {Count} adopted character row(s) after the kernel restore.", reestablished);
		}
	}
}
