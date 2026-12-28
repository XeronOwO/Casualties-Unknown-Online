using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Session;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.OnlineUi;

public sealed class OnlineUiRosterProjectionTests
{
	[Fact]
	public void PlayerRosterKeepsLobbyOrderAndShowsOnlyAvailableFacts()
	{
		var guest = new MemberPresenceTable.MemberPresence { SteamId = 20, Handshaken = true, InWorld = true, RttMs = 37f };
		var rows = OnlineUiMemberProjection.Build(
			localSteamId: 10,
			lobbyOwner: 10,
			lobbyMembers: [20, 10],
			members: [guest],
			displayName: id => $"player-{id}",
			getVitals: _ => null,
			getInventory: _ => null,
			playerInteraction: null,
			hostBan: null,
			canAdmin: false,
			sessionActive: true,
			localInWorld: true);

		Assert.Collection(rows,
			row => Assert.Equal(20UL, row.SteamId),
			row => Assert.Equal(10UL, row.SteamId));
		Assert.True(rows[0].Handshaken);
		Assert.True(rows[0].InWorld);
		Assert.Equal(37f, rows[0].RttMs);
		Assert.True(rows[1].IsLocal);
		Assert.True(rows[1].IsHost);
		Assert.True(rows[1].Handshaken);
		Assert.True(rows[1].InWorld);
		Assert.All(rows, row =>
		{
			Assert.Null(row.Vitals);
			Assert.Null(row.ItemCount);
			Assert.False(row.CanCarry);
			Assert.False(row.CanPush);
			Assert.False(row.CanViewMedical);
			Assert.False(row.CanKick);
			Assert.False(row.CanBan);
		});
	}

	[Fact]
	public void DuplicateNamesExposeStableIdsWithoutComparingAgainstASeparateLocalName()
	{
		var rows = OnlineUiMemberProjection.Build(
			localSteamId: 10,
			lobbyOwner: 10,
			lobbyMembers: [10, 20],
			members: new List<MemberPresenceTable.MemberPresence>
			{
				new() { SteamId = 20, Handshaken = true },
			},
			displayName: _ => "same name",
			getVitals: _ => null,
			getInventory: _ => null,
			playerInteraction: null,
			hostBan: null,
			canAdmin: false,
			sessionActive: true,
			localInWorld: false);

		Assert.Equal("A", rows[0].PeerIdHex);
		Assert.Equal("14", rows[1].PeerIdHex);
	}
}
