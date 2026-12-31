using System.Linq;
using System.Text.Json;
using CasualtiesUnknownOnline.AcceptanceSuite;
using CasualtiesUnknownOnline.AcceptanceSuite.Cases;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Tooling.NormativeGates;

public sealed class DenseMovementTests
{
	private static DenseMovementBaseline Pile() => new("host", "guest",
		Enumerable.Range(1, 57).ToDictionary(i => i.ToString(), _ => "bandage"));

	[Theory]
	[InlineData(4096, 0, 0, 13, true)]
	[InlineData(0, 0, 0, 13, false)]
	[InlineData(4096, 1, 0, 13, false)]
	[InlineData(4096, 0, 1, 13, false)]
	[InlineData(4096, 0, 0, 12, false)]
	[InlineData(4096, 0, 0, 14, false)]
	public void EveryRefreshMustPublishTheCompletedChunkExactlyOnce(int cells, int errors, int wrongOrder, int callbacks, bool valid)
	{
		var result = JsonSerializer.SerializeToElement(new { cells, errors, wrongOrder, callbacks, attempts = 12, elapsedMs = 0.8 });
		if (valid)
		{
			DenseMovementBaseline.CheckChunk(result);
			return;
		}

		Assert.Throws<AssertionException>(() => DenseMovementBaseline.CheckChunk(result));
	}

	[Fact]
	public void APartialSpawnBatchCannotStartTheSaveOrTheMovementSample()
	{
		var kinds = Enumerable.Range(1, 57).Select(i => "kind" + i).ToArray();
		var host = kinds.ToDictionary(kind => kind[4..]);
		var partial = Reading(52);
		Assert.False(DenseMovementBaseline.SeedReady(partial, kinds));
		Assert.False(DenseMovementBaseline.MatchesPile(partial, host, allowExtra: false));
		Assert.False(DenseMovementBaseline.MatchesPile(partial, host, allowExtra: true));
		Assert.False(DenseMovementBaseline.SeedReady(Reading(57, replace: true), kinds));
		Assert.False(DenseMovementBaseline.MatchesPile(Reading(57, replace: true), host, allowExtra: false));
		Assert.False(DenseMovementBaseline.MatchesPile(Reading(57, unbound: 1), host, allowExtra: false));
		Assert.True(DenseMovementBaseline.SeedReady(Reading(57), kinds));
		Assert.True(DenseMovementBaseline.MatchesPile(Reading(57), host, allowExtra: false));
		Assert.True(DenseMovementBaseline.MatchesPile(Reading(58), host, allowExtra: true));
		Assert.False(DenseMovementBaseline.MatchesPile(Reading(58), host, allowExtra: false));

		static JsonElement Reading(int count, bool replace = false, int unbound = 0) =>
			JsonSerializer.SerializeToElement(new
			{
				unbound,
				rows = Enumerable.Range(1, count).Select(i => new { id = i.ToString(), kind = "kind" + (replace && i == count ? 1 : i) })
			});
	}

	[Fact]
	public void SamePileCanGainAnotherLooseItemButCannotLoseOrReplaceASavedOne()
	{
		var saved = Pile();
		var current = Pile();
		current.Items.Add("58", "wood");
		saved.CheckRestored(current);
		current.Items.Remove("1");
		Assert.Throws<AssertionException>(() => saved.CheckRestored(current));
		current.Items.Add("1", "wood");
		Assert.Throws<AssertionException>(() => saved.CheckRestored(current));
	}

	[Fact]
	public void SameItemsUnderNewPlayersDoNotProveAColdContinue()
	{
		var saved = Pile();
		Assert.Throws<AssertionException>(() => saved.CheckRestored(saved with { Guest = "replacement" }));
		Assert.Throws<AssertionException>(() => saved.CheckRestored(saved with { Host = "replacement" }));
		Assert.Throws<AssertionException>(() => (saved with { Items = [] }).CheckRestored(saved));
	}

	[Theory]
	[InlineData("1", "1")]
	[InlineData("1", "0")]
	[InlineData("1", "")]
	public void SameDefinitionCannotHideDuplicateOrMissingIds(string first, string second)
	{
		var reading = JsonSerializer.SerializeToElement(new
		{
			rows = new[] { new { id = first, kind = "bandage" }, new { id = second, kind = "bandage" } }
		});
		Assert.Throws<AssertionException>(() => DenseMovementBaseline.LooseItems(reading));
	}

	[Theory]
	[InlineData("", "", false, false)]
	[InlineData("host", "", false, false)]
	[InlineData("guest", "", true, false)]
	[InlineData("guest", "bandage", false, false)]
	[InlineData("", "wood", false, false)]
	[InlineData("", "bandage", false, true)]
	public void CustodyAndSceneMustAgreeOnPickupAndRelease(string owner, string kind, bool held, bool dropped)
	{
		var reading = JsonSerializer.SerializeToElement(new
		{
			rows = new[] { new { id = "1", kind } }.Where(row => row.kind.Length > 0),
			carried = new[] { new { id = "1", owner } }.Where(row => row.owner.Length > 0)
		});
		Assert.Equal(held, Pile().InGuestHands(reading, "1"));
		Assert.Equal(dropped, Pile().Released(reading, "1"));
	}

	[Fact]
	public void ConsecutiveStallsSurviveTheTimingSummaryAndTheBoundaryIsInclusive()
	{
		Assert.Equal(12, DenseMovementBaseline.CheckSample(Sample(), guest: true));
	}

	[Theory]
	[InlineData("pass")]
	[InlineData("return")]
	public void GuestMustSeeThePileInBothDirectionsEvenIfTheStationaryHostCannot(string hidden)
	{
		var sample = Sample(hidden);
		Assert.Throws<AssertionException>(() => DenseMovementBaseline.CheckSample(sample, guest: true));
		DenseMovementBaseline.CheckSample(Sample(hidden, guest: false), guest: false);
	}

	[Theory]
	[InlineData(true, 0, 0)]
	[InlineData(true, 2, 0)]
	[InlineData(true, 1, 1)]
	[InlineData(false, 1, 0)]
	public void OnlyTheFirstGuestDescentShouldCarveTheCavity(bool guest, int first, int second)
	{
		Assert.Throws<AssertionException>(() => DenseMovementBaseline.CheckSample(
			Sample(guest: guest, first: first, second: second), guest));
	}

	[Fact]
	public void BothTheRemovedCellsAndTheSurroundingRingMustMatch()
	{
		var terrain = JsonSerializer.SerializeToElement(new { solid = 109, ring = 60 });
		Assert.True(DenseMovementBaseline.MatchesCavity(terrain, cleared: false));
		Assert.False(DenseMovementBaseline.MatchesCavity(terrain, cleared: true));
		Assert.False(DenseMovementBaseline.MatchesCavity(JsonSerializer.SerializeToElement(new { solid = 108, ring = 60 }), cleared: false));
		Assert.False(DenseMovementBaseline.MatchesCavity(JsonSerializer.SerializeToElement(new { solid = 0, ring = 59 }), cleared: true));
		Assert.False(DenseMovementBaseline.MatchesCavity(JsonSerializer.SerializeToElement(new { solid = 1, ring = 60 }), cleared: true));
		Assert.True(DenseMovementBaseline.MatchesCavity(JsonSerializer.SerializeToElement(new { solid = 0, ring = 60 }), cleared: true));
	}

	[Fact]
	public void MissingPeakOrIncompleteRouteCannotPass()
	{
		Assert.Throws<AssertionException>(() => DenseMovementBaseline.CheckSample(Sample(max: 150_000), guest: true));
		Assert.Throws<AssertionException>(() => DenseMovementBaseline.CheckSample(Sample(count: 4), guest: true));
	}

	private static JsonElement Sample(string hidden = "", int max = 120_000, int count = 6,
		bool guest = true, int? first = null, int second = 0) =>
		JsonSerializer.SerializeToElement(new
		{
			finished = true,
			result = new[] { "idle", "approach", "pass", "return", "away", "repeat" }.Take(count).Select(phase => new
			{
				phase,
				frames = 3,
				carves = phase == "away" ? first ?? (guest ? 1 : 0) : phase == "repeat" ? second : 0,
				shown = phase == hidden ? 0 : 57,
				max,
				events = new int[][] { [0, 99_999], [1, 100_000], [2, 120_000] }
			})
		});
}
