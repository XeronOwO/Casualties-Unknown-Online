using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

/// <summary>
/// The end-of-layer choice's wire decision (ticket
/// <c>layer-complete-choice-for-members</c>): a member's choice reaches the host
/// as ONE request stamped with its kernel generation, and the host admits it only
/// from a handshaken member and only for the layer it is in.
/// <para>
/// What this suite proves is the arbitration, not the drive: the host's advance
/// itself is the game's own coroutine and is covered by the adapter-side policy
/// (<c>LayerAdvancePolicyTests</c>) and the real-machine row. The stamp is the
/// same identity the direct world reports carry, so the refusals below are the
/// ones a second member's click and a peer without a run baseline produce.
/// </para>
/// </summary>
[Trait("Category", "Integration")]
public class LayerAdvanceRequestTests
{
	private static List<(ulong Sender, bool Twice)> ListenForChoices(TestNode host)
	{
		var choices = new List<(ulong Sender, bool Twice)>();
		host.Services.GetRequiredService<ILayerAdvanceControl>().LayerAdvanceRequested += (sender, request) => choices.Add((sender, request.Twice));
		return choices;
	}

	private static void DeliverRequest(ItemSimWorld w, ulong from, LayerAdvanceRequestMsg msg) =>
		w.Driver.Network.Deliver(from, w.Host.SteamId, NetPacket.Encode(NetMsg.LayerAdvanceRequest, msg));

	[Fact]
	public void AMembersChoice_ReachesTheHostForTheLayerTheSessionIsIn()
	{
		using var w = ItemSimWorld.Create();
		var choices = ListenForChoices(w.Host);
		WorldGenerationReports.CommitRun(w.Host, layerIndex: 2);
		w.Driver.Tick(33); // the member follows this host's baseline before choosing

		Assert.True(w.G1.Services.GetRequiredService<ILayerAdvanceControl>().TrySendLayerAdvanceRequest(twice: false));
		w.Driver.Tick(33);

		Assert.Equal([(w.G1.SteamId, false)], choices);
	}

	/// <summary>A peer with no committed run baseline cannot name the layer it is asking about, so nothing is sent and the caller is told — otherwise the member would suppress its own descent for a request that never existed.</summary>
	[Fact]
	public void AChoiceWithNothingToStamp_IsNotSent()
	{
		using var w = ItemSimWorld.Create();
		var choices = ListenForChoices(w.Host);

		Assert.False(w.G1.Services.GetRequiredService<ILayerAdvanceControl>().TrySendLayerAdvanceRequest(twice: false));
		w.Driver.Tick(33);

		Assert.Empty(choices);
	}

	/// <summary>
	/// The drill pod's own descent carries TWO layers, and that step must reach the host with the request: the
	/// host drives the two-layer advance the requester would have taken, not the panel's one-layer step.
	/// </summary>
	[Fact]
	public void ThePodsTwoLayerStep_ReachesTheHostWithTheExactTarget()
	{
		using var w = ItemSimWorld.Create();
		var requests = new List<LayerAdvanceRequestMsg>();
		w.Host.Services.GetRequiredService<ILayerAdvanceControl>().LayerAdvanceRequested += (_, request) => requests.Add(request);
		WorldGenerationReports.CommitRun(w.Host, layerIndex: 2);
		w.Driver.Tick(33);
		var target = new NetVector2(-7.25f, 32.75f);

		Assert.True(w.G1.Services.GetRequiredService<ILayerAdvanceControl>().TrySendLayerAdvanceRequest(twice: true, drillPod: target));
		w.Driver.Tick(33);

		var request = Assert.Single(requests);
		Assert.True(request.Twice);
		Assert.Equal(target, request.DrillPod!.ToNetVector2());
		Assert.Null(request.CargoPod);
	}

	[Theory]
	[InlineData(true, false, false, 0f)]
	[InlineData(true, true, true, 0f)]
	[InlineData(false, true, false, 0f)]
	[InlineData(true, true, false, float.NaN)]
	[InlineData(true, true, false, float.PositiveInfinity)]
	public void ARequestWithMissingConflictingOrNonFinitePodIdentity_IsRefused(bool twice, bool drill, bool cargo, float x)
	{
		using var w = ItemSimWorld.Create();
		var choices = ListenForChoices(w.Host);
		var refusals = new List<string>();
		w.G1.Services.GetRequiredService<ILayerAdvanceControl>().LayerAdvanceRefused += refusal => refusals.Add(refusal.Reason!);
		WorldGenerationReports.CommitRun(w.Host, layerIndex: 2);
		w.Driver.Tick(33);
		DeliverRequest(w, w.G1.SteamId, new LayerAdvanceRequestMsg
		{
			Generation = WorldGenerationReports.StampOf(w.Host),
			Twice = twice,
			DrillPod = drill ? new NetVector2(x, 0f).ToNetVector2Msg() : null,
			CargoPod = cargo ? new NetVector2(2f, 3f).ToNetVector2Msg() : null,
		});
		w.Driver.Tick(33);

		Assert.Empty(choices);
		Assert.Contains("valid pod", Assert.Single(refusals));
	}

	[Fact]
	public void AGuestCargoPodUse_CarriesTheTargetAndOneLayerStep()
	{
		using var w = ItemSimWorld.Create();
		var requests = new List<(ulong Sender, bool Twice, NetVector2? Pod)>();
		w.Host.Services.GetRequiredService<ILayerAdvanceControl>().LayerAdvanceRequested +=
			(sender, request) => requests.Add((sender, request.Twice, request.CargoPod?.ToNetVector2()));
		WorldGenerationReports.CommitRun(w.Host, layerIndex: 9);
		w.Driver.Tick(33);
		var guest = w.G1.Services.GetRequiredService<ILayerAdvanceControl>();
		var target = new NetVector2(12.5f, -27.2f);

		Assert.True(guest.TrySendLayerAdvanceRequest(twice: false, cargoPod: target));
		w.Driver.Tick(33);

		Assert.Equal((w.G1.SteamId, false, (NetVector2?)target), Assert.Single(requests));
		DeliverRequest(w, w.G1.SteamId, new LayerAdvanceRequestMsg
		{
			Generation = WorldGenerationReports.StampOf(w.Host),
			Twice = true,
			CargoPod = target.ToNetVector2Msg(),
		});
		w.Driver.Tick(33);
		Assert.Single(requests);
	}

	/// <summary>
	/// A request the host cannot drive is ANSWERED: the member suppressed its own descent when it asked, so the
	/// refusal line is the only way it learns the layer did not move.
	/// </summary>
	[Fact]
	public void ARefusedRequest_IsAnsweredToTheRequesterWithTheHostsReason()
	{
		using var w = ItemSimWorld.Create();
		var refusals = new List<string>();
		w.G1.Services.GetRequiredService<ILayerAdvanceControl>().LayerAdvanceRefused += refusal => refusals.Add(refusal.Reason!);

		w.Host.Services.GetRequiredService<ILayerAdvanceControl>().RefuseLayerAdvance(w.G1.SteamId, "the layer is already advancing.");
		w.Driver.Tick(33);

		Assert.Equal(["the layer is already advancing."], refusals);
	}

	/// <summary>A refusal is trusted only from this session's host: a forged answer must not print on a member.</summary>
	[Fact]
	public void ARefusalFromAPeerThatIsNotTheHost_IsDropped()
	{
		using var w = ItemSimWorld.Create();
		var refusals = new List<string>();
		w.G1.Services.GetRequiredService<ILayerAdvanceControl>().LayerAdvanceRefused += refusal => refusals.Add(refusal.Reason!);

		const ulong Stranger = 999_000_123UL;
		w.Driver.Network.Deliver(Stranger, w.G1.SteamId,
			NetPacket.Encode(NetMsg.LayerAdvanceRefused, new LayerAdvanceRefusedMsg { Reason = "forged" }));
		w.Driver.Tick(33);

		Assert.Empty(refusals);
	}

	[Fact]
	public void AChoiceForALayerTheHostHasLeft_IsRefused()
	{
		using var w = ItemSimWorld.Create();
		var choices = ListenForChoices(w.Host);
		WorldGenerationReports.CommitRun(w.Host, layerIndex: 2);
		w.Driver.Tick(33);

		// The member's stamp was taken before the descent the host has since
		// committed — the request names the layer the session already left.
		DeliverRequest(w, w.G1.SteamId, new LayerAdvanceRequestMsg { Generation = WorldGenerationReports.StampOf(w.Host, layerOverride: 1) });
		w.Driver.Tick(33);

		Assert.Empty(choices);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void AStaleOrUnstampedPodRequest_AnswersTheExactAttempt(bool stamped)
	{
		using var w = ItemSimWorld.Create();
		var choices = ListenForChoices(w.Host);
		var refusals = new List<LayerAdvanceRefusedMsg>();
		w.G1.Services.GetRequiredService<ILayerAdvanceControl>().LayerAdvanceRefused += refusals.Add;
		WorldGenerationReports.CommitRun(w.Host, layerIndex: 2);
		w.Driver.Tick(33);

		DeliverRequest(w, w.G1.SteamId, new LayerAdvanceRequestMsg
		{
			Generation = stamped ? WorldGenerationReports.StampOf(w.Host, layerOverride: 1) : null,
			Twice = true,
			DrillPod = new NetVector2(1, 2).ToNetVector2Msg(),
			PodAttempt = 41,
		});
		w.Driver.Tick(33);

		Assert.Empty(choices);
		Assert.Equal(41UL, Assert.Single(refusals).PodAttempt);
	}

	[Fact]
	public void AChoiceWithNoGenerationStamp_IsRefused()
	{
		using var w = ItemSimWorld.Create();
		var choices = ListenForChoices(w.Host);
		WorldGenerationReports.CommitRun(w.Host, layerIndex: 2);
		w.Driver.Tick(33);

		// A peer with no committed run baseline cannot name the layer it is asking
		// about, so there is nothing to arbitrate it against.
		DeliverRequest(w, w.G1.SteamId, new LayerAdvanceRequestMsg());
		w.Driver.Tick(33);

		Assert.Empty(choices);
	}

	[Fact]
	public void AChoiceFromAPeerThatIsNotAMember_IsRefused()
	{
		using var w = ItemSimWorld.Create();
		var choices = ListenForChoices(w.Host);
		WorldGenerationReports.CommitRun(w.Host, layerIndex: 2);
		w.Driver.Tick(33);

		const ulong Stranger = 999_000_111UL;
		DeliverRequest(w, Stranger, new LayerAdvanceRequestMsg { Generation = WorldGenerationReports.StampOf(w.Host) });
		w.Driver.Tick(33);

		Assert.Empty(choices);
	}

	[Fact]
	public void TheHostsOwnChoice_TravelsNowhere()
	{
		using var w = ItemSimWorld.Create();
		var choices = ListenForChoices(w.Host);
		var guestChoices = ListenForChoices(w.G1);
		WorldGenerationReports.CommitRun(w.Host, layerIndex: 2);
		w.Driver.Tick(33);

		// The host's own click IS the session's advance — the adapter drives the
		// game's entry directly, so no request is produced on either side.
		Assert.False(w.Host.Services.GetRequiredService<ILayerAdvanceControl>().TrySendLayerAdvanceRequest(twice: false));
		w.Driver.Tick(33);

		Assert.Empty(choices);
		Assert.Empty(guestChoices);
	}
}
