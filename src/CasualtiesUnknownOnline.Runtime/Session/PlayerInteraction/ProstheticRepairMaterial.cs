using System;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>The built-in materials that open the 1.0.2 prosthesis repair minigame.</summary>
internal readonly record struct ProstheticRepairMaterial(string ProsthesisId, int PatchCount)
{
	// The Item.TryProsthesisRepair calls in Item.cs carry the two parameters.
	internal static ProstheticRepairMaterial For(string itemId) => itemId switch
	{
		"scrapmetal" or "scrapcube" => new("steelprosthesis", 16),
		"scrappanel" => new("steelprosthesis", 2),
		"scraptube" => new("steelprosthesis", 6),
		"woodscraps" or "woodcube" => new("peglimb", 10),
		"woodpanel" => new("peglimb", 1),
		"stick" => new("peglimb", 4),
		"titaniumslab" => new("peo", 50),
		"titaniumsheet" => new("peo", 10),
		"titaniumrod" => new("peo", 25),
		_ => default,
	};

	internal static bool CanRepair(CharacterLimbMsg limb, string? prosthesisId) =>
		!string.IsNullOrEmpty(prosthesisId) && limb.HasProsthetic && limb.ProstheticItemId == prosthesisId
		&& limb.ProstheticMaxHoles is > 0 && !limb.Dismembered && !limb.Dislocated;

	internal int AvailablePatches(float condition) =>
		float.IsNaN(condition) || condition < 0f ? 0 : (int)Math.Floor(Math.Min(1f, condition) * PatchCount);

	internal float SpendPatch(float condition)
	{
		var after = condition - (1f / PatchCount - 0.0015f);
		return after <= 0.02f ? 0f : after;
	}
}
