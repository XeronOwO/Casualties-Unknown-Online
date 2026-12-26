using System;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using CasualtiesUnknownOnline.Tests.Session;
using Microsoft.Extensions.Logging.Abstractions;
using ProtoBuf;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Configuration;

/// <summary>Host rule persistence, personal setting isolation and safe application.</summary>
public sealed class ConfigurationProfileStoreTests
{
	[Fact]
	public void SeparateClientProfiles_SeedOnceAndKeepChangesOutOfTheInstall()
	{
		var root = CreateRoot();
		try
		{
			var installed = CreateConfig(root);
			installed.Bind("IpDirect", "DisplayName", "initial", "display name");
			installed.Bind("UI", "Language", "zh", "lang");
			installed.Save();
			var original = File.ReadAllBytes(installed.ConfigFilePath);
			Assert.Same(installed, ClientConfiguration.Open(installed, null));
			var host = Path.Combine(root, "host");
			var config = ClientConfiguration.Open(installed, host);
			Assert.Equal("initial", config.Bind("IpDirect", "DisplayName", "", "display name").Value);
			config.Bind("UI", "Language", "", "lang").Value = "en";
			config.Save();
			var restarted = ClientConfiguration.Open(installed, host);
			var guest = ClientConfiguration.Open(installed, Path.Combine(root, "guest"));
			Assert.Equal("en", restarted.Bind("UI", "Language", "", "lang").Value);
			Assert.Equal("zh", guest.Bind("UI", "Language", "", "lang").Value);
			Assert.Equal(original, File.ReadAllBytes(installed.ConfigFilePath));
		}
		finally
		{
			Cleanup(root);
		}
	}

	[Fact]
	public void ApplyingRulesLeavesPersonalChoicesAlone()
	{
		var root = CreateRoot();
		try
		{
			var config = CreateConfig(root);
			var language = config.Bind("UI", "Language", "en", "language");
			var display = config.Bind("IpDirect", "DisplayName", "local-only", "name");
			var level = config.Bind("Logging", "MinimumLevel", "Information", "level");
			var hz = config.Bind("Sync", "StateStreamHz", 20, "hz");
			var grant = config.Bind("Permissions", "Remembered", "private-list", "grants");
			var store = CreateStore(root);
			var defaults = OnlineUiHostRules.Defaults;
			var wanted = defaults with
			{
				AllowLateJoin = !defaults.AllowLateJoin,
				SaveInventory = !defaults.SaveInventory,
				EnergyRecoveryRate = 2.5f,
				AllowSleepWhileRiding = true,
			};

			Assert.True(store.TrySave("coop", wanted, false, out var error), error.ToString());
			language.Value = "zh";
			display.Value = "alternate";
			level.Value = "Debug";
			hz.Value = 5;
			grant.Value = "other-list";
			var file = ReadDocument(root);
			Assert.Equal(HostRuleCensus.Rows.Select(row => row.Name), file.Entries.Select(entry => entry.Name));
			Assert.Equal(OnlineUiHostRules.Groups(true).SelectMany(group => group.Rows).OrderBy(row => row.Id),
				HostRuleCensus.Rows.OrderBy(row => row.Id));
			foreach (var entry in file.Entries)
			{
				Assert.Equal(HostRuleValueText.Describe(wanted, HostRuleCensus.Find(entry.Name)!), entry.Value);
			}

			var reopened = CreateStore(root);
			Assert.True(reopened.TryRead("coop", out var preview, out error), error.ToString());
			var editor = new CommandConsoleTestSession.StubHostRulesEditor();
			var saves = 0;
			Assert.True(reopened.TryApply("coop", preview, defaults, editor, () => saves++, out error), error.ToString());
			Assert.Equal(1, saves);
			Assert.Equal(4, editor.Applied.Count);
			Assert.Contains((HostRuleId.AllowSleepWhileRiding, "true"), editor.Applied);
			Assert.Contains((HostRuleId.EnergyRecoveryRate, "2.5"), editor.Applied);
			Assert.Contains(editor.Applied, pair => pair.Rule == HostRuleId.SaveInventory);
			Assert.Equal("zh", language.Value);
			Assert.Equal("alternate", display.Value);
			Assert.Equal("Debug", level.Value);
			Assert.Equal(5, hz.Value);
			Assert.Equal("other-list", grant.Value);
			Assert.True(reopened.TryApply("coop", preview, wanted, editor, () => saves++, out error), error.ToString());
			Assert.Equal(1, saves);
		}
		finally
		{
			Cleanup(root);
		}
	}

	[Fact]
	public void ATemplateSurvivesReopeningAndHotReloadsTheRuleWithoutReplayingPrivateSettings()
	{
		var root = CreateRoot();
		try
		{
			var config = CreateConfig(root);
			var language = config.Bind("UI", "Language", "en", "language");
			var setting = config.Bind("HostRules", "AllowSleepWhileRiding", false, "riding");
			Assert.True(CreateStore(root).TrySave("coop", OnlineUiHostRules.Defaults with { AllowSleepWhileRiding = true }, false, out _));
			language.Value = "zh";
			config.Save();

			var reopened = CreateConfig(root);
			var live = reopened.Bind(setting.Definition, false, setting.Description);
			using var monitor = new BepInExOptionsMonitor<HostRulesOptions>(reopened,
				() => new HostRulesOptions { AllowSleepWhileRiding = live.Value }, live.Definition);
			var changes = 0;
			using var listener = monitor.OnChange((_, _) => changes++);
			var store = CreateStore(root);
			Assert.True(store.TryRead("coop", out var preview, out _));
			Assert.True(store.TryApply("coop", preview, OnlineUiHostRules.Defaults, new RidingEditor(live), reopened.Save, out _));
			Assert.Equal(1, changes);
			Assert.True(monitor.CurrentValue.AllowSleepWhileRiding);
			var after = CreateConfig(root);
			Assert.True(after.Bind(setting.Definition, false, setting.Description).Value);
			Assert.Equal("zh", after.Bind(language.Definition, "en", language.Description).Value);
		}
		finally
		{
			Cleanup(root);
		}
	}

	private sealed class RidingEditor(ConfigEntry<bool> entry) : IHostRulesEditor
	{
		public bool TrySet(HostRuleId rule, string value, out string? error)
		{
			Assert.Equal(HostRuleId.AllowSleepWhileRiding, rule);
			entry.Value = bool.Parse(value);
			error = null;
			return true;
		}
	}

	[Theory]
	[InlineData("missing")]
	[InlineData("unrelated")]
	[InlineData("repeated")]
	[InlineData("invalid")]
	[InlineData("corrupt")]
	[InlineData("version")]
	[InlineData("changed")]
	public void CannotApplyAnIncompleteOrChangedPreview(string fault)
	{
		var root = CreateRoot();
		try
		{
			var store = CreateStore(root);
			var current = OnlineUiHostRules.Defaults;
			Assert.True(store.TrySave("coop", current with { AllowSleepWhileRiding = true }, false, out _));
			Assert.True(store.TryRead("coop", out var preview, out _));
			var file = ReadDocument(root);
			var last = file.Entries[^1];
			switch (fault)
			{
				case "missing":
					file.Entries.Remove(last);
					break;
				case "repeated":
					last.Name = file.Entries[0].Name;
					break;
				case "unrelated":
					last.Name = "Language";
					break;
				case "invalid":
					last.Value = "-99";
					break;
				case "version":
					file.Version++;
					break;
				case "changed":
					file.Entries[0].Value = file.Entries[0].Value == "true" ? "false" : "true";
					break;
			}

			using (var stream = File.Create(Path.Combine(root, "coop.rules")))
			{
				if (fault == "corrupt")
				{
					stream.WriteByte(0xff);
				}
				else
				{
					Serializer.Serialize(stream, file);
				}
			}

			var editor = new CommandConsoleTestSession.StubHostRulesEditor();
			Assert.False(store.TryApply("coop", preview, current, editor, () => Assert.Fail("unexpected save"), out var error));
			Assert.NotEqual(ConfigurationProfileStore.Result.None, error);
			Assert.Empty(editor.Applied);
		}
		finally
		{
			Cleanup(root);
		}
	}

	[Fact]
	public void AFailedSaveRestoresOnlyTheChangedRulesInReverseOrder()
	{
		var root = CreateRoot();
		try
		{
			var store = CreateStore(root);
			var current = OnlineUiHostRules.Defaults;
			Assert.True(store.TrySave("coop", current with { AllowSleepWhileRiding = true, EnergyRecoveryRate = 3f }, false, out _));
			Assert.True(store.TryRead("coop", out var preview, out _));
			var editor = new CommandConsoleTestSession.StubHostRulesEditor();
			Assert.False(store.TryApply("coop", preview, current, editor, () => throw new IOException(), out _));
			Assert.Equal(4, editor.Applied.Count);
			Assert.Equal((HostRuleId.AllowSleepWhileRiding, "false"), editor.Applied[2]);
			Assert.Equal((HostRuleId.EnergyRecoveryRate, "1"), editor.Applied[3]);
		}
		finally
		{
			Cleanup(root);
		}
	}

	[Fact]
	public void NewNamesCannotReplaceAnotherSetOrReadAFullProfile()
	{
		var root = CreateRoot();
		try
		{
			var store = CreateStore(root);
			var rules = OnlineUiHostRules.Defaults;
			File.WriteAllText(Path.Combine(root, "old.profile"), "untouched");
			foreach (var bad in new[] { "", " ", "../other", "bad/name", @"bad\name", "<mark>", ".", "..", new string('a', 33) })
			{
				Assert.False(store.TrySave(bad, rules, false, out _));
				Assert.False(store.TryRead(bad, out _, out _));
				Assert.False(store.TryDelete(bad, out _));
			}

			Assert.True(store.TrySave("zeta", rules, false, out _));
			Assert.True(store.TrySave("alpha", rules, false, out _));
			Assert.True(store.TryList(out var names));
			Assert.Equal(["alpha", "zeta"], names);
			var replacement = rules with { EnergyRecoveryRate = 4f };
			Assert.False(store.TrySave("alpha", replacement, false, out _));
			Assert.True(store.TryRead("alpha", out var before, out _));
			Assert.Equal("1", before[HostRuleId.EnergyRecoveryRate]);
			Assert.True(store.TrySave("alpha", replacement, true, out _));
			Assert.True(store.TryRead("alpha", out var after, out _));
			Assert.Equal("4", after[HostRuleId.EnergyRecoveryRate]);
			Assert.True(store.TryDelete("alpha", out _));
			Assert.False(store.TryDelete("alpha", out _));
			Assert.True(store.TryList(out names));
			Assert.Equal(["zeta"], names);
			Assert.False(store.TryRead("old", out _, out _));
			Assert.Equal("untouched", File.ReadAllText(Path.Combine(root, "old.profile")));
			Assert.Empty(Directory.GetFiles(root, "*.tmp"));
		}
		finally
		{
			Cleanup(root);
		}
	}

	private static ConfigurationProfileDocument ReadDocument(string root)
	{
		using var stream = File.OpenRead(Path.Combine(root, "coop.rules"));
		return Serializer.Deserialize<ConfigurationProfileDocument>(stream);
	}

	private static ConfigurationProfileStore CreateStore(string root) =>
		new(root, NullLogger<ConfigurationProfileStore>.Instance);

	private static ConfigFile CreateConfig(string root)
	{
		var path = Path.Combine(root, "live.cfg");
		return new ConfigFile(path, saveOnInit: true);
	}

	private static string CreateRoot()
	{
		var root = Path.Combine(TestScratch.Root, "cuo-tests", $"profiles-{Guid.NewGuid():N}");
		Directory.CreateDirectory(root);
		return root;
	}

	private static void Cleanup(string root)
	{
		if (!Directory.Exists(root))
		{
			return;
		}

		foreach (var file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
		{
			File.Delete(file);
		}

		foreach (var directory in Directory.GetDirectories(root, "*", SearchOption.AllDirectories)
			.OrderByDescending(d => d.Length))
		{
			Directory.Delete(directory);
		}

		Directory.Delete(root);
	}
}
