using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Entities;
using CasualtiesUnknownOnline.GameState.Domains.Fluids;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Networking;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.Persistence;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Persistence;

/// <summary>
/// The continue side of S2 (§6, decision 165): the native Continue entry has to
/// resolve to "restore the selected CUO world" — the kernel checkpoint and the
/// stored characters — and it must refuse rather than fall back to regenerating
/// a layer the snapshot does not name. Restoring twice is idempotent and the
/// item facts keep a stable fingerprint.
/// </summary>
public class WorldSaveContinueTests
{
	private const ulong HostId = 1001UL;

	[Fact]
	public void ContinueWorldId_UsesTheLastOpenedPointerThenTheNewest()
	{
		using var fixture = WorldSaveFixture.Create("continue-target");

		// A world with no snapshot is not a continue target at all.
		Assert.Null(fixture.Service.ContinueWorldId);

		// The first world that actually carries a snapshot becomes the target.
		SaveLayerEnd(fixture, withCharacter: false);
		var first = fixture.WorldId;
		Assert.Equal(first, fixture.Service.ContinueWorldId);

		// The pointer wins over the newest world; a pointer naming a folder that no
		// longer holds a snapshot falls through to the newest one that does.
		Assert.True(fixture.Repository.Repository.SetLastOpenedWorld(first));
		Assert.Equal(first, fixture.Service.ContinueWorldId);
		Assert.True(fixture.Repository.Repository.CreateWorld("Second").Success);
		Assert.Equal(first, fixture.Service.ContinueWorldId);
	}

	[Fact]
	public void TheContinueAfterAPlayedRun_OpensTheRunThePlayerJustLeft()
	{
		using var fixture = WorldSaveFixture.Create("continue-after-play");

		// An earlier world with a REAL snapshot is the picker's selection when the run
		// below starts — the shape the stale pointer had in the batch that found this.
		var olderWorld = WorldSaveCaptureTests.PlayAnEarlierWorld(fixture);
		Assert.True(fixture.Repository.Repository.SetLastOpenedWorld(olderWorld));
		Assert.Equal(olderWorld, fixture.Service.ContinueWorldId);

		// The run the player then plays: its first committed cut is what makes the
		// world it writes continuable.
		Assert.True(fixture.Service.TryBeginRun(isTutorial: false));
		var runWorld = fixture.WorldId;
		Assert.True(fixture.Kernel.TryStartRun(HostId, WorldSaveCaptureTests.Run(layerIndex: 0), out _, out _));
		Assert.True(fixture.Kernel.TryAdvanceLayer(HostId, WorldSaveCaptureTests.Run(layerIndex: 1), out _, out _));
		Assert.Equal(runWorld, fixture.Repository.Repository.LastOpenedWorldId);

		// The Continue the player clicks opens the run they just left — not the earlier
		// world the picker selected before the run started.
		using var restarted = fixture.Restart("continue-after-play-restart");
		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);
		Assert.True(outcome.Started);
		Assert.Equal(runWorld, outcome.WorldId);

		// A cut of the RESTORED world does not move the target either: it already carried
		// a snapshot when it was restored, so a picker choice made after the continue
		// still stands (the first-cut rule belongs to a world's first snapshot, not to
		// every run this service adopts).
		Assert.True(fixture.Repository.Repository.SetLastOpenedWorld(olderWorld));
		Assert.True(restarted.Kernel.TryAdvanceLayer(HostId, WorldSaveCaptureTests.Run(layerIndex: 2), out _, out _));
		Assert.Equal(olderWorld, fixture.Repository.Repository.LastOpenedWorldId);
	}

	[Fact]
	public void TryContinue_RestoresTheKernelCheckpoint()
	{
		using var fixture = WorldSaveFixture.Create("continue-kernel");
		SaveLayerEnd(fixture, withCharacter: true);
		Assert.True(fixture.Repository.Repository.SetLastOpenedWorld(fixture.WorldId));

		using var restarted = fixture.Restart("continue-kernel-restart");
		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);

		Assert.True(outcome.Started);
		Assert.Equal(fixture.WorldId, outcome.WorldId);
		Assert.True(outcome.Salvage.IsClean, outcome.Summary);
		var run = restarted.Kernel.QueryRun();
		Assert.NotNull(run);
		Assert.Equal(1, run!.LayerIndex);
		Assert.Equal(1, Assert.Single(restarted.Kernel.QueryItems()).Value.Revision > 0 ? 1 : 0);
	}

	[Fact]
	public void TryContinue_ReleasesTheHalvesThePreviousAttemptLeftArmed()
	{
		// A restore that never reached its seam leaves its arms behind, and BOTH the
		// world-entry seam and this restore's expectation act on PRESENCE while a
		// contribution is attributed by the arm's STAMP. Kept, the dead attempt's arm
		// would be written into this layer and counted as a half this restore owes whose
		// identity can never match — the account would await a contribution the audit
		// refuses, forever. A mid-run cut is the case where nothing else releases it
		// (a layer-end cut cancels the world-entity half on its own).
		using var fixture = WorldSaveFixture.Create("continue-supersede");
		SaveMidRun(fixture);
		Assert.True(fixture.Repository.Repository.SetLastOpenedWorld(fixture.WorldId));

		var entities = new FakeRestoredWorldEntitySource { Armed = true, Sequence = 7, Facts = EntityFacts() };
		var native = new FakeNativeWorldFacts();
		native.SeedKeypad(5f, 6f, "1234");
		native.ApplyKeypadCodes(native.Keypads);
		Assert.True(native.HasPendingRestore);
		var audit = new WorldRestoreAudit();
		using var restarted = WorldSaveFixture.Create(
			"continue-supersede-restart", repository: fixture.Repository, nativeWorldFacts: native, worldEntities: entities, audit: audit);

		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);

		// The dead attempt's arms are released, with the reason named...
		Assert.False(entities.Armed);
		Assert.Contains("superseded", Assert.Single(entities.Cancels), StringComparison.Ordinal);
		Assert.Contains("cancel-pending", native.Calls);
		// ...including the adapter's native handover, which carries no stamp of its own:
		// the dead attempt's keypad code must not ride this restore's world-fact half.
		Assert.False(native.HasPendingRestore);

		// ...and it is NOT one of the halves the new restore owes: the writers armed for
		// THIS attempt are the world-fact half alone (the fixture composes no item control).
		Assert.Equal(1, audit.ExpectedHalves.Count);
		Assert.True(audit.AwaitingLiveWrite);

		// The world the new attempt replaced is still the one its own halves belong to.
		audit.LiveWriteFinished(WorldRestoreHalf.WorldFacts, restarted.Kernel.RestoreSequence, complete: true, refused: [], summary: "the world facts landed");
		Assert.False(audit.AwaitingLiveWrite);
		Assert.Equal(fixture.WorldId, audit.Last!.WorldId);
	}

	private static RestoredWorldEntityFacts EntityFacts() => new(
		[
			new EntityEventMsg
			{
				Kind = EntityEventKind.BearTrapClamped,
				Extra = 3,
				Position = new NetVector2Msg(1.5f, 2.5f),
			},
		],
		[new OpenedEntityFact(EntityPosition.FromPlacement(3.5f, 4.5f) with { PrefabId = "medcrate" })],
		[new BuildingEntityHealthEntryMsg { X = 5.5f, Y = 6.5f, Health = 12f }]);

	[Fact]
	public void TryContinue_OpensTheAccountForTheSameRestoreItStampedTheFactTablesWith()
	{
		// The identity the restore account attributes by: the click restores the kernel,
		// every arm it creates is stamped with THAT restore's sequence, and the account
		// is opened for the same value. A drift here would make the restore's own halves
		// unattributable — they would be ignored as stragglers and the restore would
		// never report.
		using var fixture = WorldSaveFixture.Create("continue-audit-identity");
		SaveLayerEnd(fixture, withCharacter: false);
		Assert.True(fixture.Repository.Repository.SetLastOpenedWorld(fixture.WorldId));

		var audit = new WorldRestoreAudit();
		var reports = new List<WorldRestoreLiveWriteReport>();
		audit.Reported += reports.Add;
		using var restarted = WorldSaveFixture.Create("continue-audit-identity-restart", repository: fixture.Repository, audit: audit);

		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);

		// The attempt this continue applied: the world-fact tables carry it...
		Assert.Equal(restarted.Kernel.RestoreSequence, restarted.WorldFacts.AppliedRestoreSequence);

		// ...and a half carrying it is THIS restore's half, not a straggler.
		audit.LiveWriteFinished(WorldRestoreHalf.WorldFacts, restarted.Kernel.RestoreSequence, complete: true, refused: [], summary: "the world facts landed");

		var report = Assert.Single(reports);
		Assert.True(report.Complete);
		Assert.Equal(fixture.WorldId, report.WorldId);
	}

	[Fact]
	public void TryContinue_Twice_KeepsTheSameFingerprintAndFacts()
	{
		using var fixture = WorldSaveFixture.Create("continue-idempotent");
		SaveLayerEnd(fixture, withCharacter: false);
		var expected = WorldArchiveRoundTrip.ItemFingerprint(fixture.Kernel.CreateCheckpoint());

		using var first = fixture.Restart("continue-idempotent-1");
		using var second = fixture.Restart("continue-idempotent-2");
		Assert.True(first.Service.TryContinue(out _));
		Assert.True(second.Service.TryContinue(out _));

		// Restoring an already-restored snapshot converges on the same world: same
		// identity, location and revision per item, and the same revision counter.
		Assert.Equal(expected, WorldArchiveRoundTrip.ItemFingerprint(first.Kernel.CreateCheckpoint()));
		Assert.Equal(expected, WorldArchiveRoundTrip.ItemFingerprint(second.Kernel.CreateCheckpoint()));
		Assert.Equal(first.Kernel.CurrentGlobalRevision, second.Kernel.CurrentGlobalRevision);
		Assert.Equal(first.Kernel.QueryRun()!.RunId, second.Kernel.QueryRun()!.RunId);
	}

	[Fact]
	public void ContainerTree_AfterRestore_HasExactlyOneParentPerChild()
	{
		// A container tree is an IN-LAYER fact, so it rides a mid-run cut: the layer the
		// cut names is the one its bodies stand in, and the restored rows belong to it.
		using var fixture = WorldSaveFixture.Create("continue-container-tree");
		var parent = new CharacterItemMsg
		{
			InstanceId = 100,
			ItemId = "bag",
			Condition = 1f,
			Contents =
			[
				new CharacterItemMsg { InstanceId = 101, ItemId = "water", Condition = 0.5f },
				new CharacterItemMsg { InstanceId = 102, ItemId = "rope", Condition = 1f },
			],
		};
		Assert.True(fixture.Kernel.TrySpawn(HostId, new ItemIdentity(100, "bag"), ItemLocation.World(1, 2), parent, out _, out _));
		Assert.True(fixture.Kernel.TrySyncContainerFacts(HostId, parent, out _, out _));
		SaveMidRun(fixture);

		using var restarted = fixture.Restart("continue-container-tree-restart");
		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);

		var items = restarted.Kernel.QueryItems().Values.OrderBy(item => item.Identity.InstanceId).ToList();
		Assert.Equal([100UL, 101UL, 102UL], items.Select(item => item.Identity.InstanceId));

		// Exactly one parent per child, and the parent is the container: no child
		// is re-materialized as a second world item (acceptance row 2).
		var children = items.Where(item => item.Identity.InstanceId != 100).ToList();
		Assert.Equal(2, children.Count);
		Assert.All(children, child => Assert.Equal(ItemLocationKind.Contained, child.Location.Kind));
		Assert.All(children, child => Assert.Equal(100UL, child.Location.ParentItemId));
		Assert.Single(children.Select(child => child.Location.ParentItemId).Distinct());
		Assert.Equal(0.5f, items.Single(item => item.Identity.InstanceId == 101).Data.Condition);
	}

	[Fact]
	public void RemovedEnemy_StaysTerminalAfterRestore()
	{
		using var fixture = WorldSaveFixture.Create("continue-terminal-enemy");
		var enemyId = new EntityId(1UL, 7U, 0);
		Assert.True(fixture.Kernel.TryUpsertEnemy(HostId, new EnemyState(enemyId, "spider", 4f, false, false), out _, out _));
		Assert.True(fixture.Kernel.TryRemoveEnemy(HostId, enemyId, out _, out _));
		SaveLayerEnd(fixture, withCharacter: false);

		using var restarted = fixture.Restart("continue-terminal-enemy-restart");
		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);

		var enemies = restarted.Kernel.QueryEnemies()!;
		Assert.Empty(enemies.Enemies);
		Assert.Equal(enemyId, Assert.Single(enemies.Removed));

		// A terminal fact never resurrects: the kernel refuses the re-upsert and the
		// tombstone keeps the id out of the table.
		Assert.False(restarted.Kernel.TryUpsertEnemy(HostId, new EnemyState(enemyId, "spider", 4f, false, false), out _, out _));
		Assert.Empty(restarted.Kernel.QueryEnemies()!.Enemies);
		Assert.Equal(enemyId, Assert.Single(restarted.Kernel.QueryEnemies()!.Removed));
	}

	[Fact]
	public void ConsumedTrap_StaysConsumedAfterRestore()
	{
		// A consumed trap is an IN-LAYER fact keyed by kind and position, so it rides
		// a mid-run cut: the layer the cut names is the one the trap stands in. A
		// layer-end cut carries none of them — the layer it names is regenerated.
		using var fixture = WorldSaveFixture.Create("continue-terminal-trap");
		var position = new EntityPosition(3, 4);
		const int kind = (int)EntityEventKind.SpikeStabbed;
		Assert.True(fixture.Kernel.TryRecordTrapConsumed(HostId, position, kind, 7, 1234, out _, out _));
		SaveMidRun(fixture);

		using var restarted = fixture.Restart("continue-terminal-trap-restart");
		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);

		var first = Assert.Single(restarted.Kernel.QueryWorldEntities()!.Consumptions);
		Assert.Equal(new TrapConsumptionFact(position, kind, 7, 1234), first);
		var revision = restarted.Kernel.CurrentGlobalRevision;
		Assert.False(restarted.Kernel.TryRecordTrapConsumed(HostId, position, kind, 8, 5678, out var batch, out _));
		Assert.Null(batch);
		Assert.Equal(revision, restarted.Kernel.CurrentGlobalRevision);
		Assert.Equal(first, Assert.Single(restarted.Kernel.QueryWorldEntities()!.Consumptions));
	}

	[Fact]
	public void TryContinue_WithoutAReadableRunBaseline_IsRecoveredFromTheCutsOwnBackup()
	{
		using var fixture = WorldSaveFixture.Create("continue-damaged-run");
		SaveLayerEnd(fixture, withCharacter: false);
		var live = fixture.Repository.Workspace.LiveDirectory(fixture.WorldId);

		// The archive's live run baseline is replaced by a file the decoder cannot use. The
		// manifest still reads, so this is the refusal the READER's fallback cannot see — and
		// the cut's own backup (the transaction archives before it commits) holds the same
		// snapshot intact, so the continue recovers from it instead of refusing (S4/§6).
		File.WriteAllText(Path.Combine(live, SaveArchiveFormat.RunFileName), "[{\"runId\":42,\"randomState\":\"\"}]\n");

		using var restarted = fixture.Restart("continue-damaged-run-restart");
		Assert.True(restarted.Service.HasRestorableWorld);
		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);

		// The baseline is the RESTORED one — the layer the cut named — never a fresh layer.
		Assert.True(outcome.Started);
		Assert.Equal(1, restarted.Kernel.QueryRun()!.LayerIndex);

		// The refused snapshot is preserved as evidence in the world folder it was read from.
		Assert.Single(Directory.GetDirectories(
			fixture.Repository.Workspace.WorldDirectory(fixture.WorldId), SaveArchiveFormat.DamagedFolderPrefix + "*"));
		Assert.Contains("was promoted to the live snapshot", outcome.Summary, StringComparison.Ordinal);
	}

	[Fact]
	public void TryContinue_AppliesTheStoredHostCharacter()
	{
		using var fixture = WorldSaveFixture.Create("continue-host-character");
		SaveLayerEnd(fixture, withCharacter: true);

		using var restarted = fixture.Restart("continue-host-character-restart");
		Assert.True(restarted.Service.TryContinue(out _));

		var character = restarted.Characters.GetHostCharacterData();
		Assert.NotNull(character);
		Assert.Equal(100UL, Assert.Single(character!.Items).InstanceId);
		Assert.Empty(restarted.Service.PendingCharacters);
	}

	[Theory]
	[InlineData(true, true, "name-guest", false)]
	[InlineData(false, true, "steam-2002", false)]
	[InlineData(true, false, "name-guest", true)]
	[InlineData(false, true, "steam-2002", true)]
	public void GuestJoiningAfterSoloContinue_ReceivesTheArchivedCharacterBeforeWorldJoin(
		bool savedOverIp, bool joinsOverIp, string savedGuestKey, bool renamed)
	{
		const string clientIdentity = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
		const ulong guestId = 3002;
		const ulong lobbyId = 9001;
		var repository = SaveTestRepository.Create("continue-restarted-host");
		using (var original = WorldSaveFixture.Create("continue-restarted-host", ipDirect: savedOverIp, repository: repository))
		{
			original.Session.AddMember(2002, "Guest").ClientIdentity = renamed ? clientIdentity : "";
			Assert.True(original.Service.TryBeginRun(isTutorial: false));
			Assert.True(original.Kernel.TryStartRun(HostId, WorldSaveCaptureTests.Run(layerIndex: 1), out _, out _));
			var guestCharacter = WorldSaveCaptureTests.Character(200, "rope");
			guestCharacter.Position = new NetVector2Msg(40f, -12f);
			var rope = Assert.Single(guestCharacter.Items);
			rope.Label = "Return rope";
			Assert.True(original.Kernel.TrySpawn(
				HostId, new ItemIdentity(rope.InstanceId, rope.ItemId), ItemLocation.Carried(new ActorId(2002)), rope, out _, out _));
			original.Characters.SaveCharacterData(2002, guestCharacter);
			original.Kernel.ObserveCarriedSpawn(2002, 201, "splint");
			Assert.True(original.Kernel.TryApplyLimb(2002, 201, new(2002), 2, null, out _, out _));
			Assert.True(original.Service.TryRequestCut(WorldCutReason.MenuReturn, out var refusal), refusal);
			var cut = Assert.IsType<WorldCutReport>(
				original.Service.TryCaptureArmedCut(WorldSaveCaptureTests.Character(100, "bag"), frame: 0));
			Assert.True(cut.Captured, cut.Summary);
			Assert.True(repository.Repository.SetLastOpenedWorld(original.WorldId));
		}

		var network = new FakeNetwork();
		var transportIdentity = new FakeTransportIdentity { LocalPeerId = HostId, LocalIpDirectDisplayName = "Host" };
		var hostSteam = new FakeSteamService(HostId) { LobbyOwner = HostId, LobbyMembers = [HostId, guestId] };
		using var host = TestNode.Create(HostId, network, hostSteam, pumpFirstFrame: true, savesRoot: repository.Workspace.Root,
			extraRegistrations: services => services.Replace(ServiceDescriptor.Singleton<ITransportIdentity>(transportIdentity)));
		var saves = host.Services.GetRequiredService<IWorldSaveControl>();
		Assert.True(saves.TryContinue(out var outcome), outcome.Summary);
		Assert.Equal(savedGuestKey, Assert.Single(saves.PendingCharacters).PlayerKey);
		var kernel = host.Services.GetRequiredService<ItemKernelAuthority>();
		Assert.Null(kernel.FindItem(201));
		host.Services.GetRequiredService<IWorldControl>().WorldParams = new WorldStartParams();
		host.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		transportIdentity.IsIpDirect = joinsOverIp;
		hostSteam.FireLobbyCreated(lobbyId);

		var guestSteam = new FakeSteamService(guestId) { LobbyOwner = HostId, LobbyMembers = [HostId, guestId] };
		guestSteam.Personas[guestId] = renamed ? "Other transport name" : "Guest";
		guestSteam.LocalClientIdentity = renamed ? clientIdentity : "";
		using var guest = TestNode.Create(guestId, network, guestSteam, pumpFirstFrame: true);
		var handovers = new List<CharacterDataMsg>();
		var entryMessages = new List<NetMsg>();
		guest.Services.GetRequiredService<ICharacterDataControl>().CharacterDataReceived += (_, data) => handovers.Add(data);
		guest.Transport.MessageReceived += (_, frame) =>
		{
			var message = (NetMsg)frame[0];
			if (message is NetMsg.CharacterData or NetMsg.WorldJoin)
			{
				entryMessages.Add(message);
			}
		};
		guestSteam.FireLobbyEntered(lobbyId);

		Assert.Equal(new[] { NetMsg.CharacterData, NetMsg.WorldJoin }, entryMessages);
		var recovered = Assert.Single(handovers);
		var recoveredRope = Assert.Single(recovered.Items);
		Assert.Equal(200UL, recoveredRope.InstanceId);
		Assert.Equal("Return rope", recoveredRope.Label);
		Assert.Equal(ItemLocation.Applied(new(guestId), 2), kernel.QueryItems()[201].Location);
		Assert.NotNull(recovered.Position);
		Assert.Equal((40f, -12f), (recovered.Position.X, recovered.Position.Y));
		Assert.Empty(saves.PendingCharacters);
	}

	[Fact]
	public void TryContinue_InIpDirectMode_ClaimsTheStoredCharacterByName()
	{
		using var fixture = WorldSaveFixture.Create("continue-ip-claim", ipDirect: true, displayName: "Host Name");
		SaveLayerEnd(fixture, withCharacter: true);

		// The same name in a different case/spacing still claims the character.
		using var restarted = fixture.Restart("continue-ip-claim-restart", ipDirect: true, displayName: " host  NAME ");
		Assert.True(restarted.Service.TryContinue(out _));

		Assert.NotNull(restarted.Characters.GetHostCharacterData());
	}

	[Fact]
	public void TryContinue_SameNamedMembersSavedTogether_UsesTheReturningClientsDigest()
	{
		const ulong originalGuestId = 2002UL;
		const ulong legacyGuestId = 2003UL;
		const ulong returningGuestId = 3002UL;
		const string clientIdentity = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
		using var fixture = WorldSaveFixture.Create("continue-same-name-cut", ipDirect: true);
		fixture.Session.AddMember(originalGuestId, "Guest").ClientIdentity = clientIdentity;
		fixture.Session.AddMember(legacyGuestId, "Guest");
		fixture.Characters.SaveCharacterData(legacyGuestId, WorldSaveCaptureTests.Character(300, "rope"));
		SaveLayerEnd(fixture, withCharacter: true, guestCharacter: true);

		using var restarted = fixture.Restart("continue-same-name-restore", ipDirect: true);
		restarted.Session.AddMember(returningGuestId, "Guest").ClientIdentity = clientIdentity;
		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);
		var restored = Assert.IsType<CharacterDataMsg>(restarted.Characters.GetSavedCharacter(returningGuestId));
		Assert.Equal(200UL, Assert.Single(restored.Items).InstanceId);
		var unclaimed = Assert.Single(restarted.Service.PendingCharacters);
		Assert.Equal("name-guest", unclaimed.PlayerKey);
		Assert.Equal(300UL, Assert.Single(unclaimed.Character.Items).InstanceId);
	}

	[Fact]
	public void TryContinue_OverSteamMode_AdoptsTheNameKeyWhoseNameMatches()
	{
		using var fixture = WorldSaveFixture.Create("continue-ip-to-steam", ipDirect: true, displayName: "Host Name");
		SaveLayerEnd(fixture, withCharacter: true);

		// The player keeps one identity across transports (2026-11-11): the stored display-name
		// key is handed to the host when the Steam persona spells the same name, so a transport
		// switch costs no progress. A different name still waits for its owner (CharacterAdoptionTests).
		using var restarted = fixture.Restart("continue-ip-to-steam-restart", displayName: "Host Name");
		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);

		Assert.NotNull(restarted.Characters.GetHostCharacterData());
		Assert.NotNull(outcome.LocalCharacter);
	}

	[Fact]
	public void TryContinue_TwoPresentPlayersSharingADisplayName_HandsTheCharacterToNobodyAndNamesIt()
	{
		// The world was saved while ONE "Bob" was present, so characters/name-bob.json exists.
		// A second player using the same display name then shows up: IP-direct keys by name, so
		// both claim that one file. Handing it to either could hand over the other player's
		// character, so it is refused for both (decision 177) — and the refusal is in the account.
		using var fixture = WorldSaveFixture.Create("continue-ambiguous-claim", ipDirect: true, displayName: "Bob");
		SaveLayerEnd(fixture, withCharacter: true);

		using var restarted = fixture.Restart("continue-ambiguous-restart", ipDirect: true, displayName: "Bob");
		restarted.Session.AddMember(2002UL, "Bob");
		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);

		Assert.Null(restarted.Characters.GetHostCharacterData());
		Assert.Null(restarted.Characters.GetSavedCharacter(2002UL));
		Assert.Contains("name-bob", outcome.Summary, StringComparison.Ordinal);
		Assert.Contains("more than one player present", outcome.Summary, StringComparison.Ordinal);
	}

	[Fact]
	public void TryContinue_BindsAPresentMembersCharacterThroughTheExistingPath()
	{
		using var fixture = WorldSaveFixture.Create("continue-guest");
		fixture.Session.AddMember(2002UL, "Guest");
		SaveLayerEnd(fixture, withCharacter: true, guestCharacter: true);

		using var restarted = fixture.Restart("continue-guest-restart");
		restarted.Session.AddMember(2002UL, "Guest");
		Assert.True(restarted.Service.TryContinue(out _));

		Assert.NotNull(restarted.Characters.GetSavedCharacter(2002UL));
		Assert.NotNull(restarted.Characters.GetHostCharacterData());
	}

	[Fact]
	public void TryContinue_WithADamagedLiveManifest_FallsBackToTheBackup()
	{
		using var fixture = WorldSaveFixture.Create("continue-backup-fallback");
		SaveLayerEnd(fixture, withCharacter: false);
		var live = fixture.Repository.Workspace.LiveDirectory(fixture.WorldId);
		var manifestPath = Path.Combine(live, SaveArchiveFormat.ManifestFileName);
		File.WriteAllText(manifestPath, "{ not json");
		Assert.Equal("{ not json", File.ReadAllText(manifestPath));

		using var restarted = fixture.Restart("continue-backup-fallback-restart");
		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);

		// The live manifest is the only hard gate: a damaged one opens the newest
		// readable backup and SAYS SO in the report (§6, decision 163).
		Assert.True(outcome.Started);
		Assert.True(outcome.Summary.Contains("ManifestUnreadable", StringComparison.Ordinal), $"summary was: {outcome.Summary} (world {restarted.WorldId}, fixture world {fixture.WorldId})");
		Assert.True(outcome.Salvage.Report.Entries.Count > 0, "a fallback is never silent (§6)");
		Assert.Contains(outcome.Salvage.Report.Entries, entry => entry.Reason == DamageReport.EntryReason.ManifestUnreadable);
		Assert.NotNull(restarted.Kernel.QueryRun());
	}

	[Fact]
	public void TryContinue_WithoutAWorld_IsRefused()
	{
		using var fixture = WorldSaveFixture.Create("continue-empty");

		// The repository lists only folders that exist: with none, the entry has
		// nothing to open and says so instead of starting a fresh run.
		Directory.Delete(fixture.Repository.Repository.PathOfWorld(fixture.Repository.WorldId), recursive: true);

		Assert.False(fixture.Service.HasRestorableWorld);
		Assert.False(fixture.Service.TryContinue(out var outcome));
		Assert.Contains("no CUO world", outcome.Summary, StringComparison.Ordinal);
	}

	// ---- the layer-scoped kernel tables (enemies, fluids) ----

	[Fact]
	public void LayerEndRestore_LendsNoReplacedLayerEnemyRowToTheNewLayer()
	{
		// A live enemy row is a fact about ONE layer: the layout it stands in and the
		// id the host allocated for it belong to that layer. A layer-end cut names the
		// layer being ENTERED — regenerated from the run baseline with its own enemies
		// — so the rows describe the layer being LEFT. Restoring them puts a foreign
		// layer's fact into the kernel, where a late-joining guest's checkpoint carries
		// it and the guest's position pairing can hand it to a freshly generated enemy.
		// The tombstone is NOT in this set (a terminal fact must stay terminal).
		using var fixture = WorldSaveFixture.Create("continue-layer-end-enemy");
		var enemyId = new EntityId(1UL, 7U, 0);
		Assert.True(fixture.Kernel.TryUpsertEnemy(
			HostId, new EnemyState(enemyId, "spider", 4f, false, false), out _, out _));
		SaveMidRunAsLayerEnd(fixture, "continue-layer-end-enemy");

		using var restarted = fixture.Restart("continue-layer-end-enemy-restart");
		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);

		Assert.Empty(restarted.Kernel.QueryEnemies()!.Enemies);
	}

	[Fact]
	public void LayerEndRestore_LendsNoReplacedLayerFluidRowToTheNewLayer()
	{
		// The fluid table is the same shape of fact: coarse per-chunk totals of ONE
		// layer's grid. The regenerated layer runs its own 5 s aggregation, so a
		// restored chunk total would be stale truth about a grid that no longer exists.
		using var fixture = WorldSaveFixture.Create("continue-layer-end-fluid");
		Assert.True(fixture.Kernel.TryUpdateFluidRegion(
			HostId, new FluidRegionState(1, 2, 7, 1, 50), out _, out _));
		SaveMidRunAsLayerEnd(fixture, "continue-layer-end-fluid");

		using var restarted = fixture.Restart("continue-layer-end-fluid-restart");
		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);

		Assert.Empty(restarted.Kernel.QueryFluids()?.Regions ?? []);
	}

	[Fact]
	public void MidRunRestore_KeepsTheLayerScopedRowsTheCutNames()
	{
		// The other half of the rule above: a mid-run cut names the layer its bodies
		// stand in, and the restore REBUILDS that layer — so its enemy rows and its fluid
		// chunks are that layer's own facts and must come back. Only a cut that names the
		// layer being ENTERED drops them, which is what makes the drop a rule about the
		// cut kind rather than a blanket "never restore these tables".
		using var fixture = WorldSaveFixture.Create("continue-mid-run-layer-tables");
		var enemyId = new EntityId(1UL, 7U, 0);
		Assert.True(fixture.Kernel.TryUpsertEnemy(
			HostId, new EnemyState(enemyId, "spider", 4f, false, false), out _, out _));
		Assert.True(fixture.Kernel.TryUpdateFluidRegion(
			HostId, new FluidRegionState(1, 2, 7, 1, 50), out _, out _));
		SaveMidRun(fixture);

		using var restarted = fixture.Restart("continue-mid-run-layer-tables-restart");
		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);

		Assert.Equal(enemyId, Assert.Single(restarted.Kernel.QueryEnemies()!.Enemies).EntityId);
		Assert.Equal(7, Assert.Single(restarted.Kernel.QueryFluids()!.Regions).TotalAmount);
	}

	[Fact]
	public void SessionEnd_ReportsTheWorldFactHalfTheRestoreStillOwed()
	{
		// A restore's world-fact half lands at the world-entry seam, which a session that
		// ends first never reaches. The account must not stay awaiting a half nobody will
		// ever report: the loss is named instead (§6: silent loss is forbidden).
		using var fixture = WorldSaveFixture.Create("continue-session-end-facts");
		fixture.WorldFacts.SeedBlockState(1, 1, 3);
		SaveMidRun(fixture);

		var audit = new WorldRestoreAudit();
		var reports = new List<WorldRestoreLiveWriteReport>();
		audit.Reported += reports.Add;
		using var restarted = WorldSaveFixture.Create(
			"continue-session-end-facts-restart", repository: fixture.Repository, audit: audit);

		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);
		Assert.Equal(1, audit.ExpectedHalves.Count);
		Assert.True(audit.AwaitingLiveWrite);
		Assert.True(restarted.WorldFacts.HasPendingLiveReplay, "the restored cut is still waiting for the world-entry seam");

		restarted.Session.FireSessionEnded();

		Assert.False(
			audit.AwaitingLiveWrite,
			"the session ended before the world-entry seam, so the world-fact half can never report and the account must be closed WITH a report");
		var report = Assert.Single(reports);
		Assert.False(report.Complete);
		Assert.Equal(fixture.WorldId, report.WorldId);
	}

	[Fact]
	public void SessionEnd_ReportsTheWorldFactHalfEvenWhenOnlyTheAdapterHoldsIt()
	{
		// The other shape of the same half: a cut that carried no Runtime world fact
		// (nothing for the block diff or the radiation line) and only the adapter's native
		// handover. The ACCOUNT is what says a half is owed, so the report must not depend
		// on the Runtime marker being set.
		using var fixture = WorldSaveFixture.Create("continue-session-end-native");
		SaveMidRun(fixture);

		var native = new FakeNativeWorldFacts();
		var audit = new WorldRestoreAudit();
		var reports = new List<WorldRestoreLiveWriteReport>();
		audit.Reported += reports.Add;
		using var restarted = WorldSaveFixture.Create(
			"continue-session-end-native-restart", repository: fixture.Repository, nativeWorldFacts: native, audit: audit);

		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);

		// The adapter holds the restored native values (keypad codes, damage rows,
		// recipes); the Runtime tables have nothing pending.
		restarted.WorldFacts.ClearPendingLiveReplay();
		native.SeedKeypad(5f, 6f, "1234");
		native.ApplyKeypadCodes(native.Keypads);
		Assert.True(native.HasPendingRestore);
		Assert.False(restarted.WorldFacts.HasPendingLiveReplay);

		restarted.Session.FireSessionEnded();

		Assert.False(
			audit.AwaitingLiveWrite,
			"the session ended before the world-entry seam, so the half only the adapter holds must still be accounted");
		var report = Assert.Single(reports);
		Assert.False(report.Complete);
	}

	[Fact]
	public void TryContinue_SupersedesThePreviousAttemptsItemReconcile()
	{
		// The item half is the port the save layer used to take as the WHOLE IItemControl, which
		// no suite could assemble — so its call sites were verified by reading only. They are
		// pinned here, the way the release METHOD is pinned by RestoredWorldItemContractTests.
		using var fixture = WorldSaveFixture.Create("continue-items-supersede");
		SaveMidRun(fixture);
		Assert.True(fixture.Repository.Repository.SetLastOpenedWorld(fixture.WorldId));

		// An attempt that never reached its generation reconcile left its set armed.
		var items = new FakeRestoredWorldItemSource { Armed = true };
		using var restarted = WorldSaveFixture.Create(
			"continue-items-supersede-restart", repository: fixture.Repository, items: items);

		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);

		Assert.False(items.Armed);
		Assert.Contains(items.Cancels, reason => reason.Contains("superseded", StringComparison.Ordinal));
	}

	[Fact]
	public void ALayerEndRestore_DropsTheItemHalfBeforeTheAccountOpens()
	{
		// A layer-end cut's item rows describe the layer being LEFT, so nothing will reconcile
		// them: the expectation is dropped BEFORE the account opens, and the account must not
		// owe a half this cut never had ("a cancelled half is not a lost one").
		using var fixture = WorldSaveFixture.Create("continue-items-layer-end");
		SaveMidRunAsLayerEnd(fixture, "continue-items-layer-end");

		var items = new FakeRestoredWorldItemSource { Armed = true };
		var audit = new WorldRestoreAudit();
		using var restarted = WorldSaveFixture.Create(
			"continue-items-layer-end-restart", repository: fixture.Repository, items: items, audit: audit);

		Assert.True(restarted.Service.TryContinue(out var outcome), outcome.Summary);

		Assert.False(items.Armed);
		Assert.Contains(items.Cancels, reason => reason.Contains("layer-end cut", StringComparison.Ordinal));
		Assert.Equal([WorldRestoreHalf.WorldFacts], audit.ExpectedHalves);
	}

	[Fact]
	public void AbandonRestore_CancelsTheArmedItemReconcileToo()
	{
		// The abandon path releases every handover the click armed — the item half included,
		// or the next run's generation would reconcile its fresh objects against a dead
		// attempt's ids.
		var items = new FakeRestoredWorldItemSource { Armed = true };
		using var fixture = WorldSaveFixture.Create("abandon-items", items: items);
		SaveMidRun(fixture);

		// A new run's own arm release belongs to the adapter (RunSaveCoordinator.BeginRun), not
		// to the save layer's TryBeginRun — so the set is still armed here.
		Assert.True(items.Armed);

		fixture.Service.AbandonRestore("the restore published no run baseline, so no world generation will consume it");

		Assert.False(items.Armed);
		Assert.Contains(items.Cancels, reason => reason.Contains("no run baseline", StringComparison.Ordinal));
	}

	// ---- helpers ----

	/// <summary>
	/// Cuts one layer-end snapshot of the fixture's kernel (with an optional host/guest
	/// character) and advances to layer 1. The seeded item is a CARRIED one: a layer-end
	/// cut names the layer being ENTERED, so a world-rooted record would describe the
	/// layer being replaced and the archive does not carry it (§3.4) — the record that
	/// crosses the boundary is the carried one.
	/// </summary>
	private static void SaveLayerEnd(WorldSaveFixture fixture, bool withCharacter, bool guestCharacter = false, bool seedItem = true)
	{
		Assert.True(fixture.Service.TryBeginRun(isTutorial: false));
		Assert.True(fixture.Kernel.TryStartRun(HostId, WorldSaveCaptureTests.Run(layerIndex: 0), out _, out _));
		if (seedItem)
		{
			Assert.True(fixture.Kernel.TrySpawn(
				HostId,
				new ItemIdentity(100, "bag"),
				ItemLocation.Carried(new ActorId(HostId)),
				new CharacterItemMsg { InstanceId = 100, ItemId = "bag", Condition = 1f },
				out _,
				out _));
		}

		if (withCharacter)
		{
			fixture.Characters.SaveHostCharacterData(WorldSaveCaptureTests.Character(100, "bag"));
		}

		if (guestCharacter)
		{
			fixture.Characters.SaveCharacterData(2002UL, WorldSaveCaptureTests.Character(200, "rope"));
		}

		Assert.True(fixture.Kernel.TryAdvanceLayer(HostId, WorldSaveCaptureTests.Run(layerIndex: 1), out _, out _));

		// The cut is written by the kernel's commit event; the world pointer makes
		// the continue deterministic.
		Assert.True(fixture.Repository.Repository.SetLastOpenedWorld(fixture.WorldId));
	}

	/// <summary>
	/// Cuts the fixture's kernel MID-RUN — so the archive carries the layer-scoped enemy
	/// and fluid rows — and then patches the manifest to name a LAYER-END cut. That is
	/// the shape a layer-end restore has to be robust against: an archive written by a
	/// build that still let those rows through, or by a hand-edited/white-box one. The
	/// encoder drops them for a layer-end cut it writes itself (pinned by
	/// <see cref="WorldSnapshotWorldFactsTests.Encode_LayerEndCut_DropsTheLiveEnemyAndFluidRowsButKeepsTheTombstone"/>),
	/// which is exactly why the restore half cannot be proven through the service's own
	/// cut path. The manifest is not covered by the payload digests, so the patch is the
	/// only edit the loader will not notice — and the restore's job is to be right anyway.
	/// </summary>
	private static void SaveMidRunAsLayerEnd(WorldSaveFixture fixture, string label)
	{
		_ = label;
		SaveMidRun(fixture);
		var manifestPath = Path.Combine(fixture.Repository.Workspace.LiveDirectory(fixture.WorldId), "manifest.json");
		var manifest = File.ReadAllText(manifestPath);
		Assert.Contains("\"mid-run\"", manifest, StringComparison.Ordinal);
		File.WriteAllText(manifestPath, manifest.Replace("\"mid-run\"", "\"layer-end\""));
	}

	/// <summary>
	/// Cuts one MID-RUN snapshot of the fixture's kernel and points the continue pointer
	/// at it. This is the kind that carries IN-LAYER facts: the layer it names is the one
	/// the bodies stand in, so its world items are restored into that same layer.
	/// </summary>
	private static void SaveMidRun(WorldSaveFixture fixture)
	{
		Assert.True(fixture.Service.TryBeginRun(isTutorial: false));
		Assert.True(fixture.Kernel.TryStartRun(HostId, WorldSaveCaptureTests.Run(layerIndex: 2), out _, out _));
		Assert.True(fixture.Service.TryRequestCut(WorldCutReason.MenuReturn, out var refusal), refusal);
		Assert.NotNull(fixture.Service.TryCaptureArmedCut(null, frame: 0));
		Assert.True(fixture.Repository.Repository.SetLastOpenedWorld(fixture.WorldId));
	}
}
