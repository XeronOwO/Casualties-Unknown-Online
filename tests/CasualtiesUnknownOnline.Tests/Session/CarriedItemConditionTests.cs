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
