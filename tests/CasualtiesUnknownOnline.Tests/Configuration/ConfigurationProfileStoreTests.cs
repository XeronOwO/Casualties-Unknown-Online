using System;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Tests.Session;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Configuration;

/// <summary>Host rule persistence, personal setting isolation and safe application.</summary>
public sealed class ConfigurationProfileStoreTests
{
	[Fact]
	public void TemplatesIncludeModRulesButNeverLocalControlsAndRejectStaleOrMissingMods()
	{
		var root = CreateRoot();
		try
		{
			var mods = new ModConfigurationStore(root, NullLogger<ModConfigurationStore>.Instance);
			var mod = mods.Open(new ModManifest("sample", "Sample", "1", NetworkMode.Synchronized, null), () => SessionRole.Host);
			var privateName = mod.Text("Name", "local-only", 32, () => "Name");
			var rule = mod.Text("Name", "", 8, () => "Title", scope: ModSettingScope.Rule);
			var weight = mod.Slider("Weight", 1, 0, 8, () => "Weight", scope: ModSettingScope.Rule);
			var store = new ConfigurationProfileStore(root, NullLogger<ConfigurationProfileStore>.Instance, mods);
			var current = OnlineUiHostRules.Defaults;
			var editor = new CommandConsoleTestSession.StubHostRulesEditor();
			Assert.True(store.TrySave("coop", current, false, out _));
			var path = Path.Combine(root, "coop.cfg");
			var original = File.ReadAllText(path);
			Assert.Contains("[Mod.sample]", original);
			Assert.DoesNotContain("local-only", original);
			Assert.True(rule.TrySet("new"));
			Assert.True(weight.TrySet(4));
			Assert.True(store.TryRead("coop", out var preview, out _));
			Assert.Equal(2, preview.ModChanges.Count());
			Assert.False(store.TryApply("coop", preview, current, editor, () => throw new IOException(), out _));
			Assert.Equal("new", rule.Value);
			Assert.Equal(4, weight.Value);
			Assert.True(store.TryApply("coop", preview, current, editor, () => { }, out _));
			Assert.Empty(editor.Applied);
			Assert.Equal("", rule.Value);
			Assert.Equal(1, weight.Value);
			Assert.Equal("local-only", privateName.Value);
			Assert.True(store.TryRead("coop", out preview, out _));
			Assert.Empty(preview.ModChanges);
			Assert.True(weight.TrySet(2));
			Assert.False(store.TryApply("coop", preview, current, editor, () => { }, out var error));
			Assert.Equal(ConfigurationProfileStore.Result.Changed, error);
			Assert.True(store.TryRead("coop", out preview, out _));
			File.WriteAllText(path, original.Replace("Weight = 1", "Weight = 3"));
			Assert.False(store.TryApply("coop", preview, current, editor, () => { }, out error));
			Assert.Equal(ConfigurationProfileStore.Result.Changed, error);
			File.WriteAllText(path, original.Replace("Weight = 1", "Weight = 9"));
			Assert.False(store.TryRead("coop", out _, out _));
			File.WriteAllText(path, original + "\n[Mod.sample]\nWeight = 1");
			Assert.False(store.TryRead("coop", out _, out _));
			File.WriteAllText(path, original);
			mods.Remove("sample");
			Assert.False(store.TryRead("coop", out _, out _));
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
				PvpEnabled = true,
			};

			Assert.True(store.TrySave("coop", wanted, false, out var error), error.ToString());
			language.Value = "zh";
			display.Value = "alternate";
			level.Value = "Debug";
			hz.Value = 5;
			grant.Value = "other-list";
			var path = Path.Combine(root, "coop.cfg");
			var contents = File.ReadAllText(path);
			var file = new ConfigFile(path, false) { SaveOnConfigSet = false };
			Assert.Equal(1, file.Bind("Template", "Version", 0).Value);
			Assert.DoesNotContain("[UI]", contents);
			Assert.DoesNotContain("private-list", contents);
			Assert.Equal(OnlineUiHostRules.Groups(true).SelectMany(group => group.Rows).OrderBy(row => row.Id),
				HostRuleCensus.Rows.OrderBy(row => row.Id));
			foreach (var rule in HostRuleCensus.Rows)
			{
				Assert.Equal(HostRuleValueText.Describe(wanted, rule), file.Bind("Rules", rule.Name, "").Value);
			}
			Assert.Equal(contents, File.ReadAllText(path));

			var reopened = CreateStore(root);
			Assert.True(reopened.TryRead("coop", out var preview, out error), error.ToString());
			var editor = new CommandConsoleTestSession.StubHostRulesEditor();
			var saves = 0;
			Assert.True(reopened.TryApply("coop", preview, defaults, editor, () => saves++, out error), error.ToString());
			Assert.Equal(1, saves);
			Assert.Equal(5, editor.Applied.Count);
			Assert.Contains((HostRuleId.PvpEnabled, "true"), editor.Applied);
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
	[InlineData("extra")]
	[InlineData("empty")]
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
			var path = Path.Combine(root, "coop.cfg");
			var original = File.ReadAllText(path);
			var rule = HostRuleCensus.Rows.First(row => row.Id == HostRuleId.AllowSleepWhileRiding);
			var line = rule.Name + " = true";
			Assert.Contains(line, original);
			var bad = fault switch
			{
				"missing" => original.Replace(line, ""),
				"repeated" => original.Replace(line, line + "\n" + line),
				"unrelated" => original.Replace(line, "Language = zh"),
				"invalid" => original.Replace(line, rule.Name + " = -99"),
				"version" => original.Replace("Version = 1", "Version = 2"),
				"changed" => original.Replace(line, rule.Name + " = false"),
				"corrupt" => "malformed",
				"extra" => original + "\n[UI]\nLanguage = en",
				"empty" => original.Replace(line, rule.Name + " = "),
				_ => throw new InvalidOperationException(),
			};
			File.WriteAllText(path, bad);

			var editor = new CommandConsoleTestSession.StubHostRulesEditor();
			Assert.False(store.TryApply("coop", preview, current, editor, () => Assert.Fail("unexpected save"), out var error));
			Assert.NotEqual(ConfigurationProfileStore.Result.None, error);
			Assert.Empty(editor.Applied);
			Assert.Equal(bad, File.ReadAllText(path));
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
			Assert.True(store.TrySave("coop", current with { AllowSleepWhileRiding = true, EnergyRecoveryRate = 3f, PvpEnabled = true }, false, out _));
			Assert.True(store.TryRead("coop", out var preview, out _));
			var editor = new CommandConsoleTestSession.StubHostRulesEditor();
			Assert.False(store.TryApply("coop", preview, current, editor, () => throw new IOException(), out _));
			Assert.Equal(6, editor.Applied.Count);
			Assert.Equal((HostRuleId.PvpEnabled, "true"), editor.Applied[2]);
			Assert.Equal((HostRuleId.PvpEnabled, "false"), editor.Applied[3]);
			Assert.Equal((HostRuleId.AllowSleepWhileRiding, "false"), editor.Applied[4]);
			Assert.Equal((HostRuleId.EnergyRecoveryRate, "1"), editor.Applied[5]);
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
