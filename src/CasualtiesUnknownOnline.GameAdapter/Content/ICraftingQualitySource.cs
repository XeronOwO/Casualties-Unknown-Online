namespace CasualtiesUnknownOnline.GameAdapter.Content;

/// <summary>Supplies a crafting vocabulary and identifies the owner of a live game-table entry.</summary>
public interface ICraftingQualitySource
{
	string Kind { get; }

	/// <summary>True for an injected entry, including one whose mod declared no namespace.</summary>
	bool TryGetInjectedNamespace(string path, out string? contentNamespace);

	/// <summary>Whether this provider can supply a quality in its own item or liquid table.</summary>
	bool ProvidesQuality(string qualityId, float requiredAmount);
}
