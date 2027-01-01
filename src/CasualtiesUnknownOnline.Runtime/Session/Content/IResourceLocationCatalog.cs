using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesUnknownOnline.Runtime.Session.Content;

/// <summary>
/// The console's content-driven resource vocabulary. It merges every
/// <see cref="IResourceLocationSource"/> and answers completion queries by
/// canonical id, bare path, and display name. The console maps the returned
/// entries to <c>CommandSuggestion</c> rows; it owns no matching policy itself.
/// </summary>
public interface IResourceLocationCatalog
{
	/// <summary>Every merged entry, deduplicated by canonical id and ordered by id.</summary>
	IReadOnlyList<ResourceLocationEntry> Entries { get; }

	/// <summary>
	/// Return canonical IDs in the requested namespace. Exact and prefix
	/// matches precede path and display-name fragments, then registered
	/// stages in registration order. Ties use canonical ID order.
	/// </summary>
	IReadOnlyList<ResourceLocationEntry> Suggest(string prefix);
}
