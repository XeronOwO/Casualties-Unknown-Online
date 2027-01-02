using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Items;

/// <summary>
/// The carried-inventory registration (sync-coverage audit row I8), both sides: a
/// guest's <c>CarriedInventory</c> is an ABSOLUTE statement of the item ids it
/// self-assigned and the host turns it into transfer-table entries; the HOST also
/// registers its OWN carried set in its own authority (the last three facts here),
/// so its untouched supplies have rows and ids from world entry. The member's report
/// is therefore REPEATABLE by design — a swallowed frame is healed by a later one —
/// so the host's half must be registration-only: it learns ids it does not know and
/// never rolls back a record the host has already arbitrated, and it never adopts an
/// id the kernel places with somebody else or has already terminated.
/// </summary>
[Trait("Category", "Integration")]
public class CarriedInventoryRegistrationTests
{
	private static CharacterItemMsg Item(ulong instanceId, string definitionId = "bandage", float condition = 1f) => new()
	{
		InstanceId = instanceId,
		ItemId = definitionId,
		Condition = condition,
		Contents = [],
	};

	private static void Register(TestNode guest, params CharacterItemMsg[] items) =>
		guest.Services.GetRequiredService<IItemControl>().SendCarriedInventory(items);

	[Fact]
	public void NewPackedGear_RegistersAsOneTreeAndKeepsItsOwnerOnBothPeers()
	{
		using var w = ItemSimWorld.Create();
		Register(w.G1, Item(101));
		w.Driver.Tick(50);
		var kernel = w.Host.Services.GetRequiredService<ItemKernelAuthority>();
		var commits = 0;
		kernel.BatchCommitted += _ => commits++;
		var belt = Item(202, "bandolier");
		belt.SlotIndex = -3;
		for (ulong i = 1; i <= 60; i++)
		{
			belt.Contents.Add(Item(202 + i, "12gauge"));
		}
		Register(w.G1, Item(101), belt);
		w.Driver.Tick(100);
		Assert.Equal(1, commits);
		foreach (var node in new[] { w.Host, w.G1, w.G2 })
		{
			var facts = node.Services.GetRequiredService<ItemKernelAuthority>();
			Assert.Equal(ItemLocationKind.Carried, facts.FindItem(202)!.Value.Location.Kind);
			foreach (var shell in belt.Contents)
			{
				var location = facts.FindItem(shell.InstanceId)!.Value.Location;
				Assert.Equal(ItemLocationKind.Contained, location.Kind);
				Assert.Equal(202UL, location.ParentItemId);
				Assert.Equal(w.G1.SteamId, location.Owner.Value);
			}
		}
		Register(w.G1, belt);
		w.Driver.Tick(100);
		Assert.Equal(1, commits);
	}

	[Fact]
	public void NewBagCannotClaimAnExistingOrRefusedChildAlongsideNewContents()
	{
		using var w = ItemSimWorld.Create();
		Register(w.G2, Item(302));
		w.Driver.Tick(50);
		w.Host.Services.GetRequiredService<RefusedItemCreations>().Record(303, RejectionReason.Conflict);
		var bag = Item(301, "trashbag");
		bag.Contents.AddRange([Item(302), Item(303), Item(304), Item(304), Item(0)]);
		Register(w.G1, bag);
		w.Driver.Tick(100);
		Assert.Equal(w.G2.SteamId, w.KernelRow(302)!.Value.Location.Owner.Value);
		Assert.Null(w.KernelRow(303));
		Assert.Null(w.KernelRow(0));
		var child = Assert.Single(Transferred(w, w.G1, 301)!.Contents);
		Assert.Equal(304UL, child.InstanceId);
	}

	private static CharacterItemMsg? Transferred(ItemSimWorld world, TestNode guest, ulong itemId)
	{
		foreach (var entry in world.Items.GetTransferredItems(guest.SteamId))
		{
			if (entry.Item.InstanceId == itemId)
			{
				return entry.Item;
			}
		}

		return null;
	}

	[Fact]
	public void RepeatedRegistration_DoesNotRollBackTheHostsArbitratedEntry()
	{
		using var w = ItemSimWorld.Create();
		Register(w.G1, Item(101));
		w.Driver.Tick(50);

		// The host's entry is the arbitrated record: a cross-player heal consumed
		// part of the item's condition (ItemArbitration.UpdateTransferredItem —
		// the reconnect restore merges this entry over the snapshot).
		w.Host.Services.GetRequiredService<ItemArbitration>().UpdateTransferredItem(
			w.G1.SteamId, 101, Item(101, condition: 0.2f));

		// The guest's re-report carries its own local copy, which has not caught
		// up yet — a registration learns ids, it does not overrule the record.
		Register(w.G1, Item(101));
		w.Driver.Tick(50);

		var entry = Transferred(w, w.G1, 101);
		Assert.True(entry is not null, "the already-registered id must stay in the transfer table");
		Assert.True(entry!.Condition == 0.2f, $"the host's arbitrated condition must survive a re-report, got {entry.Condition}");

		// The kernel is the same record: a registration states IDS, never state — the
		// guest's state channels (use/slot/container reports) are the ones that carry
		// state, so a repeat must not roll the kernel back either.
		var kernel = w.Host.Services.GetRequiredService<ItemKernelAuthority>().FindItem(101);
		Assert.True(kernel is not null, "the registration spawned the carried fact");
		Assert.True(
			ItemKernelAuthority.ToCharacterItem(kernel!.Value).Condition == 0.2f,
			"the kernel's authoritative condition must survive a re-report too");
	}

	/// <summary>
	/// A carried container's CONTENTS are part of the statement: the capture walks the tree
	/// (<c>ItemStateCodec.CaptureItem</c>) and this host adopts a child only when an instance id names
	/// it. That pair is what a give from inside a carried container relies on — the host has to hold a
	/// judged row for the item the claim names, and before the reporter stamped contained children the
	/// row did not exist. This pins the HOST half (the client half is the Unity-typed capture).
	/// </summary>
	[Fact]
	public void ContainedChildren_WithInstanceIds_LandAsTheMembersOwnRows()
	{
		using var w = ItemSimWorld.Create();
		var bag = Item(201, "trashbag");
		bag.Contents.Add(Item(202, "bandage", condition: 0.5f));
		bag.Contents.Add(Item(203, "waterbottle"));

		Register(w.G1, bag);
		w.Driver.Tick(50);

		var child = w.KernelRow(202);
		Assert.True(child is not null, "the contained child the statement names must have a judged row");
		Assert.Equal(ItemLocationKind.Contained, child!.Value.Location.Kind);
		Assert.Equal(w.G1.SteamId, child.Value.Location.Owner.Value);
		Assert.Equal(201UL, child.Value.Location.ParentItemId);
		Assert.Equal(0.5f, child.Value.Data.Condition);
		Assert.True(w.KernelRow(203) is not null, "the second child lands too");
	}

	/// <summary>
	/// The host's OWN carried inventory owes the registration a member's client sends — written by
	/// the host itself, because nobody else can state its authority: before this a host item the
	/// player had not used, moved or dropped yet had no row and no instance id, so no data verb and
	/// no member's record could name it.
	/// </summary>
	[Fact]
	public void HostRegistration_WritesTheHostsOwnCarriedRowAndTheMembersReplayIt()
	{
		using var w = ItemSimWorld.Create();
		var items = w.Host.Services.GetRequiredService<IItemControl>();

		items.ArmCarriedInventoryRegistration("world entry");
		Assert.True(items.IsCarriedInventoryRegistrationDue(), "a world entry owes the host's own registration");

		items.SendCarriedInventory([Item(101)]);

		Assert.False(items.IsCarriedInventoryRegistrationDue(), "the registration is one shot per world entry");
		var row = w.KernelRow(101);
		Assert.True(row is not null, "the host's own item now has a row");
		Assert.Equal(ItemLocationKind.Carried, row!.Value.Location.Kind);
		Assert.Equal(w.Host.SteamId, row.Value.Location.Owner.Value);

		// The row is committed to the kernel, and that batch is what a member's replay reads.
		w.Driver.Tick(50);
		var onMember = w.G1.Services.GetRequiredService<ItemKernelAuthority>().FindItem(101);
		Assert.True(onMember is not null, "the member's replay carries the host's row");
		Assert.Equal(w.Host.SteamId, onMember!.Value.Location.Owner.Value);
	}

	[Fact]
	public void HostRegistration_WithoutAnArm_WritesNothing()
	{
		using var w = ItemSimWorld.Create();
		var items = w.Host.Services.GetRequiredService<IItemControl>();

		Assert.False(items.IsCarriedInventoryRegistrationDue());
		items.SendCarriedInventory([Item(101)]);

		Assert.Null(w.KernelRow(101));
	}

	[Fact]
	public void HostRegistration_IsOwedOnce_SoALaterSendCannotRewriteTheRow()
	{
		using var w = ItemSimWorld.Create();
		var items = w.Host.Services.GetRequiredService<IItemControl>();
		items.ArmCarriedInventoryRegistration("world entry");
		items.SendCarriedInventory([Item(101, condition: 0.9f)]);

		// No new arm: the debt is spent, so a capture the pump happens to produce again is not a
		// second registration.
		items.SendCarriedInventory([Item(101, condition: 0.1f)]);

		Assert.Equal(0.9f, w.KernelRow(101)!.Value.Data.Condition);
	}

	[Fact]
	public void RegistrationOfADestroyedId_DoesNotResurrectTheEntry()
	{
		using var w = ItemSimWorld.Create();
		w.Spawn(w.G1, 42, Item(42));
		w.Pickup(w.G1, 42);
		w.Destroy(w.G1, 42);
		w.Driver.Tick(50);
		Assert.False(w.TransferredOf(w.G1, 42), "the destroy removed the item from the transfer table");

		// A stale re-report (the guest's local destroy has not reached the host, or
		// its capture predates it) must not revive a terminal fact: the kernel holds
		// item 42 as Terminal, and the reconnect restore would resurrect the ghost.
		Register(w.G1, Item(42));
		w.Driver.Tick(50);

		Assert.False(w.TransferredOf(w.G1, 42), "a terminal item id must never re-enter the transfer table");
	}

	[Fact]
	public void RegistrationOfAnotherGuestsItem_IsNotAdopted()
	{
		using var w = ItemSimWorld.Create();
		w.Spawn(w.G1, 42, Item(42));
		w.Pickup(w.G1, 42);
		w.Driver.Tick(50);
		Assert.True(w.TransferredOf(w.G1, 42), "the pickup registered the item for its owner");

		// The kernel is the carried-ownership authority; a registration for an id it
		// already places with another guest is a divergence, not a second owner.
		Register(w.G2, Item(42));
		w.Driver.Tick(50);

		Assert.False(w.TransferredOf(w.G2, 42), "another guest's carried item must not be adopted twice");
		Assert.True(w.TransferredOf(w.G1, 42), "the owner's entry must stay untouched");
	}

	[Fact]
	public void SwallowedRegistration_ConvergesOnTheDenseReReport()
	{
		using var w = ItemSimWorld.Create();
		var items = w.G1.Services.GetRequiredService<IItemControl>();

		// The guest's world generation finished: the window opens, and the lazy-P2P
		// swallow window eats every CarriedInventory frame on the way to the host.
		w.Driver.Network.SetFaults(w.G1.SteamId, w.Host.SteamId, new LinkFaults { DropMessageId = NetMsg.CarriedInventory });
		items.ArmCarriedInventoryRegistration("the local generation finished");
		Pump(w, w.G1, [Item(101), Item(102)], 500);
		Assert.False(w.TransferredOf(w.G1, 101), "the swallowed registration left the host without a record");

		// The window closes: the next dense re-report carries the same absolute set.
		w.Driver.Network.SetFaults(w.G1.SteamId, w.Host.SteamId, new LinkFaults());
		Pump(w, w.G1, [Item(101), Item(102)], 6_000);

		Assert.True(w.TransferredOf(w.G1, 101), "the re-report must register the first starting supply");
		Assert.True(w.TransferredOf(w.G1, 102), "the re-report must register the second starting supply");
	}

	[Fact]
	public void Rejoin_ReRegistersOnce_WithoutDuplicatingTheEntry()
	{
		using var w = ItemSimWorld.Create();
		Register(w.G1, Item(101));
		w.Driver.Tick(50);
		Assert.True(w.TransferredOf(w.G1, 101), "the first registration registered the id");

		// The host's registration went missing (the reconnect restore rebuilds this
		// record) and the guest rejoined: its join edge is the watermark grant.
		w.Host.Services.GetRequiredService<ItemArbitration>().ClearTransferred();
		var items = w.G1.Services.GetRequiredService<IItemControl>();
		items.ArmCarriedInventoryRegistration("the host granted the id watermark (join/reconnect)");
		Pump(w, w.G1, [Item(101)], 500);

		Assert.True(w.TransferredOf(w.G1, 101), "the join edge re-registers the carried set");
		Assert.True(w.Items.GetTransferredItems(w.G1.SteamId).Count == 1, "the rebuild must stay exactly one entry per id");
	}

	[Fact]
	public void TwoGuests_KeepSeparateTables()
	{
		using var w = ItemSimWorld.Create();

		// The id space is (counter << 32) | SteamId: the same counter on two guests is
		// two different ids, and each guest's table stands on its own.
		var g1Id = (1UL << 32) | 2001;
		var g2Id = (1UL << 32) | 3001;
		Register(w.G1, Item(g1Id));
		Register(w.G2, Item(g2Id));
		w.Driver.Tick(50);

		Assert.True(w.TransferredOf(w.G1, g1Id), "G1 owns its allocation");
		Assert.True(w.TransferredOf(w.G2, g2Id), "G2 owns its own allocation of the same counter");
		Assert.False(w.TransferredOf(w.G1, g2Id), "one guest's registration never leaks into the other's table");
	}

	[Fact]
	public void RegistrationBeforeTheItemFact_ArbitratesTheLaterReport()
	{
		using var w = ItemSimWorld.Create();
		Register(w.G1, Item(101, condition: 1f));
		w.Driver.Tick(50);

		// The registration is the item's first fact: the guest's next report about it
		// is arbitrated against the entry instead of falling through to the no-entry
		// path, so the reported condition is adopted.
		w.Use(w.G1, 101, Item(101, condition: 0.5f));
		w.Driver.Tick(50);

		var entry = Transferred(w, w.G1, 101);
		Assert.True(entry is not null, "the registered id keeps its transfer-table entry");
		Assert.True(entry!.Condition == 0.5f, $"the use report must be arbitrated against the entry, got {entry.Condition}");
	}

	[Fact]
	public void EmptyCapture_SpendsTheWindowStep_SoThePumpDoesNotReCaptureEveryFrame()
	{
		using var w = ItemSimWorld.Create();
		var items = w.G1.Services.GetRequiredService<IItemControl>();

		items.ArmCarriedInventoryRegistration("the local generation finished");
		Assert.True(items.IsCarriedInventoryRegistrationDue(), "an opened window is due at once");

		items.SendCarriedInventory([]); // the guest carries nothing (yet)
		Assert.False(items.IsCarriedInventoryRegistrationDue(), "an empty capture still spends the step");

		w.Driver.Tick(5_000);
		Assert.True(items.IsCarriedInventoryRegistrationDue(), "the next dense step is due one interval later");
	}

	[Fact]
	public void AnIdThatAppearsAfterTheFirstReport_ConvergesOnTheNextReport()
	{
		using var w = ItemSimWorld.Create();
		var items = w.G1.Services.GetRequiredService<IItemControl>();
		var carried = new List<CharacterItemMsg> { Item(101) };

		items.ArmCarriedInventoryRegistration("the local generation finished");
		Pump(w, w.G1, carried, 500);
		Assert.True(w.TransferredOf(w.G1, 101), "the first step of the window registered the starting supply");

		// The host's record is gone (the registration frame was swallowed) and the guest has
		// since self-assigned another id (a crafted product, an item unloaded from a
		// container). The production capture states the CURRENT set, so the next report
		// carries both ids.
		w.Host.Services.GetRequiredService<ItemArbitration>().ClearTransferred();
		carried.Add(Item(202));
		Pump(w, w.G1, carried, 6_000);

		Assert.True(w.TransferredOf(w.G1, 101), "the re-report re-registered the starting supply");
		Assert.True(w.TransferredOf(w.G1, 202), "an id that appears after the first report converges on the next report");
	}

	[Fact]
	public void APickedUpItem_IsPartOfTheCurrentSet_WithoutADuplicateEntry()
	{
		using var w = ItemSimWorld.Create();
		w.Spawn(w.G1, 42, Item(42));
		w.Pickup(w.G1, 42);
		w.Driver.Tick(50);
		Assert.True(w.TransferredOf(w.G1, 42), "the pickup registered the world item for the picker");

		// The current set contains host-known ids as well — the capture states every
		// authoritative item of the body, bound or not — so a repeat reports this one too,
		// and it must stay exactly one entry.
		Register(w.G1, Item(42));
		w.Driver.Tick(50);

		var entries = 0;
		foreach (var transferred in w.Items.GetTransferredItems(w.G1.SteamId))
		{
			if (transferred.Item.InstanceId == 42)
			{
				entries++;
			}
		}

		Assert.True(entries == 1, $"a host-known id keeps exactly one entry after a repeat, got {entries}");
	}

	[Fact]
	public void OnlyCurrentCarriedRowsConflictWithAnEmptyRegistration()
	{
		var recorder = new RecordingLoggerFactory();
		using var w = ItemSimWorld.Create(s => s.AddSingleton<ILoggerFactory>(recorder));
		var items = w.G1.Services.GetRequiredService<IItemControl>();
		items.ArmCarriedInventoryRegistration("fresh world");
		items.SendCarriedInventory([Item(101)]);
		w.Driver.Tick(100);

		items.SendCarriedInventory([]);
		items.SendCarriedInventory([]);
		Assert.Equal(2, Warnings());

		items.SendItemDestroyed(101);
		w.Driver.Tick(100);
		items.SendCarriedInventory([]);
		Assert.Equal(2, Warnings());

		int Warnings() => recorder.Entries.Count(entry => entry.Level == LogLevel.Warning && entry.Message.Contains("captured nothing"));
	}

	[Fact]
	public void AnEmptyCaptureBeforeAnyRegistration_IsNotWarned()
	{
		var recorder = new RecordingLoggerFactory();
		using var w = ItemSimWorld.Create(s => s.AddSingleton<ILoggerFactory>(recorder));
		var items = w.G1.Services.GetRequiredService<IItemControl>();

		items.ArmCarriedInventoryRegistration("the local generation finished");
		items.SendCarriedInventory([]);
		items.SendCarriedInventory([]);

		var named = recorder.Entries.Where(entry => entry.Level == LogLevel.Warning && entry.Message.Contains("captured nothing")).ToList();
		Assert.True(named.Count == 0, $"a capture that never had anything to state must not warn, got {named.Count}");
	}

	[Fact]
	public void TheWindowsOpeningStep_StatesAnEmptySet_SoTheHostJudgesIt()
	{
		// An empty set is a STATEMENT, not silence: the host judges "has this member
		// stated what it carries" from the report, and a window-opening report that is
		// never sent would leave that question open for the whole session — the window
		// in which a report may still materialize an item the member never claimed.
		using var w = ItemSimWorld.Create();
		var items = w.G1.Services.GetRequiredService<IItemControl>();
		var facts = w.Host.Services.GetRequiredService<ICarriedRegistrationFacts>();

		Assert.False(facts.HasJudgedCarriedSet(w.G1.SteamId));

		items.ArmCarriedInventoryRegistration("the local generation finished");
		items.SendCarriedInventory([]);
		w.Driver.Tick(33);

		Assert.True(facts.HasJudgedCarriedSet(w.G1.SteamId), "the opening step's empty statement reaches the host");
		Assert.True(w.RegistrationDue(w.G1) == false, "and it spent its step of the window like any other report");
	}

	/// <summary>
	/// The Game Adapter's pump, minus the Unity capture: while the runtime's cadence
	/// says a report is due, hand it the current carried set. The simulation has no
	/// body to enumerate, so the captured set is the test's — and it CHANGES between
	/// reports exactly like the production capture does (items appear, ids get stamped).
	/// </summary>
	private static void Pump(ItemSimWorld world, TestNode guest, IReadOnlyList<CharacterItemMsg> captured, int ms)
	{
		var items = guest.Services.GetRequiredService<IItemControl>();
		for (var elapsed = 0; elapsed < ms; elapsed += 50)
		{
			world.Driver.Tick(50);
			if (items.IsCarriedInventoryRegistrationDue())
			{
				items.SendCarriedInventory(captured);
			}
		}
	}
}
