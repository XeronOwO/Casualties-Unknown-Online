namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>
/// Optional trade and wear flags. <c>secret</c> hides an
/// item from the game's random-item rolls and <c>untradeable</c> keeps traders from
/// buying it. Both are read together by <c>Item.GlobalItems.PickRandom</c>'s
/// exclusion loop (<c>Item.cs:7932</c>), so an item that declares either must reach
/// the vanilla <c>ItemInfo</c> field.
/// </summary>
/// <remarks>
/// A separate interface keeps these flags optional on
/// <see cref="IModItemDefinition"/>: the flags are optional, and an implementation
/// that does not carry them (a test double, a module's own record) keeps compiling
/// and reads as the default (false).
/// </remarks>
public interface IModItemFlags
{
	/// <summary>Whether the item is hidden from the game's random-item rolls.</summary>
	bool Secret { get; }

	/// <summary>Whether traders refuse the item.</summary>
	bool Untradeable { get; }

	/// <summary>Report lasting condition loss from custom actions that continue after ordinary item use returns.</summary>
	bool ReportsWear { get; }
}
