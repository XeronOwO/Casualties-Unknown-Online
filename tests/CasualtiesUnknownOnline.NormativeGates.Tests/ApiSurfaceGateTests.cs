using System;
using System.IO;
using System.Linq;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Tooling.NormativeGates;

/// <summary>
/// Gate + contract tests for the Mod API public-surface baseline
/// (<c>docs/contracts/abstractions-api-baseline.txt</c>). The first test re-derives the
/// Abstractions public surface from the project's source and compares it with the
/// recorded one; the rest pin the comparison's own contract with synthetic
/// sources, so the gate cannot pass by finding nothing.
/// </summary>
public class ApiSurfaceGateTests
{
	[Fact]
	public void AbstractionsPublicSurface_MatchesTheReviewedBaseline()
	{
		var scan = ApiSurfaceGate.ScanTree();
		if (File.Exists(RepositoryPaths.File(ApiSurfaceGate.BaselinePath))
			&& ApiSurfaceGate.Matches(scan, RepositoryPaths.ReadText(ApiSurfaceGate.BaselinePath)))
		{
			return;
		}

		ApiSurfaceGate.EmitForReview(scan);
		if (scan.Findings.Count > 0)
		{
			Assert.Fail($"Cannot verify the public API: {scan.Findings[0].Detail}");
		}

		Assert.Fail($"Review the current API snapshot at {ApiSurfaceGate.EmittedBaselinePath} and replace {ApiSurfaceGate.BaselinePath}.");
	}

	[Fact]
	public void TheBaselineAndTheScan_MeetTheCensusFloor()
	{
		var scan = ApiSurfaceGate.ScanTree();
		var baseline = RepositoryPaths.ReadText(ApiSurfaceGate.BaselinePath).Split('\n');
		var baselineTypes = baseline.Count(line => line.StartsWith("type|", StringComparison.Ordinal));
		var baselineMembers = baseline.Count(line => line.StartsWith("member|", StringComparison.Ordinal));
		var surfaceTypes = scan.Entries.Count(entry => entry.Key.StartsWith("type|", StringComparison.Ordinal));

		Assert.True(scan.FileCount >= ApiSurfaceGate.SourceFileFloor, "Too few Abstractions source files.");
		Assert.True(scan.Entries.Count >= ApiSurfaceGate.EntryCensusFloor, "Too few public API entries.");
		Assert.True(surfaceTypes >= ApiSurfaceGate.TypeCensusFloor, "Too few public API types.");
		Assert.True(baselineMembers + baselineTypes >= ApiSurfaceGate.EntryCensusFloor, "Too few snapshot entries.");
		Assert.True(baselineTypes >= ApiSurfaceGate.TypeCensusFloor, "Too few snapshot types.");
	}

	[Fact]
	public void TheMatcher_RequiresExactlyTheCurrentMembers()
	{
		var contract = Scan(SourceWithoutExtraMember);
		var extended = Scan(SourceWithExtraMember);
		var snapshot = ApiSurfaceGate.BaselineTextFor(contract.Entries);
		var extendedSnapshot = ApiSurfaceGate.BaselineTextFor(extended.Entries);

		Assert.False(ApiSurfaceGate.Matches(extended, snapshot));
		Assert.False(ApiSurfaceGate.Matches(contract, extendedSnapshot));
		Assert.True(ApiSurfaceGate.Matches(contract, snapshot));
		Assert.DoesNotContain("Extra(", snapshot, StringComparison.Ordinal);
		Assert.Contains("member|Stable|Sample.IContract.Extra(int attempts)|method", extendedSnapshot, StringComparison.Ordinal);
	}

	[Fact]
	public void TheMatcher_AcceptsOnlyTheCanonicalSnapshotAcrossLineEndings()
	{
		var scan = Scan(SourceWithoutExtraMember);
		var snapshot = ApiSurfaceGate.BaselineTextFor(scan.Entries);

		Assert.True(ApiSurfaceGate.Matches(scan, snapshot.ReplaceLineEndings("\n")));
		Assert.True(ApiSurfaceGate.Matches(scan, snapshot.ReplaceLineEndings("\r\n")));
		Assert.False(ApiSurfaceGate.Matches(scan, snapshot + scan.Entries[0].Line + Environment.NewLine));
		Assert.False(ApiSurfaceGate.Matches(scan, snapshot + "type|Sample.IContract|interface|-" + Environment.NewLine));
		Assert.False(ApiSurfaceGate.Matches(scan, snapshot + "# historical note" + Environment.NewLine));
	}

	[Fact]
	public void TheMatcher_RejectsConflictingDeclarationsEvenIfTheSnapshotMatches()
	{
		var scan = ApiSurfaceGate.ExtractFromSources([("a.cs", SourceWithStableMarker), ("b.cs", SourceWithAdvancedMarker)]);

		Assert.Contains(scan.Findings, finding => finding.Kind == "DUPLICATE");
		Assert.False(ApiSurfaceGate.Matches(scan, ApiSurfaceGate.BaselineTextFor(scan.Entries)));
	}

	[Fact]
	public void TheMatcher_RejectsAnIncorrectStabilityLevel() =>
		Assert.False(MatchesBaselineOf(SourceWithStableMarker, SourceWithAdvancedMarker));

	[Fact]
	public void TheMatcher_IgnoresHowAReferenceIsSpelled() =>
		Assert.True(MatchesBaselineOf(SourceWithQualifiedReferences, SourceWithUsingDirective));

	[Fact]
	public void TheMatcher_SeesACSharp14ExtensionMember()
	{
		Assert.False(MatchesBaselineOf(SourceWithoutExtensionMember, SourceWithExtensionMember));
		Assert.Contains(Scan(SourceWithExtensionMember).Entries, entry => entry.Key.Contains("IsBlank(string text)", StringComparison.Ordinal));
	}

	[Fact]
	public void TheMatcher_FlagsAModifierOnlyChange()
	{
		Assert.False(MatchesBaselineOf(SourceWithStaticFactory, SourceWithInstanceFactory));
		Assert.False(MatchesBaselineOf(SourceWithPlainStruct, SourceWithReadonlyStruct));
	}

	[Fact]
	public void TheMatcher_AcceptsAPartialTypeSplitAcrossFiles()
	{
		var scan = ApiSurfaceGate.ExtractFromSources(
		[
			("a.cs", "namespace Sample;\n\npublic sealed partial class Split\n{\n\tpublic void A() { }\n}\n"),
			("b.cs", "namespace Sample;\n\npublic sealed partial class Split\n{\n\tpublic void B() { }\n}\n")
		]);

		Assert.Single(scan.Entries, entry => entry.Key == "type|Sample.Split");
		Assert.True(ApiSurfaceGate.Matches(scan, ApiSurfaceGate.BaselineTextFor(scan.Entries)));
	}

	[Fact]
	public void TheMatcher_SeesANestedTypeDeclaredInAnInterfaceWithoutAModifier()
	{
		Assert.False(MatchesBaselineOf(SourceWithBareInterface, SourceWithNestedInterfaceType));
		Assert.Contains(Scan(SourceWithNestedInterfaceType).Entries, entry => entry.Key == "type|Sample.IContract+Nested");
	}

	[Fact]
	public void TheMatcher_FlagsAStabilityArgumentItCannotResolve()
	{
		var scan = Scan(SourceWithUnresolvableMarker);

		Assert.Contains(scan.Findings, finding => finding.Kind == "MALFORMED");
		Assert.False(ApiSurfaceGate.Matches(scan, ApiSurfaceGate.BaselineTextFor(scan.Entries)));
	}

	private const string SourceWithoutExtraMember = """
		namespace Sample;

		public interface IContract
		{
			bool TryTake(string id, int count);
		}
		""";

	private const string SourceWithExtraMember = """
		namespace Sample;

		public interface IContract
		{
			bool TryTake(string id, int count);

			void Extra(int attempts);
		}
		""";

	private const string SourceWithStableMarker = """
		using CasualtiesUnknownOnline.Abstractions;

		namespace Sample;

		[ApiStability(ApiStabilityLevel.Stable)]
		public interface IContract
		{
			bool TryTake(string id, int count);
		}
		""";

	private const string SourceWithAdvancedMarker = """
		using CasualtiesUnknownOnline.Abstractions;

		namespace Sample;

		[ApiStability(ApiStabilityLevel.Advanced)]
		public interface IContract
		{
			bool TryTake(string id, int count);
		}
		""";

	private const string SourceWithUnresolvableMarker = """
		using CasualtiesUnknownOnline.Abstractions;

		namespace Sample;

		[ApiStability((ApiStabilityLevel)7)]
		public interface IContract
		{
			void M();
		}
		""";

	private const string SourceWithQualifiedReferences = """
		namespace Sample;

		public interface IContract
		{
			System.Collections.Generic.IReadOnlyList<Sample.Entry> TryTake(System.String id, System.Int32 count);
		}

		public sealed class Entry
		{
		}
		""";

	private const string SourceWithUsingDirective = """
		using System.Collections.Generic;

		namespace Sample;

		public interface IContract
		{
			IReadOnlyList<Entry> TryTake(string id, int count);
		}

		public sealed class Entry
		{
		}
		""";

	private const string SourceWithoutExtensionMember = """
		namespace Sample;

		public static class Ext
		{
		}
		""";

	private const string SourceWithExtensionMember = """
		namespace Sample;

		public static class Ext
		{
			extension(string text)
			{
				public bool IsBlank() => text.Length == 0;
			}
		}
		""";

	private const string SourceWithStaticFactory = """
		namespace Sample;

		public sealed class Factory
		{
			public static Factory Create() => new Factory();
		}
		""";

	private const string SourceWithInstanceFactory = """
		namespace Sample;

		public sealed class Factory
		{
			public Factory Create() => new Factory();
		}
		""";

	private const string SourceWithPlainStruct = """
		namespace Sample;

		public struct Box
		{
			public int Value { get; }
		}
		""";

	private const string SourceWithReadonlyStruct = """
		namespace Sample;

		public readonly struct Box
		{
			public int Value { get; }
		}
		""";

	private const string SourceWithBareInterface = """
		namespace Sample;

		public interface IContract
		{
			void M();
		}
		""";

	private const string SourceWithNestedInterfaceType = """
		namespace Sample;

		public interface IContract
		{
			void M();

			sealed class Nested
			{
			}
		}
		""";

	private static ApiSurfaceScan Scan(string source) =>
		ApiSurfaceGate.ExtractFromSources([("sample.cs", source)]);

	private static bool MatchesBaselineOf(string baselineSource, string surfaceSource) =>
		ApiSurfaceGate.Matches(Scan(surfaceSource), ApiSurfaceGate.BaselineTextFor(Scan(baselineSource).Entries));
}
