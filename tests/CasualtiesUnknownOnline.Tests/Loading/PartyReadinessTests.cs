using System.Linq;
using CasualtiesUnknownOnline.GameAdapter.Run;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using CasualtiesUnknownOnline.Tests.Session;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Loading;

public sealed class PartyReadinessTests
{
	private static PartyReadiness Party(TestNode node) => node.Services.GetRequiredService<IWorldControl>().Readiness;

	[Fact]
	public void ATooltipCannotInterpretANicknameAsMarkupOrAnExtraRow()
	{
		Assert.Equal("＜size=50＞Guest", PartyReadyButton.DisplayName("<size=50>\r\nGuest", "Player"));
		Assert.Equal("Player", PartyReadyButton.DisplayName("\t\r", "Player"));
		Assert.Equal("0123456789ABCDEF…ABCDEFG", PartyReadyButton.DisplayName("0123456789ABCDEF🌱🪴📌ABCDEFG", "Player"));
	}

	[Fact]
	public void PlayersWithTheSameNameKeepTheirNumbersWhenOneConfirms()
	{
		using var sim = ItemSimWorld.Create();
		var party = Party(sim.G1);
		var text = sim.G1.Services.GetRequiredService<ILocalizationService>();
		var snapshot = new PartyReadinessMsg
		{
			Menu = 1,
			Members =
			[
				new() { Player = sim.Host.SteamId, Name = "Test" },
				new() { Player = sim.G1.SteamId, Name = "Test" },
				new() { Player = sim.G2.SteamId, Name = "Test" },
			],
		};
		party.Receive(sim.Host.SteamId, snapshot);
		var names = PartyReadyButton.MissingNames(party, sim.G1.SteamId, sim.Host.SteamId, text);
		Assert.Equal([$"Test #1 ({text.T("character.host")})", $"Test #2 ({text.T("character.you")})", "Test #3"], names);
		snapshot.Members[1].Character = 1;
		party.Receive(sim.Host.SteamId, snapshot);
		Assert.Equal([names[0], names[2]], PartyReadyButton.MissingNames(party, sim.G1.SteamId, sim.Host.SteamId, text));
	}

	[Fact]
	public void AChoiceIsNotAWorldJoinEvenAfterTheEntryDeadline()
	{
		using var sim = ItemSimWorld.Create();
		var host = Party(sim.Host);
		var first = Party(sim.G1);
		var second = Party(sim.G2);
		host.OpenHostMenu();
		sim.Driver.Tick(100);
		Assert.Equal(3, first.Total);
		Assert.Equal(0, first.Confirmed);
		first.Report(0);
		first.Report(0);
		sim.Driver.Tick(100);
		Assert.Equal(1, second.Confirmed);
		var before = sim.ReceivedCount(sim.G1, NetMsg.PartyReadiness);
		first.Report(0);
		sim.Driver.Tick(100);
		Assert.Equal(before, sim.ReceivedCount(sim.G1, NetMsg.PartyReadiness));
		host.RequestStart(2);
		sim.Driver.Tick(31000);
		Assert.True(second.Waiting);
		Assert.Equal(2, host.Confirmed);
		Assert.Equal(sim.G2.SteamId, Assert.Single(first.Members.Where(m => m.Character == 0)).Player);
		Assert.False(host.Commit());
		Assert.Equal(0, sim.ReceivedCount(sim.G1, NetMsg.WorldJoin));
		first.Report(CharacterIndex.Unknown);
		second.Report(1);
		sim.Driver.Tick(100);
		Assert.False(host.CanStart);
		Assert.Equal(CharacterIndex.Unknown, second.Character(sim.G1.SteamId));
		first.Report(2);
		sim.Driver.Tick(100);
		Assert.True(host.Commit());
		Assert.False(host.Commit());
		sim.Driver.Tick(100);
		foreach (var party in new[] { host, first, second })
		{
			Assert.True(party.Committed);
			Assert.False(party.Waiting);
			Assert.Equal(3, party.Confirmed);
			Assert.Equal(2, party.Character(sim.Host.SteamId));
			Assert.Equal(2, party.Character(sim.G1.SteamId));
			Assert.Equal(1, party.Character(sim.G2.SteamId));
		}

		host.OpenHostMenu();
		host.Receive(sim.G2.SteamId, new CharacterReadyMsg { Menu = 1, Character = 1 });
		host.Receive(sim.G1.SteamId, new CharacterReadyMsg { Menu = 2, Character = 4 });
		host.Receive(999, new CharacterReadyMsg { Menu = 2, Character = 1 });
		sim.Driver.Tick(100);
		Assert.Equal(0, first.Confirmed);
		Assert.False(second.Committed);
	}

	[Fact]
	public void CancellingReleasesTheGuestsAndRemovingTheLastHoldoutCanReleaseTheStart()
	{
		using var sim = ItemSimWorld.Create();
		var host = Party(sim.Host);
		var guest = Party(sim.G1);
		host.OpenHostMenu();
		host.RequestStart(1);
		sim.Driver.Tick(100);
		Assert.True(guest.Waiting);
		guest.Report(2);
		sim.Driver.Tick(100);
		host.Cancel();
		sim.Driver.Tick(100);
		Assert.False(guest.Waiting);
		Assert.Equal(1, guest.Confirmed);
		Assert.Equal(CharacterIndex.Unknown, guest.Character(sim.Host.SteamId));
		host.RequestStart(0);
		Assert.False(host.CanStart);
		Assert.True(sim.Host.Session.KickMember(sim.G2.SteamId, "test departure"));
		sim.Driver.Tick(100);
		Assert.True(host.CanStart);
		Assert.Equal(2, guest.Total);
		Assert.Equal(2, guest.Confirmed);
		Assert.True(host.Commit());
	}

	[Fact]
	public void ANewHandshakeJoinsThePendingStartWithoutAnAssumedChoice()
	{
		var (_, host, guest) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(9001);
		var party = Party(host);
		party.OpenHostMenu();
		party.RequestStart(0);
		host.Steam.LobbyMembers = [host.SteamId, guest.SteamId];
		guest.Steam.FireLobbyEntered(9001);
		Assert.Equal(2, party.Total);
		Assert.False(party.CanStart);
		Assert.True(Party(guest).Waiting);
		Assert.Equal(CharacterIndex.Unknown, party.Character(guest.SteamId));
		Party(guest).Report(1);
		Assert.True(party.CanStart);
	}
}
