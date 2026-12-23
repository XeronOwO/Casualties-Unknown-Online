using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.Permissions;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.CommandConsoleTestSession;

namespace CasualtiesUnknownOnline.Tests.Session;

public sealed class TravelCommandsTests
{
	private sealed class Local : ILocalTravel
	{
		internal List<TravelInstructionMsg> Actions { get; } = [];
		internal List<int> Layers { get; } = [];

		public bool Apply(TravelInstructionMsg instruction)
		{
			Actions.Add(instruction);
			return true;
		}

		public bool TryAdvance(int? target, out int layer)
		{
			layer = target ?? 1;
			if (layer is < 0 or > 11)
			{
				return false;
			}

			Layers.Add(layer);
			return true;
		}
	}

	private static (TestNode Host, TestNode Guest, FakeNetwork Network) Pair(bool grant = true)
	{
		var rules = new MutableOptionsMonitor<HostRulesOptions>(new() { AllowMemberCheatVerbs = true });
		var pair = TestNode.CreatePairWithNetwork(HostId, GuestId, LobbyId, services =>
		{
			services.AddSingleton<ILocalTravel>(_ => new Local());
			services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<HostRulesOptions>>(rules));
		});
		MarkInWorld(pair.Host);
		MarkInWorld(pair.Guest);
		WorldGenerationReports.CommitRun(pair.Host, 0);
		WorldGenerationReports.CommitRun(pair.Guest, 0);
		SeedHostEntities(pair.Host, GuestId, 5, 4);
		_ = Console(pair.Host);
		_ = Console(pair.Guest);
		if (grant)
		{
			GrantAndAnnounceCheatVerbs(pair.Host, pair.Guest);
		}

		return pair;
	}

	private static Local Port(TestNode node) => (Local)node.Services.GetRequiredService<ILocalTravel>();
	private static ICommandControl Console(TestNode node) => node.Services.GetRequiredService<ICommandControl>();

	[Fact]
	public void GuestRequestIsAppliedOnlyToTheSelectedBodyAndRelativeToThatBody()
	{
		var (host, guest, _) = Pair();
		Assert.True(Console(guest).TryExecute("/tp @s ~2 ~-1"));
		Assert.Empty(Port(host).Actions);
		var action = Assert.Single(Port(guest).Actions);
		Assert.Equal(TravelAction.Teleport, action.Action);
		Assert.Equal(7f, action.Position!.X);
		Assert.Equal(3f, action.Position.Y);
		host.Session.Members.Single(m => m.SteamId == GuestId).DisplayName = "@a";
		Assert.True(Console(host).TryExecute("/teleport \"@a\""));
		var other = Assert.Single(Port(host).Actions);
		Assert.Equal(5f, other.Position!.X);
		Assert.Equal(4f, other.Position.Y);
	}

	[Fact]
	public void TeleportAcceptsSelfCoordinatesAndGroupCoordinates()
	{
		var (host, guest, _) = Pair();

		Assert.True(Console(host).TryExecute("/tp 8 9"));
		var self = Assert.Single(Port(host).Actions);
		Assert.Equal(TravelAction.Teleport, self.Action);
		Assert.Equal(8f, self.Position!.X);
		Assert.Equal(9f, self.Position.Y);
		Assert.Empty(Port(guest).Actions);

		Assert.True(Console(host).TryExecute("/tp @a 12 13"));
		Assert.Equal(2, Port(host).Actions.Count);
		var guestMove = Assert.Single(Port(guest).Actions);
		Assert.Equal(12f, guestMove.Position!.X);
		Assert.Equal(13f, guestMove.Position.Y);

		Assert.True(Console(host).TryExecute("/tp @a @s"));
		Assert.Equal(3, Port(host).Actions.Count);
		Assert.Equal(2, Port(guest).Actions.Count);
		var sharedPosition = Port(guest).Actions[1].Position!;
		Assert.Equal(0f, sharedPosition.X);
		Assert.Equal(0f, sharedPosition.Y);
	}

	[Theory]
	[InlineData("clip", TravelAction.NoClip, null)]
	[InlineData("noclip off", TravelAction.NoClip, false)]
	[InlineData("unchipped true", TravelAction.Unchipped, true)]
	[InlineData("unchipped off", TravelAction.Unchipped, false)]
	public void NativeAndCuoUseTheSameGrantAndRoute(string command, TravelAction action, bool? desired)
	{
		var (host, guest, _) = Pair(false);
		var input = new NativeConsoleInput();
		input.Bind(Console(guest));
		input.Execute(command.Split(' '));
		Assert.Empty(Port(guest).Actions);
		GrantAndAnnounceCheatVerbs(host, guest);
		Assert.True(input.Execute(command.Split(' ')));
		var applied = Assert.Single(Port(guest).Actions);
		Assert.Equal(action, applied.Action);
		Assert.Equal(desired, applied.Enabled);
		Assert.True(host.Services.GetRequiredService<CheatPermissions>().Revoke(GuestId, out _));
		Console(guest).TryExecute("/" + command);
		Assert.Single(Port(guest).Actions);
		Assert.Empty(Port(host).Actions);
	}

	[Fact]
	public void NoClipDefaultsToTheRequesterAndRoutesExplicitTargetsAndGroups()
	{
		var (host, guest, _) = Pair();
		host.Session.Members.Single(m => m.SteamId == GuestId).DisplayName = "Guest Player";

		Assert.True(Console(host).TryExecute("/noclip"));
		Assert.Equal(TravelAction.NoClip, Assert.Single(Port(host).Actions).Action);
		Assert.Null(Port(host).Actions[0].Enabled);
		Assert.Empty(Port(guest).Actions);

		Assert.True(Console(guest).TryExecute("/noclip"));
		Assert.Equal(TravelAction.NoClip, Assert.Single(Port(guest).Actions).Action);
		Assert.Null(Port(guest).Actions[0].Enabled);
		Assert.Single(Port(host).Actions);

		Assert.True(Console(host).TryExecute("/noclip \"Guest Player\" off"));
		Assert.False(Port(guest).Actions[1].Enabled);
		Assert.Single(Port(host).Actions);

		Assert.True(Console(host).TryExecute("/noclip @a on"));
		Assert.True(Port(host).Actions[1].Enabled);
		Assert.True(Port(guest).Actions[2].Enabled);
	}

	[Fact]
	public void QuotedStateWordIsALiteralPlayerNameWhileAnUnquotedWordKeepsItsLegacyMeaning()
	{
		var (host, guest, _) = Pair();
		host.Session.Members.Single(m => m.SteamId == GuestId).DisplayName = "off";

		Assert.True(Console(host).TryExecute("/noclip off"));
		Assert.False(Assert.Single(Port(host).Actions).Enabled);
		Assert.Empty(Port(guest).Actions);

		Assert.True(Console(host).TryExecute("/noclip \"off\""));
		Assert.Null(Port(guest).Actions[0].Enabled);
		Assert.Single(Port(host).Actions);
	}

	[Fact]
	public void NoClipRefusesDuplicateAndMissingNamesAndAppliesGroupsOnlyAfterResolution()
	{
		var (host, guest, _) = Pair();
		host.Steam.Personas[HostId] = "Shared";
		host.Session.Members.Single(m => m.SteamId == GuestId).DisplayName = "Shared";

		Console(host).TryExecute("/noclip Shared");
		Assert.Equal(ConsoleLineKind.Error, Console(host).Lines.Last().Kind);
		Console(host).TryExecute("/noclip Missing");
		Assert.Equal(ConsoleLineKind.Error, Console(host).Lines.Last().Kind);
		Assert.Empty(Port(host).Actions);
		Assert.Empty(Port(guest).Actions);

		Assert.True(Console(host).TryExecute("/noclip @a off"));
		Assert.False(Assert.Single(Port(host).Actions).Enabled);
		Assert.False(Assert.Single(Port(guest).Actions).Enabled);
	}

	[Fact]
	public void UnchippedKeepsLocalStateSyntaxAndSupportsTargetedStateChanges()
	{
		var (host, guest, _) = Pair();
		host.Session.Members.Single(m => m.SteamId == GuestId).DisplayName = "off";

		Assert.True(Console(host).TryExecute("/unchipped \"off\""));
		Assert.Empty(Port(host).Actions);
		Assert.Equal(ConsoleLineKind.Error, Console(host).Lines.Last().Kind);

		Assert.True(Console(host).TryExecute("/unchipped true"));
		Assert.Equal(TravelAction.Unchipped, Assert.Single(Port(host).Actions).Action);
		Assert.True(Port(host).Actions[0].Enabled);

		Assert.True(Console(host).TryExecute("/unchipped \"off\" off"));
		Assert.False(Port(guest).Actions[0].Enabled);

		Assert.True(Console(guest).TryExecute("/unchipped @s on"));
		Assert.True(Port(guest).Actions[1].Enabled);
		Assert.Single(Port(host).Actions);

		Assert.True(Console(host).TryExecute("/unchipped @a off"));
		Assert.False(Port(host).Actions[1].Enabled);
		Assert.False(Port(guest).Actions[2].Enabled);
	}

	[Fact]
	public void TargetedTravelCommandsRemainClosedOnBothSidesOfMemberPermission()
	{
		var (host, guest, _) = Pair(grant: false);
		Assert.False(Console(guest).TryExecute("/noclip @a off"));
		Assert.Empty(Port(host).Actions);
		Assert.Empty(Port(guest).Actions);

		GrantAndAnnounceCheatVerbs(host, guest);
		Assert.True(host.Services.GetRequiredService<CheatPermissions>().Revoke(GuestId, out _));
		Assert.True(Console(guest).TryExecute("/noclip @a off"));
		Assert.Empty(Port(host).Actions);
		Assert.Empty(Port(guest).Actions);
		Assert.Equal(ConsoleLineKind.Error, Console(guest).Lines.Last().Kind);
	}

	[Fact]
	public void HostExecutesAnAuthorizedMembersLayerRequestButNeverInvalidTargets()
	{
		var (host, guest, _) = Pair();
		Assert.True(Console(guest).TryExecute("/skilayer 10"));
		Assert.True(Console(host).TryExecute("/skiplayer"));
		foreach (var invalid in new[] { "-1", "NaN", "1000", "56", "1 2" })
		{
			Console(guest).TryExecute("/skiplayer " + invalid);
		}

		Assert.Equal([10, 1], Port(host).Layers);
		Assert.Empty(Port(guest).Layers);
	}

	[Fact]
	public void BadCoordinatesAndAmbiguousTargetsNeverMoveAnyone()
	{
		var (host, guest, _) = Pair();
		foreach (var args in new[] { "@s NaN 4", "@s 3 1e99", "@s ~a ~", "@s @a", "@a @a", "@a", "@s 4 3 2" })
		{
			Assert.True(Console(host).TryExecute("/tp " + args));
			Assert.Equal(ConsoleLineKind.Error, Console(host).Lines.Last().Kind);
		}

		Assert.Empty(Port(guest).Actions);
		Assert.Empty(Port(host).Actions);
	}

	[Fact]
	public void LateAndForeignInstructionsNeverChangeTheNewWorld()
	{
		var (host, guest, network) = Pair();
		var msg = new TravelInstructionMsg { Action = TravelAction.NoClip, Generation = WorldGenerationReports.StampOf(host, layerOverride: 3) };
		network.Deliver(HostId, GuestId, NetPacket.Encode(NetMsg.TravelInstruction, msg));
		msg.Generation = WorldGenerationReports.StampOf(host);
		network.Deliver(GuestId, HostId, NetPacket.Encode(NetMsg.TravelInstruction, msg));
		Assert.Empty(Port(guest).Actions);
		Assert.Empty(Port(host).Actions);
	}
}
