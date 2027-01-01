using System.Linq;
using CasualtiesCraft;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.PlayerInteractionTestSession;

namespace CasualtiesUnknownOnline.Tests.Mods;

public sealed class CasualtiesCraftCommandTests
{
	[Theory]
	[InlineData("NaN,1")]
	[InlineData("2,Infinity")]
	[InlineData("2,3,4")]
	[InlineData("0,1e60")]
	[InlineData("5,")]
	public void WorldCoordinatesRequireTwoFiniteNumbers(string point)
	{
		Assert.False(CraftCommands.TryPoint(point, out _, out _));
		Assert.True(CraftCommands.TryPoint("-3.5,2", out var x, out var y));
		Assert.Equal(-3.5f, x);
		Assert.Equal(2f, y);
	}

	[Fact]
	public void BothPeersKnowTheCommandsButAnUnauthorizedGuestCannotRunOrDiscoverThem()
	{
		var (host, guest) = TestNode.CreatePair(1001, 2001, 9001, CasualtiesCraftTests.Install);
		using (host)
		using (guest)
		{
			foreach (var action in new[] { "locate_lime_lifepod", "blueblood", "unlock_brainsurgery", "brainsurgery_prepared",
				"level_18", "level_21", "level_25", "oploots" })
			{
				var name = action;
				Assert.False(Mod(host).Context.ConsoleCommands.IsRegistered("casualties_craft_" + name));
				Assert.True(Mod(host).Context.ConsoleCommands.IsRegistered(name));
				Assert.True(Mod(guest).Context.ConsoleCommands.IsRegistered(name));
				Assert.DoesNotContain(guest.Services.GetRequiredService<ICommandCompletionSource>().Suggest("/" + name), s => s.Text == name);
			}
			Assert.False(guest.Services.GetRequiredService<ICommandControl>().TryExecute("/unlock_brainsurgery @s"));
			Assert.False(Mod(guest).SurgeryUnlocked);
		}
	}

	[Fact]
	public void PlayerArgumentsOfferSelectorsAndKeepWorldPositionsOnExplicitPlacementOnly()
	{
		var (host, guest) = TestNode.CreatePair(1001, 2001, 9001, CasualtiesCraftTests.Install);
		using (host)
		using (guest)
		{
			Enter(host, guest);
			var console = host.Services.GetRequiredService<ICommandControl>();
			var commands = host.Services.GetRequiredService<ICommandCompletionSource>();
			foreach (var input in new[] { "/blueblood addvolume 1 ", "/blueblood remove ", "/blueblood query ",
				"/level_21 ", "/unlock_brainsurgery ", "/brainsurgery_prepared ", "/oploots " })
			{
				var words = commands.Suggest(input).Select(x => x.Text).ToArray();
				Assert.Contains("@s", words);
				Assert.Contains("@a", words);
				Assert.DoesNotContain("player", words);
				Assert.DoesNotContain("cursor", words);
			}
			Assert.Contains(commands.Suggest("/oploots at "), x => x.Text == "cursor");
			Assert.DoesNotContain(commands.Suggest("/blueblood query "), x => x.Text == "at");
			foreach (var line in new[] { "/unlock_brainsurgery 5,4", "/blueblood query 5,4", "/blueblood setvolume NaN @s",
				"/blueblood addvolume -1 @s", "/blueblood query @a[id=0]" })
			{
				console.TryExecute(line);
				Assert.Equal(ConsoleLineKind.Error, console.Lines[^1].Kind);
			}
			Assert.False(Mod(guest).SurgeryUnlocked);
			Assert.True(console.TryExecute("/unlock_brainsurgery"));
			Assert.True(Mod(host).SurgeryUnlocked);
			Assert.False(Mod(guest).SurgeryUnlocked);
			Assert.True(console.TryExecute("/unlock_brainsurgery @a"));
			Assert.True(Mod(guest).SurgeryUnlocked);
		}
	}

	[Fact]
	public void EveryBloodOperationUsesTheSelectedOwnersAndQueriesReportBothPlayers()
	{
		var (host, guest) = TestNode.CreatePair(1001, 2001, 9001, CasualtiesCraftTests.Install);
		using (host)
		using (guest)
		{
			Enter(host, guest);
			var console = host.Services.GetRequiredService<ICommandControl>();
			Assert.True(console.TryExecute("/blueblood setvolume 100 @a"));
			Assert.Equal(100, Mod(host).Blood.Volume);
			Assert.Equal(100, Mod(guest).Blood.Volume);
			Assert.True(console.TryExecute("/blueblood addvolume 50"));
			Assert.Equal(150, Mod(host).Blood.Volume);
			Assert.Equal(100, Mod(guest).Blood.Volume);
			Assert.True(console.TryExecute("/blueblood addvolume 20 @a"));
			Assert.Equal(170, Mod(host).Blood.Volume);
			Assert.Equal(120, Mod(guest).Blood.Volume);
			var count = console.Lines.Count;
			Assert.True(console.TryExecute("/blueblood query @a"));
			var answers = console.Lines.Skip(count).Where(row => row.Key == "casualties_craft.command.volume").ToArray();
			Assert.Equal(2, answers.Length);
			Assert.Contains(answers, row => row.Text.Contains("170"));
			Assert.Contains(answers, row => row.Text.Contains("120"));
			Assert.True(console.TryExecute("/blueblood remove @a"));
			Assert.Equal(0, Mod(host).Blood.Volume);
			Assert.Equal(0, Mod(guest).Blood.Volume);
		}
	}

	[Fact]
	public void AnAbsoluteVolumeOverridesAnOutstandingRestoreAndRemovalClearsTheOxygen()
	{
		var (host, guest) = TestNode.CreatePair(1001, 2001, 9001, CasualtiesCraftTests.Install);
		using (host)
		using (guest)
		{
			Enter(host, guest);
			var owner = Mod(host);
			var member = Mod(guest);
			var store = host.Services.GetRequiredService<ModWorldStateStore>();
			owner.BloodSync.Update(1000, true);
			member.BloodSync.Infuse(750);
			var saved = store.Capture("one");
			owner.BloodSync.Reset();
			member.BloodSync.Reset();
			store.Clear();
			member.BloodSync.SetVolume(200);
			member.BloodSync.SetVolume(25, add: true);
			store.ReplaceWorld("one", saved);
			owner.BloodSync.Update(2000);
			member.BloodSync.Update(2000, true);
			Assert.Equal(225, member.Blood.Volume);
			Assert.Equal(100, member.Blood.StoredOxygen);
			Assert.Equal(225, owner.BloodSync.RemoteVolume(guest.SteamId));
			member.BloodSync.SetVolume(float.PositiveInfinity);
			member.BloodSync.SetVolume(-1);
			Assert.Equal(225, member.Blood.Volume);
			member.BloodSync.SetVolume(0);
			Assert.Equal(0, member.Blood.StoredOxygen);
			Assert.Equal(0, owner.BloodSync.RemoteVolume(guest.SteamId));
			Assert.Equal(0, owner.Blood.Volume);
		}
	}

	private static void Enter(TestNode host, TestNode guest)
	{
		host.Services.GetRequiredService<ModWorldStateStore>().SelectEmptyWorld("one");
		host.Session.ReportSceneState(SceneStateType.InWorld, "level1");
		guest.Session.ReportSceneState(SceneStateType.InWorld, "level1");
		WorldGenerationReports.CommitRun(host, 0);
		host.Update();
		guest.Update();
		SeedHostEntities(host, guest.SteamId, 5, 4);
	}

	private static CasualtiesCraftMod Mod(TestNode node) =>
		Assert.IsType<CasualtiesCraftMod>(Assert.Single(node.Services.GetRequiredService<ModService>().LoadedMods));
}
