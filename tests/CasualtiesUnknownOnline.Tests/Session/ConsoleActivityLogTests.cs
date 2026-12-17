using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.CommandConsoleTestSession;

namespace CasualtiesUnknownOnline.Tests.Session;

[Trait("Category", "Integration")]
public class ConsoleActivityLogTests
{
	[Fact]
	public void BothParticipantsSeeTheTransferAndItsReturnInCommitOrder()
	{
		var (host, guest) = CreateSession();
		var transfer = Transfer() with { ExactDestination = true };
		var returned = new PlayerInventoryTransferEvent(GuestId, HostId, transfer.Item, Returned: true);

		foreach (var node in new[] { host, guest })
		{
			var log = node.Services.GetRequiredService<ConsoleActivityLog>();
			ISessionControl session = node.Session;
			node.Steam.Personas[node.SteamId] = node == host ? "Alex" : "Sam";
			session.GetOrCreateMember(node == host ? GuestId : HostId).DisplayName = node == host ? "Sam" : "Alex";
			log.Record(Batch(1, transfer));
			log.Record(Batch(2, returned));

			Assert.Collection(log.Lines,
				line => Assert.Equal("console.activity.transfer", line.Key),
				line => Assert.Equal("console.activity.returned", line.Key));
			Assert.Equal(["Alex", "Sam", "bandage"], log.Lines[0].Args!);
			Assert.Equal(["Sam", "Alex", "bandage"], log.Lines[1].Args!);
			Assert.All(log.Lines, line => Assert.False(line.Notifiable));
		}
	}

	[Fact]
	public void ACommittedBatchKeepsEveryDistinctEffectExactlyOnce()
	{
		var (host, _) = CreateSession();
		var log = host.Services.GetRequiredService<ConsoleActivityLog>();
		var use = Use();
		var batch = Batch(1,
			Heal(),
			use with { WornItem = PlayerInteractionKernelCodec.FromCharacterItem(Item(42, "hat")) },
			use with { DrinkDose = [new("water", 0.25f)] },
			use with { AppliedDose = [new("water", 0.1f)] },
			use with { BloodVolumeAfterDraw = 0f });

		log.Record(batch);
		log.Record(batch);

		Assert.Collection(log.Lines,
			line => Assert.Equal("console.activity.heal", line.Key),
			line => Assert.Equal("console.activity.wear", line.Key),
			line => Assert.Equal("console.activity.drink", line.Key),
			line => Assert.Equal("console.activity.topical", line.Key),
			line => Assert.Equal("console.activity.draw", line.Key));
	}

	[Fact]
	public void CreationSelfActionsAndOtherPlayersInteractionsStayPrivate()
	{
		var (host, _) = CreateSession();
		var log = host.Services.GetRequiredService<ConsoleActivityLog>();
		var transfer = Transfer();
		var heal = Heal();
		var draw = Use() with { BloodVolumeAfterDraw = 2f };

		log.Record(Batch(1,
			transfer with { FromSteamId = 0, ToSteamId = HostId },
			transfer with { ToSteamId = 0 },
			transfer with { ToSteamId = HostId },
			transfer with { FromSteamId = 3001 },
			heal with { HealerSteamId = HostId },
			heal with { TargetSteamId = 3001 },
			draw with { UserSteamId = 0 },
			draw with { TargetSteamId = 3001 }));

		Assert.Empty(log.Lines);
	}

	[Fact]
	public void DeferredRequestsItemSettlementAndUnverifiedRebuildingAreNotEffects()
	{
		var (host, _) = CreateSession();
		var log = host.Services.GetRequiredService<ConsoleActivityLog>();
		var use = Use();
		log.Record(Batch(1,
			use with { TargetEatsTheItem = true, DrinkDose = [new("water", 0.25f)] },
			use with { TargetRunsLimbAction = true, AppliedDose = [new("water", 0.1f)] },
			use with { ItemAfter = Transfer().Item },
			use with { ItemDestroyed = true },
			use with { BecameLimbComponent = true },
			use with { FleshRebuilder = new(1, 0, 0, FleshRebuilderEffect.RestoreFace, 0, 1) }));

		Assert.Empty(log.Lines);
	}

	[Fact]
	public void MenuAndEndedSessionsDoNotCollectActivity()
	{
		var (host, _) = CreateSession();
		var log = host.Services.GetRequiredService<ConsoleActivityLog>();
		host.Session.ReportSceneState(SceneStateType.InMenu, "PreGen");
		log.Record(Batch(1, Transfer()));
		Assert.Empty(log.Lines);

		MarkInWorld(host);
		log.Record(Batch(2, Transfer()));
		Assert.Single(log.Lines);
		host.Session.EndSession();
		Assert.Empty(log.Lines);
		log.Record(Batch(3, Transfer()));
		Assert.Empty(log.Lines);
	}

	[Fact]
	public void GuestSkipsCheckpointHistoryButRecordsNewRevisionsDeliveredOutOfOrder()
	{
		var (_, guest) = CreateSession();
		var log = guest.Services.GetRequiredService<ConsoleActivityLog>();
		var kernel = guest.Services.GetRequiredService<ItemKernelAuthority>();
		var checkpoint = kernel.CreateCheckpoint() with { GlobalRevision = 20 };
		Assert.True(kernel.Restore(checkpoint).Success);
		log.Record(Batch(19, Heal()) with { RunEpoch = checkpoint.RunEpoch });
		log.Record(Batch(20, Heal()) with { RunEpoch = checkpoint.RunEpoch });
		Assert.Empty(log.Lines);

		log.Record(Batch(22, Transfer()) with { RunEpoch = checkpoint.RunEpoch });
		log.Record(Batch(21, Heal()) with { RunEpoch = checkpoint.RunEpoch });
		Assert.Collection(log.Lines,
			line => Assert.Equal("console.activity.transfer", line.Key),
			line => Assert.Equal("console.activity.heal", line.Key));
	}

	[Fact]
	public void ClearPreservesReplayProtectionWhileNewEpochsAndSessionResetsAllowRevisionReuse()
	{
		var (host, _) = CreateSession();
		var log = host.Services.GetRequiredService<ConsoleActivityLog>();
		var first = Batch(1, Transfer());
		var second = Batch(2, Heal());
		log.Record(first);
		log.Record(second);
		log.Clear();
		Assert.Empty(log.Lines);

		log.Record(first);
		log.Record(second with { OperationId = new OperationId(3) });
		Assert.Empty(log.Lines);
		log.Record(first with { RunEpoch = new RunEpoch(2) });
		Assert.Equal("console.activity.transfer", Assert.Single(log.Lines).Key);

		log.ResetSessionState();
		Assert.Empty(log.Lines);
		log.Record(first);
		Assert.Single(log.Lines);
	}

	[Fact]
	public void RepeatedRealTransfersAreRetainedButOnlyTheNewestHundredLinesFit()
	{
		var (host, _) = CreateSession();
		var log = host.Services.GetRequiredService<ConsoleActivityLog>();
		log.Record(Batch(1, Heal()));
		for (ulong revision = 2; revision <= 100; revision++)
		{
			log.Record(Batch(revision, Transfer()));
		}
		log.Record(Batch(101, Use() with { BloodVolumeAfterDraw = 1f }));

		Assert.Equal(100, log.Lines.Count);
		Assert.DoesNotContain(log.Lines, line => line.Key == "console.activity.heal");
		Assert.Equal("console.activity.transfer", log.Lines[0].Key);
		Assert.Equal("console.activity.draw", log.Lines[99].Key);
	}

	private static CommittedBatch Batch(ulong revision, params GameEvent[] events) =>
		new(new OperationId(revision), revision, new ActorId(HostId), AuthorityKind.HostOnly, new RunEpoch(73), [], events);

	private static PlayerInventoryTransferEvent Transfer() =>
		new(HostId, GuestId, PlayerInteractionKernelCodec.FromCharacterItem(Item(42)));

	private static PlayerHealResultEvent Heal() => new(GuestId, HostId, 43, true, 0f, 0, null, []);

	private static PlayerItemUseResultEvent Use() => new(GuestId, HostId, 42, false, null, null, null, [], [], 0, []);
}
