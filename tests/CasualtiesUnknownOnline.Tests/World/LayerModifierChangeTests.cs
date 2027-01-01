using System;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

public class LayerModifierChangeTests
{
	private static RunDecisionService Decisions(TestNode node) => node.Services.GetRequiredService<IWorldControl>().Decisions;

	[Fact]
	public void ChangesKeepTheGenerationDrawAndReplaceOnlyTheMatchingEffectAcrossReplicas()
	{
		using var sim = ItemSimWorld.Create();
		var world = sim.Host.Services.GetRequiredService<IWorldControl>();
		world.PublishWorldParams(new WorldStartParams { RandomState = [1, 2, 3] });
		var host = Decisions(sim.Host);
		var guest = Decisions(sim.G1);
		var gen = host.Generation!.Value;
		Assert.NotNull(host.CommitDraw(gen, new(2, [2, 3, 4])));
		sim.Driver.Tick(50);
		Assert.False(guest.ChangeModifier(gen, new(3, true, 1)));
		Assert.False(host.ChangeModifier(gen, new(2, true, 1)));
		Assert.False(host.ChangeModifier(gen, new(3, true, 2)));
		Assert.False(host.ChangeModifier(gen, new(5, true, 1)));
		Assert.False(host.ChangeModifier(gen, new(5, true, 1, Water: new(4, 8, [1]))));
		Assert.False(host.ChangeModifier(gen, new(19, true, 1)));
		Assert.True(host.ChangeModifier(gen, new(3, true, 1)));
		Assert.False(host.ChangeModifier(gen, new(2, false, 2)));
		Assert.True(host.ChangeModifier(gen, new(10, true, 2)));
		Assert.True(host.ChangeModifier(gen, new(3, false, 3)));
		Assert.True(host.ChangeModifier(gen, new(5, true, 4, Water: new(4, 3, [71, 1]))));
		sim.Driver.TickUntil(() => Decisions(sim.G2).Run?.ModifierRevision == 4 && guest.Run?.ModifierRevision == 4, 1_000);
		foreach (var replica in new[] { host, guest, Decisions(sim.G2) })
		{
			var run = replica.Run!;
			Assert.Equal(2, run.Modifier!.Index);
			Assert.Equal(3, run.ModifierChanges.Count);
			Assert.False(LayerModifierChange.Active(run, 2));
			Assert.False(LayerModifierChange.Active(run, 3));
			Assert.True(LayerModifierChange.Active(run, 10));
			Assert.Equal([71, 1], run.ModifierChanges[^1].Water!.Added);
		}
		Assert.True(host.ChangeModifier(gen, new(10, false, 5)));
		Assert.False(host.ChangeModifier(gen, new(10, false, 6)));
		world.PublishWorldParams(new WorldStartParams { RandomState = [4, 5, 6], BiomeDepth = 1 });
		sim.Driver.Tick(100);
		Assert.False(host.ChangeModifier(gen, new(10, true, 1)));
		Assert.Empty(guest.Run!.ModifierChanges);
	}

	[Fact]
	public void FloodCopiesOnlyNewWaterAndPreservesLocalObstaclesAndOtherLiquids()
	{
		byte[,] before = { { 0, 1, 2 }, { 0, 0, 0 }, { 0, 0, 0 } };
		byte[,] after = { { 1, 1, 2 }, { 1, 1, 0 }, { 0, 0, 1 } };
		var water = LayerFlood.Capture(before, after);
		var blocks = new ushort[3, 3];
		var peer = new byte[3, 3];
		blocks[1, 0] = 8;
		peer[1, 1] = 4;
		Assert.Equal(2, water.Apply(peer, blocks, out var existing, out var skipped));
		Assert.Equal(0, existing);
		Assert.Equal(2, skipped);
		Assert.Equal(0, water.Apply(peer, blocks, out existing, out skipped));
		Assert.Equal(2, existing);
		Assert.Equal(2, skipped);
		Assert.Equal(1, peer[0, 0]);
		Assert.Equal(0, peer[0, 1]);
		Assert.Equal(0, peer[1, 0]);
		Assert.Equal(4, peer[1, 1]);
		Assert.Equal(1, peer[2, 2]);
		Assert.Throws<ArgumentException>(() => water.Apply(new byte[4, 3], blocks, out _, out _));
	}
}
