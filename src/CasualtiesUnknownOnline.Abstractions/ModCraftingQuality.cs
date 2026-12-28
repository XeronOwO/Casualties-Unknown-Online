namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>
/// One crafting-quality label carried by a mod content definition: the
/// crafting-quality id and the amount it provides. The label surface is shared
/// by items and liquids — the vanilla <c>CraftingQuality</c> is the same type on
/// both — so the CUO API has one DTO for it rather than two identical ones.
///
/// <para>
/// Use canonical content addresses on both the provider and the ingredient,
/// for example <c>casualties_unknown:rippable</c> or <c>mymod:material</c>.
/// Only the adapter translates a built-in address into a native label.
/// </para>
/// </summary>
public sealed class ModCraftingQuality : IModCraftingQuality
{
	/// <summary>The crafting-quality id.</summary>
	public string Id { get; set; } = "";

	/// <summary>The quality amount.</summary>
	public float Amount { get; set; } = 1f;
}
