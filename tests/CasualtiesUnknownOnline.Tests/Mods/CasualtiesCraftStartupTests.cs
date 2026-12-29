using System;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using CasualtiesCraft;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Mods;

public sealed class CasualtiesCraftStartupTests
{
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void AStartupChangeAffectsOnlyTheNextLaunchAndBothPeersMustAgree(bool changeHost)
	{
		var root = Path.Combine(TestScratch.Root, Guid.NewGuid().ToString("N"));
		var hostPath = Path.Combine(root, "host.cfg");
		var guestPath = Path.Combine(root, "guest.cfg");
		Check(true, true, false);
		Check(!changeHost, changeHost, true);
		Check(true, true, true);

		void Check(bool hostOn, bool guestOn, bool next)
		{
			var clock = new FakeClock();
			var network = new FakeNetwork(clock: clock);
			using var host = Boot(1001, hostPath, hostOn);
			using var guest = Boot(2001, guestPath, guestOn);
			var chosen = changeHost ? host : guest;
			var registry = chosen.Services.GetRequiredService<ModRegistry>();
			registry.Startup.Change(Catalog.ModId, next);
			Assert.Equal(next, registry.Startup.Requested(Catalog.ModId));
			Assert.Equal(changeHost ? hostOn : guestOn, registry.Startup.EnabledAtLaunch(Catalog.ModId));

			host.Steam.FireLobbyCreated(9001);
			host.Steam.LobbyMembers = [1001, 2001];
			guest.Steam.FireLobbyEntered(9001);
			Assert.Equal(hostOn == guestOn, host.Session.Members.Any(row => row.SteamId == 2001 && row.Handshaken));
			if (hostOn != guestOn)
			{
				Assert.Empty(host.Session.Members);
			}

			TestNode Boot(ulong id, string path, bool enabled)
			{
				var steam = new FakeSteamService(id) { LobbyOwner = 1001, LobbyMembers = [1001, 2001], IsActive = true };
				var node = TestNode.Create(id, network, steam, clock, extraRegistrations: CasualtiesCraftTests.Install);
				var mods = node.Services.GetRequiredService<ModRegistry>();
				mods.Startup.Configure(new ConfigFile(path, saveOnInit: false));
				node.Update();
				var service = node.Services.GetRequiredService<ModService>();
				Assert.Contains(mods.Startup.Installed, entry => entry.Manifest.Id == Catalog.ModId);
				Assert.Equal(enabled, service.CurrentModManifests.Any(mod => mod.Id == Catalog.ModId));
				Assert.Equal(enabled, service.LoadedMods.Any(mod => mod is CasualtiesCraftMod));
				Assert.Equal(enabled ? 188 : 0, service.Entries.Count);
				return node;
			}
		}
	}
}
