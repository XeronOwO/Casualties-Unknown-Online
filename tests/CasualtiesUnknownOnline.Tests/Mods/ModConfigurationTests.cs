using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Mods;

public sealed class ModConfigurationTests
{
	private static string Root() => Path.Combine(TestScratch.Root, "settings-" + Guid.NewGuid().ToString("N"));
	private static ModConfigurationStore Store(string root) => new(root, NullLogger<ModConfigurationStore>.Instance);
	private static ModManifest Mod(string id = "demo", NetworkMode mode = NetworkMode.Synchronized) => new(id, id, "1.0.0", mode, null);

	[Fact]
	public void KeybindsUseTheirOwnFileAndRequireANewPressAfterCaptureOrFocusLoss()
	{
		var root = Root();
		var store = Store(root);
		var mod = store.Open(Mod(), () => SessionRole.Guest);
		var other = store.Open(Mod("second"), () => SessionRole.None);
		var key = (ModKeybind)mod.Keybind("Talk", "V", () => "Talk");
		var second = other.Keybind("Talk", "V", () => "Speak");
		Assert.Throws<InvalidOperationException>(() => mod.Keybind("talk", "B", () => "Duplicate"));
		Assert.Throws<ArgumentException>(() => mod.Keybind("a", "123", () => "Invalid"));
		Assert.Empty(store.Rules);
		Assert.False(mod.Has(ModSettingScope.Local));
		key.Sample(true, false, true);
		Assert.False(key.Held);
		key.Sample(true, true, true);
		Assert.True(key.Pressed && key.Held);
		key.Sample(true, false, true);
		Assert.True(key.Held && !key.Pressed);
		key.Sample(false, false, true);
		key.Sample(true, false, true);
		Assert.False(key.Held);
		key.Sample(true, false, false);
		key.Sample(false, true, true);
		// A deferred key-down after leaving chat is still part of the blocked hold.
		key.Sample(true, true, true);
		Assert.False(key.Pressed || key.Held);
		key.Sample(true, false, false);
		key.Sample(true, true, true);
		Assert.True(key.Pressed && key.Held);
		key.Rebind("Mouse4");
		Assert.False(key.Held);
		Assert.Equal("V", second.KeyName);
		Assert.Equal("Mouse4", key.KeyName);
		store.Remove("demo");
		Assert.Single(store.Bindings);
		Assert.Equal("Mouse4", Store(root).Open(Mod(), () => SessionRole.None).Keybind("Talk", "V", () => "Talk").KeyName);
	}

	[Fact]
	public void ControlsDispatchToTheSameValidatedEntriesAndReopenWithStableKeys()
	{
		var root = Root();
		var store = Store(root);
		var adapter = store.Open(Mod(), () => SessionRole.None);
		IModConfiguration api = adapter;
		var enabled = api.Toggle("Active", false, () => "Active", () => "Preview this effect");
		var language = "A";
		var keys = new[] { "light", "dark" };
		var tone = api.Dropdown("Tone", "dark", keys, key => language + key, () => "Tone");
		var size = api.Slider("Size", 1, 0, 2, () => "Size");
		var name = api.Text("Name", "", 6, () => "Name");
		var count = api.Custom("Count", 2, value => value is >= 0 and <= 3,
			(ui, setting) => ui.Button("plus", "+", () => setting.TrySet(setting.Value + 1)), () => "Count");
		keys[0] = "changed";
		language = "B";
		var panels = adapter.Render(ModSettingScope.Local).ToArray();
		Assert.Equal(5, panels.Length);
		Assert.Equal("Preview this effect", panels[0].Rows.Single().Elements.Single().HoverText);
		Assert.Equal(["Blight", "Bdark"], panels[1].Rows.Single().Elements.Single().Options);
		Click(panels[0], OnlineUiIntentKind.ControlToggled, flag: true);
		Click(panels[1], OnlineUiIntentKind.ControlSelected, index: 0);
		Click(panels[2], OnlineUiIntentKind.ControlChanged, number: 1.75f);
		Click(panels[3], OnlineUiIntentKind.ControlEdited, text: "custom");
		Click(panels[4], OnlineUiIntentKind.ControlInvoked);
		Assert.True(enabled.Value);
		Assert.Equal("light", tone.Value);
		Assert.Equal(1.75f, size.Value);
		Assert.Equal("custom", name.Value);
		Assert.Equal(3, count.Value);
		Assert.False(size.TrySet(float.NaN));
		Assert.False(size.TrySet(3));
		Assert.False(tone.TrySet("changed"));
		Assert.False(name.TrySet("toolong"));
		Assert.False(name.TrySet("a\nb"));
		Assert.False(count.TrySet(-1));
		Assert.Empty(store.Snapshot());
		store.Remove("demo");
		Assert.False(enabled.TrySet(false));
		var reopened = Store(root).Open(Mod(), () => SessionRole.None);
		Assert.True(reopened.Toggle("Active", false, () => "Active").Value);
		Assert.Equal("light", reopened.Dropdown("Tone", "dark", ["dark", "light"], key => key, () => "Tone").Value);
		Assert.Equal(1.75f, reopened.Slider("Size", 1, 0, 2, () => "Size").Value);
		Assert.Equal("custom", reopened.Text("Name", "", 6, () => "Name").Value);
		Assert.Equal(3, reopened.Custom("Count", 0, x => x <= 3, (_, _) => { }, () => "Count").Value);
		Assert.Single(Directory.GetFiles(root, "*.cfg", SearchOption.AllDirectories));
	}

	private static void Click(ModUiLayoutBuilder view, OnlineUiIntentKind kind, string text = "", int index = -1,
		float number = 0, bool flag = false)
	{
		var pair = view.Actions.First();
		pair.Value(new OnlineUiIntent(kind, pair.Key, text, number, index, flag));
	}

	[Fact]
	public void SettingsPagesPublishOnlyTheirScopeAndGuestRulesHaveNoActions()
	{
		var root = Root();
		var store = Store(root);
		var role = SessionRole.Host;
		var mod = store.Open(Mod(), () => role);
		var local = mod.Toggle("Ready", false, () => "Local");
		var rule = mod.Toggle("Ready", false, () => "Shared", scope: ModSettingScope.Rule);
		var controls = new Dictionary<string, Action<OnlineUiIntent>>();
		var localRows = mod.Build(ModSettingScope.Local, controls);
		Assert.Equal("Local", Assert.Single(Assert.Single(localRows).Elements).Text);
		var toggle = Assert.Single(controls);
		toggle.Value(new OnlineUiIntent(OnlineUiIntentKind.ControlToggled, toggle.Key, Flag: true));
		Assert.True(local.Value);
		Assert.False(rule.Value);
		controls.Clear();
		var hostRows = mod.Build(ModSettingScope.Rule, controls);
		Assert.Equal("Shared", Assert.Single(Assert.Single(hostRows).Elements).Text);
		var stale = Assert.Single(controls);
		role = SessionRole.Guest;
		stale.Value(new OnlineUiIntent(OnlineUiIntentKind.ControlToggled, stale.Key, Flag: true));
		controls.Clear();
		var guestRows = mod.Build(ModSettingScope.Rule, controls);
		Assert.Contains("Shared", Assert.Single(Assert.Single(guestRows).Elements).Text);
		Assert.Empty(controls);
		role = SessionRole.Host;
		Assert.False(rule.Value);
	}

	[Fact]
	public void BoundPluginAndModShareOneEntryIncludingFileEdits()
	{
		var root = Root();
		Directory.CreateDirectory(root);
		var file = new ConfigFile(Path.Combine(root, "standalone.cfg"), false);
		var original = file.Bind("General", "Enabled", true);
		var mod = Store(root).Open(Mod(), () => SessionRole.None);
		((IModConfigurationFile<ConfigFile>)mod).UseFile(file);
		var handle = mod.Toggle("Enabled", true, () => "Enabled");
		Assert.True(handle.TrySet(false));
		Assert.False(original.Value);
		original.Value = true;
		Assert.True(handle.Value);
		Assert.Single(Directory.GetFiles(root, "*.cfg", SearchOption.AllDirectories));
		Assert.Throws<InvalidOperationException>(() => mod.UseFile(file));
	}

	[Fact]
	public void RejectsForbiddenKeysBrokenControlsAndInvalidValuesWithoutLosingOtherSettings()
	{
		var root = Root();
		var store = Store(root);
		var mod = store.Open(Mod("local", NetworkMode.ClientOnly), () => SessionRole.None);
		Assert.Throws<InvalidOperationException>(() => mod.Toggle("Private", true, () => "", scope: ModSettingScope.Rule));
		Assert.Throws<ArgumentException>(() => mod.Text("../escape", "", 4, () => ""));
		Assert.Throws<ArgumentException>(() => mod.Slider("Bad", 10, 0, 5, () => ""));
		Assert.Throws<ArgumentException>(() => mod.Dropdown("Bad", "a", ["a", "a"], key => key, () => ""));
		Assert.Throws<ArgumentException>(() => mod.Custom("Bad", 2m, _ => true, (_, _) => { }, () => ""));
		mod.Custom("Broken", 0, _ => true, (_, _) => throw new InvalidOperationException(), () => "Broken");
		var ok = mod.Toggle("Enabled", false, () => "Enabled");
		Assert.Throws<InvalidOperationException>(() => mod.Text("enabled", "", 3, () => ""));
		Assert.Single(mod.Render(ModSettingScope.Local));
		Assert.True(ok.TrySet(true));
		var other = store.Open(Mod("other"), () => SessionRole.Host);
		Assert.False(other.Toggle("Enabled", false, () => "Enabled").Value);
		Assert.Throws<ArgumentException>(() => store.Open(Mod("../escape"), () => SessionRole.None).Toggle("X", true, () => ""));
		Assert.Empty(store.Snapshot());
	}

	[Fact]
	public void InvalidDiskValueDoesNotEscapeValidationOrBreakReload()
	{
		var root = Root();
		Directory.CreateDirectory(root);
		var file = new ConfigFile(Path.Combine(root, "config.cfg"), false);
		var disk = file.Bind("General", "Size", 1f);
		disk.Value = 12f;
		var mod = Store(root).Open(Mod(), () => SessionRole.None);
		mod.UseFile(file);
		var size = mod.Slider("Size", 1, 0, 5, () => "Size");
		Assert.Equal(1f, size.Value);
		Assert.True(size.TrySet(3));
		disk.Value = -1;
		Assert.Equal(3f, size.Value);
		Assert.Equal(3f, disk.Value);
	}

	[Fact]
	public void HostChangesTravelEvenWhenBuiltInRulesRepeatAndNeverOverwriteGuestDefaults()
	{
		var clock = new FakeClock();
		var network = new FakeNetwork(clock: clock);
		var hosting = new FakeSteamService(1001) { LobbyOwner = 1001, LobbyMembers = [1001], IsActive = true };
		var joining = new FakeSteamService(2001) { LobbyOwner = 1001, LobbyMembers = [1001, 2001], IsActive = true };
		using (var host = TestNode.Create(1001, network, hosting, clock, pumpFirstFrame: true))
		using (var guest = TestNode.Create(2001, network, joining, clock, pumpFirstFrame: true))
		{
			var owner = Open(host);
			var client = Open(guest);
			var source = owner.Slider("Cost", 1, 0, 9, () => "Cost", scope: ModSettingScope.Rule);
			var received = client.Slider("Cost", 1, 0, 9, () => "Cost", scope: ModSettingScope.Rule);
			var personal = client.Toggle("Local", false, () => "Local");
			Assert.True(personal.TrySet(true));
			Assert.True(source.TrySet(4));
			hosting.FireLobbyCreated(9001);
			host.Update();
			hosting.LobbyMembers = [1001, 2001];
			joining.FireLobbyEntered(9001);
			new SimulationDriver(host.Clock, network, host, guest).TickUntil(
				() => host.Session.Members.Any(m => m.SteamId == 2001 && m.Handshaken)
					&& guest.Session.Members.Any(m => m.SteamId == 1001 && m.Handshaken), maxMs: 5000);
			var snapshot = host.Services.GetRequiredService<ModConfigurationStore>().Snapshot();
			Assert.Equal("4", Assert.Single(snapshot).Value);
			Assert.Equal(4, received.Value);
			Assert.False(received.CanEdit);
			Assert.False(received.TrySet(6));
			Assert.True(source.TrySet(7));
			host.Update();
			Assert.Equal(7, received.Value);
			Assert.True(personal.Value);
			Assert.Empty(guest.Services.GetRequiredService<ModConfigurationStore>().Mods.Single(m => m.Id == "test.data")
				.Render(ModSettingScope.Rule).Single().Actions);
			var invalid = HostRulesMsg.From(HostRuleSet.From(host.Services.GetRequiredService<IHostRules>()));
			invalid.ModRules = [new() { ModId = "test.data", Key = "Cost", Value = "-1" }];
			host.Services.GetRequiredService<PacketSender>().Send(2001, NetMsg.HostRules, invalid);
			Assert.Equal(7, received.Value);
			guest.Steam.FireLobbyLeft(9001);
			Assert.True(received.CanEdit);
			Assert.Equal(2f, received.Value);
		}

		static IModConfiguration Open(TestNode node)
		{
			var api = node.Services.GetRequiredService<ModService>().LoadedMods.OfType<TestDataMod>().Single().Context!.Configuration;
			var file = new ConfigFile(Path.Combine(TestScratch.Root, $"setting-{Guid.NewGuid():N}.cfg"), false);
			file.Bind("Rules", "Cost", 2f);
			((IModConfigurationFile<ConfigFile>)api).UseFile(file);
			return api;
		}
	}

	[Fact]
	public void MissingOptionalModIsHarmlessAndKnownRulesApplyAsOneSet()
	{
		var store = Store(Root());
		var mod = store.Open(Mod(), () => SessionRole.Guest);
		var toggle = mod.Toggle("A", false, () => "A", scope: ModSettingScope.Rule);
		var value = mod.Slider("B", 0, 0, 3, () => "B", scope: ModSettingScope.Rule);
		ModRuleValueMsg first = new() { ModId = "demo", Key = "A", Value = "true" };
		ModRuleValueMsg second = new() { ModId = "demo", Key = "B", Value = "2" };
		Assert.True(store.Apply([first, second, new() { ModId = "absent", Key = "custom", Value = "0" }]));
		Assert.True(toggle.Value);
		Assert.Equal(2, value.Value);
		first.Value = "false";
		second.Value = "NaN";
		Assert.False(store.Apply([first, second]));
		Assert.True(toggle.Value);
		Assert.Equal(2, value.Value);
		Assert.True(store.Apply([]));
		Assert.False(toggle.Value);
		Assert.Equal(0, value.Value);
		Assert.NotNull(new HostRulesMsg { ModRules = [first, first] }.Malformed());
		Assert.NotNull(new HostRulesMsg { ModRules = [new() { ModId = "demo", Key = "A", Value = new string('x', 513) }] }.Malformed());
	}
}
