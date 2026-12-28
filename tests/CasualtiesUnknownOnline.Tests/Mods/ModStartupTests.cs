using System;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Mods;

public sealed class ModStartupTests
{
	private static TestNode Client() => TestNode.Create(1001, new FakeNetwork(), new FakeSteamService(1001));

	[Fact]
	public void AFailedEntryIsNeverOfferedToPeersAsAnActiveMod()
	{
		using var node = Client();
		node.Update();
		var running = node.Services.GetRequiredService<ModService>().CurrentModManifests;
		var announced = node.Services.GetRequiredService<IModListProvider>().CurrentModInfos();
		Assert.DoesNotContain(announced, entry => entry.Id == TestBindFailingMod.Id);
		Assert.Equal(running.Select(x => x.Id), announced.Select(x => x.Id));
	}

	[Fact]
	public void DisablingObservesRestartBoundariesAndPreservesDependentChoices()
	{
		var path = Path.Combine(TestScratch.Root, Guid.NewGuid().ToString("N"), "loader.cfg");
		const string id = "test.depbase";
		using (var first = Client())
		{
			var registry = Boot(first);
			Assert.True(registry.Startup.Requested(id));
			registry.Startup.Change(id, false);
			Assert.True(registry.Startup.EnabledAtLaunch(id));
			Assert.False(registry.Startup.Requested(id));
			first.Update();
			Assert.Contains(registry.CurrentModInfos(), x => x.Id == id);
			registry.Startup.Change(id, true);
			Assert.True(registry.Startup.Requested(id));
			registry.Startup.Change(id, false);
		}

		using (var second = Client())
		{
			var registry = Boot(second);
			Assert.False(registry.Startup.EnabledAtLaunch(id));
			Assert.True(registry.Startup.Requested("test.depchild"));
			foreach (var name in new[] { id, "test.depchild", "test.depgrand" })
			{
				Assert.Contains(registry.Startup.Installed, x => x.Manifest.Id == name);
				Assert.DoesNotContain(registry.CurrentModInfos(), x => x.Id == name);
				Assert.DoesNotContain(second.Services.GetRequiredService<ModService>().CurrentModManifests, x => x.Id == name);
			}
			Assert.Contains(registry.CurrentModInfos(), x => x.Id == "test.echo");
			registry.Startup.Change(id, true);
			Assert.DoesNotContain(registry.CurrentModInfos(), x => x.Id == id);
		}

		using var third = Client();
		Assert.Contains(Boot(third).CurrentModInfos(), x => x.Id == "test.depgrand");

		ModRegistry Boot(TestNode client)
		{
			var registry = client.Services.GetRequiredService<ModRegistry>();
			registry.Startup.Configure(new ConfigFile(path, saveOnInit: false));
			client.Update();
			return registry;
		}
	}

	[Fact]
	public void ADisabledProviderDoesNotReserveItsNamespaceAndRemembersAnUninstalledId()
	{
		var path = Path.Combine(TestScratch.Root, Guid.NewGuid().ToString("N"), "mods.cfg");
		using var first = Client();
		var registry = first.Services.GetRequiredService<ModRegistry>();
		registry.Startup.Configure(new ConfigFile(path, false));
		var assembly = typeof(ModStartupTests).Assembly;
		var winner = registry.Discover([assembly]).Single(m => m.Manifest.Namespace == "testdupns");
		registry.Startup.Change(winner.Manifest.Id, false);
		Assert.Empty(registry.Discover([]));
		Assert.Empty(registry.Startup.Installed);
		var other = new ConfigFile(path, false);
		other.Bind("Other", "Unrelated", true).Value = false;
		registry.Startup.Configure(new ConfigFile(path, false));
		var next = registry.Discover([assembly]).Single(m => m.Manifest.Namespace == "testdupns");
		Assert.NotEqual(winner.Manifest.Id, next.Manifest.Id);
		Assert.False(registry.Startup.Requested(winner.Manifest.Id));
	}
}
