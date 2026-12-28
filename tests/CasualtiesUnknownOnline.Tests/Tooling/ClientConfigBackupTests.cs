using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using CasualtiesUnknownOnline.AcceptanceHost;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Tooling;

public sealed class ClientConfigBackupTests
{
	private static string Root() => Directory.CreateDirectory(Path.Combine(TestScratch.Root,
		Guid.NewGuid().ToString("N"), "BepInEx", "config")).FullName;

	[Fact]
	public void RestoresEveryOriginalByteAndTimeAndOnlyRemovesGeneratedFiles()
	{
		var root = Root();
		var config = Path.Combine(root, "CasualtiesUnknownOnline.cfg");
		var plugin = Path.Combine(root, "CasualtiesUnknownOnline.PinyinSearch.cfg");
		var key = Path.Combine(root, "CasualtiesUnknownOnline.direct.key");
		var history = Path.Combine(root, "CasualtiesUnknownOnline.command-history.txt");
		var unrelated = Path.Combine(root, "user.notes");
		var copy = Path.Combine(root, "CasualtiesUnknownOnline.cfg.bak");
		var saved = Directory.CreateDirectory(Path.Combine(root, "CasualtiesUnknownOnline.Profiles"));
		var existing = Path.Combine(saved.FullName, "existing.cfg");
		foreach (var path in new[] { config, plugin, key, existing, copy })
		{
			File.WriteAllBytes(path, [0xff, 0, 0x22]);
		}
		var time = File.GetLastWriteTimeUtc(config);
		var backup = ClientConfigBackup.Begin(root);
		Assert.False(File.Exists(key));
		File.WriteAllText(config, "partial");
		File.Delete(plugin);
		File.WriteAllText(history, "test");
		File.WriteAllText(key, "changed");
		File.WriteAllText(unrelated, "keep");
		File.Delete(existing);
		var generated = Path.Combine(saved.FullName, "fixture.cfg");
		File.WriteAllText(generated, "test");
		var mods = Directory.CreateDirectory(Path.Combine(root, "CasualtiesUnknownOnline.Mods"));
		File.WriteAllText(Path.Combine(mods.FullName, "mod.sample.cfg"), "test");
		backup.Restore();
		foreach (var path in new[] { config, plugin, key, existing, copy })
		{
			Assert.Equal(new byte[] { 0xff, 0, 0x22 }, File.ReadAllBytes(path));
		}
		Assert.Equal(time, File.GetLastWriteTimeUtc(config));
		Assert.Equal("keep", File.ReadAllText(unrelated));
		Assert.False(File.Exists(history));
		Assert.False(File.Exists(generated));
		Assert.False(Directory.Exists(mods.FullName));
		Assert.False(File.Exists(backup.Journal));
	}

	[Fact]
	public void AnotherLaunchCannotTakeOverALiveRoleOrUseAnExpiredReceipt()
	{
		var root = Root();
		var host = ClientConfigBackup.Begin(root);
		var guest = ClientConfigBackup.Begin(Root());
		Assert.Throws<InvalidOperationException>(() => ClientConfigBackup.Begin(root));
		host.Restore();
		var next = ClientConfigBackup.Begin(root);
		host.Restore();
		Assert.True(File.Exists(next.Journal));
		Assert.True(File.Exists(guest.Journal));
		next.Restore();
		guest.Restore();
	}

	[Fact]
	public void AnInterruptedOrModifiedBackupStopsRestoreBeforeChangingAnyFile()
	{
		var root = Root();
		var config = Path.Combine(root, "CasualtiesUnknownOnline.cfg");
		File.WriteAllText(config, "original");
		var backup = ClientConfigBackup.Begin(root);
		var original = File.ReadAllText(backup.Journal);
		File.WriteAllText(config, "changed");
		File.WriteAllText(backup.Journal, "{");
		Assert.Throws<JsonException>(backup.Restore);
		Assert.Throws<JsonException>(() => ClientConfigBackup.Begin(root));
		Assert.Equal("changed", File.ReadAllText(config));
		File.WriteAllText(backup.Journal, original.Replace("CasualtiesUnknownOnline.cfg", "../outside.cfg"));
		Assert.Throws<InvalidDataException>(backup.Restore);
		Assert.True(File.Exists(backup.Journal));
		File.WriteAllText(backup.Journal, original);
		backup.Restore();
		Assert.Equal("original", File.ReadAllText(config));
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void DetachedExitAndRecoveryBeforeTheNextLaunchRestoreThePriorFile(bool watcherLost)
	{
		var root = Root();
		var original = Path.Combine(root, "CasualtiesUnknownOnline.cfg");
		File.WriteAllText(original, "initial");
		var backup = ClientConfigBackup.Begin(root);
		using var child = Process.Start(new ProcessStartInfo("dotnet", "--version")
		{
			RedirectStandardOutput = true,
			UseShellExecute = false,
			CreateNoWindow = true
		})!;
		backup.Attach(child, detached: true);
		File.WriteAllText(original, "changed");
		Assert.True(child.WaitForExit(15000));
		if (watcherLost)
		{
			var next = ClientConfigBackup.Begin(root);
			Assert.Equal("initial", File.ReadAllText(original));
			next.Restore();
		}
		else
		{
			backup.Watch();
		}
		Assert.Equal("initial", File.ReadAllText(original));
		Assert.False(File.Exists(backup.Journal));
	}

	[Fact]
	public void AClientMustExitBeforeItsConfigurationCanBeRestored()
	{
		var backup = ClientConfigBackup.Begin(Root());
		using var self = Process.GetCurrentProcess();
		backup.Attach(self);
		Assert.Throws<InvalidOperationException>(backup.Restore);
		Assert.True(File.Exists(backup.Journal));
	}
}
