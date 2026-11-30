using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>Restores a saved prosthesis on one limb, including the native overlay.</summary>
internal static class NativeProstheticState
{
	private static readonly AccessTools.FieldRef<Limb, Material> LimbMaterial =
		AccessTools.FieldRefAccess<Limb, Material>("mat");

	internal static void Apply(Limb limb, CharacterLimbMsg data)
	{
		var previous = limb.prostheticInfo;
		if (!previous.hasProsthetic && !data.HasProsthetic)
		{
			return;
		}

		// AttachProsthetic also writes the connected limbs and counts an installation.
		// A snapshot already names the exact state of each limb.
		var restored = data.HasProsthetic ? Read(data) : default;
		limb.prostheticInfo = restored;
		if (previous.hasProsthetic == restored.hasProsthetic && previous.appearancePath == restored.appearancePath)
		{
			return;
		}

		var material = LimbMaterial(limb);
		if (material == null) // Unity object — ==
		{
			return;
		}

		var overlay = string.IsNullOrEmpty(restored.appearancePath) ? null : Resources.Load<Sprite>(restored.appearancePath);
		if (overlay != null) // Unity object — !=
		{
			material.SetTexture("_OverlayTex", overlay.texture);
		}
		material.SetFloat("_OverlayVis", overlay != null ? 1f : 0f);
	}

	private static Limb.ProstheticInfo Read(CharacterLimbMsg data)
	{
		// Built-in fitting values from Item.cs:827-832, :892-897 and :7910-7915.
		// Older character archives carried the identity and colour only.
		var (drop, overlay, holes) = data.ProstheticItemId switch
		{
			"peglimb" => ("woodscraps", "Sprites/peglimboverlay", 10),
			"steelprosthesis" => ("scrapmetal", "Sprites/steelprosthesisoverlay", 15),
			"peo" => ("titaniumsheet", "Sprites/peooverlay", 20),
			_ => (string.Empty, string.Empty, 0),
		};
		return new Limb.ProstheticInfo
		{
			hasProsthetic = true,
			itemId = data.ProstheticItemId ?? string.Empty,
			forceChange = data.ProstheticForceChange,
			armorChange = data.ProstheticArmorChange,
			r = data.ProstheticR,
			g = data.ProstheticG,
			b = data.ProstheticB,
			destroyItem = data.ProstheticDestroyItem ?? drop,
			appearancePath = data.ProstheticAppearancePath ?? overlay,
			maxHoles = data.ProstheticMaxHoles ?? holes,
		};
	}
}
