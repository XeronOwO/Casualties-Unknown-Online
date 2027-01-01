using System.Collections.Generic;
using System.Linq;
using CasualtiesCraft;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.PlayerInteractionTestSession;

namespace CasualtiesUnknownOnline.Tests.Mods;

public sealed class CasualtiesCraftSurgeryTests
{
	[Fact]
	public void SwitchingLanguagePreservesNativeAndThirdPartyNotesAndRemovesOnlyOurEntries()
	{
		var pools = Enumerable.Range(0, 7).Select(_ => new List<(string, string, string)>()).ToArray();
		pools[1].Add(("other", "", "milky"));
		pools[3].Add(("lime_note_layer3", "", "milky"));
		try
		{
			StoryNotes.Append(pools, key => key);
			StoryNotes.Append(pools, key => key);
			Assert.Equal(new[] { 0, 2, 1, 1, 1, 1, 0 }, pools.Select(pool => pool.Count));
			Assert.Equal(("traveller_note", "", "experiment"), pools[5][0]);
			Assert.Equal(("lime_note_layer2", "", "milky"), pools[2][0]);
		}
		finally
		{
			StoryNotes.Clear();
		}
		Assert.Equal(new[] { 0, 1, 0, 1, 0, 0, 0 }, pools.Select(pool => pool.Count));
	}

	[Fact]
	public void OnlyAnUndiscoveredExpeditionCanUseANonTraderPodOnLayersFiveThroughNine()
	{
		Assert.Equal(-1, LimePod.Select(3, false, 3));
		Assert.Equal(2, LimePod.Select(4, false, 3));
		Assert.Equal(0, LimePod.Select(8, false, 1));
		Assert.Equal(-1, LimePod.Select(9, false, 3));
		Assert.Equal(-1, LimePod.Select(5, false, 0));
		Assert.Equal(-1, LimePod.Select(6, true, 3));
		Assert.False(LimePod.InSight(false, 0, 0));
		Assert.True(LimePod.InSight(true, -24, 32));
		Assert.False(LimePod.InSight(true, -24, 32.1f));
	}

	[Theory]
	[InlineData("asepticoperatingtable_building")]
	[InlineData("lime_note")]
	[InlineData("plasticexplosive")]
	public void OnlyInstalledObjectsFromTheSameVisitCanBeReconstructed(string id)
	{
		var prefix = BuildingJournal.Prefix(4, 5, 0);
		var key = BuildingJournal.Key(prefix, id, -4.1251f, 509.1f);
		Assert.True(BuildingJournal.Decode(prefix, key, out var type, out var x, out var y));
		Assert.Equal(id, type);
		Assert.Equal(-4.13f, x);
		Assert.Equal(509.1f, y);
		Assert.False(BuildingJournal.Decode(BuildingJournal.Prefix(5, 5, 0), key, out _, out _, out _));
		Assert.False(BuildingJournal.Decode(BuildingJournal.Prefix(4, 6, 0), key, out _, out _, out _));
		Assert.False(BuildingJournal.Decode(BuildingJournal.Prefix(4, 5, 1), key, out _, out _, out _));
		Assert.False(BuildingJournal.Decode(prefix, key.Replace(id, "mine"), out _, out _, out _));
		Assert.False(BuildingJournal.Decode(prefix, key + ".0", out _, out _, out _));
		Assert.False(BuildingJournal.Decode(prefix, key.Replace("-413", "NaN"), out _, out _, out _));
	}

	[Theory]
	[InlineData(17, 0f)]
	[InlineData(18, 0.342857f)]
	[InlineData(20, 0.380952f)]
	[InlineData(21, 1f)]
	[InlineData(25, 1f)]
	public void FullEquipmentUsesTheInstalledCellSizesAndThePatientsOwnSkill(int intelligence, float expected)
	{
		var ready = new SurgeryReadiness(intelligence, 1, 0.8f, 270, 1, 45, 90);
		Assert.Equal(expected, ready.Chance, 5);
		Assert.Equal(intelligence >= 18, ready.CanStart);
		Assert.Equal(0f, new SurgeryReadiness(intelligence, 1, null, 300, 1, 50, 100).Chance);
		Assert.Equal(0f, new SurgeryReadiness(intelligence, 1, 1, null, 1, 50, 100).Chance);
		Assert.Equal(0f, new SurgeryReadiness(intelligence, 1, 1, 300, 1, 50, null).Chance);
	}

	[Fact]
	public void OptionalFeederAndDepletedEquipmentContributeTheirActualShare()
	{
		Assert.Equal(0.8f, new SurgeryReadiness(21, 1, 1, 300, 1, null, 100).Chance, 5);
		Assert.Equal(0.9f, new SurgeryReadiness(21, 1, 1, 300, 1, 50, 45).Chance, 5);
		Assert.Equal(0.5f, new SurgeryReadiness(21, 0.5f, 1, 300, 1, 50, 100).Chance, 5);
		Assert.False(new SurgeryReadiness(21, 0.1f, 1, 300, 1, 50, 100).CanStart);
		Assert.False(new SurgeryReadiness(21, 1, 0, 0, 0, null, 0).CanStart);
	}

	[Fact]
	public void TheFivePreparationDeficitsCoverDistinctPartsOfTheSameRoll()
	{
		var risky = new SurgeryReadiness(21, 1, 0.4f, 135, 0.5f, 22.5f, 45);
		Assert.Equal(0.5f, risky.Chance);
		Assert.Equal(SurgeryComplication.Infection, risky.Roll(0.05f));
		Assert.Equal(SurgeryComplication.Embolism, risky.Roll(0.15f));
		Assert.Equal(SurgeryComplication.Fibrillation, risky.Roll(0.25f));
		Assert.Equal(SurgeryComplication.Starvation, risky.Roll(0.35f));
		Assert.Equal(SurgeryComplication.Detected, risky.Roll(0.45f));
		Assert.Equal(SurgeryComplication.None, risky.Roll(0.55f));
		var prepared = new SurgeryReadiness(21, 1, 1, 300, 1, 50, 100);
		Assert.Equal(SurgeryComplication.None, prepared.Roll(0));
		Assert.Equal(SurgeryComplication.None, prepared.Roll(1));
	}

	[Fact]
	public void ATableHasOnePatientAndLosesSterilityOnTheClockAndOnDismantling()
	{
		var table = new TableState();
		Assert.True(table.Restore(TableState.Encode(1, false)));
		Assert.False(table.Right);
		Assert.True(table.Reserve(1001));
		Assert.False(table.Reserve(2001));
		Assert.False(table.Release(2001));
		Assert.False(table.Dismantle(out _));
		table.Tick(150);
		Assert.Equal(0.75f, table.Condition);
		var restored = new TableState();
		Assert.True(restored.Restore(TableState.Encode(table.Condition, table.Right)));
		Assert.Equal(0UL, restored.Patient);
		Assert.False(restored.Right);
		Assert.True(table.Release(1001));
		Assert.True(table.Dismantle(out var remaining));
		Assert.Equal(0.55f, remaining);
		Assert.False(table.Dismantle(out _));
		Assert.False(table.Reserve(1001));
		restored.Tick(600);
		Assert.True(restored.Dismantle(out var dirty));
		Assert.Equal(0, dirty);
	}

	[Fact]
	public void AStationaryOperationAndACarryAreMutuallyExclusiveForEitherPlayer()
	{
		var pair = TestNode.CreatePair(HostId, GuestId, LobbyId, CasualtiesCraftTests.Install);
		using var host = pair.Host;
		using var guest = pair.Guest;
		var runtime = Mod(host).Context.BuildingRuntime;
		Assert.Null(runtime.TryReserveOccupant(GuestId));
		MarkInWorld(host);
		MarkInWorld(guest);
		var characters = host.Services.GetRequiredService<ICharacterDataControl>();
		characters.SaveHostCharacterData(Snapshot(HostId, conscious: true));
		characters.SaveCharacterData(GuestId, Snapshot(GuestId, conscious: true));
		var control = host.Services.GetRequiredService<IPlayerInteractionControl>();
		var handle = runtime.TryReserveOccupant(GuestId);
		Assert.NotNull(handle);
		Assert.Null(runtime.TryReserveOccupant(GuestId));
		Assert.True(control.CarryBlockedByBuilding(GuestId));
		handle.Dispose();
		Assert.False(control.CarryBlockedByBuilding(GuestId));
		control.SendPiggybackRequest(GuestId);
		Assert.True(control.TryGetCarrier(HostId, out var carrier));
		Assert.Equal(GuestId, carrier);
		Assert.Null(runtime.TryReserveOccupant(GuestId));
		Assert.Null(runtime.TryReserveOccupant(HostId));
	}

	[Fact]
	public void ChecklistBelongsToItsReaderAndTheArchiveRestoresOnlyThatMembersRecipes()
	{
		var pair = TestNode.CreatePair(HostId, GuestId, LobbyId, CasualtiesCraftTests.Install);
		using var host = pair.Host;
		using var guest = pair.Guest;
		var owner = Mod(host);
		var member = Mod(guest);
		var store = host.Services.GetRequiredService<ModWorldStateStore>();
		store.SelectEmptyWorld("one");
		host.Session.ReportSceneState(SceneStateType.InWorld, "level1");
		guest.Session.ReportSceneState(SceneStateType.InWorld, "level1");
		WorldGenerationReports.CommitRun(host, 0);
		host.Update();
		guest.Update();
		var ledger = host.Services.GetRequiredService<ItemArbitration>();
		ledger.RegisterCarried(HostId, [Item(81, "brainsurgerychecklist")]);
		ledger.RegisterCarried(GuestId, [Item(82, "brainsurgerychecklist"), Item(83, "bandage")]);
		member.Journal.ReadChecklist(81, 25);
		member.Journal.ReadChecklist(83, 25);
		member.Journal.ReadChecklist(82, 20);
		Assert.False(member.SurgeryUnlocked);
		member.Journal.ReadChecklist(82, 21);
		Assert.True(member.SurgeryUnlocked);
		Assert.False(owner.SurgeryUnlocked);
		Assert.Equal(8, Visible(guest));
		Assert.Equal(0, Visible(host));
		member.Journal.ReadChecklist(82, 21);
		Assert.Single(owner.Context.WorldState.Keys);
		Assert.False(member.Journal.Complete(GuestId));
		Assert.True(owner.Journal.Complete(GuestId));
		Assert.False(owner.Journal.Complete(GuestId));
		Assert.True(member.Journal.ChipRemoved);
		Assert.False(owner.Journal.ChipRemoved);
		var saved = store.Capture("one");
		member.Journal.Reset();
		owner.Journal.Reset();
		store.ReplaceWorld("one", saved);
		owner.Journal.Update(1000);
		member.Journal.Update(1000);
		Assert.True(member.SurgeryUnlocked);
		Assert.True(member.Journal.ChipRemoved);
		Assert.False(owner.Journal.ChipRemoved);
		Assert.False(owner.SurgeryUnlocked);
		member.Journal.Reset();
		owner.Journal.Reset();
		store.SelectEmptyWorld("two");
		owner.Journal.Update(2000);
		member.Journal.Update(2000);
		Assert.False(member.SurgeryUnlocked);
		Assert.False(member.Journal.ChipRemoved);

		static int Visible(TestNode node) => node.Services.GetRequiredService<ModService>()
			.Entries.Select(e => e.Definition).OfType<IModRecipeAccess>().Count(r => r.AlwaysVisible);
	}

	private static CasualtiesCraftMod Mod(TestNode node) =>
		Assert.IsType<CasualtiesCraftMod>(Assert.Single(node.Services.GetRequiredService<ModService>().LoadedMods));
}
