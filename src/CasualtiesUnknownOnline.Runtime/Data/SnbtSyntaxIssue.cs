namespace CasualtiesUnknownOnline.Runtime.Data;

/// <summary>The reader's failure category, independent of the console's language.</summary>
internal enum SnbtSyntaxIssue
{
	None,
	Value,
	Key,
	DuplicateKey,
	Colon,
	CompoundSeparator,
	ListSeparator,
	Number,
	QuotedString,
	TypedArray,
	Operation,
	Depth,
	TrailingText,
}
