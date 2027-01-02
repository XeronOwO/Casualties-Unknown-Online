using System.Collections.Generic;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.World;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

public sealed class WorldSeedTests
{
	[Theory]
	[InlineData("0", 0U, 2)]
	[InlineData(" 4294967295 ", uint.MaxValue, 2)]
	[InlineData("cuo1-1-000007", 7U, 1)]
	[InlineData("CUO1-0-132", 132U, 0)]
	public void ASharedCodeRestoresTheOriginalSeason(string input, uint value, byte season)
	{
		Assert.True(WorldSeed.TryParse(input, 2, out var parsed));
		var expected = new WorldSeed(value, season);
		Assert.Equal(expected, parsed);
		Assert.True(WorldSeed.TryParse(expected.ToString(), 1, out var pasted));
		Assert.Equal(expected, pasted);
	}

	[Theory]
	[InlineData("-1")]
	[InlineData("4,294")]
	[InlineData("4294967296")]
	[InlineData("CUO2-0-7")]
	[InlineData("CUO1-3-1")]
	[InlineData("CUO1-1-3-2")]
	[InlineData("CUO1-2-")]
	[InlineData("1.2")]
	public void InvalidInputNeverStartsASurpriseRandomWorld(string text)
	{
		Assert.False(WorldSeed.TryParse(text, 1, out _));
	}

	[Fact]
	public void OnlyAnEmptyFieldRequestsANewNumber()
	{
		Assert.True(WorldSeed.TryParse("  ", 0, out var automatic));
		Assert.Null(automatic);
		Assert.True(WorldSeed.TryParse("0", 0, out var zero));
		Assert.NotNull(zero);
	}

	[Theory]
	[InlineData(0U, 0, 0, 0U, -177991005)]
	[InlineData(42U, 0, 2, 3U, 88908442)]
	[InlineData(123456789U, 4, 0, 2U, -1956913190)]
	[InlineData(uint.MaxValue, 25, 11, 9U, -1151658878)]
	public void FixedStreamsDoNotDependOnTheSeasonOrTheOrderOfVisits(uint number, int cycle, byte depth, uint pass, int expected)
	{
		var seed = new WorldSeed(number, 0);
		Assert.Equal(expected, seed.Stream(cycle, depth, pass));
		Assert.NotEqual(expected, seed.Stream(cycle + 1, depth, pass));
		Assert.NotEqual(expected, seed.Stream(cycle, depth, pass + 1));
		Assert.Equal(expected, (seed with { Season = 2 }).Stream(cycle, depth, pass));
	}

	[Fact]
	public void DelayedRollsBelongToTheirPlacementAcrossReorderedCallbacks()
	{
		var seed = new WorldSeed(42, 0);
		var corpses = seed.Stream(0, 2, 10);
		var loot = WorldSeed.PlacementStream(corpses, -125, 37, 0);
		Assert.NotEqual(loot, WorldSeed.PlacementStream(corpses, -125, 37, 1));
		Assert.NotEqual(loot, WorldSeed.PlacementStream(corpses, 37, -125, 0));
		Assert.NotEqual(loot, WorldSeed.PlacementStream(seed.Stream(0, 2, 11), -125, 37, 0));
		Assert.Equal(loot, WorldSeed.PlacementStream(corpses, -125, 37, 0));
	}

	[Fact]
	public void MovingToTheNextLayerAndNextPassCannotCancelOut()
	{
		var streams = new HashSet<int>();
		var seed = new WorldSeed(42, 0);
		for (byte depth = 0; depth <= 11; depth++)
		{
			for (uint pass = 0; pass <= 9; pass++)
			{
				Assert.True(streams.Add(seed.Stream(0, depth, pass)));
			}
		}
	}

	[Theory]
	[InlineData(0, 0)]
	[InlineData(2, 0)]
	[InlineData(1, 3)]
	public void IncompatibleLayoutsAreRefusedBeforeRestore(int revision, byte season)
	{
		var kernel = new GameStateKernel(new RunEpoch(1));
		var before = kernel.CreateCheckpoint();
		var run = new RunState(1, [1, 2, 3], 0, 0, 0, false) { Seed = new WorldSeed(42, season, revision) };
		var decoded = KernelDomainWireMapper.FromWireRun(KernelDomainWireMapper.ToWireRun(run));
		Assert.False(kernel.Restore(before with { Run = decoded }).Success);
		Assert.Null(kernel.CreateCheckpoint().Run);
	}
}
