using System.Linq;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Tests.Items;

/// <summary>
/// The crafting domain's message flow over the three-node simulated world:
/// ONE craft report carries the operation's complete terminal state; the host
/// classifies per entry against its tables (world vs transfer), applies,
/// stamps the relay routing and relays the WHOLE report (source excluded —
/// never decomposed into per-entry broadcasts). Accept-with-adopt, never
/// reject: the sender's consumption is irreversible.
/// </summary>
[Trait("Category", "Integration")]
public class CraftSyncSimulationTests
{
	private static CraftEntryMsg Destroyed(ulong id) =>
		new() { Disposition = CraftEntryDisposition.Destroyed, Item = new CharacterItemMsg { InstanceId = id, ItemId = "cloth" } };

	private static CraftEntryMsg Changed(ulong id, float condition) =>
		new() { Disposition = CraftEntryDisposition.Changed, Item = new CharacterItemMsg { InstanceId = id, ItemId = "knife", Condition = condition } };

	private static CharacterItemMsg Product(ulong id, string type = "bandage") =>
		new() { InstanceId = id, ItemId = type, Condition = 1f, SlotIndex = 3 };

	private static CharacterItemMsg WorldItem(ulong id, float condition = 1f) =>
		new() { InstanceId = id, ItemId = "cloth", Condition = condition };

	[Fact]
	public void GuestCraft_FloorMaterialDestroyed_WorldTableRemovedAndRelayed()
	{
		using var w = ItemSimWorld.Create();
		w.Spawn(w.G1, 42, WorldItem(42));

		w.Craft(w.G1, new CraftReportMsg { Kind = CraftOperationKind.Craft, Entries = [Destroyed(42)], Products = [Product(44)] });
		w.Driver.Tick(33);

		Assert.False(w.HostTable(42), "the consumed floor material leaves the host's world table");
		Assert.True(w.TransferredOf(w.G1, 44), "the product registers in the crafter's transfer table");
		Assert.Equal(0, w.ReceivedCount(w.G1, NetMsg.CraftReport)); // the source is excluded from the relay
		Assert.Equal(1, w.ReceivedCount(w.G2, NetMsg.CraftReport)); // the WHOLE report relays once — never per-entry broadcasts
	}

	[Fact]
	public void GuestCraft_CarriedMaterialDestroyed_TransferTableRemoved()
	{
		// A carried material's destruction must leave the transfer table — the
		// ghost would otherwise resurrect the item on reconnect (the restore
		// merge replays the transfer entries).
		using var w = ItemSimWorld.Create();
		w.Spawn(w.G1, 42, WorldItem(42));
		w.Pickup(w.G1, 42, WorldItem(42));

		Assert.True(w.TransferredOf(w.G1, 42));
		w.Craft(w.G1, new CraftReportMsg { Entries = [Destroyed(42)] });
		w.Driver.Tick(33);

		Assert.False(w.TransferredOf(w.G1, 42), "the destroyed carried material leaves the transfer table");
	}

	[Fact]
	public void GuestCraft_CarriedMaterialDestroyed_RetiresTheSendersFactRowOnTheHostAndOnTheRelay()
	{
		// The craft report IS the destruction event for a carried row: both apply
		// halves retire the row, addressed by the owner the host attributed it to, so
		// the next 1 Hz character snapshot is not the first thing that announces the
		// disappearance. The relay's receivers cannot classify for themselves (their
		// tables are empty), so their retirement rides the host's CarriedRetire stamp.
		using var w = ItemSimWorld.Create();
		w.Spawn(w.G1, 42, WorldItem(42));
		w.Pickup(w.G1, 42, WorldItem(42));
		var hostRetired = new List<(ulong Owner, ulong ItemId)>();
		var relayRetired = new List<(ulong Owner, ulong ItemId)>();
		w.Host.Services.GetRequiredService<IItemControl>().CarriedItemRetired += (owner, id) => hostRetired.Add((owner, id));
		w.G2.Services.GetRequiredService<IItemControl>().CarriedItemRetired += (owner, id) => relayRetired.Add((owner, id));

		w.Craft(w.G1, new CraftReportMsg { Entries = [Destroyed(42)] });
		w.Driver.Tick(33);

		Assert.Contains((w.G1.SteamId, 42ul), hostRetired);
		Assert.Contains((w.G1.SteamId, 42ul), relayRetired);
		Assert.False(w.TransferredOf(w.G1, 42));
	}

	[Fact]
	public void GuestCraft_UntrackedEntryAnchoredByTheKernelRow_RetiresTheSendersFactRow()
	{
		// The lost-registration half: the host's transfer table no longer names the
		// item, but its kernel row still says the sender carries it, so the destroy is
		// attributable and the retirement is anchored — the report's own fact wins over
		// the missing registration instead of waiting for the next snapshot.
		using var w = ItemSimWorld.Create();
		w.Spawn(w.G1, 42, WorldItem(42));
		w.Pickup(w.G1, 42, WorldItem(42));
		w.Items.RemoveTransferredItem(w.G1.SteamId, 42); // the swallowed registration frame
		var hostRetired = new List<(ulong Owner, ulong ItemId)>();
		var relayRetired = new List<(ulong Owner, ulong ItemId)>();
		w.Host.Services.GetRequiredService<IItemControl>().CarriedItemRetired += (owner, id) => hostRetired.Add((owner, id));
		w.G2.Services.GetRequiredService<IItemControl>().CarriedItemRetired += (owner, id) => relayRetired.Add((owner, id));

		w.Craft(w.G1, new CraftReportMsg { Entries = [Destroyed(42)] });
		w.Driver.Tick(33);

		Assert.Contains((w.G1.SteamId, 42ul), hostRetired);
		Assert.Contains((w.G1.SteamId, 42ul), relayRetired);
	}

	[Fact]
	public void GuestCraft_FloorMaterialDestroyed_DoesNotRetireAFactRowAndTheRelayStillRemovesTheSceneCopy()
	{
		// The other side of the same distinction: a WORLD row has no clone fact-table
		// entry, and the relay's receivers act on their scene instead. A retirement
		// fired here would be a no-op at best; a scene removal skipped here would leave
		// the item standing on every viewer.
		using var w = ItemSimWorld.Create();
		w.Spawn(w.G1, 42, WorldItem(42));
		var hostRetired = new List<(ulong Owner, ulong ItemId)>();
		var relayRetired = new List<(ulong Owner, ulong ItemId)>();
		w.Host.Services.GetRequiredService<IItemControl>().CarriedItemRetired += (owner, id) => hostRetired.Add((owner, id));
		w.G2.Services.GetRequiredService<IItemControl>().CarriedItemRetired += (owner, id) => relayRetired.Add((owner, id));

		w.Craft(w.G1, new CraftReportMsg { Entries = [Destroyed(42)] });
		w.Driver.Tick(33);

		Assert.False(w.HostTable(42));
		Assert.Empty(hostRetired);
		Assert.Empty(relayRetired);
		Assert.Contains(42ul, w.DestroyedIds(w.G2)); // the stamped WorldDestroy route still removes the guest's scene copy
	}

	[Fact]
	public void HostCraft_CarriedMaterialDestroyed_RetiresTheHostsOwnKernelRow()
	{
		// The host has no clone fact table for itself, but the kernel row is the
		// authority its members' reports are judged against — and the in-craft destroy
		// claim keeps the ordinary destroy report off it, so the craft report is the one
		// event that can retire the row.
		using var w = ItemSimWorld.Create();
		var item = new CharacterItemMsg { InstanceId = 42, ItemId = "cloth", SlotIndex = 0 };
		Assert.True(w.StageKernelRow(
			w.Host.SteamId,
			42,
			"cloth",
			ItemLocation.Carried(new ActorId(w.Host.SteamId)),
			item));

		w.Host.Services.GetRequiredService<ICraftControl>().ReportCraft(new CraftReportMsg { Entries = [Destroyed(42)] });
		w.Driver.Tick(33);

		var row = w.KernelRow(42);
		Assert.True(row is not null, "the row this test staged disappeared from the kernel before the craft applied");
		Assert.Equal(ItemLocationKind.Terminal, row!.Value.Location.Kind);
	}

	[Fact]
	public void HostCraft_ChangedCarriedMaterial_DoesNotTerminateItsKernelRow()
	{
		// Only the Destroyed branch retires: a Changed entry leaves the host's
		// authority row where it is — the scene is the item's fact.
		using var w = ItemSimWorld.Create();
		var item = new CharacterItemMsg { InstanceId = 42, ItemId = "cloth", SlotIndex = 0 };
		Assert.True(w.StageKernelRow(
			w.Host.SteamId,
			42,
			"cloth",
			ItemLocation.Carried(new ActorId(w.Host.SteamId)),
			item));

		w.Host.Services.GetRequiredService<ICraftControl>().ReportCraft(new CraftReportMsg { Entries = [Changed(42, 0.4f)] });
		w.Driver.Tick(33);

		var row = w.KernelRow(42);
		Assert.True(row is not null, "a changed entry must not retire the authority row");
		Assert.Equal(ItemLocationKind.Carried, row!.Value.Location.Kind);
	}

	[Fact]
	public void GuestCraft_ChangedEntry_AdoptsConditionIntoTransferTable()
	{
		using var w = ItemSimWorld.Create();
		w.Spawn(w.G1, 42, WorldItem(42));
		w.Pickup(w.G1, 42, WorldItem(42));
		var hostRetired = new List<(ulong Owner, ulong ItemId)>();
		var relayRetired = new List<(ulong Owner, ulong ItemId)>();
		w.Host.Services.GetRequiredService<IItemControl>().CarriedItemRetired += (owner, id) => hostRetired.Add((owner, id));
		w.G2.Services.GetRequiredService<IItemControl>().CarriedItemRetired += (owner, id) => relayRetired.Add((owner, id));

		w.Craft(w.G1, new CraftReportMsg { Entries = [Changed(42, 0.4f)] });
		w.Driver.Tick(33);

		var entry = w.Items.GetTransferredItems(w.G1.SteamId).Single(e => e.Item.InstanceId == 42);
		Assert.Equal(0.4f, entry.Item.Condition); // the protobuf float round-trip preserves the exact bits
		Assert.Empty(hostRetired); // only a Destroyed entry retires a carried row
		Assert.Empty(relayRetired);
	}

	[Fact]
	public void GuestCraft_StaleTransferCannotChangeAnotherHoldersContents()
	{
		using var w = ItemSimWorld.Create();
		var holder = new ActorId(w.G2.SteamId);
		var former = new ActorId(w.G1.SteamId);
		var pack = Product(51, "duffelbag");
		var vessel = Product(52, "canteen");
		Assert.True(w.StageKernelRow(holder.Value, 51, pack.ItemId, ItemLocation.Carried(holder), pack));
		Assert.True(w.StageKernelRow(former.Value, 52, vessel.ItemId, ItemLocation.Contained(former, 51), vessel));
		w.Items.RegisterTransferredItem(former.Value, 52, vessel);
		var changed = Changed(52, 0.25f);
		changed.Item.ItemId = vessel.ItemId;
		w.Craft(w.G1, new CraftReportMsg { Entries = [changed] });
		w.Driver.Tick(33);
		Assert.Equal(1f, w.KernelRow(52)!.Value.Data.Condition);
		Assert.DoesNotContain(w.CarriedEvents(w.G2), e => e.Owner == former.Value);
	}

	[Theory]
	[InlineData(true, false)]
	[InlineData(false, false)]
	[InlineData(true, true)]
	[InlineData(false, true)]
	public void Craft_DrainedVesselRetainsItsSlotAndUpdatesItsWholeTree(bool asHost, bool nested)
	{
		using var w = ItemSimWorld.Create();
		var crafter = asHost ? w.Host : w.G1;
		var craft = crafter.Services.GetRequiredService<ICraftControl>();
		var vessel = Product(42, "canteen");
		vessel.SlotIndex = nested ? -6 : 0;
		vessel.Liquids = [new() { LiquidId = "biochem", Amount = 30f }];
		var root = vessel;
		if (nested)
		{
			root = Product(43, "duffelbag");
			root.SlotIndex = -6;
			root.Contents = [vessel, Product(44, "bandage")];
		}
		craft.ReportCraft(new CraftReportMsg { Products = [root] });
		w.Driver.Tick(33);
		var visible = new List<CharacterItemMsg>();
		w.Host.Services.GetRequiredService<IItemControl>().ItemCarriedSyncReceived += (_, item, _) => visible.Add(item);
		var digest = Product(42, "canteen");
		digest.SlotIndex = -1;
		digest.Liquids = [new() { LiquidId = "biochem", Amount = 20f }];
		craft.ReportCraft(new CraftReportMsg { Entries = [new() { Item = digest, Disposition = CraftEntryDisposition.Changed }] });
		w.Driver.Tick(33);

		var row = w.KernelRow(42)!.Value;
		Assert.Equal(20f, Assert.Single(row.Data.Liquids).Amount);
		Assert.Equal(vessel.SlotIndex, row.Data.SlotIndex);
		Assert.Equal(nested ? ItemLocationKind.Contained : ItemLocationKind.Carried, row.Location.Kind);
		if (!asHost)
		{
			CheckRoot(Assert.Single(visible));
			w.CarriedSet(crafter, root);
			w.Driver.Tick(33);
		}
		CheckRoot(Assert.Single(w.Items.GetTransferredItems(crafter.SteamId)).Item);
		CheckRoot(w.CarriedEvents(w.G2).Last(e => e.Owner == crafter.SteamId).Item);

		void CheckRoot(CharacterItemMsg actual)
		{
			Assert.Equal(root.InstanceId, actual.InstanceId);
			Assert.Equal(root.SlotIndex, actual.SlotIndex);
			if (nested)
			{
				Assert.Equal([42UL, 44UL], actual.Contents.Select(i => i.InstanceId));
			}
			Assert.Equal(20f, Assert.Single((nested ? actual.Contents[0] : actual).Liquids).Amount);
		}
	}

	[Fact]
	public void GuestCraft_Products_RegisteredInTransferTable()
	{
		using var w = ItemSimWorld.Create();

		w.Craft(w.G1, new CraftReportMsg { Products = [Product(44), Product(45, "gun")] });
		w.Driver.Tick(33);

		Assert.True(w.TransferredOf(w.G1, 44));
		Assert.True(w.TransferredOf(w.G1, 45));
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void Craft_PouchAndSlotProductsKeepTheirNativeLocations(bool asHost)
	{
		using var w = ItemSimWorld.Create();
		var crafter = asHost ? w.Host : w.G1;
		var owner = new ActorId(crafter.SteamId);
		var pouch = Product(410, "materialpouch");
		pouch.SlotIndex = -6;
		CharacterItemMsg[] sheets = [Product(411, "titaniumsheet"), Product(412, "titaniumsheet")];
		foreach (var sheet in sheets)
		{
			sheet.SlotIndex = pouch.SlotIndex;
			pouch.Contents.Add(sheet);
		}

		var overflow = Product(413, "titaniumsheet");
		var report = new CraftReportMsg { Products = [pouch, overflow] };
		var craft = crafter.Services.GetRequiredService<ICraftControl>();
		craft.ReportCraft(report);
		w.Driver.Tick(33);

		Assert.Equal(ItemLocation.Carried(owner), w.KernelRow(410)!.Value.Location);
		Assert.Equal(ItemLocation.Carried(owner), w.KernelRow(413)!.Value.Location);
		Assert.Equal(3, w.KernelRow(413)!.Value.Data.SlotIndex);
		foreach (var sheet in sheets)
		{
			Assert.Equal(ItemLocation.Contained(owner, 410), w.KernelRow(sheet.InstanceId)!.Value.Location);
			Assert.False(w.TransferredOf(crafter, sheet.InstanceId));
		}

		var view = w.CarriedEvents(w.G2);
		Assert.DoesNotContain(view, e => e.Item.InstanceId is 411 or 412);
		var bag = view.Last(e => e.Owner == crafter.SteamId && e.Item.InstanceId == 410).Item;
		Assert.Equal(-6, bag.SlotIndex);
		Assert.Equal([411UL, 412UL], bag.Contents.Select(child => child.InstanceId));
		Assert.Equal(1, w.ReceivedCount(w.G2, NetMsg.CraftReport));
		Assert.Equal(asHost ? 1 : 0, w.ReceivedCount(w.G1, NetMsg.CraftReport));

		var kernel = w.Host.Services.GetRequiredService<ItemKernelAuthority>();
		var revision = kernel.CurrentGlobalRevision;
		craft.ReportCraft(report);
		w.Driver.Tick(33);
		Assert.Equal(revision, kernel.CurrentGlobalRevision);
	}

	[Fact]
	public void GuestCraft_TransferredPouchRetiresItsIngredientAndKeepsExistingSiblings()
	{
		using var w = ItemSimWorld.Create();
		var guest = w.G1.SteamId;
		var pouch = Product(420, "materialpouch");
		pouch.SlotIndex = -6;
		Assert.True(w.StageKernelRow(guest, 420, pouch.ItemId, ItemLocation.Carried(new ActorId(guest)), pouch));
		var original = new ActorId(w.G2.SteamId);
		var ingredient = Product(421, "titaniumslab");
		var kept = Product(422, "woodpanel");
		kept.Condition = 0.5f;
		kept.Label = "kept";
		Assert.True(w.StageKernelRow(original.Value, 421, ingredient.ItemId, ItemLocation.Contained(original, 420), ingredient));
		Assert.True(w.StageKernelRow(original.Value, 422, kept.ItemId, ItemLocation.Contained(original, 420), kept));
		var sheet = Product(423, "titaniumsheet");
		sheet.SlotIndex = -6;
		pouch.Contents = [Product(422, "woodpanel"), sheet];
		var removals = new List<ulong>();
		w.G2.Services.GetRequiredService<IItemControl>().CarriedItemRetired += (_, id) => removals.Add(id);
		w.Craft(w.G1, new CraftReportMsg
		{
			Entries = [new CraftEntryMsg { Disposition = CraftEntryDisposition.Destroyed, Item = ingredient }],
			Products = [pouch],
		});
		w.Driver.Tick(33);

		Assert.Equal(421UL, Assert.Single(removals));
		Assert.Equal(ItemLocationKind.Terminal, w.KernelRow(421)!.Value.Location.Kind);
		Assert.Equal(ItemLocation.Contained(new ActorId(guest), 420), w.KernelRow(423)!.Value.Location);
		var restored = Assert.Single(w.Items.GetTransferredItems(guest)).Item;
		Assert.Equal([422UL, 423UL], restored.Contents.Select(child => child.InstanceId));
		var relay = w.CarriedEvents(w.G2).Last(e => e.Owner == guest && e.Item.InstanceId == 420).Item;
		Assert.Equal([422UL, 423UL], relay.Contents.Select(child => child.InstanceId));
		Assert.Equal(0.5f, relay.Contents[0].Condition);
		Assert.Equal("kept", relay.Contents[0].Label);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void Craft_StaleTransferCannotRegisterProductsOrConsumeMaterialsInAnotherPlayersPouch(bool asHost)
	{
		using var w = ItemSimWorld.Create();
		var crafter = asHost ? w.Host : w.G1;
		var pouch = Product(430, "materialpouch");
		var child = Product(431, "titaniumslab");
		var previous = new ActorId(crafter.SteamId);
		Assert.True(w.StageKernelRow(w.G2.SteamId, 430, pouch.ItemId, ItemLocation.Carried(new ActorId(w.G2.SteamId)), pouch));
		Assert.True(w.StageKernelRow(previous.Value, 431, child.ItemId, ItemLocation.Contained(previous, 430), child));
		w.Items.RegisterTransferredItem(previous.Value, 431, child);
		var removals = new List<ulong>();
		w.G2.Services.GetRequiredService<IItemControl>().CarriedItemRetired += (_, id) => removals.Add(id);
		pouch.Contents = [Product(432, "titaniumsheet")];
		var stale = Destroyed(431);
		stale.ApplyKind = CraftApplyKind.CarriedRetire;
		crafter.Services.GetRequiredService<ICraftControl>().ReportCraft(new CraftReportMsg { Entries = [stale], Products = [pouch] });
		w.Driver.Tick(33);

		Assert.Null(w.KernelRow(432));
		Assert.Equal(ItemLocation.Contained(previous, 430), w.KernelRow(431)!.Value.Location);
		Assert.Empty(removals);
		Assert.DoesNotContain(w.CarriedEvents(w.G2), e => e.Owner == previous.Value);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void Craft_SlotProductLeavesNoConsumedIngredientInTheRestoredPouch(bool asHost)
	{
		using var w = ItemSimWorld.Create();
		var crafter = asHost ? w.Host : w.G1;
		var craft = crafter.Services.GetRequiredService<ICraftControl>();
		var pouch = Product(440, "materialpouch");
		pouch.SlotIndex = -6;
		pouch.Contents = [Product(441, "cloth")];
		craft.ReportCraft(new CraftReportMsg { Products = [pouch] });
		w.Driver.Tick(33);
		Assert.Single(Assert.Single(w.Items.GetTransferredItems(crafter.SteamId)).Item.Contents);

		craft.ReportCraft(new CraftReportMsg { Entries = [Destroyed(441)], Products = [Product(442)] });
		w.Driver.Tick(33);

		Assert.Equal(ItemLocationKind.Terminal, w.KernelRow(441)!.Value.Location.Kind);
		Assert.Equal(ItemLocation.Carried(new ActorId(crafter.SteamId)), w.KernelRow(442)!.Value.Location);
		Assert.Empty(w.Items.GetTransferredItems(crafter.SteamId).Single(row => row.Item.InstanceId == 440).Item.Contents);
	}

	[Fact]
	public void GuestCraft_WorldChanged_FiresCorrectionWithTheReducedCondition()
	{
		// A destroyItem=false floor material (knife, cloth — 99 recipes use
		// them) leaves the world with a reduced condition: the host's table and
		// scene copy must adopt it, and the correction event is the scene
		// channel (ItemApplication.OnItemCorrection on every side).
		using var w = ItemSimWorld.Create();
		w.Spawn(w.G1, 42, WorldItem(42));
		var corrections = new List<CharacterItemMsg>();
		w.Host.Services.GetRequiredService<IItemControl>().ItemCorrectionReceived += corrections.Add;

		w.Craft(w.G1, new CraftReportMsg { Entries = [Changed(42, 0.6f)] });
		w.Driver.Tick(33);

		var correction = Assert.Single(corrections);
		Assert.Equal(42ul, correction.InstanceId);
		Assert.Equal(0.6f, correction.Condition);
		Assert.True(w.HostTable(42), "the world item stays in the table (its condition changed, it was not consumed)");
	}

	[Fact]
	public void GuestCraft_DuplicateReport_IsIdempotent()
	{
		// A Steam-reliable retransmit re-applies the same report: every apply
		// step is idempotent (table removes no-op, registration overwrites) —
		// no reject, no crash, the state lands once.
		using var w = ItemSimWorld.Create();
		w.Spawn(w.G1, 42, WorldItem(42));
		w.Pickup(w.G1, 42, WorldItem(42));

		w.Craft(w.G1, new CraftReportMsg { Entries = [Destroyed(42)], Products = [Product(44)] });
		w.Craft(w.G1, new CraftReportMsg { Entries = [Destroyed(42)], Products = [Product(44)] });
		w.Driver.Tick(33);

		Assert.False(w.TransferredOf(w.G1, 42));
		Assert.True(w.TransferredOf(w.G1, 44));
		Assert.Empty(w.Rejects(w.G1));
	}

	[Fact]
	public void GuestCraft_UnknownEntries_SkippedNoReject()
	{
		// Never rejected (the consumption is irreversible on the sender — a
		// race with another guest's pickup): the untracked entry skips with a
		// warning, and the known entries still apply.
		using var w = ItemSimWorld.Create();
		w.Spawn(w.G1, 42, WorldItem(42));

		w.Craft(w.G1, new CraftReportMsg { Entries = [Destroyed(42), Destroyed(999)], Products = [Product(44)] });
		w.Driver.Tick(33);

		Assert.False(w.HostTable(42));
		Assert.True(w.TransferredOf(w.G1, 44));
		Assert.Empty(w.Rejects(w.G1));
	}

	[Fact]
	public void GuestCraft_RaceWithOtherGuestsPickup_CraftFirst_PickupRefused()
	{
		using var w = ItemSimWorld.Create();
		w.Spawn(w.G1, 42, WorldItem(42));

		w.Craft(w.G1, new CraftReportMsg { Entries = [Destroyed(42)] });
		w.Pickup(w.G2, 42, WorldItem(42)); // the losing pickup after the craft consumed the item
		w.Driver.Tick(33);
		w.Driver.Tick(600); // the unknown claim waits out the bounded pending-pickup hold, then rejects

		Assert.False(w.HostTable(42));
		var reject = Assert.Single(w.Rejects(w.G2));
		Assert.Equal(42ul, reject.ItemId);
	}

	[Fact]
	public void GuestCraft_RaceWithOtherGuestsPickup_PickupFirst_CraftEntrySkipped()
	{
		using var w = ItemSimWorld.Create();
		w.Spawn(w.G1, 42, WorldItem(42));
		w.Pickup(w.G2, 42, WorldItem(42)); // G2 wins the item first
		var retired = new List<(ulong Owner, ulong ItemId)>();
		w.Host.Services.GetRequiredService<IItemControl>().CarriedItemRetired += (owner, id) => retired.Add((owner, id));
		w.G2.Services.GetRequiredService<IItemControl>().CarriedItemRetired += (owner, id) => retired.Add((owner, id));

		w.Craft(w.G1, new CraftReportMsg { Entries = [Destroyed(42)] });
		w.Driver.Tick(33);

		Assert.True(w.TransferredOf(w.G2, 42), "the winner's transfer entry survives — the craft's unknown entry skips");
		Assert.Empty(w.Rejects(w.G1));
		Assert.Empty(retired); // and it must never retire the winner's fact row: the id is not the reporter's
	}

	[Fact]
	public void HostCraft_BroadcastsToBothGuests_AndAppliesItsOwnWorldTable()
	{
		using var w = ItemSimWorld.Create();
		w.Spawn(w.G1, 42, WorldItem(42));

		w.Host.Services.GetRequiredService<ICraftControl>().ReportCraft(
			new CraftReportMsg { Entries = [Destroyed(42)], Products = [Product(44)] });
		w.Driver.Tick(33);

		Assert.False(w.HostTable(42), "the host's own craft removes the consumed floor material from its own table");
		Assert.Contains(42ul, w.DestroyedIds(w.G2)); // the own branch's WorldDestroy stamp still removes the guests' scene copy
		Assert.Equal(1, w.ReceivedCount(w.G1, NetMsg.CraftReport));
		Assert.Equal(1, w.ReceivedCount(w.G2, NetMsg.CraftReport));
	}

	[Fact]
	public void RecipeUnlock_GuestReport_RelaysExcludingSource_EventEverywhereElse()
	{
		using var w = ItemSimWorld.Create();
		var hostUnlocks = 0;
		var g2Unlocks = 0;
		w.Host.Services.GetRequiredService<ICraftControl>().RecipeUnlockReceived += _ => hostUnlocks++;
		w.G2.Services.GetRequiredService<ICraftControl>().RecipeUnlockReceived += _ => g2Unlocks++;

		w.Unlock(w.G1, 3);
		w.Driver.Tick(33);

		Assert.Equal(1, hostUnlocks);
		Assert.Equal(1, g2Unlocks);
		Assert.Equal(0, w.ReceivedCount(w.G1, NetMsg.RecipeUnlock)); // the source is excluded — its own static was set by the game's useAction
		Assert.Equal(1, w.ReceivedCount(w.G2, NetMsg.RecipeUnlock));
	}

	[Fact]
	public void RecipeUnlock_HostOwn_BroadcastsToBothGuests()
	{
		using var w = ItemSimWorld.Create();
		var g1Unlocks = 0;
		var g2Unlocks = 0;
		w.G1.Services.GetRequiredService<ICraftControl>().RecipeUnlockReceived += _ => g1Unlocks++;
		w.G2.Services.GetRequiredService<ICraftControl>().RecipeUnlockReceived += _ => g2Unlocks++;

		w.Host.Services.GetRequiredService<ICraftControl>().SendRecipeUnlock(3);
		w.Driver.Tick(33);

		Assert.Equal(1, g1Unlocks);
		Assert.Equal(1, g2Unlocks);
		Assert.Equal(1, w.ReceivedCount(w.G1, NetMsg.RecipeUnlock));
		Assert.Equal(1, w.ReceivedCount(w.G2, NetMsg.RecipeUnlock));
	}
}
