using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.Content;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.CommandConsoleTestSession;

namespace CasualtiesUnknownOnline.Tests.Session;

/// <summary>
/// The <c>/give</c> host half through the real console, the real kernel and the
/// production composition root: the item is created from the definition, the
/// properties are applied to it BEFORE delivery, the destination is chosen from the
/// recipient's own snapshot, and the answer names what landed where. The permission
/// cases and the member's request/answer path are
/// <see cref="CommandConsoleMemberItemGiveTests"/>'s, because those are a different
/// half of the same verb.
///
/// <para>
/// The creation port is the suite's own fixture (<see cref="FakeItemGrantSource"/>):
/// the game's item table, prefab capture and id allocator are exactly what a test
/// host has none of, and the real implementation's answers (a definition in the
/// table, a prefab that loads, an id from the one allocator) are the adapter's own
/// to prove at runtime.
/// </para>
/// </summary>
[Trait("Category", "Integration")]
public class CommandConsoleItemGiveTests
{
	private const ulong SecondGuest = 2002;

	[Fact]
	public void Host_GivesToAGuest_WritesTheSnapshotTheLedgerAndTheKernelRow()
	{
		var (host, guest, creation) = CreateGiveSession();
		SeedGuestSnapshot(host);

		var answer = Run(host, "/give @p[distance=1..] bandage");

		var item = Assert.Single(creation.Created);
		Assert.Equal($"player-1001: Gave bandage (#{item.InstanceId}) to player-{GuestId} in slot 0.", answer);
		var landed = Assert.Single(Characters(host).GetSavedCharacter(GuestId)!.Items);
		Assert.Equal(item.InstanceId, landed.InstanceId);
		Assert.Equal("bandage", landed.ItemId);
		Assert.Equal(0, landed.SlotIndex);
		Assert.Equal(ItemLocationKind.Carried, Kernel(host).FindItem(item.InstanceId)!.Value.Location.Kind);
		Assert.Equal(GuestId, Kernel(host).FindItem(item.InstanceId)!.Value.Location.Owner.Value);
		Assert.Contains(Items(host).GetTransferredItems(GuestId), world => world.Item.InstanceId == item.InstanceId);
		Assert.NotNull(Kernel(guest).FindItem(item.InstanceId)); // the committed batch carried the row to the member
	}

	[Theory]
	[InlineData("Mira", "Mira")]
	[InlineData("Kim Lee", "\"Kim Lee\"")]
	[InlineData("@a", "\"@a\"")]
	[InlineData("@a", "@a[name=\"@a\"]")]
	[InlineData("1001", "\"1001\"")]
	[InlineData("J\"J\\K", "\"J\\\"J\\\\K\"")]
	public void LiteralPlayerReceivesOnlyTheirOwnItem(string name, string input)
	{
		var (host, _, creation) = CreateGiveSession();
		SeedGuestSnapshot(host);
		host.Session.Members.Single(m => m.SteamId == GuestId).DisplayName = name;
		var answer = Run(host, "/give " + input + " bandage");
		Assert.True(creation.Created.Count == 1, answer);
		Assert.Single(Characters(host).GetSavedCharacter(GuestId)!.Items);
	}

	[Fact]
	public void Host_GivesToItself_WritesItsOwnSnapshot()
	{
		var (host, _, creation) = CreateGiveSession();
		Characters(host).SaveHostCharacterData(Snapshot(HostId, conscious: true));

		var answer = Run(host, "/give @s bandage");

		var item = Assert.Single(creation.Created);
		Assert.Equal($"player-1001: Gave bandage (#{item.InstanceId}) to player-{HostId} in slot 0.", answer);
		var landed = Assert.Single(Characters(host).GetHostCharacterData()!.Items);
		Assert.Equal(item.InstanceId, landed.InstanceId);
		Assert.Equal(ItemLocationKind.Carried, Kernel(host).FindItem(item.InstanceId)!.Value.Location.Kind);
	}

	[Fact]
	public void SingleAndMultipleGiftsRenderTheReadersItemNames()
	{
		var (host, _, _) = CreateGiveSession(displayName: "Field Dressing");
		SeedGuestSnapshot(host);
		Assert.Contains("Field Dressing", Run(host, "/give @p[distance=1..] casualties_unknown:bandage"));
		Assert.Contains("Field Dressing", Run(host, "/give @p[distance=1..] bandage 2"));
	}

	[Fact]
	public void MissingTargetsCreateNothing()
	{
		var (host, _, creation) = CreateGiveSession();
		SeedGuestSnapshot(host);
		Assert.Contains("match", Run(host, "/give @a[id=999] bandage 3"), StringComparison.OrdinalIgnoreCase);
		Assert.Empty(creation.Attempts);
	}

	[Fact]
	public void PartialOwnerReportPreservesOnlyGrantsStillInFlight()
	{
		var (host, _, _) = CreateGiveSession();
		SeedGuestSnapshot(host);
		var store = host.Services.GetRequiredService<CharacterDataStore>();
		Run(host, "/give @p[distance=1..] bandage 2");
		var items = store.GetSavedCharacter(GuestId)!.Items;
		var partial = Snapshot(GuestId, true, Item(items[0].InstanceId, "bandage", slot: 0));
		Assert.True(store.SaveReportedCharacterData(GuestId, partial));
		Assert.Equal(items.Select(i => i.InstanceId), partial.Items.Select(i => i.InstanceId));
		var moved = Snapshot(GuestId, true, Item(items[1].InstanceId, "bandage", slot: 2));
		Assert.True(store.SaveReportedCharacterData(GuestId, moved));
		Assert.Equal(2, Assert.Single(store.GetSavedCharacter(GuestId)!.Items).SlotIndex);
		Assert.True(store.SaveReportedCharacterData(GuestId, Snapshot(GuestId, true)));
		Assert.Empty(store.GetSavedCharacter(GuestId)!.Items);
	}

	[Fact]
	public void PendingContainerGrantFollowsItsBagWithoutOverwritingTheLiveInventory()
	{
		var (host, _, creation) = CreateGiveSession(containers: new FakeItemContainerFit { Fits = 4100 });
		var store = host.Services.GetRequiredService<CharacterDataStore>();
		store.SaveCharacterData(GuestId, Snapshot(GuestId, true,
			Item(4100, "backpack", 0), Item(4101, "knife", 1), Item(4102, "bandage", 2)));
		Run(host, "/give @p[distance=1..] bandage");
		var granted = Assert.Single(creation.Created);
		var moved = Snapshot(GuestId, true, Item(4100, "backpack", 2), Item(4101, "knife", 1));
		Assert.True(store.SaveReportedCharacterData(GuestId, moved));
		var child = Assert.Single(moved.Items[0].Contents);
		Assert.Equal(granted.InstanceId, child.InstanceId);
		Assert.Equal(2, child.SlotIndex);
		var live = Snapshot(GuestId, true, Item(granted.InstanceId, "bandage", 0), Item(4100, "backpack", 1));
		Assert.True(store.SaveReportedCharacterData(GuestId, live));
		Assert.Empty(live.Items[1].Contents);
		Assert.Null(store.GetSavedCharacter(GuestId)!.PendingGrants);
	}

	[Fact]
	public void HandOnlyGrantsUseTheRecipientsActualHandsBeforeOverflow()
	{
		var (host, guest, _) = CreateGiveSession(containers: new FakeItemContainerFit { HandsOnly = true });
		var data = Snapshot(GuestId, conscious: true, Item(4100, "knife", slot: 1));
		data.SlotCount = 6;
		data.HandSlots.AddRange([1, 3, 4]);
		Characters(host).SaveCharacterData(GuestId, data);
		var transfers = new List<PlayerInventoryTransferMsg>();
		guest.Services.GetRequiredService<IPlayerInteractionControl>().TransferReceived += transfers.Add;
		Run(host, "/give @p[distance=1..] bandage 4");
		Assert.Equal(new[] { 3, 4 }, transfers.Where(t => t.Destination == PlayerInventoryDestination.BodySlot).Select(t => t.Item!.SlotIndex));
		Assert.Equal(2, transfers.Count(t => t.Destination == PlayerInventoryDestination.Drop));
	}

	[Fact]
	public void CountFillsFreeSlotsBeforeDroppingTheRest()
	{
		var (host, guest, creation) = CreateGiveSession();
		Characters(host).SaveCharacterData(GuestId, Snapshot(GuestId, conscious: true, Item(4100, "knife", slot: 1)));
		var transfers = new List<PlayerInventoryTransferMsg>();
		guest.Services.GetRequiredService<IPlayerInteractionControl>().TransferReceived += transfers.Add;
		var answer = Run(host, "/give @p[distance=1..] casualties_unknown:bandage{Condition:0.25f} 4");
		Assert.Equal(4, creation.Created.Count);
		Assert.Equal(4, transfers.Select(t => t.Item!.InstanceId).Distinct().Count());
		Assert.Equal(new[] { 0, 2 }, transfers.Where(t => t.Destination == PlayerInventoryDestination.BodySlot).Select(t => t.Item!.SlotIndex));
		Assert.Equal(2, transfers.Count(t => t.Destination == PlayerInventoryDestination.Drop));
		Assert.All(transfers, t => Assert.Equal(0.25f, t.Item!.Condition));
		Assert.Contains("dropped 2", answer);
		Assert.Contains(Characters(host).GetSavedCharacter(GuestId)!.Items, item => item.InstanceId == 4100 && item.SlotIndex == 1);
	}

	[Fact]
	public void Host_SkipsOccupiedSlotsAndSaysWhereTheItemWent()
	{
		var (host, _, creation) = CreateGiveSession();
		Characters(host).SaveCharacterData(GuestId, Snapshot(GuestId, conscious: true, Item(4100, "backpack", slot: 2)));

		var answer = Run(host, "/give @p[distance=1..] bandage");

		Assert.Equal($"player-1001: Gave bandage (#{creation.Created[0].InstanceId}) to player-{GuestId} in slot 0.", answer);
		Assert.Contains(Characters(host).GetSavedCharacter(GuestId)!.Items, item => item.InstanceId == 4100 && item.SlotIndex == 2);
		Assert.Contains(Characters(host).GetSavedCharacter(GuestId)!.Items, item => item.InstanceId == creation.Created[0].InstanceId && item.SlotIndex == 0);
	}

	/// <summary>
	/// The ladder's last rung: a body with no free slot and no container that can take the item. The item is
	/// not carried — no snapshot row, no transfer-table entry, no kernel carried row — and the published
	/// transfer carries the DROP destination, which is what makes the receiving client drop it where it
	/// stands. The answer says so instead of claiming a slot.
	/// </summary>
	[Fact]
	public void Host_GivesToATargetWithNoRoom_DropsAtItsPositionAndSaysSo()
	{
		var (host, guest, creation) = CreateGiveSession();
		Characters(host).SaveCharacterData(GuestId, Snapshot(GuestId, conscious: true,
			Item(4100, "backpack", slot: 0), Item(4101, "bandage", slot: 1), Item(4102, "knife", slot: 2)));
		PlayerInventoryTransferMsg? transfer = null;
		guest.Services.GetRequiredService<IPlayerInteractionControl>().TransferReceived += message => transfer = message;

		var answer = Run(host, "/give @p[distance=1..] bandage");

		var item = Assert.Single(creation.Created);
		// The answer is the catalogue's own sentence now (`give.answer.dropped`): the rung that settled the item, phrased for the reader.
		Assert.Equal($"player-1001: Gave bandage (#{item.InstanceId}) to player-{GuestId}, dropped at that player's position because nothing accepted it.", answer);
		Assert.Equal(3, Characters(host).GetSavedCharacter(GuestId)!.Items.Count);
		Assert.Empty(Items(host).GetTransferredItems(GuestId));
		// The host writes no row here: a drop is not a carried item, and the world row is the RECEIVING client's
		// own creation report (the adapter's half — the acceptance batch reads the row on both peers).
		Assert.Null(Kernel(host).FindItem(item.InstanceId));
		Assert.NotNull(transfer);
		Assert.Equal(PlayerInventoryDestination.Drop, transfer!.Destination);
		Assert.Equal(0UL, transfer.TargetParentItemId);
		Assert.Equal(item.InstanceId, transfer.Item!.InstanceId);
	}

	/// <summary>
	/// A dead target cannot hold an item: the RECEIVING client's own placement drops it beside the body, so an
	/// answer naming a slot would name a slot the item never occupied. Measured 2026-11-02 on the deployed build:
	/// `Gave machete (#…) in slot 0` for a corpse whose slot read empty while the same instance id was a world
	/// object at the body — so the verb now refuses and says what to do about it.
	/// </summary>
	[Fact]
	public void Host_GivesToADeadTarget_RefusesAndSaysWhy()
	{
		var (host, _, creation) = CreateGiveSession();
		var snapshot = SnapshotWithLimbs(GuestId, conscious: false, alive: false);
		Characters(host).SaveCharacterData(GuestId, snapshot);

		var answer = Run(host, "/give @p[distance=1..] bandage");

		Assert.Contains("is dead", answer, StringComparison.Ordinal);
		Assert.Empty(creation.Created);
	}

	/// <summary>
	/// Rung 2: a full body whose carried container can take the item. The item lands INSIDE that container
	/// (the snapshot's parent-slot convention), the transfer names the container, and the answer names it —
	/// the ladder's order is the Runtime's, the room is the fixture's.
	/// </summary>
	[Fact]
	public void Host_GivesToAFullBodyWithACarriedContainer_PlacesItInsideAndSaysSo()
	{
		var containers = new FakeItemContainerFit { Fits = 4100 };
		var (host, guest, creation) = CreateGiveSession(containers: containers);
		var backpack = Item(4100, "backpack", slot: 0);
		Characters(host).SaveCharacterData(GuestId, Snapshot(GuestId, conscious: true,
			backpack, Item(4101, "bandage", slot: 1), Item(4102, "knife", slot: 2)));
		PlayerInventoryTransferMsg? transfer = null;
		guest.Services.GetRequiredService<IPlayerInteractionControl>().TransferReceived += message => transfer = message;

		var answer = Run(host, "/give @p[distance=1..] bandage");

		var item = Assert.Single(creation.Created);
		Assert.Equal($"player-1001: Gave bandage (#{item.InstanceId}) to player-{GuestId} inside the carried container backpack (#4100).", answer);
		var saved = Characters(host).GetSavedCharacter(GuestId)!;
		var parent = saved.Items.Single(candidate => candidate.InstanceId == 4100);
		var child = Assert.Single(parent.Contents);
		Assert.Equal(item.InstanceId, child.InstanceId);
		Assert.Equal(0, child.SlotIndex); // a container child carries its parent's slot
		Assert.DoesNotContain(saved.Items, candidate => candidate.InstanceId == item.InstanceId);
		var ledger = Assert.Single(Items(host).GetTransferredItems(GuestId));
		Assert.Equal(-1, ledger.Item.SlotIndex); // "carried, no slot of its own" — the container owns the slot
		Assert.Equal(GuestId, Kernel(host).FindItem(item.InstanceId)!.Value.Location.Owner.Value);
		Assert.NotNull(transfer);
		Assert.Equal(PlayerInventoryDestination.Container, transfer!.Destination);
		Assert.Equal(4100UL, transfer.TargetParentItemId);
	}

	/// <summary>
	/// Rungs 2 then 3: the carried candidates are offered before the worn ones, and the worn container is
	/// what answers when no carried one can take the item — the ladder's own order, read from the fixture.
	/// </summary>
	[Fact]
	public void Host_GivesToAWornContainer_CarriedCandidatesAreOfferedFirst()
	{
		var containers = new FakeItemContainerFit { Fits = 4200 };
		var (host, _, creation) = CreateGiveSession(containers: containers);
		Characters(host).SaveCharacterData(GuestId, Snapshot(GuestId, conscious: true,
			Item(4100, "backpack", slot: 0), Item(4101, "bandage", slot: 1), Item(4102, "knife", slot: 2),
			Item(4200, "pants", slot: -3)));

		var answer = Run(host, "/give @p[distance=1..] bandage");

		var item = Assert.Single(creation.Created);
		Assert.Contains($"inside the worn container pants (#4200)", answer);
		Assert.Equal(new ulong[] { 4100, 4101, 4102, 4200 }, containers.Offered); // the whole carried set, then the worn one
		var saved = Characters(host).GetSavedCharacter(GuestId)!;
		Assert.Equal(item.InstanceId, Assert.Single(saved.Items.Single(candidate => candidate.InstanceId == 4200).Contents).InstanceId);
	}

	[Fact]
	public void Host_GivesWithAProperty_AppliesItBeforeDelivery()
	{
		var (host, _, creation) = CreateGiveSession();
		SeedGuestSnapshot(host);

		var answer = Run(host, "/give @p[distance=1..] bandage{Condition:0.25f}");

		var item = Assert.Single(creation.Created);
		// The state is its own PART of the answer now (`give.answer.state`), so it reads as its own line after the sentence that settled the item.
		Assert.Contains("Its state: {Condition:0.25f,", answer);
		Assert.Equal(0.25f, Assert.Single(Characters(host).GetSavedCharacter(GuestId)!.Items).Condition);
		Assert.Equal(0.25f, Kernel(host).FindItem(item.InstanceId)!.Value.Data.Condition);
	}

	[Fact]
	public void Host_GivesWithALiquidAndAComponent_AppliesBoth()
	{
		var (host, _, creation) = CreateGiveSession();
		SeedGuestSnapshot(host);

		var liquid = Run(host, "/give @p[distance=1..] waterbottle{Liquids:[{LiquidId:'water',Amount:500f}]}");
		var component = Run(host, "/give @p[distance=1..] largebattery{Components:{BatteryItem:{charge:0.9f}}}");

		Assert.Contains("Liquids:[{LiquidId:", liquid);
		Assert.Contains("Amount:500f}]", liquid);
		Assert.Contains("Components:{BatteryItem:{charge:0.9f,", component);
		var landed = Characters(host).GetSavedCharacter(GuestId)!.Items;
		Assert.Equal(500f, landed.Single(item => item.ItemId == "waterbottle").Liquids.Single().Amount);
		var battery = landed.Single(item => item.ItemId == "largebattery");
		Assert.Equal(0.9f, battery.Components.Single().Fields.Single(field => field.Name == "charge").FloatValue);
		Assert.Equal(2, creation.Created.Count);
	}

	/// <summary>
	/// A property the definition does not carry refuses the whole give: the created
	/// fact is discarded and NOTHING is delivered — the same one-commit rule the
	/// write verbs' merge has, applied before the item ever starts existing for the
	/// recipient.
	/// </summary>
	[Fact]
	public void Host_GivesWithAPropertyTheDefinitionDoesNotCarry_IsRefusedAndDeliversNothing()
	{
		var (host, _, creation) = CreateGiveSession();
		SeedGuestSnapshot(host);

		var answer = Run(host, "/give @p[distance=1..] bandage{Liquids:[{LiquidId:'water',Amount:500f}]}");

		Assert.Contains("has no liquid container", answer);
		Assert.Empty(creation.Created); // refused by the bind, before an id exists
		Assert.Empty(Characters(host).GetSavedCharacter(GuestId)!.Items);
		Assert.Empty(Items(host).GetTransferredItems(GuestId));
	}

	[Fact]
	public void Host_GivesADefinitionTheBuildDoesNotKnow_IsRefusedByName()
	{
		var (host, _, creation) = CreateGiveSession();
		SeedGuestSnapshot(host);

		var answer = Run(host, "/give @p[distance=1..] notanitem");

		Assert.Contains("No item definition 'notanitem' is known", answer);
		Assert.Empty(creation.Created);
		Assert.Empty(Characters(host).GetSavedCharacter(GuestId)!.Items);
	}

	/// <summary>
	/// The delivery's own guard: a target the host does not know is refused by name
	/// before anything is placed on a snapshot. The console cannot address such a
	/// target — its selector expands against the entity table, so a member that left
	/// the world is no longer in it — which makes this the race the guard exists for
	/// rather than a shape an operator can type; it is driven through the surface the
	/// console calls.
	/// </summary>
	[Fact]
	public void Host_GivesToATargetOutsideTheWorld_IsRefusedByName()
	{
		var (host, _, _) = CreateGiveSession();
		SeedGuestSnapshot(host);

		var answer = host.Services.GetRequiredService<IPlayerInteractionControl>()
			.GiveItem(9999, "bandage", 1, "").Text;

		Assert.Contains("9999 is not in-world", answer);
		Assert.Empty(Characters(host).GetSavedCharacter(GuestId)!.Items);
		Assert.Empty(Items(host).GetTransferredItems(GuestId));
	}

	[Fact]
	public void AllPlayersReceiveTheCountWithDistinctIdentities()
	{
		var (host, guest, creation) = CreateGiveSession();
		Characters(host).SaveHostCharacterData(Snapshot(HostId, conscious: true));
		SeedGuestSnapshot(host);
		var answer = Run(host, "/give @a bandage 2");
		Assert.Equal(4, creation.Created.Select(c => c.InstanceId).Distinct().Count());
		Assert.Equal(2, Characters(host).GetHostCharacterData()!.Items.Count);
		Assert.Equal(2, Characters(host).GetSavedCharacter(GuestId)!.Items.Count);
		Assert.Contains($"player-{GuestId}", answer);
		Assert.All(creation.Created, item => Assert.NotNull(Kernel(guest).FindItem(item.InstanceId)));
	}

	[Fact]
	public void APlayerWithoutASnapshotDoesNotCancelOtherRecipients()
	{
		var (host, _, creation) = CreateGiveSession();
		AddSecondRemote(host);
		SeedGuestSnapshot(host);
		var answer = Run(host, "/give @a[distance=1..] bandage");
		Assert.Single(creation.Created);
		Assert.Single(Characters(host).GetSavedCharacter(GuestId)!.Items);
		Assert.Contains("Gave", answer);
		Assert.Contains("snapshot", answer, StringComparison.OrdinalIgnoreCase);
	}

	[Theory]
	[InlineData("/give", "Usage:")]
	[InlineData("/give @p[distance=1..]", "Usage:")]
	[InlineData("/give @p[distance=1..] bandage slot 2", "Usage:")]
	[InlineData("/give @a bandage 0", "128")]
	[InlineData("/give @a bandage 129", "128")]
	[InlineData("/give bandage", "Usage:")]
	[InlineData("/give @s id 5 bandage", "names an item, not a definition")]
	public void MalformedGive_IsRefusedWithItsOwnSentence(string line, string expected)
	{
		var (host, _, creation) = CreateGiveSession();
		SeedGuestSnapshot(host);

		var answer = Run(host, line);

		Assert.Contains(expected, answer);
		Assert.Empty(creation.Created);
	}

	/// <summary>
	/// The property words are parsed on the typing client BEFORE the gate and the host:
	/// a malformed line never reaches the creation port, so nothing is created and
	/// nothing is sent — the refusal is the write parser's own sentence, quoting the
	/// give grammar.
	/// </summary>
	[Fact]
	public void Host_GivesWithAStateTheDefinitionDoesNotCarry_IsRefusedByTheCreationPort()
	{
		var (host, guest, creation) = CreateGiveSession();
		SeedGuestSnapshot(host);

		var answer = Run(host, "/give @p[distance=1..] bandage{Quality:5}");

		Assert.Contains("not part of an item's state", answer);
		Assert.Contains("bandage", creation.Attempts); // it reached the port, which refused it
		Assert.Empty(creation.Created);
		Assert.Empty(Characters(host).GetSavedCharacter(GuestId)!.Items);
		_ = guest;
	}

	/// <summary>
	/// The host's own standing is the online switch: neither the cheat switch nor a
	/// roster entry gates the host's own console, exactly as the landed write verb's
	/// tests pin. The member's half is the other class's.
	/// </summary>
	[Fact]
	public void Host_GivesWhileTheMemberSwitchIsClosed()
	{
		var (host, _, creation) = CreateGiveSession(memberCheatSwitch: false);
		SeedGuestSnapshot(host);

		var answer = Run(host, "/give @p[distance=1..] bandage");

		Assert.StartsWith("player-1001: Gave bandage", answer);
		Assert.Single(creation.Created);
	}

	/// <summary>
	/// Every console case runs against a scene of its own: the fake creation port and
	/// the host rules the member cases vary. The roster is granted and announced only
	/// when the case is about a member (`grant: true`), because the host's own cases
	/// must not depend on it.
	/// </summary>
	private static (TestNode Host, TestNode Guest, FakeItemGrantSource Creation) CreateGiveSession(bool memberCheatSwitch = false, bool grant = false, bool announceRoster = true, FakeItemContainerFit? containers = null, string? displayName = null)
	{
		var creation = new FakeItemGrantSource();
		var containerFit = containers ?? new FakeItemContainerFit();
		var rules = new MutableOptionsMonitor<HostRulesOptions>(
			new HostRulesOptions { AllowMemberCheatVerbs = memberCheatSwitch });
		var (host, guest) = CreateSession(
			services =>
			{
				if (displayName is not null)
				{
					services.AddSingleton<IResourceLocationSource>(new StubResourceSource(
						new ResourceLocationEntry(ContentId.Parse("casualties_unknown:bandage"), ModContentKind.Item, displayName)));
				}
				services.Replace(ServiceDescriptor.Singleton<IItemGrantSource>(creation));
				services.Replace(ServiceDescriptor.Singleton<IItemContainerFit>(containerFit));
				services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<HostRulesOptions>>(rules));
			},
			swallowHostToGuest: announceRoster ? null : NetMsg.CheatPermissions);

		if (grant)
		{
			GrantAndAnnounceCheatVerbs(host, guest);
		}

		SeedHostEntities(host, GuestId, 5f);
		return (host, guest, creation);
	}

	private static void SeedGuestSnapshot(TestNode host) =>
		Characters(host).SaveCharacterData(GuestId, Snapshot(GuestId, conscious: true));

	private static void AddSecondRemote(TestNode host)
	{
		var entities = host.Services.GetRequiredService<IEntitySyncControl>();
		entities.ProcessPlayerJoin(new PlayerJoinMsg
		{
			HostSteamId = HostId,
			GuestSteamId = SecondGuest,
			HostPosition = new NetVector2Msg(0f, 0f),
			GuestPosition = new NetVector2Msg(7f, 0f),
		});
	}

	private static CharacterItemMsg Item(ulong instanceId, string definition, int slot) => new()
	{
		InstanceId = instanceId,
		ItemId = definition,
		SlotIndex = slot,
		Condition = 1f,
	};

	private static ICharacterDataControl Characters(TestNode node) =>
		node.Services.GetRequiredService<ICharacterDataControl>();

	private static IItemControl Items(TestNode node) =>
		node.Services.GetRequiredService<IItemControl>();

	private static ItemKernelAuthority Kernel(TestNode node) =>
		node.Services.GetRequiredService<ItemKernelAuthority>();

	/// <summary>
	/// Runs one console line and answers with EVERY line it printed, joined: a give answer is more than one line (the rung it settled, then the item's
	/// state as a second part), and a test that read only the last line would miss the first.
	/// </summary>
	private static string Run(TestNode node, string line)
	{
		var console = node.Services.GetRequiredService<ICommandControl>();
		var before = console.Lines.Count;
		Assert.True(console.TryExecute(line), $"'{line}' was not accepted by the console");
		var text = "";
		for (var i = before; i < console.Lines.Count; i++)
		{
			text = text.Length == 0 ? console.Lines[i].Text : text + "\n" + console.Lines[i].Text;
		}

		return text;
	}
}
