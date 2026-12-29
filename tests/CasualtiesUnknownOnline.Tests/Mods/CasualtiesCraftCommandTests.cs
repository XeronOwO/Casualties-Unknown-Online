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
	private const string Prefix = "/casualties_craft_";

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
				var name = (Prefix + action).Substring(1);
				Assert.True(Mod(host).Context.ConsoleCommands.IsRegistered(name));
				Assert.True(Mod(guest).Context.ConsoleCommands.IsRegistered(name));
				Assert.DoesNotContain(guest.Services.GetRequiredService<ICommandCompletionSource>().Suggest(Prefix), s => s.Text == name);
			}
			Assert.False(guest.Services.GetRequiredService<ICommandControl>().TryExecute(Prefix + "unlock_brainsurgery @s"));
			Assert.False(Mod(guest).SurgeryUnlocked);
		}
	}

	[Fact]
	public void APointAndAnExplicitSelectorEachAddressOnePatientWithoutGrantingTheWholeParty()
	{
		var (host, guest) = TestNode.CreatePair(1001, 2001, 9001, CasualtiesCraftTests.Install);
		using (host)
		using (guest)
		{
			Enter(host, guest);
			var console = host.Services.GetRequiredService<ICommandControl>();
			console.TryExecute(Prefix + "unlock_brainsurgery @a");
			Assert.Equal(ConsoleLineKind.Error, console.Lines[^1].Kind);
			console.TryExecute(Prefix + "unlock_brainsurgery 40,40");
			Assert.Equal(ConsoleLineKind.Error, console.Lines[^1].Kind);
			Assert.True(console.TryExecute(Prefix + "unlock_brainsurgery 5,4"));
			Assert.True(Mod(guest).SurgeryUnlocked);
			Assert.False(Mod(host).SurgeryUnlocked);
			Assert.True(console.TryExecute(Prefix + "unlock_brainsurgery @s"));
			Assert.True(Mod(host).SurgeryUnlocked);
			console.TryExecute(Prefix + "blueblood addvolume -1 @s");
			Assert.Equal(ConsoleLineKind.Error, console.Lines[^1].Kind);
			console.TryExecute(Prefix + "blueblood setvolume NaN @s");
			Assert.Equal(ConsoleLineKind.Error, console.Lines[^1].Kind);
			Assert.True(console.TryExecute(Prefix + "blueblood query 5,4"));
			Assert.Equal(ConsoleLineKind.Success, console.Lines[^1].Kind);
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
