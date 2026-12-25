using System;
using CasualtiesUnknownOnline.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Content;

/// <summary>
/// The canonical content-id vocabulary: grammar, normalisation, equality and
/// ordering. Every console resource suggestion and every namespaced mod content
/// id flows through this type, so the malformed cases are locked here.
/// </summary>
public class ContentIdTests
{
	[Theory]
	[InlineData("casualties_unknown:fentanyl", "casualties_unknown", "fentanyl")]
	[InlineData("CASUALTIES_UNKNOWN:Fentanyl", "casualties_unknown", "fentanyl")]
	[InlineData("  casualties_unknown:bandage  ", "casualties_unknown", "bandage")]
	[InlineData("mymod:wooden.sword", "mymod", "wooden.sword")]
	[InlineData("casualties_unknown:9mm", "casualties_unknown", "9mm")]
	[InlineData("a1_b2:a-b_c.9", "a1_b2", "a-b_c.9")]
	public void TryParse_AcceptsAndNormalisesCase(string text, string expectedNamespace, string expectedPath)
	{
		Assert.True(ContentId.TryParse(text, out var id));

		Assert.Equal(expectedNamespace, id.Namespace);
		Assert.Equal(expectedPath, id.Path);
		Assert.Equal($"{expectedNamespace}:{expectedPath}", id.ToString());
	}

	[Theory]
	[InlineData("")]
	[InlineData("   ")]
	[InlineData("casualties_unknown")]
	[InlineData(":x")]
	[InlineData("casualties_unknown:")]
	[InlineData("casualties_unknown:a:b")]
	[InlineData("CASUALTIES_UNKNOWN Fentanyl")]
	[InlineData("casualties_unknown :a")]
	[InlineData("casualties_unknown: fen")]
	[InlineData("casualties_unknown:fen tanyl")]
	[InlineData("casualties_unknown:fen/tanyl")]
	[InlineData("casualties_unknown:芬太尼")]
	[InlineData("9cu:x")]
	[InlineData("_cu:x")]
	[InlineData("casualties_unknown:fen:tanyl")]
	public void TryParse_RejectsMalformedInput(string text)
	{
		Assert.False(ContentId.TryParse(text, out var id));
		Assert.Equal(default, id);
	}

	[Fact]
	public void OnlyTheFullGameNamespaceIsReserved()
	{
		Assert.Equal("casualties_unknown", ContentId.BuiltInNamespace);
		Assert.True(ContentId.Parse("CASUALTIES_UNKNOWN:Glass").IsBuiltIn);
		Assert.False(ContentId.Parse("cu:glass").IsBuiltIn);
	}

	[Fact]
	public void NamespaceLengthCap_IsExact()
	{
		var maxNamespace = new string('a', ContentId.MaxNamespaceLength);
		var overNamespace = new string('a', ContentId.MaxNamespaceLength + 1);

		Assert.True(ContentId.TryParse($"{maxNamespace}:x", out _));
		Assert.False(ContentId.TryParse($"{overNamespace}:x", out _));
	}

	[Fact]
	public void PathLengthCap_IsExact()
	{
		var maxPath = new string('a', ContentId.MaxPathLength);
		var overPath = new string('a', ContentId.MaxPathLength + 1);

		Assert.True(ContentId.TryParse($"casualties_unknown:{maxPath}", out _));
		Assert.False(ContentId.TryParse($"casualties_unknown:{overPath}", out _));
		Assert.Equal(ContentId.MaxLength, ContentId.MaxNamespaceLength + 1 + ContentId.MaxPathLength);
	}

	[Fact]
	public void TryCreate_NormalisesCaseAndRefusesInvalidParts()
	{
		Assert.True(ContentId.TryCreate("MyMod", "Sword", out var id));
		Assert.Equal("mymod:sword", id.ToString());

		Assert.False(ContentId.TryCreate(null, "sword", out _));
		Assert.False(ContentId.TryCreate("mymod", null, out _));
		Assert.False(ContentId.TryCreate("", "sword", out _));
		Assert.False(ContentId.TryCreate("mymod", "", out _));
		Assert.False(ContentId.TryCreate("my mod", "sword", out _));
		Assert.False(ContentId.TryCreate(" casualties_unknown", "sword", out _));
		Assert.False(ContentId.TryCreate("mymod", " sword", out _));
		Assert.False(ContentId.TryCreate("mymod", "sword:x", out _));
	}

	[Fact]
	public void DefaultId_IsSafeToHashAndFormat()
	{
		var id = default(ContentId);

		Assert.Equal(string.Empty, id.ToString());
		Assert.Equal(0, id.GetHashCode());
		Assert.False(id.IsBuiltIn);
		Assert.NotEqual(id, ContentId.Parse("casualties_unknown:player"));
	}

	[Fact]
	public void IsValidPath_IsStrictLowercaseSoRegisteredIdsAreAlreadyCanonical()
	{
		Assert.True(ContentId.IsValidPath("wooden.sword"));
		Assert.True(ContentId.IsValidPath("a-b_c.9"));
		Assert.True(ContentId.IsValidPath("9mm"));

		Assert.False(ContentId.IsValidPath("Wooden.Sword"));
		Assert.False(ContentId.IsValidPath("bad id"));
		Assert.False(ContentId.IsValidPath("ns:path"));
		Assert.False(ContentId.IsValidPath(""));
		Assert.False(ContentId.IsValidPath(null));
	}

	[Fact]
	public void IsValidNamespace_IsStrictLowercase()
	{
		Assert.True(ContentId.IsValidNamespace("casualties_unknown"));
		Assert.True(ContentId.IsValidNamespace("my_mod2"));

		Assert.False(ContentId.IsValidNamespace("Casualties_Unknown"));
		Assert.False(ContentId.IsValidNamespace("9mod"));
		Assert.False(ContentId.IsValidNamespace("mod!"));
		Assert.False(ContentId.IsValidNamespace(""));
		Assert.False(ContentId.IsValidNamespace(null));
	}

	[Fact]
	public void Equality_IsValueBased()
	{
		ContentId.TryParse("casualties_unknown:fentanyl", out var first);
		ContentId.TryParse("CASUALTIES_UNKNOWN:FENTANYL", out var second);
		ContentId.TryParse("casualties_unknown:bandage", out var other);

		Assert.True(first == second);
		Assert.False(first != second);
		Assert.Equal(first.GetHashCode(), second.GetHashCode());
		Assert.True(first.Equals((object)second));
		Assert.False(first == other);
		Assert.True(other.CompareTo(first) < 0);
		Assert.True(first.CompareTo(other) > 0);
		Assert.True(first.IsBuiltIn);
		Assert.False(other == default);
	}

	[Fact]
	public void Parse_ReturnsCanonicalIdOrThrows()
	{
		Assert.Equal("casualties_unknown:fentanyl", ContentId.Parse("CASUALTIES_UNKNOWN:Fentanyl").ToString());
		Assert.Throws<FormatException>(() => ContentId.Parse("not-an-id"));
	}
}
