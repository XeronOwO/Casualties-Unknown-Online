namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>
/// One resource completion stage. A qualified query restricts candidates
/// to the specified namespace. Mod stages follow the built-in exact, prefix
/// and substring matches in registration order. Each stage decides whether
/// an entry matches. The menu controls the number of rows in view.
///
/// A mod registers a stage through <see cref="IModContext.ResourceCompletion"/>,
/// which scopes it to the registering mod and owns its lifetime. A stage runs on
/// the console's own completion path, so an exception it throws is isolated by
/// the catalog: the entry it was answering for counts as "no match" and the
/// other stages still run.
///
/// The pinyin completion stage is the first consumer (it completes a Chinese
/// display name by full pinyin, initials, or mixed input).
/// </summary>
[ApiStability(ApiStabilityLevel.Experimental)]
public interface IResourceLocationMatchStage
{
	/// <summary>
	/// True when <paramref name="entry"/> matches <paramref name="prefix"/> for
	/// this stage. The prefix is already trimmed and lower-cased by the catalog,
	/// and an empty prefix never reaches a stage (it takes the catalog's own
	/// "first entries" path).
	/// </summary>
	bool Matches(ResourceLocationEntry entry, string prefix);
}
