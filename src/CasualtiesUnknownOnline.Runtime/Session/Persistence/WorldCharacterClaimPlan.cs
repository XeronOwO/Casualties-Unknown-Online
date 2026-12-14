using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Persistence;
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
	internal GameCheckpoint BindInventory(GameCheckpoint checkpoint, ILogger log)
	{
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

		if (owners.Count == 0)
		{
			return checkpoint;
		}

		var kept = new List<ItemState>(checkpoint.Items.Count);
		var rebound = 0;
		foreach (var row in checkpoint.Items)
		{
			if (row.Location.Kind is not (ItemLocationKind.Carried or ItemLocationKind.Contained)
				|| !owners.TryGetValue(row.Identity.InstanceId, out var owner))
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
}
