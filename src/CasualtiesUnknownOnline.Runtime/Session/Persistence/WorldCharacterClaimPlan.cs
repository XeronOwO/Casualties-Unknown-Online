using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Persistence;

/// <summary>
/// The claims a restore's stored characters resolve to against the PRESENT peers, decided
/// before the kernel write: a character no present peer claims is carried by no body, so its
/// item rows stay out of the checkpoint until a matching member claims the file.
///
/// It is data so the caller can act on the rows and then bind the claimed characters without
/// resolving the claim twice.
/// </summary>
/// <param name="Space">The key space the stored characters were written in (the live one when the archive does not say).</param>
/// <param name="Claimed">The stored characters a present peer claims, with the peer each goes to.</param>
/// <param name="Unclaimed">The stored characters no present peer claims — kept in the archive, never restored now.</param>
/// <param name="Refusals">One line per stored character this restore refused to hand over (ambiguous claim, key-space mismatch); empty when every stored character was claimed or merely unclaimed.</param>
internal sealed record WorldCharacterClaimPlan(
	PlayerKeySpace Space,
	IReadOnlyList<(SavedCharacter Character, ulong PeerId)> Claimed,
	IReadOnlyList<SavedCharacter> Unclaimed,
	IReadOnlyList<string> Refusals)
{
	// Transport IDs can change on Continue. Only the saved inventory tree identifies which rows
	// travel with a claimed character. The old peer ID can now belong to somebody else.
	internal GameCheckpoint BindInventory(GameCheckpoint checkpoint, ILogger log, out IReadOnlyList<SavedCharacter> pending)
	{
		// Only an unambiguous link within this archive can name a body or its installed components.
		var peers = new Dictionary<ulong, ulong>();
		var ambiguous = new HashSet<ulong>();
		foreach (var (character, peerId) in Claimed.Concat(Unclaimed.Select(c => (c, 0ul))))
		{
			if (character.OwnerPeerId != 0 && !peers.TryAdd(character.OwnerPeerId, peerId))
			{
				ambiguous.Add(character.OwnerPeerId);
				peers[character.OwnerPeerId] = 0;
			}
		}
		pending = [.. Unclaimed.Select(c => c.OwnerPeerId == 0 || ambiguous.Contains(c.OwnerPeerId) ? c : c with
		{
			PendingPlayer = checkpoint.Players?.Players.FirstOrDefault(p => p.SteamId == c.OwnerPeerId),
			PendingApplied = [.. checkpoint.Items.Where(i => i.Location.Kind == ItemLocationKind.Applied && i.Location.Owner.Value == c.OwnerPeerId)]
		})];
		checkpoint = checkpoint with { Players = BindPlayers(checkpoint.Players, peers) };
		var owners = new Dictionary<ulong, ulong>();
		var ids = new List<ulong>();
		foreach (var (character, peerId) in Claimed)
		{
			ids.Clear();
			RestoredItemIds.Collect(character.Character.Items, ids);
			foreach (var id in ids)
			{
				owners[id] = owners.TryGetValue(id, out var previous) && previous != peerId ? 0 : peerId;
			}
		}

		ids.Clear();
		foreach (var character in Unclaimed)
		{
			RestoredItemIds.Collect(character.Character.Items, ids);
		}
		foreach (var id in ids)
		{
			owners[id] = 0;
		}

		if (owners.Count == 0 && peers.Count == 0)
		{
			return checkpoint;
		}

		var kept = new List<ItemState>(checkpoint.Items.Count);
		var rebound = 0;
		foreach (var row in checkpoint.Items)
		{
			ulong owner = 0;
			var resolved = row.Location.Kind switch
			{
				ItemLocationKind.Applied => peers.TryGetValue(row.Location.Owner.Value, out owner),
				ItemLocationKind.Carried or ItemLocationKind.Contained => owners.TryGetValue(row.Identity.InstanceId, out owner),
				_ => false,
			};
			if (!resolved)
			{
				kept.Add(row);
			}
			else if (owner != 0)
			{
				if (row.Location.Owner.Value != owner)
				{
					rebound++;
				}
				kept.Add(row with { Location = row.Location with { Owner = new ActorId(owner) } });
			}
		}

		if (rebound == 0 && kept.Count == checkpoint.Items.Count)
		{
			return checkpoint;
		}

		log.LogInformation("Continue rebound {Rebound} inventory row(s) and withheld {Withheld} without a unique present claimant.",
			rebound, checkpoint.Items.Count - kept.Count);
		return checkpoint with { Items = kept };
	}

	private PlayerStateTable? BindPlayers(PlayerStateTable? table, Dictionary<ulong, ulong> peers)
	{
		if (table is null || peers.Count == 0)
		{
			return table;
		}

		var destinations = new HashSet<ulong>(Claimed.Select(c => c.PeerId));
		ulong? Map(ulong? source) => source is not ulong id ? null
			: peers.TryGetValue(id, out var owner) ? owner == 0 ? null : owner
			: destinations.Contains(id) ? null : id;
		var players = new List<PlayerState>();
		foreach (var player in table.Players)
		{
			if (Map(player.SteamId) is ulong id)
			{
				players.Add(player.WithCarry(Map(player.CarrierOfSteamId), Map(player.CarriedBySteamId)) with { SteamId = id });
			}
		}
		foreach (var (character, peerId) in Claimed)
		{
			if (!players.Any(p => p.SteamId == peerId))
			{
				var health = character.Character.Health;
				players.Add(new PlayerState(peerId, health?.Alive ?? true, health is null || (health.Alive && health.Conscious)));
			}
		}
		return new PlayerStateTable(players);
	}

	internal static bool RestorePendingBody(ItemKernelAuthority kernel, ulong host, SavedCharacter character, ulong peerId)
	{
		if (character.PendingPlayer is null && character.PendingApplied.Count == 0)
		{
			return true;
		}

		var player = character.PendingPlayer is { } saved ? saved.WithCarry(null, null) with { SteamId = peerId }
			: new PlayerState(peerId, true, true);
		var actor = new ActorId(host);
		var epoch = kernel.CurrentRunEpoch;
		var commands = new List<GameCommand> { new UpdatePlayerStatusCommand(kernel.NextOperationId(), actor, epoch, AuthorityKind.HostOnly, player) };
		foreach (var row in character.PendingApplied)
		{
			// Re-enter through the same two legal transitions as an item the character put on in play.
			commands.Add(new SpawnItemCommand(kernel.NextOperationId(), actor, epoch, AuthorityKind.HostOnly,
				row.Identity, ItemLocation.Carried(new(peerId)), 0, row.Data));
			commands.Add(new ApplyLimbItemCommand(kernel.NextOperationId(), actor, epoch, AuthorityKind.HostOnly,
				row.Identity.InstanceId, new(peerId), row.Location.LimbIndex, 1));
		}
		return kernel.TryExecuteHostCommand(new CompositeGameCommand(kernel.NextOperationId(), actor, epoch, AuthorityKind.HostOnly, commands),
			host, "claim-pending-body", out _, out _);
	}
}
