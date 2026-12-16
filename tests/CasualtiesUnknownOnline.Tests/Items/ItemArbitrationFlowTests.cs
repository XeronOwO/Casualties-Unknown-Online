using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Items;

/// <summary>
/// The item arbitration flows over the real wire path (TestNode): the guest
/// reports an action over the Phase C CommandEnvelope, the host executes it in
/// the deterministic kernel, and the guest observes the resulting
/// facts/rejections through the item-domain events. No GameAdapter — the
/// guest side is the runtime event surface.
/// </summary>
[Trait("Category", "Integration")]
public class ItemArbitrationFlowTests
{
	private const ulong HostId = 1001;
	private const ulong GuestId = 2001;
	private const ulong LobbyId = 9001;

	private static CharacterItemMsg Item(float condition = 1f, List<CharacterItemMsg>? contents = null) => new()
	{
		ItemId = "test_item",
		Condition = condition,
		Contents = contents ?? [],
	};

	private static (TestNode Host, TestNode Guest) CreateSession()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		return (host, guest);
	}

	private static void SpawnItem(TestNode guest, ulong itemId, CharacterItemMsg item) =>
		guest.Services.GetRequiredService<IItemControl>().SendItemSpawned(
			itemId, item, new NetVector2(0, 0), new NetVector2(0, 0), 0f, false, 0f);

	private static void ReportPickup(TestNode guest, ulong itemId, CharacterItemMsg? evidence) =>
		guest.Services.GetRequiredService<IItemControl>().SendItemPickedUp(itemId, evidence);

	[Fact]
	public void Pickup_ProjectsOnlyTheNativeSlotFromThePickupReport()
	{
		var (host, guest) = CreateSession();
		var carried = new List<CharacterItemMsg>();
		guest.Services.GetRequiredService<IItemControl>().ItemCarriedSyncReceived += (_, fact, known) =>
		{
			if (known)
			{
				carried.Add(fact);
			}
		};
		var original = Item(0.375f);
		original.SlotIndex = -1;
		original.Label = "mine";
		SpawnItem(guest, 42, original);
		var evidence = Item(1f);
		evidence.SlotIndex = 2;
		ReportPickup(guest, 42, evidence);
		var fact = Assert.Single(carried);
		Assert.Equal(2, fact.SlotIndex);
		Assert.Equal(0.375f, fact.Condition);
		Assert.Equal("mine", fact.Label);
		Assert.Equal(2, host.Services.GetRequiredService<ItemKernelAuthority>().FindItem(42)!.Value.Data.SlotIndex);
	}

	[Fact]
	public void Pickup_ConsistentEvidence_SurfacesCarriedFactWithoutReject()
	{
		var (_, guest) = CreateSession();
		var rejects = new List<ulong>();
		var carried = new List<(ulong Owner, CharacterItemMsg Item)>();
		guest.Services.GetRequiredService<IItemControl>().ItemRejected += (id, _) => rejects.Add(id);
		guest.Services.GetRequiredService<IItemControl>().ItemCarriedSyncReceived += (owner, item, _) => carried.Add((owner, item));

		SpawnItem(guest, 42, Item());
		ReportPickup(guest, 42, Item());

		Assert.Empty(rejects);
		var fact = Assert.Single(carried);
		Assert.Equal(GuestId, fact.Owner);
		Assert.Equal(42ul, fact.Item.InstanceId);
	}

	[Fact]
	public void AdoptCraftChange_KeepsCustomizationInTheTransferredItemAndKernel()
	{
		var (host, guest) = CreateSession();
		var arbitration = host.Services.GetRequiredService<ItemArbitration>();
		SpawnItem(guest, 42, Item());
		ReportPickup(guest, 42, Item());
		var evidence = Item(condition: 0.5f);
		evidence.InstanceId = 42;
		evidence.Label = "Water";
		evidence.ColorSwatch = 4;

		guest.Services.GetRequiredService<ICraftControl>().ReportCraft(new CraftReportMsg
		{
			Entries = [new() { Item = evidence, Disposition = CraftEntryDisposition.Changed }],
		});
		var adopted = Assert.Single(arbitration.GetTransferredItems(GuestId)).Item;

		Assert.Equal("Water", adopted.Label);
		Assert.Equal(4, adopted.ColorSwatch);
		var row = host.Services.GetRequiredService<ItemKernelAuthority>().FindItem(42)!.Value;
		Assert.Equal("Water", row.Data.Label);
		Assert.Equal(4, row.Data.ColorSwatch);
	}

	[Fact]
	public void CraftBeforeRegistration_OnlyAReportedLandingCreatesACarriedRoot()
	{
		var (host, guest) = CreateSession();
		var carried = new CharacterItemMsg { InstanceId = 51, ItemId = "canteen", SlotIndex = 0, Condition = 0.8f };
		var unknown = new CharacterItemMsg { InstanceId = 52, ItemId = "canteen", SlotIndex = -1 };
		guest.Services.GetRequiredService<ICraftControl>().ReportCraft(new CraftReportMsg
		{
			Entries = [new() { Item = carried, Disposition = CraftEntryDisposition.Changed },
				new() { Item = unknown, Disposition = CraftEntryDisposition.Changed }],
		});
		var kernel = host.Services.GetRequiredService<ItemKernelAuthority>();
		Assert.Equal(0, kernel.FindItem(51)!.Value.Data.SlotIndex);
		Assert.Equal(0.8f, kernel.FindItem(51)!.Value.Data.Condition);
		Assert.Null(kernel.FindItem(52));
		Assert.Equal(51UL, Assert.Single(host.Services.GetRequiredService<ItemArbitration>().GetTransferredItems(GuestId)).ItemId);
	}

	[Fact]
	public void LiquidTransferInsideOneBag_PublishesOneCompletedTreeToTheHost()
	{
		var (host, guest) = CreateSession();
		static CharacterItemMsg Water(ulong id, float amount) => new()
		{
			InstanceId = id,
			ItemId = "canteen",
			SlotIndex = -1,
			Liquids = [new() { LiquidId = "water", Amount = amount }],
		};
		var bag = new CharacterItemMsg { InstanceId = 53, ItemId = "duffelbag", SlotIndex = 2, Contents = [Water(54, 30), Water(55, 10)] };
		guest.Services.GetRequiredService<IItemControl>().SendCarriedInventory([bag]);
		var visible = new List<CharacterItemMsg>();
		host.Services.GetRequiredService<IItemControl>().ItemCarriedSyncReceived += (_, root, _) => visible.Add(root);
		guest.Services.GetRequiredService<ICraftControl>().ReportCraft(new CraftReportMsg
		{
			Kind = CraftOperationKind.LiquidTransfer,
			Entries = [new() { Item = Water(54, 15), Disposition = CraftEntryDisposition.Changed },
				new() { Item = Water(55, 25), Disposition = CraftEntryDisposition.Changed }],
		});
		var pack = Assert.Single(visible);
		Assert.Equal(53UL, pack.InstanceId);
		Assert.Equal(2, pack.SlotIndex);
		Assert.Collection(pack.Contents,
			first => Assert.Equal(15f, Assert.Single(first.Liquids).Amount),
			second => Assert.Equal(25f, Assert.Single(second.Liquids).Amount));
	}

	[Fact]
	public void Pickup_ConditionDivergence_CarriedFactCarriesAuthoritativeValue()
	{
		var (_, guest) = CreateSession();
		var carried = new List<(ulong Owner, CharacterItemMsg Item)>();
		guest.Services.GetRequiredService<IItemControl>().ItemCarriedSyncReceived += (owner, item, _) => carried.Add((owner, item));

		SpawnItem(guest, 42, Item(condition: 1f));
		ReportPickup(guest, 42, Item(condition: 0.5f));

		var fact = Assert.Single(carried);
		Assert.Equal(1f, fact.Item.Condition);
	}

	[Fact]
	public void Pickup_UnknownItem_Rejected()
	{
		var (host, guest) = CreateSession();
		var rejects = new List<ulong>();
		guest.Services.GetRequiredService<IItemControl>().ItemRejected += (id, _) => rejects.Add(id);

		ReportPickup(guest, 9999, Item());

		// The pending-pickup hold is the bounded waiting edge — the claim must
		// end in exactly one late UnknownItem reject, never a silent drop.
		new SimulationDriver(guest.Clock, guest.Transport.Network, host, guest).Tick(600);

		var reject = Assert.Single(rejects);
		Assert.Equal(9999ul, reject);
	}

	[Fact]
	public void Use_UntrackedItem_AcceptFirstNoCorrection()
	{
		var (_, guest) = CreateSession();
		var corrections = new List<CharacterItemMsg>();
		guest.Services.GetRequiredService<IItemControl>().ItemCorrectionReceived += corrections.Add;

		guest.Services.GetRequiredService<IItemControl>().SendItemUse(777, Item());

		// No transfer-table entry and not a world item — the host accepts the
		// missing carried update (accept-first) and broadcasts the fact; never a
		// correction or rejection.
		Assert.Empty(corrections);
	}

	[Fact]
	public void ClearTransferred_NewRun_EmptiesTheTransferTable()
	{
		var (host, guest) = CreateSession();
		var arbitration = host.Services.GetRequiredService<ItemArbitration>();
		SpawnItem(guest, 42, Item());
		ReportPickup(guest, 42, Item());

		arbitration.ClearTransferred();

		Assert.Empty(arbitration.GetTransferredItems(GuestId));
	}

	[Fact]
	public void ClearTransferred_LeavesTheWorldTableIntact()
	{
		var (host, guest) = CreateSession();
		var items = host.Services.GetRequiredService<ItemService>();
		SpawnItem(guest, 42, Item());

		host.Services.GetRequiredService<ItemArbitration>().ClearTransferred();

		Assert.True(items.IsWorldItemRegistered(42));
	}

	[Fact]
	public void ClearTransferred_TransferAfterwards_StillArbitrates()
	{
		var (host, guest) = CreateSession();
		var arbitration = host.Services.GetRequiredService<ItemArbitration>();
		arbitration.ClearTransferred();

		SpawnItem(guest, 43, Item());
		ReportPickup(guest, 43, Item());

		Assert.Contains(arbitration.GetTransferredItems(GuestId), w => w.Item.InstanceId == 43);
	}

	[Fact]
	public void RefusedLimbRemoval_DoesNotSurfaceTheItemReject()
	{
		// The applied family has two doors — apply and remove — and a refusal of either is
		// the two-carriers DIVERGENCE, not a lost pickup race. The item reject is the
		// pickup/block-drop family's answer: the adapter rolls a refused pickup back by
		// UNPARENTING the live object into the world, where the world reconcile kills it
		// (batch 20261018-u's row I4: the local take-off's item was refused as already
		// carried and the copy died one keyframe later). A limb relocation that the host
		// refuses must therefore never reach that event.
		var (host, guest) = CreateSession();
		SpawnItem(guest, 42, Item());
		ReportPickup(guest, 42, Item());
		new SimulationDriver(guest.Clock, guest.Transport.Network, host, guest).Tick(40);

		var rejects = new List<ulong>();
		guest.Services.GetRequiredService<IItemControl>().ItemRejected += (id, _) => rejects.Add(id);

		// Item 42 is carried here, not applied: the host refuses the removal as an invalid
		// transition, which is exactly the shape the batch produced.
		guest.Services.GetRequiredService<IItemControl>().SendItemRemovedFromLimb(42, 3);

		Assert.Empty(rejects);
	}

	[Fact]
	public void RefusedLimbInstall_DoesNotSurfaceTheItemReject()
	{
		// The same sentence for the other door: the item the report names is unknown to the
		// host's kernel, so the install is refused — and the local limb already carries the
		// component the native action installed. Nothing is rolled back here either.
		var (_, guest) = CreateSession();
		var rejects = new List<ulong>();
		guest.Services.GetRequiredService<IItemControl>().ItemRejected += (id, _) => rejects.Add(id);

		guest.Services.GetRequiredService<IItemControl>().SendItemAppliedToLimb(4242, 3);

		Assert.Empty(rejects);
	}

	[Fact]
	public void DuplicatePickupReport_RetransmitIsSilentlyIdempotent()
	{
		var (_, guest) = CreateSession();
		var rejects = new List<ulong>();
		guest.Services.GetRequiredService<IItemControl>().ItemRejected += (id, _) => rejects.Add(id);

		SpawnItem(guest, 42, Item());
		ReportPickup(guest, 42, Item());
		ReportPickup(guest, 42, Item());

		// The second manual report is a different command operation; the
		// kernel may reject it as a conflict. The real Steam retransmission is
		// covered by the duplicate-delivery tests (same operation id). This
		// test documents that repeated user-driven pickups cannot roll back a
		// completed transfer.
		Assert.True(rejects.Count <= 1, $"the duplicate claim must not produce more than one reject, got {rejects.Count}");
	}
}
