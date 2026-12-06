using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>Projects a successful native fit onto the patient's stored anatomy. The caller must first
/// authorize the exact carried item and commit its consumption; an ordinary limb report cannot call this.</summary>
internal static class ProstheticFittingResult
{
	internal static CharacterDataMsg? Merge(CharacterDataMsg current, int chartIndex, string itemId, IReadOnlyList<CharacterLimbMsg> result)
	{
		if (current.Health is not { Alive: true } || chartIndex is not (1 or 2) || current.Limbs.Count != 15
			|| current.Limbs.Where((limb, index) => limb.Index != index).Any() || current.Limbs[chartIndex].Dismembered
			|| Values(itemId) is not { } values)
		{
			return null;
		}

		// The item uses the first missing limb connected to the selected torso row. Retail's
		// torso slots connect to the upper segments, not the forearms, hands or lower legs.
		var root = -1;
		foreach (var neighbour in current.Limbs[chartIndex].ConnectedLimbIndices)
		{
			if (neighbour < 0 || neighbour >= current.Limbs.Count)
			{
				return null;
			}

			if (current.Limbs[neighbour].Dismembered)
			{
				root = neighbour;
				break;
			}
		}

		if ((chartIndex == 1 ? root is not (3 or 6) : root is not (9 or 12)) || result.Count != 3)
		{
			return null;
		}

		var affected = new HashSet<int>();
		ProstheticRemovalResult.CollectSevered(current.Limbs, root, affected);
		if (!affected.SetEquals([root, root + 1, root + 2]))
		{
			return null;
		}

		foreach (var row in result)
		{
			if (!affected.Remove(row.Index) || !current.Limbs[row.Index].Dismembered || row.Dismembered || !row.HasProsthetic
				|| row.ProstheticItemId != itemId || row.SkinHealth != 100f || row.MuscleHealth != 100f || row.BleedAmount != 0f
				|| row.Pain != 0f || row.InfectionAmount != 0f || row.Infected || row.Shrapnel != 0
				|| row.BoneHealTimer != 0f || row.DislocationTimer != 0f)
			{
				return null;
			}
		}

		var next = CharacterDataClone.Of(current);
		foreach (var row in result)
		{
			var limb = next.Limbs[row.Index];
			limb.Dismembered = false;
			limb.MuscleHealth = 100f;
			limb.SkinHealth = 100f;
			limb.BoneHealTimer = 0f;
			limb.DislocationTimer = 0f;
			limb.InfectionAmount = 0f;
			limb.BleedAmount = 0f;
			limb.Pain = 0f;
			limb.Shrapnel = 0;
			limb.Infected = false;
			limb.HasProsthetic = true;
			limb.ProstheticItemId = itemId;
			limb.ProstheticForceChange = values.Force;
			limb.ProstheticArmorChange = values.Armor;
			limb.ProstheticDestroyItem = values.Scrap;
			limb.ProstheticAppearancePath = values.Overlay;
			limb.ProstheticMaxHoles = values.Holes;
			limb.ProstheticR = values.R;
			limb.ProstheticG = values.G;
			limb.ProstheticB = values.B;
		}

		return next;
	}

	// Stock definition data (retail Item's limb-use delegates and PegLimbInfo). A receipt's
	// visual assets, scrap type and armour are never a source of authority for the host.
	private static (float Force, float Armor, string Scrap, string Overlay, int Holes, float R, float G, float B)? Values(string id) => id switch
	{
		"peglimb" => (-0.55f, -0.1f, "woodscraps", "Sprites/peglimboverlay", 10, 0.412f, 0.231f, 0.174f),
		"steelprosthesis" => (0f, 0.2f, "scrapmetal", "Sprites/steelprosthesisoverlay", 15, 0.5f, 0.5f, 0.5f),
		"peo" => (0.25f, 0.6f, "titaniumsheet", "Sprites/peooverlay", 20, 0.361f, 0.729f, 0.729f),
		_ => null,
	};
}
