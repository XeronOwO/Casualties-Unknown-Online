using System;
using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

/// <summary>
/// The limb-latch event (LimbStateEventMsg): a player's break/mend/dislocate/
/// dismember applies locally and reports the FULL post-event limb + body
/// state as a dedicated event (never the 1 Hz snapshot). The host adopts it
/// (accept-first) and relays to the other members; a guest's report and the
/// host's own latch both reach the peers.
/// </summary>
[Trait("Category", "Integration")]
public class LimbStateSyncTests
{
	private const ulong HostId = 1001;
	private const ulong GuestId = 2001;
	private const ulong LobbyId = 9001;

	private static LimbStateEventMsg LimbEvent(ulong owner = GuestId) => new()
	{
		OwnerSteamId = owner,
		Limbs =
		[
			new CharacterLimbMsg
			{
				Index = 0,
				SkinHealth = 80f,
				MuscleHealth = 90f,
				BleedAmount = 4f,
				FurBloodAmount = 0.97f,
				Pain = 12f,
				Broken = true,
			},
			new CharacterLimbMsg
			{
				Index = 1,
				SkinHealth = 100f,
				MuscleHealth = 100f,
			},
		],
		Health = new CharacterHealthMsg
		{
			Adrenaline = 75f,
			InternalBleeding = 10f,
			Happiness = 40f,
		},
	};

	[Fact]
	public void LimbStateEvent_RoundTripsTheFullPostEventState()
	{
		var source = LimbEvent();

		var decoded = NetPacket.DecodePayload<LimbStateEventMsg>(NetPacket.Encode(NetMsg.LimbStateEvent, source));

		Assert.Equal(source.OwnerSteamId, decoded.OwnerSteamId);
		Assert.Equal(2, decoded.Limbs.Count);
		Assert.Equal(source.Limbs[0].Index, decoded.Limbs[0].Index);
		Assert.Equal(source.Limbs[0].Broken, decoded.Limbs[0].Broken);
		Assert.Equal(source.Limbs[0].BleedAmount, decoded.Limbs[0].BleedAmount);
		Assert.Equal(source.Limbs[0].FurBloodAmount, decoded.Limbs[0].FurBloodAmount);
		Assert.Equal(source.Health!.Adrenaline, decoded.Health!.Adrenaline);
		Assert.Equal(source.Health!.InternalBleeding, decoded.Health!.InternalBleeding);
		Assert.Equal(source.Health!.Happiness, decoded.Health!.Happiness);
	}

	[Fact]
	public void LimbIndexZero_IsAValidFirstLimb_AndRoundTrips()
	{
		// Limb index 0 (the head) is valid — protobuf omits zero, and the
		// omission must decode back to 0 (the same discipline as EnemyBiteMsg).
		var decoded = NetPacket.DecodePayload<LimbStateEventMsg>(
			NetPacket.Encode(NetMsg.LimbStateEvent, new LimbStateEventMsg
			{
				Limbs = [new CharacterLimbMsg { Index = 0, Broken = true }],
			}));

		Assert.Single(decoded.Limbs);
		Assert.Equal(0, decoded.Limbs[0].Index);
	}

	[Fact]
	public void VitalsAcknowledgeTheOwnersJudgedEvent_EvenAfterARefusal()
	{
		using var w = ItemSimWorld.Create();
		var host = w.Host.Services.GetRequiredService<CharacterDataStore>();
		var owner = w.G1.Services.GetRequiredService<CharacterDataStore>();
		var reporter = new OwnerStateEventReporter(w.G1.Session, owner, _ => throw new NotSupportedException(),
			_ => throw new NotSupportedException(), NullLogger.Instance);
		var first = LimbEvent(w.G1.SteamId);
		host.SaveCharacterData(w.G1.SteamId, new CharacterDataMsg { Health = new(), Limbs = [new() { Index = 0, SkinHealth = 80, MuscleHealth = 90 }] });
		Assert.True(reporter.CoversLocalEvent(0));
		Assert.True(reporter.TrySend(first));
		Assert.False(reporter.CoversLocalEvent(0));
		w.Driver.Tick(33);
		Assert.True(((ISessionControl)w.Host.Session).TryGetMember(w.G1.SteamId, out var member));
		Assert.Equal(first.OwnerSequence, member.JudgedLimbSequence);
		Assert.True(reporter.CoversLocalEvent(member.JudgedLimbSequence));
		Assert.Equal(4f, host.GetSavedCharacter(w.G1.SteamId)!.Limbs[0].BleedAmount);

		LimbStateEventMsg? correction = null;
		owner.LimbStateEventReceived += (_, msg) => correction = msg;
		var delayedRow = new PlayerVitalsMsg { SteamId = w.G1.SteamId, LimbSequence = member.JudgedLimbSequence };
		var second = LimbEvent(w.G1.SteamId);
		second.Limbs[0].SkinHealth = 180f;
		Assert.True(reporter.TrySend(second));
		Assert.False(reporter.CoversLocalEvent(delayedRow.LimbSequence));
		w.Driver.Tick(33);
		Assert.Equal(second.OwnerSequence, member.JudgedLimbSequence);
		Assert.Equal(second.OwnerSequence, correction!.OwnerSequence);
		Assert.True(reporter.CoversLocalEvent(correction.OwnerSequence));
		Assert.False(reporter.CoversLocalEvent(delayedRow.LimbSequence));
		Assert.False(reporter.CoversLocalEvent(0));
		w.G1.Session.EndSession();
		Assert.False(reporter.TrySend(LimbEvent(w.G1.SteamId)));
		Assert.False(reporter.CoversLocalEvent(second.OwnerSequence));
		reporter.ResetInjury();
		Assert.True(reporter.CoversLocalEvent(0));
		Assert.Equal(80f, correction.Limbs[0].SkinHealth);
		Assert.Equal(1, w.ReceivedCount(w.G2, NetMsg.LimbStateEvent));
	}

	[Fact]
	public void GuestReport_HostAppliesAndRelaysToTheOtherGuest()
	{
		using var w = ItemSimWorld.Create();
		var hostStore = w.Host.Services.GetRequiredService<CharacterDataStore>();
		var applied = 0;
		hostStore.LimbStateEventReceived += (_, _) => applied++;

		w.G1.Services.GetRequiredService<CharacterDataStore>().SendLimbStateEvent(LimbEvent(w.G1.SteamId));
		w.Driver.Tick(33);

		Assert.True(applied == 1, "the host must apply the guest's limb-latch report");
		Assert.True(w.ReceivedCount(w.G2, NetMsg.LimbStateEvent) == 1, "the host must relay the latch to the other guest");
	}

	[Fact]
	public void HostOwnLimbLatch_BroadcastsToBothGuests()
	{
		using var w = ItemSimWorld.Create();

		w.Host.Services.GetRequiredService<CharacterDataStore>().SendLimbStateEvent(LimbEvent(HostId));
		w.Driver.Tick(33);

		Assert.True(w.ReceivedCount(w.G1, NetMsg.LimbStateEvent) == 1, "the host's own latch must reach G1");
		Assert.True(w.ReceivedCount(w.G2, NetMsg.LimbStateEvent) == 1, "the host's own latch must reach G2");
	}

	[Fact]
	public void GuestRelay_AppliesOnTheOtherGuest()
	{
		using var w = ItemSimWorld.Create();
		var g2Store = w.G2.Services.GetRequiredService<CharacterDataStore>();
		var applied = 0;
		g2Store.LimbStateEventReceived += (_, _) => applied++;

		w.G1.Services.GetRequiredService<CharacterDataStore>().SendLimbStateEvent(LimbEvent(w.G1.SteamId));
		w.Driver.Tick(33);

		Assert.True(applied == 1, "the relayed latch must fire the received event on the other guest");
	}

	[Fact]
	public void LimbReportNamingAnotherMembersBody_IsDroppedAtTheHost()
	{
		// The payload's OwnerSteamId is a CLAIM, not the fact: the body belongs to
		// the reporter's own local simulation, so a report naming somebody else's
		// body is not a report this host can place. Nothing durable changes and
		// nothing is relayed — the member the report names is the judge of its own
		// limbs, and its own report is what moves them.
		using var w = ItemSimWorld.Create();
		var hostStore = w.Host.Services.GetRequiredService<CharacterDataStore>();
		var applied = 0;
		hostStore.LimbStateEventReceived += (_, _) => applied++;

		w.G1.Services.GetRequiredService<CharacterDataStore>().SendLimbStateEvent(LimbEvent(w.G2.SteamId));
		w.Driver.Tick(33);

		Assert.True(applied == 0, "the host must not adopt a latch another member's body never reported");
		Assert.True(w.ReceivedCount(w.G2, NetMsg.LimbStateEvent) == 0, "and it must not relay the claim to the member it names");
	}

	[Fact]
	public void HostReport_MergesTheFullStateIntoTheSavedCharacterImmediately()
	{
		using var w = ItemSimWorld.Create();
		var hostStore = w.Host.Services.GetRequiredService<CharacterDataStore>();
		hostStore.SaveCharacterData(w.G1.SteamId, new CharacterDataMsg
		{
			Health = new CharacterHealthMsg { Happiness = 1f },
			Limbs =
			[
				new CharacterLimbMsg { Index = 0, SkinHealth = 80f, MuscleHealth = 90f, Pain = 1f },
				new CharacterLimbMsg { Index = 3, SkinHealth = 100f, MuscleHealth = 100f, Broken = true },
			],
		});

		w.G1.Services.GetRequiredService<CharacterDataStore>().SendLimbStateEvent(LimbEvent(w.G1.SteamId));
		w.Driver.Tick(33);

		var saved = hostStore.GetSavedCharacter(w.G1.SteamId);
		Assert.True(saved != null, "the host must keep the saved character");
		Assert.True(saved!.Health!.Happiness == 40f, "the body terminal state must merge immediately");
		Assert.True(saved.Health.Adrenaline == 75f, "the post-event adrenaline must merge immediately");
		Assert.Equal(2, saved.Limbs.Count);
		Assert.True(saved.Limbs[0].Broken, "the event's full limb set replaces the saved limb set");
		Assert.False(saved.Limbs[1].Broken);
	}
}
