using System;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Content;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Content;

/// <summary>
/// The console's resource vocabulary catalog: it merges every source by
/// canonical id and owns the completion matching/ranking contract — the console
/// itself must never invent a suggestion text.
/// </summary>
public class ResourceLocationCatalogTests
{
	private static ResourceLocationCatalog CreateCatalog(params IResourceLocationSource[] sources) =>
		new(sources, [], new ModResourceCompletionStore(), NullLogger<ResourceLocationCatalog>.Instance);

	private static ResourceLocationCatalog CreateCatalogWithStages(
		IResourceLocationSource source, params IResourceLocationMatchStage[] stages) =>
		new([source], stages, new ModResourceCompletionStore(), NullLogger<ResourceLocationCatalog>.Instance);

	private static ResourceLocationEntry Entry(string id, string kind = ModContentKind.Item, string displayName = "") =>
		new(ContentId.Parse(id), kind, string.IsNullOrEmpty(displayName) ? id : displayName);

	private static StubResourceSource Source(params ResourceLocationEntry[] entries) => new(entries);

	[Fact]
	public void FragmentsMatchPathsAndLabelsWithoutCrossingANamespaceBoundary()
	{
		var catalog = CreateCatalog(Source(
			Entry("casualties_craft:chipjammer", displayName: "芯片干扰器"),
			Entry("base:jamjar", displayName: "Jar"),
			Entry("base:tool", displayName: "Field Jammer"),
			Entry("myjam_mod:knife", displayName: "Knife")));
		string[] Matches(string text) => [.. catalog.Suggest(text).Select(item => item.Id.ToString())];
		Assert.Equal(["base:jamjar", "casualties_craft:chipjammer", "base:tool"], Matches("JAM"));
		Assert.Equal(["casualties_craft:chipjammer"], Matches("casualties_craft:jam"));
		Assert.Equal(["casualties_craft:chipjammer"], Matches("干扰"));
		Assert.Equal(["base:jamjar", "base:tool"], Matches("base:jam"));
		Assert.Empty(Matches("craft:jam"));
	}

	[Fact]
	public void Entries_MergeSourcesAndDeduplicateByCanonicalId()
	{
		var catalog = CreateCatalog(
			Source(Entry("casualties_unknown:fentanyl", displayName: "芬太尼"), Entry("casualties_unknown:bandage", displayName: "绷带")),
			Source(Entry("casualties_unknown:fentanyl", displayName: "duplicate loser"), Entry("mymod:sword", displayName: "Wooden Sword")));

		var entries = catalog.Entries;

		Assert.Equal(3, entries.Count);
		Assert.Equal("芬太尼", entries.Single(e => e.Id.ToString() == "casualties_unknown:fentanyl").DisplayName);
		Assert.Equal(["casualties_unknown:bandage", "casualties_unknown:fentanyl", "mymod:sword"], entries.Select(e => e.Id.ToString()));
	}

	[Fact]
	public void Suggest_MatchesBarePathCanonicalPrefixAndDisplayName()
	{
		var catalog = CreateCatalog(Source(
			Entry("casualties_unknown:fentanyl", displayName: "芬太尼"),
			Entry("mymod:wooden.sword", displayName: "Wooden Sword")));

		Assert.Equal(["casualties_unknown:fentanyl"], catalog.Suggest("fen").Select(e => e.Id.ToString()));
		Assert.Equal(["casualties_unknown:fentanyl"], catalog.Suggest("casualties_unknown:fen").Select(e => e.Id.ToString()));
		Assert.Equal(["casualties_unknown:fentanyl"], catalog.Suggest("芬太").Select(e => e.Id.ToString()));
		Assert.Equal(["casualties_unknown:fentanyl"], catalog.Suggest("FEN").Select(e => e.Id.ToString()));
		Assert.Equal(["mymod:wooden.sword"], catalog.Suggest("wo").Select(e => e.Id.ToString()));
		Assert.Equal(["mymod:wooden.sword"], catalog.Suggest("wooden").Select(e => e.Id.ToString()));
		Assert.Equal(["mymod:wooden.sword"], catalog.Suggest("mymod:wo").Select(e => e.Id.ToString()));
		Assert.Equal(["mymod:wooden.sword"], catalog.Suggest("wooden sword").Select(e => e.Id.ToString()));
	}

	[Fact]
	public void Suggest_ReturnsCanonicalIdNeverTheInputAlias()
	{
		var catalog = CreateCatalog(Source(Entry("casualties_unknown:fentanyl", displayName: "芬太尼")));

		foreach (var prefix in new[] { "fen", "casualties_unknown:fen", "芬太", "FEN" })
		{
			var suggestion = Assert.Single(catalog.Suggest(prefix));
			Assert.Equal("casualties_unknown:fentanyl", suggestion.Id.ToString());
			Assert.NotEqual(prefix, suggestion.Id.ToString());
			Assert.Equal("芬太尼", suggestion.DisplayName);
		}
	}

	[Fact]
	public void Suggest_ExactCanonicalMatchRanksBeforePrefixAndNameMatches()
	{
		var catalog = CreateCatalog(Source(
			Entry("casualties_unknown:fen", displayName: "Fen Something"),
			Entry("casualties_unknown:fentanyl", displayName: "Fen"),
			Entry("casualties_unknown:bandage", displayName: "casualties_unknown:fen")));

		var suggestions = catalog.Suggest("casualties_unknown:fen").Select(e => e.Id.ToString()).ToList();

		Assert.Equal("casualties_unknown:fen", suggestions[0]);
		Assert.Contains("casualties_unknown:fentanyl", suggestions);
	}

	[Fact]
	public void Suggest_PathPrefixRanksBeforeDisplayNamePrefix()
	{
		var catalog = CreateCatalog(Source(
			Entry("casualties_unknown:bandage", displayName: "Unrelated"),
			Entry("casualties_unknown:aaa", displayName: "Bandage Box")));

		var suggestions = catalog.Suggest("ban").Select(e => e.Id.ToString()).ToList();

		Assert.Equal(["casualties_unknown:bandage", "casualties_unknown:aaa"], suggestions);
	}

	[Fact]
	public void Suggest_ListsEveryMatchInDeterministicOrder()
	{
		var entries = Enumerable.Range(0, 87)
			.Select(i => Entry($"casualties_unknown:item{i:D2}"))
			.ToArray();
		var catalog = CreateCatalog(Source(entries));

		Assert.Equal(entries.Length, catalog.Suggest("").Count);
		var first = catalog.Suggest("casualties_unknown:").Select(e => e.Id.ToString()).ToList();
		var second = catalog.Suggest("casualties_unknown:").Select(e => e.Id.ToString()).ToList();

		Assert.Equal(entries.Length, first.Count);
		Assert.Equal(first, second);
		Assert.Equal("casualties_unknown:item00", first[0]);
		Assert.Equal("casualties_unknown:item86", first[first.Count - 1]);
	}

	[Fact]
	public void Suggest_EmptyOrNullPrefix_ReturnsFirstEntriesInIdOrder()
	{
		var catalog = CreateCatalog(Source(Entry("casualties_unknown:bandage"), Entry("casualties_unknown:fentanyl")));

		Assert.Equal(["casualties_unknown:bandage", "casualties_unknown:fentanyl"], catalog.Suggest("").Select(e => e.Id.ToString()));
		Assert.Equal(["casualties_unknown:bandage", "casualties_unknown:fentanyl"], catalog.Suggest(null!).Select(e => e.Id.ToString()));
		Assert.Equal(["casualties_unknown:bandage", "casualties_unknown:fentanyl"], catalog.Suggest("   ").Select(e => e.Id.ToString()));
	}

	[Fact]
	public void Suggest_NoMatch_ReturnsEmpty()
	{
		var catalog = CreateCatalog(Source(Entry("casualties_unknown:bandage")));

		Assert.Empty(catalog.Suggest("zzz"));
		Assert.Empty(CreateCatalog().Suggest("casualties_unknown:"));
		Assert.Empty(CreateCatalog().Entries);
	}

	[Fact]
	public void Entries_SkipUninitialisedIdsFromSources()
	{
		var catalog = CreateCatalog(Source(
			new ResourceLocationEntry(default, ModContentKind.Item, "broken"),
			Entry("casualties_unknown:bandage")));

		var entry = Assert.Single(catalog.Entries);
		Assert.Equal("casualties_unknown:bandage", entry.Id.ToString());
		Assert.Single(catalog.Suggest("casualties_unknown:"));
	}

	[Theory]
	[InlineData("casualties_unknown:exact", "casualties_unknown:exact")]
	[InlineData("casualties_unknown:ex", "casualties_unknown:exact")]
	[InlineData("fenp", "casualties_unknown:fenpath")]
	[InlineData("芬太", "casualties_unknown:name")]
	public void Suggest_ExtraStageMatches_RankAfterEveryBuiltInRank(string query, string builtInId)
	{
		var catalog = CreateCatalogWithStages(
			Source(
				Entry("casualties_unknown:exact", displayName: "Unrelated"),
				Entry("casualties_unknown:fenpath", displayName: "Unrelated"),
				Entry("casualties_unknown:name", displayName: "芬太尼"),
				Entry("casualties_unknown:zzz", displayName: "Stage only")),
			new StubMatchStage((entry, _) => entry.Id.Path == "zzz"));

		var suggestions = catalog.Suggest(query).Select(e => e.Id.ToString()).ToList();

		Assert.Equal([builtInId, "casualties_unknown:zzz"], suggestions);
	}

	[Fact]
	public void Suggest_ExtraStages_RankInRegistrationOrder()
	{
		var catalog = CreateCatalogWithStages(
			Source(Entry("casualties_unknown:aaa", displayName: "None"), Entry("casualties_unknown:bbb", displayName: "None")),
			new StubMatchStage((entry, _) => entry.Id.Path == "bbb"),
			new StubMatchStage((entry, _) => entry.Id.Path == "aaa"));

		var suggestions = catalog.Suggest("zz").Select(e => e.Id.ToString()).ToList();

		Assert.Equal(["casualties_unknown:bbb", "casualties_unknown:aaa"], suggestions);
	}

	[Fact]
	public void Suggest_ExtraStageMatches_AreAllOrderedByIdWithinTheStage()
	{
		// The source order is deliberately the reverse of the id order: the
		// result must come back ordered by canonical id, not by source position.
		var entries = Enumerable.Range(0, 87)
			.Select(i => Entry($"casualties_unknown:item{i:D2}"))
			.Reverse()
			.ToArray();
		var catalog = CreateCatalogWithStages(Source(entries), new StubMatchStage((_, _) => true));

		var first = catalog.Suggest("zz").Select(e => e.Id.ToString()).ToList();
		var second = catalog.Suggest("zz").Select(e => e.Id.ToString()).ToList();

		Assert.Equal(entries.Length, first.Count);
		Assert.Equal(first, second);
		Assert.Equal("casualties_unknown:item00", first[0]);
		Assert.Equal("casualties_unknown:item86", first[first.Count - 1]);
	}

	[Fact]
	public void Suggest_BuiltInsPrecedeEveryExtraStageMatch()
	{
		var stageOnly = Enumerable.Range(0, 87)
			.Select(i => Entry($"casualties_unknown:aaa{i:D2}"))
			.ToArray();
		var builtIn = Enumerable.Range(0, 87)
			.Select(i => Entry($"casualties_unknown:item{i:D2}"))
			.ToArray();
		var catalog = CreateCatalogWithStages(Source([.. stageOnly, .. builtIn]), new StubMatchStage((_, _) => true));

		var suggestions = catalog.Suggest("casualties_unknown:item").Select(e => e.Id.ToString()).ToList();

		Assert.Equal(builtIn.Concat(stageOnly).Select(e => e.Id.ToString()), suggestions);
	}

	[Fact]
	public void Suggest_WithoutMatchStages_KeepsTheBuiltInResultsExactly()
	{
		var catalog = CreateCatalog(Source(Entry("casualties_unknown:fentanyl", displayName: "芬太尼")));

		Assert.Equal(["casualties_unknown:fentanyl"], catalog.Suggest("fen").Select(e => e.Id.ToString()));
		Assert.Equal(["casualties_unknown:fentanyl"], catalog.Suggest("芬太").Select(e => e.Id.ToString()));
		Assert.Empty(catalog.Suggest("ftn"));
	}

	[Fact]
	public void Suggest_EmptyPrefix_StillTakesTheFirstEntriesPath_AndNeverConsultsStages()
	{
		var consulted = false;
		var catalog = CreateCatalogWithStages(
			Source(Entry("casualties_unknown:aaa"), Entry("casualties_unknown:bbb")),
			new StubMatchStage((_, _) =>
			{
				consulted = true;
				return true;
			}));

		Assert.Equal(["casualties_unknown:aaa", "casualties_unknown:bbb"], catalog.Suggest("").Select(e => e.Id.ToString()));
		Assert.False(consulted, "an empty prefix takes the catalog's own first-entries path");
	}

	[Fact]
	public void Suggest_ThrowingFrameworkStage_CountsAsNoMatchAndTheLaterStageStillMatches()
	{
		var log = new RecordingLogger<ResourceLocationCatalog>();
		var catalog = new ResourceLocationCatalog(
			[Source(
				Entry("casualties_unknown:aaa", displayName: "None"),
				Entry("casualties_unknown:bbb", displayName: "None"),
				Entry("casualties_unknown:ccc", displayName: "None"))],
			[
				new StubMatchStage((entry, _) => entry.Id.Path == "bbb"
					? throw new InvalidOperationException("stage failure")
					: entry.Id.Path == "ccc"),
				new StubMatchStage((entry, _) => entry.Id.Path == "bbb")
			],
			new ModResourceCompletionStore(),
			log);

		// "bbb" is reachable only through the SECOND stage, so the throwing first
		// stage was treated as "no match" rather than aborting the entry, and
		// "ccc" — the throwing stage's own match — keeps the rank it earned.
		Assert.Equal(["casualties_unknown:ccc", "casualties_unknown:bbb"], catalog.Suggest("zz").Select(e => e.Id.ToString()));
		Assert.Contains(
			log.Entries,
			entry => entry.Level == LogLevel.Debug
				&& entry.Message.Contains("treated as no match", StringComparison.Ordinal));
		Assert.DoesNotContain(log.Entries, entry => entry.Level >= LogLevel.Warning);
	}

	[Fact]
	public void Suggest_StageThatRegistersDuringAQuery_SeesTheNextQueryNotTheRunningOne()
	{
		var modStages = new ModResourceCompletionStore();
		var added = false;
		var catalog = new ResourceLocationCatalog(
			[Source(Entry("casualties_unknown:aaa", displayName: "None"))],
			[
				new StubMatchStage((_, _) =>
				{
					if (!added)
					{
						added = true;
						modStages.Add(new StubMatchStage((entry, _) => entry.Id.Path == "aaa"));
					}

					return false;
				})
			],
			modStages,
			NullLogger<ResourceLocationCatalog>.Instance);

		// The running query ranks the table it started with — no match, and no
		// failure on the collection the stage just modified...
		Assert.Empty(catalog.Suggest("zz"));
		// ...and the next query consults the stage that was added.
		Assert.Equal(["casualties_unknown:aaa"], catalog.Suggest("zz").Select(e => e.Id.ToString()));
	}

	[Fact]
	public void Suggest_ThrowingModStage_CountsAsNoMatchAndTheLaterStagesStillRun()
	{
		var modStages = new ModResourceCompletionStore();
		var catalog = new ResourceLocationCatalog(
			[Source(
				Entry("casualties_unknown:aaa", displayName: "None"),
				Entry("casualties_unknown:bbb", displayName: "None"),
				Entry("casualties_unknown:ccc", displayName: "None"))],
			[new StubMatchStage((entry, _) => entry.Id.Path == "aaa")],
			modStages,
			NullLogger<ResourceLocationCatalog>.Instance);
		modStages.Add(new StubMatchStage((entry, _) => entry.Id.Path == "bbb"
			? throw new InvalidOperationException("mod stage failure")
			: entry.Id.Path == "ccc"));
		modStages.Add(new StubMatchStage((entry, _) => entry.Id.Path == "bbb"));

		// Rank order: the framework stage, then the two mod stages in
		// registration order. "bbb" is only reachable through the LAST stage,
		// which proves the throwing stage counted as no match instead of
		// aborting the query.
		Assert.Equal(["casualties_unknown:aaa", "casualties_unknown:ccc", "casualties_unknown:bbb"], catalog.Suggest("zz").Select(e => e.Id.ToString()));
	}
}
