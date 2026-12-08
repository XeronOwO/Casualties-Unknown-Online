using System.Linq;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Networking;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public sealed class FleshRebuilderSettlementTests
{
	private const ulong Tool = 70;
	private const ulong First = 71;

	[Theory]
	[InlineData(false, "matching")]
	[InlineData(true, "matching")]
	[InlineData(false, "wrong life")]
	[InlineData(true, "wrong life")]
	[InlineData(false, "different branch")]
	[InlineData(false, "missing head")]
	[InlineData(true, "unreadable body")]
	public void WoundRequestUsesThePatientsLiveVerdictBeforeSpending(bool guestPays, string liveState)
	{
		var live = new RebuilderPatientCapture();
		using var world = ItemSimWorld.Create(services => services.AddSingleton<ILocalCharacterCapture>(live));
		var fixture = Arrange(world, guestPays);
		var actor = guestPays ? world.G1 : world.Host;
		var liveBody = CharacterDataClone.Of(fixture.Body);
		liveBody.Health = fixture.Body.Health!.Copy();
		switch (liveState)
		{
			case "wrong life":
				liveBody.Deaths++;
				break;
			case "different branch":
				liveBody.Health.BothEyesGone = true;
				break;
			case "missing head":
				liveBody.Limbs[0].Dismembered = true;
				break;
		}
		live.Body = liveState == "unreadable body" ? null : liveBody;

		var interaction = actor.Services.GetRequiredService<IPlayerInteractionControl>();
		PlayerItemUseResultMsg? result = null;
		var refused = false;
		interaction.UseReceived += message => result = message;
		interaction.UseRefused += () => refused = true;
		world.Driver.Tick(33);
		interaction.SendUseRequest(fixture.Patient, Tool, 0);
		world.Driver.TickUntil(() => result is not null || refused, 500);

		Assert.Equal(1, live.Reads);
		Assert.Equal(liveState != "matching", refused);
		Assert.True(liveBody.Health.Disfigured); // Preflight/transport does not mutate the live body.
		if (refused)
		{
			Assert.Null(result);
			Assert.True(Snapshot(world, fixture.Patient).Health!.Disfigured);
			Assert.Equal(ItemLocationKind.Contained, fixture.Kernel.FindItem(First)!.Value.Location.Kind);
		}
		else
		{
			Assert.Equal(FleshRebuilderEffect.RestoreFace, result?.FleshRebuilder?.Effect);
			Assert.False(Snapshot(world, fixture.Patient).Health!.Disfigured);
			Assert.Equal(ItemLocationKind.Terminal, fixture.Kernel.FindItem(First)!.Value.Location.Kind);
		}
	}

	private sealed class RebuilderPatientCapture : ILocalCharacterCapture
	{
		public bool HasLiveCapture => true;
		internal CharacterDataMsg? Body { get; set; }
		internal int Reads { get; private set; }

		public CharacterDataMsg? CaptureLocal()
		{
			Reads++;
			return Body;
		}
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void ExactLoadAndPatientStateCommitTogetherBeforePublication(bool guestPays)
	{
		using var world = ItemSimWorld.Create();
		var fixture = Arrange(world, guestPays);
		var body = fixture.Body;
		var offer = fixture.Settlement.Capture(fixture.Operator, fixture.Patient, Tool, 0);
		Assert.NotNull(offer);
		Assert.Equal(4, offer.Load.Count);
		var publications = 0;
		PlayerItemUseResultMsg? hostUse = null;
		PlayerItemUseResultMsg? guestUse = null;
		world.Host.Services.GetRequiredService<IPlayerInteractionControl>().UseReceived += msg => hostUse = msg;
		world.G1.Services.GetRequiredService<IPlayerInteractionControl>().UseReceived += msg => guestUse = msg;
		fixture.Kernel.BatchCommitted += batch =>
		{
			var use = batch.Events.OfType<PlayerItemUseResultEvent>().SingleOrDefault();
			if (use?.FleshRebuilder is not { } receipt)
			{
				return; // Ordinary player state traffic may publish independently during the network tick.
			}

			Assert.Equal(batch.OperationId.Value, receipt.TreatmentId);
			Assert.Equal(4, batch.Events.OfType<ItemDestroyedEvent>().Count());
			Assert.False(Assert.Single(batch.Events.OfType<PlayerStatusUpdatedEvent>()).State.Body!.Disfigured);
			var saved = Snapshot(world, fixture.Patient);
			Assert.False(saved.Health!.Disfigured);
			Assert.Equal(12f, saved.Limbs[1].BleedAmount);
			Assert.Empty(Assert.Single(Snapshot(world, fixture.Operator).Items).Contents);
			publications++;
		};

		Assert.True(fixture.Settlement.TryCommit(offer, FleshRebuilderEffect.RestoreFace));
		Assert.True(body.Health!.Disfigured);
		Assert.False(fixture.Settlement.TryCommit(offer, FleshRebuilderEffect.RestoreFace));
		Assert.Equal(1, publications);
		Assert.Equal(ItemLocationKind.Carried, fixture.Kernel.FindItem(Tool)!.Value.Location.Kind);
		world.Driver.Tick(33);
		Assert.Equal(1, publications);
		Assert.NotNull(hostUse);
		Assert.NotNull(guestUse);
		Assert.Equal(hostUse.FleshRebuilder, guestUse.FleshRebuilder);
		var paid = new[] { First, First + 1, First + 2, First + 3 };
		Assert.Equal(paid, hostUse.FleshRebuilderPaidItems.OrderBy(id => id));
		Assert.Equal(paid, guestUse.FleshRebuilderPaidItems.OrderBy(id => id));
		Assert.Equal(hostUse.FleshRebuilderGeneration!.RunEpoch, guestUse.FleshRebuilderGeneration!.RunEpoch);
		Assert.Equal(offer.Generation.RunEpoch, guestUse.FleshRebuilderGeneration.RunEpoch);
		Assert.Equal(offer.Generation.LayerIndex, guestUse.FleshRebuilderGeneration.LayerIndex);
		Assert.Equal(fixture.Operator, guestUse.UserSteamId);
		Assert.Equal(fixture.Patient, guestUse.TargetSteamId);
		Assert.Equal(0, guestUse.LimbIndex);
		Assert.False(guestUse.ItemDestroyed);
		Assert.False(guestUse.TargetRunsLimbAction);
		Assert.Null(guestUse.Health);
		Assert.Empty(guestUse.Limbs);
		Assert.NotNull(guestUse.FleshRebuilder);
		Assert.NotEqual(0ul, guestUse.FleshRebuilder.TreatmentId);
		Assert.Equal(offer.PatientDeaths, guestUse.FleshRebuilder.PatientDeaths);
		Assert.Equal(FleshRebuilderEffect.RestoreFace, guestUse.FleshRebuilder.Effect);
	}

	[Fact]
	public void LostTreatmentBatchReplaysOnceThroughTheExistingRevisionGap()
	{
		using var world = ItemSimWorld.Create();
		var fixture = Arrange(world, guestPays: false);
		var offer = fixture.Settlement.Capture(fixture.Operator, fixture.Patient, Tool, 0);
		Assert.NotNull(offer);
		world.Driver.Tick(33);
		var network = world.Driver.Network;
		var seen = 0;
		world.G1.Services.GetRequiredService<IPlayerInteractionControl>().UseReceived += msg =>
		{
			Assert.Equal(FleshRebuilderEffect.RestoreFace, msg.FleshRebuilder?.Effect);
			Assert.Equal([First, First + 1, First + 2, First + 3], msg.FleshRebuilderPaidItems.OrderBy(id => id));
			seen++;
		};
		network.SetFaults(world.Host.SteamId, world.G1.SteamId, new LinkFaults { DropMessageId = NetMsg.KernelEnvelope });
		Assert.True(fixture.Settlement.TryCommit(offer, FleshRebuilderEffect.RestoreFace));
		Assert.Equal(0, seen);
		network.SetFaults(world.Host.SteamId, world.G1.SteamId, new LinkFaults { Duplicate = true });
		Spawn(fixture.Kernel, fixture.Operator, 99, "flashlight", ItemLocation.Carried(new(fixture.Operator)));
		world.Driver.TickUntil(() => seen > 0, 500);
		Assert.Equal(1, seen);
		Assert.Equal(ItemLocationKind.Terminal, world.G1.Services.GetRequiredService<ItemKernelAuthority>().FindItem(First)?.Location.Kind);
	}

	[Fact]
	public void CheckpointAfterLostTreatmentRetainsThePatientReceipt()
	{
		using var world = ItemSimWorld.Create();
		var fixture = Arrange(world, guestPays: false);
		var offer = fixture.Settlement.Capture(fixture.Operator, fixture.Patient, Tool, 0);
		Assert.NotNull(offer);
		world.Driver.Tick(33);
		PlayerItemUseResultMsg? recovery = null;
		world.G1.Services.GetRequiredService<IPlayerInteractionControl>().UseReceived += msg => recovery = msg;
		world.Driver.Network.SetFaults(world.Host.SteamId, world.G1.SteamId, new LinkFaults { DropMessageId = NetMsg.KernelEnvelope });
		Assert.True(fixture.Settlement.TryCommit(offer, FleshRebuilderEffect.RestoreFace));
		Assert.Null(recovery);

		world.Driver.Network.SetFaults(world.Host.SteamId, world.G1.SteamId, new LinkFaults());
		world.Host.Services.GetRequiredService<IKernelProtocolControl>().SendCheckpoint(fixture.Patient);
		world.Driver.TickUntil(() => recovery is not null, 500);
		Assert.NotNull(recovery);
		Assert.Equal(fixture.Patient, recovery.TargetSteamId);
		Assert.Equal(offer.Generation.RunEpoch, recovery.FleshRebuilderGeneration!.RunEpoch);
		Assert.Equal(offer.HeadIndex, recovery.LimbIndex);
		Assert.Equal(FleshRebuilderEffect.RestoreFace, recovery.FleshRebuilder?.Effect);
		Assert.Equal(Snapshot(world, fixture.Patient).Health!.AppliedRebuilderTreatment, recovery.FleshRebuilder!.TreatmentId);
		var guest = world.G1.Services.GetRequiredService<ItemKernelAuthority>();
		Assert.Equal(ItemLocationKind.Terminal, guest.FindItem(First)?.Location.Kind);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void HandbackKeepsTheCommittedGuestTreatmentOrTheEmptyTool(bool guestPays)
	{
		using var world = ItemSimWorld.Create();
		var fixture = Arrange(world, guestPays);
		var offer = fixture.Settlement.Capture(fixture.Operator, fixture.Patient, Tool, 0);
		Assert.NotNull(offer);
		Assert.True(fixture.Settlement.TryCommit(offer, FleshRebuilderEffect.RestoreFace));

		CharacterDataMsg? handback = null;
		world.G1.Services.GetRequiredService<CharacterDataStore>().CharacterDataReceived += (_, row) =>
		{
			if (row.OwnerSteamId == world.G1.SteamId)
			{
				handback = row;
			}
		};
		world.Host.Services.GetRequiredService<ICharacterDataControl>().SendSavedCharacter(world.G1.SteamId);
		world.Driver.Tick(33);
		Assert.NotNull(handback);
		if (guestPays)
		{
			var tool = Assert.Single(handback.Items);
			Assert.Equal(Tool, tool.InstanceId);
			Assert.Empty(tool.Contents);
		}
		else
		{
			Assert.False(handback.Health!.Disfigured);
			Assert.Equal(12f, handback.Limbs[1].BleedAmount);
		}
	}

	[Fact]
	public void PatientReportsPreserveOnlyThePaidEffectUntilTheExactReceipt()
	{
		using var world = ItemSimWorld.Create();
		var fixture = Arrange(world, guestPays: false);
		var offer = fixture.Settlement.Capture(fixture.Operator, fixture.Patient, Tool, 0);
		Assert.NotNull(offer);
		Assert.True(fixture.Settlement.TryCommit(offer, FleshRebuilderEffect.RestoreFace));
		var store = world.Host.Services.GetRequiredService<CharacterDataStore>();
		var receipt = Snapshot(world, fixture.Patient).Health!.AppliedRebuilderTreatment;
		Assert.NotEqual(0ul, receipt);

		var earlyEvent = new LimbStateEventMsg { OwnerSteamId = fixture.Patient, Health = fixture.Body.Health!.Copy() };
		earlyEvent.Health.EyeGone = true;
		Assert.True(store.ApplyLimbStateEvent(earlyEvent));
		Assert.False(Snapshot(world, fixture.Patient).Health!.Disfigured);
		Assert.True(Snapshot(world, fixture.Patient).Health!.EyeGone);

		var early = CharacterDataClone.Of(fixture.Body);
		early.Health = fixture.Body.Health!.Copy();
		early.Health.AppliedRebuilderTreatment = receipt + 1;
		early.Health.Stamina = 37f;
		Assert.True(store.SaveReportedCharacterData(fixture.Patient, early));
		Assert.False(Snapshot(world, fixture.Patient).Health!.Disfigured);
		Assert.Equal(37f, Snapshot(world, fixture.Patient).Health!.Stamina);
		Assert.Equal(receipt, Snapshot(world, fixture.Patient).Health!.AppliedRebuilderTreatment);

		var applied = CharacterDataClone.Of(Snapshot(world, fixture.Patient));
		applied.Health = applied.Health!.Copy();
		var oldLayer = CharacterDataClone.Of(applied);
		oldLayer.Generation = WorldGenerationReports.StampOf(world.Host, offer.Generation.LayerIndex + 1);
		Assert.True(store.SaveReportedCharacterData(fixture.Patient, oldLayer));
		Assert.True(store.RebuilderReports.IsPending(fixture.Patient, offer.Generation, offer.PatientDeaths));
		Assert.True(store.SaveReportedCharacterData(fixture.Patient, applied));
		Assert.False(store.RebuilderReports.IsPending(fixture.Patient, offer.Generation, offer.PatientDeaths));

		var injuredAgain = CharacterDataClone.Of(applied);
		injuredAgain.Health = applied.Health.Copy();
		injuredAgain.Health.Disfigured = true;
		Assert.True(store.SaveReportedCharacterData(fixture.Patient, injuredAgain));
		Assert.True(Snapshot(world, fixture.Patient).Health!.Disfigured);
	}

	[Fact]
	public void ReconnectingPatientKeepsPendingProtectionAcrossIpIdentityAdoption()
	{
		using var world = ItemSimWorld.Create();
		var fixture = Arrange(world, guestPays: false);
		var session = (ISessionControl)world.Host.Session;
		((FakeTransportIdentity)world.Host.Services.GetRequiredService<ITransportIdentity>()).IsIpDirect = true;
		var before = session.GetOrCreateMember(fixture.Patient);
		before.ClientIdentity = "11111111111111111111111111111111";
		var offer = fixture.Settlement.Capture(fixture.Operator, fixture.Patient, Tool, 0);
		Assert.NotNull(offer);
		Assert.True(fixture.Settlement.TryCommit(offer, FleshRebuilderEffect.RestoreFace));
		var store = world.Host.Services.GetRequiredService<CharacterDataStore>();
		Assert.True(store.RebuilderReports.IsPending(fixture.Patient, offer.Generation, offer.PatientDeaths));
		world.Host.Session.RemoveMember(fixture.Patient, "test reconnect");
		const ulong rejoined = 4001;
		var member = session.GetOrCreateMember(rejoined);
		member.ClientIdentity = before.ClientIdentity;
		member.Handshaken = true;
		store.SendSavedCharacter(rejoined);

		Assert.Null(store.GetSavedCharacter(fixture.Patient));
		Assert.False(store.RebuilderReports.IsPending(fixture.Patient, offer.Generation, offer.PatientDeaths));
		var handback = Assert.IsType<CharacterDataMsg>(store.GetSavedCharacter(rejoined));
		Assert.True(store.RebuilderReports.IsPending(rejoined, offer.Generation, offer.PatientDeaths));
		Assert.False(handback.Health!.Disfigured);
		Assert.NotEqual(0ul, handback.Health.AppliedRebuilderTreatment);

		var early = CharacterDataClone.Of(fixture.Body);
		early.Health = fixture.Body.Health!.Copy();
		Assert.True(store.SaveReportedCharacterData(rejoined, early));
		Assert.False(store.GetSavedCharacter(rejoined)!.Health!.Disfigured);
		Assert.True(store.SaveReportedCharacterData(rejoined, handback));
		Assert.False(store.RebuilderReports.IsPending(rejoined, offer.Generation, offer.PatientDeaths));
	}

	[Fact]
	public void MissingHeadInAnEarlierSnapshotDoesNotLosePaidTissueTreatment()
	{
		using var world = ItemSimWorld.Create();
		var fixture = Arrange(world, guestPays: false);
		var store = world.Host.Services.GetRequiredService<CharacterDataStore>();
		fixture.Body.Health!.Disfigured = false;
		fixture.Body.Limbs[0].MuscleHealth = 57f;
		Assert.True(store.SaveCharacterData(fixture.Patient, fixture.Body));
		var offer = fixture.Settlement.Capture(fixture.Operator, fixture.Patient, Tool, 0);
		Assert.NotNull(offer);
		Assert.True(fixture.Settlement.TryCommit(offer, FleshRebuilderEffect.RestoreTissue));

		var partial = CharacterDataClone.Of(fixture.Body);
		partial.Health = null;
		partial.Limbs.RemoveAt(0);
		partial.Limbs[0].Pain = 19f;
		Assert.True(store.SaveReportedCharacterData(fixture.Patient, partial));
		var saved = Snapshot(world, fixture.Patient);
		var head = Assert.Single(saved.Limbs, limb => limb.Index == 0);
		Assert.Equal(100f, head.MuscleHealth);
		Assert.True(head.Infected);
		Assert.Equal(50f, head.InfectionAmount);
		Assert.Equal(19f, Assert.Single(saved.Limbs, limb => limb.Index == 1).Pain);
		Assert.NotEqual(0ul, saved.Health!.AppliedRebuilderTreatment);
	}

	[Fact]
	public void LatePayerReportCannotReturnSpentIngredientsToTheArchive()
	{
		using var world = ItemSimWorld.Create();
		var fixture = Arrange(world, guestPays: true);
		var stale = CharacterDataClone.Of(Snapshot(world, fixture.Operator));
		stale.Generation = WorldGenerationReports.StampOf(world.Host);
		var offer = fixture.Settlement.Capture(fixture.Operator, fixture.Patient, Tool, 0);
		Assert.NotNull(offer);
		Assert.True(fixture.Settlement.TryCommit(offer, FleshRebuilderEffect.RestoreFace));

		// A later pickup not yet known to the kernel must not be discarded with the spent load.
		const ulong unjudged = 80;
		Assert.Single(stale.Items).Contents.Add(Item(unjudged, SpendFleshRebuilderLoadCommand.IngredientDefinition));
		var seen = false;
		world.Host.Services.GetRequiredService<CharacterDataStore>().CharacterDataReceived += (sender, report) =>
		{
			if (sender == fixture.Operator)
			{
				Assert.Equal(unjudged, Assert.Single(Assert.Single(report.Items).Contents).InstanceId);
				seen = true;
			}
		};

		world.G1.Services.GetRequiredService<ICharacterDataControl>().ReportCharacterData(stale);
		world.Driver.TickUntil(() => seen, 500);
		var saved = Assert.Single(Snapshot(world, fixture.Operator).Items);
		Assert.Equal(Tool, saved.InstanceId);
		Assert.Equal(unjudged, Assert.Single(saved.Contents).InstanceId);
		Assert.Equal(ItemLocationKind.Terminal, fixture.Kernel.FindItem(First)!.Value.Location.Kind);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(1)]
	[InlineData(2)]
	[InlineData(3)]
	[InlineData(4)]
	public void RejectChangedLoadOrPatientBeforeSaving(int changed)
	{
		using var world = ItemSimWorld.Create();
		var fixture = Arrange(world, guestPays: true);
		var offer = fixture.Settlement.Capture(fixture.Operator, fixture.Patient, Tool, 0);
		Assert.NotNull(offer);
		var patient = fixture.Body;
		switch (changed)
		{
			case 0:
				Spawn(fixture.Kernel, fixture.Operator, 75, SpendFleshRebuilderLoadCommand.IngredientDefinition, ItemLocation.Contained(new(fixture.Operator), Tool));
				break;
			case 1:
				patient.Generation = WorldGenerationReports.StampOf(world.Host, 1);
				break;
			case 2:
				patient.Deaths++;
				break;
			case 3:
				patient.Health!.BothEyesGone = true;
				break;
			case 4:
				var stored = fixture.Kernel.QueryPlayers()!.Players.Single(row => row.SteamId == fixture.Patient);
				Assert.True(fixture.Kernel.TryUpdatePlayerStatus(fixture.Operator,
					stored.WithBody(stored.Body! with { BothEyesGone = true }), out _, out _));
				break;
		}

		var publications = 0;
		fixture.Kernel.BatchCommitted += _ => publications++;
		Assert.False(fixture.Settlement.TryCommit(offer, FleshRebuilderEffect.RestoreFace));
		Assert.Same(patient, Snapshot(world, fixture.Patient));
		Assert.Equal(0, publications);
		Assert.Equal(ItemLocationKind.Contained, fixture.Kernel.FindItem(First)!.Value.Location.Kind);
	}

	private static (ItemKernelAuthority Kernel, FleshRebuilderSettlement Settlement, ulong Operator, ulong Patient, CharacterDataMsg Body) Arrange(ItemSimWorld world, bool guestPays)
	{
		WorldGenerationReports.CommitRun(world.Host, 0);
		PlayerInteractionTestSession.MarkInWorld(world.Host);
		PlayerInteractionTestSession.MarkInWorld(world.G1);
		var kernel = world.Host.Services.GetRequiredService<ItemKernelAuthority>();
		var archive = world.Host.Services.GetRequiredService<CharacterDataStore>();
		var operatorId = guestPays ? world.G1.SteamId : world.Host.SteamId;
		var patient = guestPays ? world.Host.SteamId : world.G1.SteamId;
		var body = new CharacterDataMsg
		{
			Health = new CharacterHealthMsg { Alive = true, Disfigured = true },
			Generation = WorldGenerationReports.StampOf(world.Host),
			Limbs = [new CharacterLimbMsg { Index = 0, IsHead = true }, new CharacterLimbMsg { Index = 1, BleedAmount = 12f }],
		};
		var tool = Item(Tool, SpendFleshRebuilderLoadCommand.ToolDefinition);
		var operatorData = new CharacterDataMsg { Health = new CharacterHealthMsg { Alive = true, Conscious = true }, Items = [tool] };
		Save(world, archive, operatorId, operatorData);
		Save(world, archive, patient, body);
		var owner = new ActorId(operatorId);
		Spawn(kernel, operatorId, Tool, SpendFleshRebuilderLoadCommand.ToolDefinition, ItemLocation.Carried(owner));
		for (var id = First; id < First + 4; id++)
		{
			Spawn(kernel, operatorId, id, SpendFleshRebuilderLoadCommand.IngredientDefinition, ItemLocation.Contained(owner, Tool));
			tool.Contents.Add(Item(id, SpendFleshRebuilderLoadCommand.IngredientDefinition));
		}

		return (kernel, new FleshRebuilderSettlement(kernel, archive, world.Host.Services.GetRequiredService<ISessionControl>()), operatorId, patient, body);
	}

	private static CharacterItemMsg Item(ulong id, string definition) => new() { InstanceId = id, ItemId = definition, Condition = 1f };

	private static CharacterDataMsg Snapshot(ItemSimWorld world, ulong owner)
	{
		var archive = world.Host.Services.GetRequiredService<CharacterDataStore>();
		return owner == world.Host.SteamId ? archive.GetHostCharacterData()! : archive.GetSavedCharacter(owner)!;
	}

	private static void Save(ItemSimWorld world, CharacterDataStore archive, ulong owner, CharacterDataMsg snapshot)
	{
		if (owner == world.Host.SteamId)
		{
			archive.SaveHostCharacterData(snapshot);
		}
		else
		{
			Assert.True(archive.SaveCharacterData(owner, snapshot));
		}
	}

	private static void Spawn(ItemKernelAuthority kernel, ulong owner, ulong id, string definition, ItemLocation location)
	{
		var command = new SpawnItemCommand(kernel.NextOperationId(), new(owner), kernel.CurrentRunEpoch, AuthorityKind.HostOnly,
			new(id, definition), location, 0, ItemData.Empty with { Condition = 1f });
		Assert.True(kernel.TryExecuteHostCommand(command, owner, "rebuilder-test-spawn", out _, out var rejection), rejection?.Message);
	}
}
