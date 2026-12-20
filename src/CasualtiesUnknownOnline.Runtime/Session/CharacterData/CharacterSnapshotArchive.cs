using System;
using System.Collections.Generic;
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
	ILogger log)
{
	private readonly Dictionary<ulong, CharacterDataMsg> _savedCharacters = [];
	private readonly CharacterEntryHandover _entryHandovers = new();

	internal event Action<ulong>? CharacterDataMissing;

	internal void Store(ulong steamId, CharacterDataMsg msg) => _savedCharacters[steamId] = msg;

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

		var data = FindOrClaim(steamId);
		if (data is null)
		{
			return;
		}

		restore.Prepare(steamId, data);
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

	internal void RestorePresentPlayers()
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

			restore.Prepare(member.SteamId, data);
			reestablished++;
		}

		if (reestablished > 0)
		{
			log.LogInformation("Re-established {Count} character row(s) after the kernel restore.", reestablished);
		}
	}
}
