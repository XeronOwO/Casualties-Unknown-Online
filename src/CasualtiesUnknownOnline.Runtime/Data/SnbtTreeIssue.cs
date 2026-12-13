namespace CasualtiesUnknownOnline.Runtime.Data;

/// <summary>Structured path failures for the console; the public tree API still returns the English diagnostic.</summary>
internal abstract record SnbtTreeIssue(string Text)
{
	internal sealed record MissingKey(string Parent, string Key, string Keys, bool Setting)
		: SnbtTreeIssue($"{Name(Parent)} has no '{Key}' — it carries: {(Keys.Length == 0 ? "no key" : Keys)}"
			+ (Setting ? ". Set replaces a value; merge is how a compound gains a key" : ""));

	internal sealed record NeedsCompound(string Parent, string Key, SnbtValue Actual)
		: SnbtTreeIssue($"{Name(Parent)} is {Actual.Kind}, not a compound — '{Key}' needs a compound");

	internal sealed record NeedsList(string Parent, int Index, SnbtValue Actual)
		: SnbtTreeIssue($"{Name(Parent)} is {Actual.Kind}, not a list — '[{Index}]' needs a list");

	internal sealed record InvalidIndex(string Parent, int Count, int Index)
		: SnbtTreeIssue($"{Name(Parent)} has {Count} element(s), so [{Index}] is out of range");

	internal sealed record InvalidInsert(string Path, int Count, int Index)
		: SnbtTreeIssue($"{Name(Path)} has {Count} element(s), so index {Index} is out of range — insert takes 0..{Count}");

	internal sealed record MergeTarget(string Path, SnbtValue Actual)
		: SnbtTreeIssue($"{Name(Path)} is {Actual.Kind}, not a compound — merge needs a compound to merge into");

	internal sealed record InsertTarget(string Path, SnbtValue Actual)
		: SnbtTreeIssue($"{Name(Path)} is {Actual.Kind}, not a list — append, prepend and insert add to a list");

	internal sealed record RemoveRoot() : SnbtTreeIssue("the whole state cannot be removed — remove a key or a list element, e.g. <list>[0]");

	internal sealed record Unsupported() : SnbtTreeIssue("unsupported path segment");

	private static string Name(string path) => path.Length == 0 ? "the state" : $"'{path}'";
}
