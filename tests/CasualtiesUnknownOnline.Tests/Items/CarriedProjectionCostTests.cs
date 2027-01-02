using System;
using System.Diagnostics;
using System.Linq;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using Xunit.Abstractions;

namespace CasualtiesUnknownOnline.Tests.Items;

[Trait("Category", "Performance")]
[Collection(PerformanceCollection.Name)]
public class CarriedProjectionCostTests(ITestOutputHelper output)
{
	[Fact]
	public void OnlyLoosePlacementsCanSkipTheCarriedProjection()
	{
		var item = new ItemIdentity(2, "shell");
		var ground = ItemLocation.World(1, 2);
		var bag = ItemLocation.World(1, 2, 3);
		var hand = ItemLocation.Carried(new ActorId(7));
		var spawn = new ItemSpawnedEvent(item, 1, ground);
		var move = new ItemRelocatedEvent(item, 1, 2, ground, bag);
		Assert.True(ItemKernelProjectionWiring.OnlyWorldPlacements([spawn, move]));
		Assert.False(ItemKernelProjectionWiring.OnlyWorldPlacements([spawn, move with { OldLocation = hand }]));
		Assert.False(ItemKernelProjectionWiring.OnlyWorldPlacements([move with { NewLocation = hand }, spawn]));
		Assert.False(ItemKernelProjectionWiring.OnlyWorldPlacements([spawn with { Location = hand }]));
	}

	[Fact]
	public void Rebuild_OrdersEveryChildOnce_AndPreservesIndependentRoots()
	{
		var (host, _) = TestNode.CreatePair(1001, 2001, 9001);
		var kernel = new ItemKernelAuthority(NullLogger<ItemKernelAuthority>.Instance);
		var table = new ItemArbitration(host.Services.GetRequiredService<ISessionControl>(), kernel, new RefusedItemCreations(), NullLogger<ItemArbitration>.Instance);
		for (ulong i = 1; i <= 1024; i++)
		{
			kernel.ObserveSpawn(1001, i, "stone", 0, 0);
		}
		for (ulong i = 0; i < 32; i++)
		{
			var owner = i % 2 == 0 ? 1001UL : 2001UL;
			var root = 2000 + i * 10;
			Assert.True(kernel.TrySpawnCarried(owner, root, "bag", new CharacterItemMsg { SlotIndex = (int)i / 2 }, out _, out _));
			for (ulong j = 4; j > 0; j--)
			{
				Assert.True(kernel.TrySpawn(owner, new ItemIdentity(root + j, "child"), ItemLocation.Contained(new ActorId(owner), root),
					new CharacterItemMsg { Condition = j * 0.125f }, out _, out _));
			}
		}
		table.RebuildCarriedTableFromKernel();
		var first = table.GetTransferredItems(1001)[0].Item;
		first.Contents.Clear();
		const int samples = 40;
		var clock = Stopwatch.StartNew();
		var allocated = GC.GetAllocatedBytesForCurrentThread();
		for (var i = 0; i < samples; i++)
		{
			table.RebuildCarriedTableFromKernel();
		}
		allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
		clock.Stop();
		output.WriteLine($"Carried rebuild: {clock.Elapsed.TotalMilliseconds / samples:F3} ms, {allocated / samples} bytes per pass, {kernel.QueryItems().Count} rows, {samples} passes");
		Assert.InRange(allocated / samples, 0L, 128L * 1024);
		Assert.Empty(first.Contents);
		foreach (var owner in new[] { 1001UL, 2001UL })
		{
			var roots = table.GetTransferredItems(owner);
			Assert.Equal(16, roots.Count);
			foreach (var root in roots)
			{
				Assert.Equal(owner, kernel.FindItem(root.ItemId)!.Value.Location.Owner.Value);
				Assert.Equal(Enumerable.Range(1, 4).Select(n => root.ItemId + (ulong)n), root.Item.Contents.Select(c => c.InstanceId));
				Assert.Equal(0.125f, root.Item.Contents[0].Condition);
			}
		}
	}
}
