using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>
/// The bounded character-data access used by the direct player-interaction
/// domain services. It owns no state: it is a thin projection over the session
/// membership and the character-data control surfaces, keeping the SteamId
/// local/remote branching in one place.
/// </summary>
internal sealed class PlayerCharacterAccess(ISessionControl session, ICharacterDataControl characters,
	IHostRules? rules = null, ItemKernelAuthority? kernel = null, IPlayerInteractionVisibility? visibility = null)
{
	private readonly ISessionControl _session = session;
	private readonly ICharacterDataControl _characters = characters;

	/// <summary>Only the named holder can supply an item. A displayed copy grants no access.</summary>
	internal bool CanUseSupply(ulong actor, ulong holder, ulong instanceId)
	{
		if (holder == actor && instanceId == 0)
		{
			return true;
		}

		if (instanceId == 0 || !IsInWorld(holder))
		{
			return false;
		}

		if (holder != actor)
		{
			var health = GetCharacterData(holder)?.Health;
			if (visibility?.HasLineOfSight(actor, holder) == false || rules is null
				|| !RemoteBackpackAccessPolicy.MayOperate(rules.RemoteBackpackAccess,
				health is not null, health?.Conscious ?? false, health?.Alive ?? false))
			{
				return false;
			}
		}

		if (kernel?.FindItem(instanceId) is { } item)
		{
			return ItemLocationChain.HolderOf(item, kernel.FindItem) == holder;
		}

		return GetCharacterData(holder) is { } data && CarriedItemUseTree.TryFind(data.Items, instanceId, out _);
	}

	public CharacterDataMsg? GetCharacterData(ulong steamId) =>
		steamId == _session.LocalSteamId
			? _characters.GetHostCharacterData()
			: _characters.GetSavedCharacter(steamId);

	/// <summary>The supply commit may have just changed the patient's own inventory.</summary>
	internal void SaveTreatment(ulong holder, ulong patient, CharacterDataMsg result)
	{
		if (holder == patient && GetCharacterData(patient) is { } current)
		{
			result.Items = current.Items;
		}

		SaveCharacterData(patient, result);
	}

	public void SaveCharacterData(ulong steamId, CharacterDataMsg data)
	{
		if (steamId == _session.LocalSteamId)
		{
			_characters.SaveHostCharacterData(data);
		}
		else
		{
			_characters.SaveCharacterData(steamId, data);
		}
	}

	public bool IsInWorld(ulong steamId) =>
		steamId == _session.LocalSteamId
			? _session.LocalInWorld
			: _session.TryGetMember(steamId, out var member) && member.InWorld;

	/// <summary>
	/// The first unoccupied backpack/hand slot in a character snapshot. SlotCount
	/// is carried by v26 snapshots; a 0 from an older peer falls back to the
	/// game's known minimum slot count (3) rather than refusing every transfer.
	/// </summary>
	public static int FirstEmptySlot(CharacterDataMsg data, bool handOnly = false)
	{
		var count = data.SlotCount > 0 ? data.SlotCount : 3;
		var occupied = data.Items.Where(i => i.SlotIndex >= 0).Select(i => i.SlotIndex).ToHashSet();
		for (var slot = 0; slot < count; slot++)
		{
			if (!occupied.Contains(slot) && (!handOnly || data.HandSlots.Contains(slot)))
			{
				return slot;
			}
		}

		return -1;
	}

	/// <summary>The deep copy lives in <see cref="CharacterDataClone"/> — the one field list every writer and consumer of a snapshot shares. Kept as a delegate here so the interaction services' call sites do not move.</summary>
	public static CharacterDataMsg CloneCharacter(CharacterDataMsg source) => CharacterDataClone.Of(source);

	public static CharacterItemMsg CloneItem(CharacterItemMsg item) => CharacterDataClone.Item(item);

	public static CharacterLimbMsg CloneLimb(CharacterLimbMsg limb) => CharacterDataClone.Limb(limb);
}
