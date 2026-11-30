using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

[Trait("Category", "Integration")]
public sealed class LabGuardDoorChannelTests
{
	[Fact]
	public void ReadinessAndCommittedState_UseTheCurrentWorldAndSessionRoles()
	{
		using var pair = ItemSimWorld.Create();
		WorldGenerationReports.CommitRun(pair.Host, layerIndex: 11);
		WorldGenerationReports.CommitRun(pair.G1, layerIndex: 11);
		pair.Host.Session.ReportSceneState(SceneStateType.InWorld, "Lab");
		pair.G1.Session.ReportSceneState(SceneStateType.InWorld, "Lab");
		pair.Driver.Tick(33);
		var host = pair.Host.Services.GetRequiredService<IWorldControl>();
		var guest = pair.G1.Services.GetRequiredService<IWorldControl>();
		var requests = new List<(ulong Peer, LabGuardDoorMsg Message)>();
		var states = new List<LabGuardDoorMsg>();
		host.LabGuardDoorReceived += (peer, message) => requests.Add((peer, message));
		guest.LabGuardDoorReceived += (_, message) => states.Add(message);
		var door = new NetVector2Msg(37f, -9.25f);

		guest.SendLabGuardDoor(new LabGuardDoorMsg { Position = door });
		var sender = pair.G1.Services.GetRequiredService<PacketSender>();
		sender.Send(pair.Host.SteamId, NetMsg.LabGuardDoor, new LabGuardDoorMsg
		{
			Position = door,
			Generation = WorldGenerationReports.StampOf(pair.Host, layerOverride: 10),
		});
		sender.Send(pair.Host.SteamId, NetMsg.LabGuardDoor, new LabGuardDoorMsg { Position = door });
		pair.Driver.Tick(33);

		var request = Assert.Single(requests);
		Assert.Equal(pair.G1.SteamId, request.Peer);
		Assert.Equal(0, request.Message.Revision);
		Assert.Equal(-9.25f, request.Message.Position.Y);

		host.SendLabGuardDoor(new LabGuardDoorMsg { Position = door, Revision = 1, Remaining = 4, Reinforced = true });
		guest.FireLabGuardDoorReceived(pair.G2.SteamId, new LabGuardDoorMsg
		{
			Position = door,
			Revision = 2,
			Generation = WorldGenerationReports.StampOf(pair.G1),
		});
		pair.Driver.Tick(33);

		var state = Assert.Single(states);
		Assert.Equal(1, state.Revision);
		Assert.Equal(4, state.Remaining);
		Assert.True(state.Reinforced);
	}
}
