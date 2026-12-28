using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using CasualtiesUnknownOnline.Tests.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Items;

/// <summary>
/// The world-item snapshot surface (host → guest): the full-table snapshot on
/// world entry (the late joiner / reconnect receives the authoritative table),
/// the periodic unreliable keyframe (the drift self-heal), and the
/// generation-time ground-item broadcast.
/// </summary>
[Trait("Category", "Integration")]
public class ItemSnapshotSimulationTests
{
	private static CharacterItemMsg Item(string id) => new() { ItemId = id, Condition = 1f };

	private static ItemSimWorld CompletedLayer()
	{
		var world = ItemSimWorld.Create();
		world.Items.PublishGeneratedItems([]);
		world.Driver.Tick(50);
		return world;
	}

	[Fact]
	public void WorldEntryAndPeriodicSnapshotsIncludeChargeInsideAGroundContainer()
	{
		var native = new FakeNativeWorldFacts();
		using var w = ItemSimWorld.Create(services => services.AddSingleton<INativeWorldFacts>(native));
		var belt = Item("belt");
		belt.InstanceId = 1;
		belt.Contents.Add(new CharacterItemMsg { InstanceId = 2, ItemId = "battery", Condition = 0.1f });
		w.Items.PublishGeneratedItems([new WorldItem(1, belt, default, default, 0, 0f, false)]);
		w.Driver.Tick(50);
		Assert.Equal(ItemLocationKind.Contained, w.KernelRow(2)!.Value.Location.Kind);
		var received = new List<IReadOnlyList<WorldItem>>();
		w.G2.Services.GetRequiredService<IItemControl>().ItemSnapshotReceived += received.Add;
		native.ItemConditions[(1, "belt", 0)] = 0.6f;
		native.ItemConditions[(2, "battery", 1)] = 0.2f;
		w.Items.SendItemSnapshot(w.G2.SteamId);
		w.Driver.Tick(50);
		Assert.Equal(0.6f, Assert.Single(received).Single(i => i.ItemId == 1).Item.Condition);
		Assert.Equal(0.2f, received[0].Single(i => i.ItemId == 2).Item.Condition);

		received.Clear();
		native.ItemConditions[(2, "battery", 1)] = 0.7f;
		w.SetInWorld(w.G2, true);
		w.Items.SendPeriodicItemSnapshot();
		w.Driver.Tick(50);
		var child = Assert.Single(received).Single(i => i.ItemId == 2);
		Assert.Equal(1UL, child.ParentItemId);
		Assert.Equal(0.7f, child.Item.Condition);

		w.Pickup(w.G1, 1);
		w.Driver.Tick(50);
		received.Clear();
		w.Items.SendItemSnapshot(w.G2.SteamId);
		w.Driver.Tick(50);
		Assert.Empty(Assert.Single(received));
	}

	[Fact]
	public void WorldEntrySnapshot_CarriesEveryWorldItem()
	{
		using var w = CompletedLayer();
		w.Spawn(w.G1, 100, Item("ore"));
		w.Spawn(w.G1, 200, Item("water"));

		var received = new List<IReadOnlyList<WorldItem>>();
		w.G2.Services.GetRequiredService<IItemControl>().ItemSnapshotReceived += items => received.Add(items);

		w.Host.Services.GetRequiredService<IItemControl>().SendItemSnapshot(w.G2.SteamId);
		w.Driver.Tick(50);

		Assert.True(received.Count == 1, $"the world-entry snapshot must arrive, got {received.Count}");
		Assert.True(received[0].Count == 2, $"every table item rides the snapshot, got {received[0].Count}");
		Assert.Contains(received[0], i => i.ItemId == 100);
		Assert.Contains(received[0], i => i.ItemId == 200);
	}

	[Fact]
	public void WorldEntrySnapshot_CompletedEmptyLayer_ClearsOnlyTheJoiningMember()
	{
		using var w = ItemSimWorld.Create();
		w.Items.ResetItems();
		w.Items.PublishGeneratedItems([]);

		var received = new List<IReadOnlyList<WorldItem>>();
		w.G1.Services.GetRequiredService<IItemControl>().ItemSnapshotReceived += items => received.Add(items);
		var other = new List<IReadOnlyList<WorldItem>>();
		w.G2.Services.GetRequiredService<IItemControl>().ItemSnapshotReceived += other.Add;

		w.Items.SendItemSnapshot(w.G1.SteamId);
		w.Driver.Tick(50);

		Assert.Empty(Assert.Single(received));
		Assert.Empty(other);
	}

	[Fact]
	public void GenerationSnapshot_CompletedEmptyLayer_ReachesStillLoadingMember()
	{
		using var w = ItemSimWorld.Create();
		w.SetInWorld(w.G2, false);
		var received = new List<IReadOnlyList<WorldItem>>();
		w.G2.Services.GetRequiredService<IItemControl>().WorldItemsSnapshotReceived += (items, _) => received.Add(items);
		w.Items.ResetItems();
		w.Items.PublishGeneratedItems([]);
		w.Driver.Tick(50);

		Assert.Empty(Assert.Single(received));
	}

	[Fact]
	public void PeriodicSnapshot_ReachesEveryInWorldMember()
	{
		using var w = CompletedLayer();
		w.Spawn(w.G1, 100, Item("ore"));
		w.SetInWorld(w.G1, true);
		w.SetInWorld(w.G2, true);

		var g1Snapshots = new List<IReadOnlyList<WorldItem>>();
		var g2Snapshots = new List<IReadOnlyList<WorldItem>>();
		w.G1.Services.GetRequiredService<IItemControl>().ItemSnapshotReceived += items => g1Snapshots.Add(items);
		w.G2.Services.GetRequiredService<IItemControl>().ItemSnapshotReceived += items => g2Snapshots.Add(items);

		w.Host.Services.GetRequiredService<IItemControl>().SendPeriodicItemSnapshot();
		w.Driver.Tick(50);

		Assert.Single(g1Snapshots);
		Assert.Single(g2Snapshots);
	}

	[Fact]
	public void PeriodicSnapshot_SkipsMemberReportedInMenu()
	{
		using var w = CompletedLayer();
		w.Spawn(w.G1, 100, Item("ore"));
		w.SetInWorld(w.G1, true);
		w.SetInWorld(w.G2, false);

		var inWorldSnapshots = new List<IReadOnlyList<WorldItem>>();
		var menuSnapshots = new List<IReadOnlyList<WorldItem>>();
		w.G1.Services.GetRequiredService<IItemControl>().ItemSnapshotReceived += items => inWorldSnapshots.Add(items);
		w.G2.Services.GetRequiredService<IItemControl>().ItemSnapshotReceived += items => menuSnapshots.Add(items);

		w.Host.Services.GetRequiredService<IItemControl>().SendPeriodicItemSnapshot();
		w.Driver.Tick(50);

		Assert.Single(inWorldSnapshots);
		Assert.Empty(menuSnapshots);
	}

	[Fact]
	public void PeriodicSnapshot_AllMembersOutOfWorld_SendsNothing()
	{
		using var w = CompletedLayer();
		w.Spawn(w.G1, 100, Item("ore"));
		w.SetInWorld(w.G1, false);
		w.SetInWorld(w.G2, false);

		var snapshots = new List<IReadOnlyList<WorldItem>>();
		w.G1.Services.GetRequiredService<IItemControl>().ItemSnapshotReceived += items => snapshots.Add(items);
		w.G2.Services.GetRequiredService<IItemControl>().ItemSnapshotReceived += items => snapshots.Add(items);

		w.Host.Services.GetRequiredService<IItemControl>().SendPeriodicItemSnapshot();
		w.Driver.Tick(50);

		Assert.Empty(snapshots);
	}

	[Fact]
	public void EmptyLayer_HealsOnlyAfterGenerationAndStopsOnNextReset()
	{
		using var w = ItemSimWorld.Create();
		w.SetInWorld(w.G1, true);
		w.SetInWorld(w.G2, false);
		var snapshots = new List<IReadOnlyList<WorldItem>>();
		w.G1.Services.GetRequiredService<IItemControl>().ItemSnapshotReceived += snapshots.Add;
		var menu = new List<IReadOnlyList<WorldItem>>();
		w.G2.Services.GetRequiredService<IItemControl>().ItemSnapshotReceived += menu.Add;

		w.Items.SendItemSnapshot(w.G1.SteamId);
		w.Items.SendPeriodicItemSnapshot();
		w.Driver.Tick(50);
		Assert.Empty(snapshots);

		w.Items.ResetItems();
		w.Items.SendItemSnapshot(w.G1.SteamId);
		w.Items.SendPeriodicItemSnapshot();
		w.Driver.Tick(50);
		Assert.Empty(snapshots);

		w.Items.PublishGeneratedItems([]);
		w.Items.SendPeriodicItemSnapshot();
		w.Driver.Tick(50);
		Assert.Empty(Assert.Single(snapshots));

		w.Items.ResetItems();
		w.Items.SendPeriodicItemSnapshot();
		w.Items.SendItemSnapshot(w.G1.SteamId);
		w.Driver.Tick(50);
		Assert.Single(snapshots);
		Assert.Empty(menu);
	}

	[Fact]
	public void PeriodicSnapshot_CarriesTopLevelComponentAndLiquidState()
	{
		using var w = CompletedLayer();
		w.Spawn(w.G1, 100, new CharacterItemMsg
		{
			ItemId = "waterbottle",
			Condition = 0.8f,
			Liquids = [new LiquidStackMsg { LiquidId = "water", Amount = 0.4f }],
			Components =
			[
				new ComponentStateMsg
				{
					TypeName = "CustomItemBehaviour",
					Fields = [new ComponentFieldMsg { Name = "state", Kind = 2, IntValue = 2 }],
				},
			],
		});

		var received = new List<IReadOnlyList<WorldItem>>();
		w.G2.Services.GetRequiredService<IItemControl>().ItemSnapshotReceived += items => received.Add(items);
		w.SetInWorld(w.G2, true);

		w.Host.Services.GetRequiredService<IItemControl>().SendPeriodicItemSnapshot();
		w.Driver.Tick(50);

		Assert.True(received.Count == 1, $"the keyframe must arrive, got {received.Count}");
		var entry = received[0].Single(i => i.ItemId == 100);
		Assert.True(entry.Item.Liquids.Count == 1 && entry.Item.Liquids[0].Amount == 0.4f,
			"the keyframe carries the current liquid stacks");
		Assert.True(entry.Item.Components.Count == 1
			&& entry.Item.Components[0].Fields.Single(f => f.Name == "state").IntValue == 2,
			"the keyframe carries the current component state");
	}

	[Fact]
	public void GenerationSnapshot_AWorldContainersContents_LandAsContainedRows()
	{
		// A generated container's contents are items of their own in the kernel (one row each, contained —
		// never nested copies). Without rows no report could address one: the give bound refuses an id the
		// host never judged, and the native give has already destroyed the object on the giver's client.
		var log = new RecordingLogger<ItemService>();
		using var w = ItemSimWorld.Create(services => services.Replace(
			ServiceDescriptor.Singleton<ILogger<ItemService>>(_ => log)));
		var bag = Item("trashbag");
		bag.InstanceId = 1;
		bag.Contents.Add(new CharacterItemMsg { InstanceId = 41, ItemId = "bandage", Condition = 0.5f });
		bag.Contents.Add(new CharacterItemMsg { InstanceId = 42, ItemId = "waterbottle", Condition = 1f });

		w.Host.Services.GetRequiredService<IItemControl>().PublishGeneratedItems(
		[
			new WorldItem(1, bag, new NetVector2(10, 20), new NetVector2(0, 0), 0, 0f, false),
		]);
		w.Driver.Tick(50);

		Assert.True(w.HostTable(1), "the container itself registered as a world row");
		var child = w.KernelRow(41);
		Assert.True(child is not null,
			"the container's contents must have judged rows; the item service said: " + string.Join(" | ", log.Entries.Select(e => $"{e.Level}:{e.Message}")));
		Assert.Equal(ItemLocationKind.Contained, child!.Value.Location.Kind); Assert.Equal(1UL, child.Value.Location.ParentItemId);
		Assert.Equal(0.5f, child.Value.Data.Condition);
		Assert.True(w.KernelRow(42) is not null, "the second child lands too");
	}

	[Fact]
	public void GenerationSnapshot_PublishBroadcastsRawEntries()
	{
		using var w = ItemSimWorld.Create();

		var received = new List<IReadOnlyList<WorldItem>>();
		w.G1.Services.GetRequiredService<IItemControl>().WorldItemsSnapshotReceived += (entries, _) => received.Add([.. entries]);
		w.Host.Services.GetRequiredService<IItemControl>().PublishGeneratedItems(
		[
			new WorldItem(1, Item("ore"), new NetVector2(0, 0), new NetVector2(0, 0), 0, 0f, false),
			new WorldItem(2, Item("medkit"), new NetVector2(0, 0), new NetVector2(0, 0), 0, 0f, false),
		]);
		w.Driver.Tick(50);

		Assert.True(received.Count == 1, $"the generation snapshot must arrive, got {received.Count}");
		Assert.True(received[0].Count == 2, $"both entries ride the broadcast, got {received[0].Count}");
	}

	[Fact]
	public void GenerationSnapshot_ReachesMemberNotYetInWorld()
	{
		// The generation publish must reach a member whose own generation is still
		// running: the host's InWorld record is false until that member reports
		// InWorld, and GeneratedItemApplication holds the snapshot until the local
		// generation finishes. Deliberately NOT an InWorld-targeted send — only
		// the steady-state keyframe and move streams are (batch 20261002-i).
		using var w = ItemSimWorld.Create();
		w.SetInWorld(w.G1, false);
		w.SetInWorld(w.G2, false);

		var received = new List<IReadOnlyList<WorldItem>>();
		w.G2.Services.GetRequiredService<IItemControl>().WorldItemsSnapshotReceived += (entries, _) => received.Add(entries);

		w.Host.Services.GetRequiredService<IItemControl>().PublishGeneratedItems(
		[
			new WorldItem(1, Item("ore"), new NetVector2(0, 0), new NetVector2(0, 0), 0, 0f, false),
		]);
		w.Driver.Tick(50);

		Assert.Single(received);
	}

	[Fact]
	public void GenerationSnapshot_LandingUsesGroundMembershipAfterReplayAdvances()
	{
		using var w = ItemSimWorld.Create();
		w.SetInWorld(w.G2, false);
		var guest = w.G2.Services.GetRequiredService<IItemControl>();
		var received = new List<(IReadOnlyList<WorldItem> Items, ulong Revision)>();
		guest.WorldItemsSnapshotReceived += (items, revision) => received.Add((items, revision));
		var bag = Item("trashbag");
		bag.InstanceId = 4;
		bag.Contents.Add(new CharacterItemMsg { InstanceId = 41, ItemId = "bandage", Condition = 1f });
		w.Items.PublishGeneratedItems([
			new WorldItem(1, Item("ore"), default, default, 0, 0, false),
			new WorldItem(2, Item("water"), default, default, 0, 0, false),
			new WorldItem(3, Item("medkit"), default, default, 0, 0, false),
			new WorldItem(4, bag, new NetVector2(5, 6), new NetVector2(1, 2), 0, 48, true, AngularVelocity: 12),
		]);
		w.Driver.Tick(50);
		var (census, revision) = Assert.Single(received);
		Assert.NotEqual(0UL, revision);
		Assert.Equal(4, census.Count);

		w.Items.SendItemDestroyed(1);
		w.Pickup(w.G1, 2);
		w.Pickup(w.G1, 3);
		w.Driver.Tick(50);
		w.Drop(w.G1, 3, Item("medkit"));
		w.Spawn(w.G1, 5, Item("ore"));
		w.Driver.Tick(50);

		var landed = guest.ResolveGeneratedItems(census, revision).ToDictionary(i => i.ItemId);
		Assert.Equal(new ulong[] { 3, 4, 5 }, landed.Keys.OrderBy(id => id));
		Assert.Equal(new NetVector2(10, 10), landed[3].Pos);
		Assert.Equal(new NetVector2(1, 2), landed[4].Vel);
		Assert.Equal(48f, landed[4].Rotation);
		Assert.Equal(41UL, Assert.Single(landed[4].Item.Contents).InstanceId);
		Assert.Equal(12f, landed[4].AngularVelocity);
		Assert.True(landed[4].FreshItemDrop);
		Assert.Equal(ItemLocationKind.Contained, guest.QueryJudgedItems()[41].Location.Kind);
		Assert.Single(received);
	}

	[Fact]
	public void GenerationSnapshot_AheadOfReplayStandsUntilTheLastGroundRowIsRetired()
	{
		using var w = ItemSimWorld.Create();
		var guest = w.G2.Services.GetRequiredService<IItemControl>();
		var received = new List<(IReadOnlyList<WorldItem> Items, ulong Revision)>();
		guest.WorldItemsSnapshotReceived += (items, revision) => received.Add((items, revision));
		w.Items.PublishGeneratedItems([new WorldItem(1, Item("ore"), default, default, 0, 0, false)]);
		w.Driver.Tick(50);
		var (census, revision) = Assert.Single(received);
		Assert.Same(census, guest.ResolveGeneratedItems(census, revision));
		w.Items.SendItemDestroyed(1);
		w.Driver.Tick(50);
		Assert.Empty(guest.ResolveGeneratedItems(census, revision));
		Assert.Same(census, guest.ResolveGeneratedItems(census, revision + 2));
	}

	[Fact]
	public void GenerationSnapshot_PublishesGroundWorldItemsOnly()
	{
		using var w = ItemSimWorld.Create();

		w.Host.Services.GetRequiredService<IItemControl>().PublishGeneratedItems(
		[
			new WorldItem(1, Item("ore"), new NetVector2(0, 0), new NetVector2(0, 0), 0, 0f, false),
		]);
		w.Driver.Tick(50);

		// The world-entry snapshot is the table's truth: the ground item rides.
		var received = new List<IReadOnlyList<WorldItem>>();
		w.G2.Services.GetRequiredService<IItemControl>().ItemSnapshotReceived += items => received.Add(items);
		w.Host.Services.GetRequiredService<IItemControl>().SendItemSnapshot(w.G2.SteamId);
		w.Driver.Tick(50);

		Assert.True(received.Count == 1, $"the snapshot must arrive, got {received.Count}");
		Assert.True(received[0].Count == 1 && received[0][0].ItemId == 1,
			"the ground item is the only world-table entry after a generation publish");
		Assert.True(w.HostTable(1), "the ground item registered");
	}
}
