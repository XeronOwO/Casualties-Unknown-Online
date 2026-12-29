using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.PlayerInteractionTestSession;

namespace CasualtiesUnknownOnline.Tests.Session;

[Trait("Category", "Integration")]
public class CarriedItemConditionTests
{
	private static (TestNode Host, TestNode Guest) Pair() => TestNode.CreatePair(HostId, GuestId, LobbyId, services =>
		services.Replace(ServiceDescriptor.Singleton<IKernelItemUseFacts>(new FakeItemUseFacts().Decay("rope", "canvas", "torch"))));

	[Theory]
	[InlineData(HostId)]
	[InlineData(GuestId)]
	public void PassiveWear_UpdatesNestedAndDirectItemsInOneBatchAndPreservesLedgerFields(ulong owner)
	{
		var pair = Pair();
		using var host = pair.Host;
		using var guest = pair.Guest;
		WorldGenerationReports.CommitRun(host, 2);
		var kernel = host.Services.GetRequiredService<ItemKernelAuthority>();
		var belt = Item(20, "belt", -4);
		belt.Contents.Add(Item(21, "torch"));
		var rope = Item(22, "rope", 1);
		var items = host.Services.GetRequiredService<ItemArbitration>();
		items.RegisterCarried(owner, [belt, rope]);
		var before = kernel.CurrentGlobalRevision;
		var report = new CharacterDataMsg { OwnerSteamId = owner, Items = [belt, rope], Generation = WorldGenerationReports.StampOf(host) };
		belt.Contents[0].Condition = 0.6f;
		rope.Condition = 0.4f;
		rope.Label = "local";
		rope.Favourited = false;
		rope.SlotIndex = 4;
		var store = host.Services.GetRequiredService<CharacterDataStore>();
		if (owner == GuestId)
		{
			guest.Services.GetRequiredService<CharacterDataStore>().ReportCharacterData(report);
			Assert.Equal(0UL, store.GetSavedCharacter(owner)!.Items[1].ObservedDecayRevision);
		}
		else
		{
			store.BroadcastHostCharacterData(report);
			Assert.Equal(0UL, report.Items[1].ObservedDecayRevision);
		}
		Assert.Equal(before + 1, kernel.CurrentGlobalRevision);
		foreach (var side in new[] { host, guest })
		{
			var rows = side.Services.GetRequiredService<ItemKernelAuthority>();
			Assert.Equal(0.6f, rows.FindItem(21)!.Value.Data.Condition);
			Assert.Equal(20UL, rows.FindItem(21)!.Value.Location.ParentItemId);
			var data = rows.FindItem(22)!.Value.Data;
			Assert.Equal(0.4f, data.Condition);
			Assert.Equal(1, data.SlotIndex);
			Assert.True(data.Favourited);
			Assert.Empty(data.Label);
		}
		Assert.Contains(items.GetTransferredItems(owner), entry => entry.Item.InstanceId == 20 && entry.Item.Contents[0].Condition == 0.6f);
		var old = Snapshot(owner, true, Item(22, "rope"));
		TransferTableRestoreMerge.Apply(old, items.GetTransferredItems(owner));
		Assert.Equal(0.4f, old.Items[0].Condition);
	}

	[Theory]
	[InlineData(HostId)]
	[InlineData(GuestId)]
	public void WornPower_ReportsFuelAndSocketChangesTogetherAndRestoresTheNewCharge(ulong owner)
	{
		var pair = Pair();
		using var host = pair.Host;
		using var guest = pair.Guest;
		WorldGenerationReports.CommitRun(host, 1);
		var items = host.Services.GetRequiredService<ItemArbitration>();
		var belt = Item(31, "charger", -4);
		var device = Device(32);
		var child = Device(33);
		var cell = Item(34, "cell");
		belt.Contents.AddRange([child, cell]);
		items.RegisterCarried(owner, [belt, device]);
		var old = Snapshot(owner, true, Item(31, "charger", -4), Device(32));
		var kernel = host.Services.GetRequiredService<ItemKernelAuthority>();
		var before = kernel.CurrentGlobalRevision;
		belt.Condition = 0.748f;
		device.Condition = 0.65f;
		child.Condition = 0.76f;
		cell.Condition = 0.76f;
		var data = new CharacterDataMsg { OwnerSteamId = owner, Items = [belt, device], Generation = WorldGenerationReports.StampOf(host) };
		if (owner == HostId)
		{
			host.Services.GetRequiredService<CharacterDataStore>().BroadcastHostCharacterData(data);
		}
		else
		{
			guest.Services.GetRequiredService<CharacterDataStore>().ReportCharacterData(data);
		}
		Assert.Equal(before + 1, kernel.CurrentGlobalRevision);
		foreach (var side in new[] { host, guest })
		{
			var rows = side.Services.GetRequiredService<ItemKernelAuthority>();
			Assert.Equal(0.748f, rows.FindItem(31)!.Value.Data.Condition);
			Assert.Equal(0.65f, rows.FindItem(32)!.Value.Data.Condition);
			Assert.Equal(0.76f, rows.FindItem(33)!.Value.Data.Condition);
			Assert.Equal(0.76f, rows.FindItem(34)!.Value.Data.Condition);
		}
		TransferTableRestoreMerge.Apply(old, items.GetTransferredItems(owner));
		Assert.Equal(0.748f, old.Items[0].Condition);
		Assert.Equal(0.65f, old.Items[1].Condition);
	}

	[Fact]
	public void DelayedUseCanSpendEvenAFractionOfAPercentButCannotRepairTheKit()
	{
		var pair = Pair();
		using var host = pair.Host;
		using var guest = pair.Guest;
		WorldGenerationReports.CommitRun(host, 1);
		var ledger = host.Services.GetRequiredService<ItemArbitration>();
		ledger.RegisterCarried(GuestId, [Item(53, "kit")]);
		var kit = Item(53, "kit");
		var store = guest.Services.GetRequiredService<CharacterDataStore>();
		foreach (var value in new[] { 0.7499f, 0.7189f, 1f })
		{
			kit.Condition = value;
			store.ReportCharacterData(new CharacterDataMsg
			{
				OwnerSteamId = GuestId,
				Items = [kit],
				Generation = WorldGenerationReports.StampOf(host)
			});
			var old = Snapshot(GuestId, true, Item(53, "kit"));
			TransferTableRestoreMerge.Apply(old, ledger.GetTransferredItems(GuestId));
			Assert.Equal(value == 1f ? 0.7189f : value, old.Items[0].Condition);
		}
	}

	[Fact]
	public void OnlyACommittedSocketOrCellInTheActualChargerCanGainCharge()
	{
		var pair = Pair();
		using var host = pair.Host;
		using var guest = pair.Guest;
		WorldGenerationReports.CommitRun(host, 1);
		var kernel = host.Services.GetRequiredService<ItemKernelAuthority>();
		var store = host.Services.GetRequiredService<CharacterDataStore>();
		var bag = Item(40, "bag");
		bag.Contents.Add(Device(41));
		var charger = Item(42, "charger");
		charger.Contents.AddRange([Item(43, "wrench"), Item(44, "device"), Item(45, "cell")]);
		host.Services.GetRequiredService<ItemArbitration>().RegisterCarried(GuestId, [bag, charger, Device(46)]);
		var before = kernel.CurrentGlobalRevision;
		Report(GuestId, 40, "bag", Device(41));
		Report(GuestId, 42, "charger", Device(41));
		Report(GuestId, 42, "charger", Item(43, "wrench"));
		Report(GuestId, 42, "charger", Device(44));
		Report(GuestId, 42, "charger", Item(45, "cell"), 2);
		Report(HostId, 42, "charger", Item(45, "cell"));
		Report(GuestId, 0, "", Device(46));
		Assert.Equal(before, kernel.CurrentGlobalRevision);
		Report(GuestId, 42, "charger", Item(45, "cell"));
		Assert.Equal(0.95f, kernel.FindItem(45)!.Value.Data.Condition);

		void Report(ulong owner, ulong parent, string container, CharacterItemMsg sample, ulong revision = 1)
		{
			sample.Condition = 0.95f;
			sample.ObservedDecayRevision = revision;
			var root = Item(parent, container);
			root.Contents.Add(sample);
			store.SaveReportedCharacterData(owner, new CharacterDataMsg
			{
				OwnerSteamId = owner,
				Items = [parent == 0 ? sample : root],
				Generation = WorldGenerationReports.StampOf(host)
			});
		}
	}

	private static CharacterItemMsg Device(ulong id)
	{
		var item = Item(id, "device", -3);
		item.Components.Add(new ComponentStateMsg
		{
			TypeName = "BatteryItem",
			Fields = [new ComponentFieldMsg { Name = "batteryType", Kind = 4, StringValue = "cell" }]
		});
		return item;
	}

	[Fact]
	public void Reports_CannotSpendMovedOrChangedRowsOrOverrideAnotherOperation()
	{
		var pair = Pair();
		using var host = pair.Host;
		using var guest = pair.Guest;
		WorldGenerationReports.CommitRun(host, 1);
		var kernel = host.Services.GetRequiredService<ItemKernelAuthority>();
		var store = host.Services.GetRequiredService<CharacterDataStore>();
		var bag = Item(1, "bag");
		bag.Contents.Add(Item(2, "canvas"));
		var loaded = Item(5, "rope");
		loaded.Liquids.Add(new LiquidStackMsg { LiquidId = "water", Amount = 2f });
		host.Services.GetRequiredService<ItemArbitration>().RegisterCarried(GuestId, [bag, Item(3, "rope"), Item(4, "wrench"), loaded]);
		var before = kernel.CurrentGlobalRevision;
		Report(3, "rope", 0.5f, layer: 0);
		Report(3, "rope", 0.5f, revision: 0);
		Report(3, "rope", 0.5f, revision: 2);
		Report(3, "rope", 0.749f);
		Report(3, "rope", 0.9f);
		Report(3, "rope", -0.1f);
		Report(3, "rope", float.NaN);
		Report(3, "canvas", 0.5f);
		Report(3, "rope", 0.5f, owner: 3001);
		Report(4, "wrench", 0.5f);
		Report(5, "rope", 0.5f);
		Report(2, "canvas", 0.5f);
		Assert.Equal(before, kernel.CurrentGlobalRevision);
		Report(3, "rope", 0.6f);
		Report(3, "rope", 0.4f);
		Assert.Equal(0.6f, kernel.FindItem(3)!.Value.Data.Condition);
		Assert.True(kernel.TryDestroy(HostId, 3, TerminalKind.Consumed, out _, out _));
		Report(3, "rope", 0.4f, revision: 3);
		Assert.Equal(before + 2, kernel.CurrentGlobalRevision);
		Assert.Empty(store.GetSavedCharacter(GuestId)!.Items);

		void Report(ulong id, string definition, float condition, int layer = 1, ulong revision = 1, ulong owner = GuestId)
		{
			var sample = Item(id, definition);
			sample.Condition = condition;
			sample.ObservedDecayRevision = revision;
			var data = new CharacterDataMsg { OwnerSteamId = owner, Items = [sample], Generation = WorldGenerationReports.StampOf(host, layer) };
			store.SaveReportedCharacterData(owner, data);
		}
	}
}
