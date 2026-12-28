using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Mods;

namespace CasualtiesUnknownOnline.GameAdapter.Content;

/// <summary>
/// Use the same canonical addresses on providers and consumers. Only the game
/// table uses a bare token for a built-in quality. Custom labels stay qualified.
///
/// <para>
/// A declaration carries its AMOUNT as well as its id, because the matcher asks
/// <c>q.amount &gt;= target.amount</c>: an item declaring <c>cutting 1</c> cannot
/// satisfy a recipe asking for <c>cutting 4</c>, so a check that only asked
/// "does anybody carry this label" would inject that recipe anyway. Membership in
/// the VANILLA vocabulary is deliberately not decided here — a mod binds before
/// the item table need not exist — so this is a shape-and-amount record, and the
/// recipe provider is where a label that resolves to nothing is caught.
/// </para>
/// </summary>
internal static class CraftingQualityDeclarations
{
	/// <summary>
	/// True when every label is one the game could match. False names the
	/// offending label so the caller can report it; a null entry is refused with
	/// an empty id, because a mod can put a null entry in the list and the
	/// injection path would otherwise dereference it.
	/// </summary>
	internal static bool IsValid(List<IModCraftingQuality> qualities, out string rejectedId)
	{
		foreach (var quality in qualities)
		{
			if (quality is not null && ModContentPolicy.TryReference(quality.Id, out _))
			{
				continue;
			}

			rejectedId = quality?.Id ?? string.Empty;
			return false;
		}

		rejectedId = string.Empty;
		return true;
	}

	/// <summary>
	/// The game-side qualities of a definition, ready for its item or liquid entry.
	/// A non-positive declared amount becomes <c>1</c> — the rule the liquid
	/// provider applied before this type existed, kept because the matcher needs a
	/// reachable amount and the recipe side normalises its own requirement to at
	/// least 1.
	/// </summary>
	internal static List<CraftingQuality> ToGameQualities(List<IModCraftingQuality> qualities) =>
		[.. qualities.Select(quality => new CraftingQuality(GameLabel(quality.Id), ReachableAmount(quality.Amount)))];

	/// <summary>
	/// The amount a declaration and a recipe requirement normalise to: the
	/// matcher compares the two directly, so both sides must apply one rule.
	/// </summary>
	internal static float ReachableAmount(float declared) => declared <= 0f ? 1f : declared;

	internal static string GameLabel(string id) =>
		ModContentPolicy.TryReference(id, out var address) && address.IsBuiltIn ? address.Path : id;
}
