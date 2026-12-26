using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using CasualtiesUnknownOnline.Tests.Session;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Loading;

public sealed class LoadingPartyTests
{
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void AHandshakeJoiningAnExistingRunLearnsThePartyBeforeAnySceneReport(bool generating)
	{
		var (_, host, guest) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(9001);
		host.Steam.LobbyMembers = [host.SteamId, guest.SteamId];
		var world = host.Services.GetRequiredService<IWorldControl>();
		world.PublishWorldParams(new WorldStartParams { RandomState = [1, 2, 3] });
		if (generating)
		{
			world.SetHostRunPending(true);
		}
		else
		{
			host.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		}

		guest.Steam.FireLobbyEntered(9001);
		var participants = guest.Services.GetRequiredService<IWorldControl>().LoadingParticipants;
		Assert.Equal([host.SteamId, guest.SteamId], participants);
	}

	[Fact]
	public void TheInvitationIncludesBothGuestsBeforeEitherHasEnteredAndShrinksOnDeparture()
	{
		using var sim = ItemSimWorld.Create();
		var host = sim.Host.Services.GetRequiredService<IWorldControl>();
		var guest = sim.G2.Services.GetRequiredService<IWorldControl>();
		WorldGenerationReports.CommitRun(sim.Host, layerIndex: 0);
		host.SetHostRunPending(true);
		host.SendWorldJoin(false);
		sim.Driver.Tick(100);
		Assert.Equal(3, host.LoadingParticipants.Count);
		Assert.Equal(host.LoadingParticipants, guest.LoadingParticipants);
		Assert.Contains(sim.G1.SteamId, guest.LoadingParticipants);
		Assert.Contains(sim.Host.SteamId, guest.LoadingParticipants);
		var sent = sim.ReceivedCount(sim.G2, NetMsg.LoadingParty);
		host.SendWorldJoin(false, retry: true);
		sim.Driver.Tick(100);
		Assert.Equal(sent, sim.ReceivedCount(sim.G2, NetMsg.LoadingParty));
		Assert.True(sim.Host.Session.KickMember(sim.G1.SteamId, "test departure"));
		sim.Driver.Tick(100);
		Assert.Equal(2, guest.LoadingParticipants.Count);
		Assert.DoesNotContain(sim.G1.SteamId, guest.LoadingParticipants);
	}

	[Fact]
	public void TheMemberWhoReturnedToMenuMissesTheDescentUntilExplicitReentry()
	{
		using var sim = ItemSimWorld.Create();
		var host = sim.Host.Services.GetRequiredService<IWorldControl>();
		var guest = sim.G2.Services.GetRequiredService<IWorldControl>();
		WorldGenerationReports.CommitRun(sim.Host, layerIndex: 0);
		sim.G1.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		sim.G2.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		sim.Driver.Tick(100);
		sim.G1.Session.ReportSceneState(SceneStateType.InMenu, "PreGen");
		sim.Driver.Tick(100);
		host.SendLayerDescent(false);
		sim.G2.Session.ReportSceneState(SceneStateType.InMenu, "PreGen");
		sim.Driver.Tick(100);
		Assert.Equal(2, guest.LoadingParticipants.Count);
		Assert.DoesNotContain(sim.G1.SteamId, guest.LoadingParticipants);
		host.SendWorldJoinTo(sim.G1.SteamId);
		sim.Driver.Tick(100);
		Assert.Equal(3, guest.LoadingParticipants.Count);
		Assert.Contains(sim.G1.SteamId, guest.LoadingParticipants);
	}
}
