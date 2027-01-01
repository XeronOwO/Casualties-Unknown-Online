using System;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using CasualtiesUnknownOnline.Tests.Session;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.OnlineUi;

public sealed class OnlineUiHostRulesTests
{
	[Theory]
	[InlineData("en", "grant", "join", "session")]
	[InlineData("zh", "授权", "加入", "本局")]
	public void GrantControlsExplainAccessAndTimingInTheReadersLanguage(string locale, string grant, string join, string session)
	{
		var monitor = new MutableOptionsMonitor<LocalizationOptions>(new LocalizationOptions { Language = locale });
		var language = new LocalizationService(monitor);
		var gate = language.T("admin.cheat.switch_help");
		var now = language.T("admin.cheat.grant_help");
		var revoke = language.T("admin.cheat.revoke_help");
		var later = language.T("admin.cheat.whitelist_help");
		var forget = language.T("admin.cheat.unwhitelist_help");
		Assert.Contains(grant, gate, StringComparison.OrdinalIgnoreCase);
		Assert.Contains(grant, now, StringComparison.OrdinalIgnoreCase);
		Assert.Contains(session, now, StringComparison.OrdinalIgnoreCase);
		Assert.Contains(join, later, StringComparison.OrdinalIgnoreCase);
		Assert.Contains(session, revoke, StringComparison.OrdinalIgnoreCase);
		Assert.Contains(session, forget, StringComparison.OrdinalIgnoreCase);
		Assert.DoesNotContain("admin.cheat.", gate + now + later + revoke + forget);
	}

	[Fact]
	public void LabelsFollowTheReaderAndPreserveNumbersAndUnrecognisedTokens()
	{
		var monitor = new MutableOptionsMonitor<LocalizationOptions>(new LocalizationOptions { Language = "zh" });
		var language = new LocalizationService(monitor);
		foreach (var row in HostRuleCensus.Rows)
		{
			var choices = HostRuleValueText.Choices(row);
			var labels = choices.Select(value => OnlineUiHostRules.ValueLabel(language, row, value)).ToArray();
			Assert.Equal(choices.Count, labels.Distinct().Count());
			Assert.All(labels, label => Assert.Contains(label, LocalizationCatalog.Chinese.Values));
		}

		var access = HostRuleCensus.Of(HostRuleId.RemoteBackpackAccess);
		var parity = HostRuleCensus.Of(HostRuleId.NativeBindingParity);
		var scale = HostRuleCensus.Of(HostRuleId.PiggybackWeightMultiplier);
		Assert.Equal("0.8001", OnlineUiHostRules.ValueLabel(language, scale, "0.8001"));
		Assert.Equal("warn", OnlineUiHostRules.ValueLabel(language, access, "warn"));
		Assert.Equal("允许加入并记录", OnlineUiHostRules.ValueLabel(language, parity, "warn"));
		Assert.Equal("仅昏迷或死亡", OnlineUiHostRules.ValueLabel(language, access, "unconscious_or_dead"));
		monitor.Set(new LocalizationOptions { Language = "en" });
		Assert.Equal("Unconscious or dead only", OnlineUiHostRules.ValueLabel(language, access, "unconscious_or_dead"));
		Assert.Equal("Allow and log", OnlineUiHostRules.ValueLabel(language, parity, "warn"));
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void BothViewsGroupExactlyTheirOwnCensusOnce(bool isHost)
	{
		var expected = isHost ? HostRuleCensus.Rows : HostRuleCensus.MemberRows;
		var groups = OnlineUiHostRules.Groups(isHost);
		Assert.Equal(["access", "players", "spectator", "world", "respawn"], groups.Select(group => group.Name));
		Assert.Equal(expected.OrderBy(row => row.Id), groups.SelectMany(group => group.Rows).OrderBy(row => row.Id));
		foreach (var group in groups)
		{
			Assert.NotEmpty(group.Rows);
			Assert.Equal(0, group.ChangedCount(HostRuleSet.FromOptions(new HostRulesOptions(), new RespawnOptions())));
			Assert.True(LocalizationCatalog.English.ContainsKey($"admin.group.{group.Name}"));
			Assert.True(LocalizationCatalog.Chinese.ContainsKey($"admin.group.{group.Name}"));
		}
	}

	[Fact]
	public void CountsCompareActualValuesAndOnlyRowsVisibleToTheReader()
	{
		var current = OnlineUiHostRules.Defaults with
		{
			NativeBindingParity = NativeBindingParity.Require,
			RemoteBackpackAccess = RemoteBackpackAccess.Deny,
			PiggybackWeightMultiplier = 0.8001f,
			LayerCompleteLivingShare = 0.5f,
			SaveInventory = false,
		};
		var groups = OnlineUiHostRules.Groups(isHost: true);
		Assert.Equal([1, 2, 0, 1, 1], groups.Select(group => group.ChangedCount(current)));
		var weight = HostRuleCensus.Of(HostRuleId.PiggybackWeightMultiplier);
		Assert.Equal("0.8001", OnlineUiHostRules.NumberText(weight, current.PiggybackWeightMultiplier));
		Assert.Equal("0.80", OnlineUiHostRules.NumberText(weight, OnlineUiHostRules.Defaults.PiggybackWeightMultiplier));
		var visible = OnlineUiHostRules.GroupRows([HostRuleCensus.Of(HostRuleId.RemoteBackpackAccess)]);
		Assert.Equal(1, Assert.Single(visible).ChangedCount(current));
	}

	[Theory]
	[InlineData(HostRuleId.RemoteBackpackAccess, "allow")]
	[InlineData(HostRuleId.NativeBindingParity, "warn")]
	[InlineData(HostRuleId.PiggybackWeightMultiplier, "0.8")]
	[InlineData(HostRuleId.LayerCompleteLivingShare, "1")]
	[InlineData(HostRuleId.SaveInventory, "true")]
	[InlineData(HostRuleId.Permadeath, "false")]
	[InlineData(HostRuleId.ManualWorldSpeedPermission, "disabled")]
	[InlineData(HostRuleId.SleepAcceleration, "unconscious")]
	[InlineData(HostRuleId.EnergyRecoveryRate, "1")]
	[InlineData(HostRuleId.AllowVoluntaryWake, "false")]
	[InlineData(HostRuleId.AllowSleepWhileRiding, "false")]
	[InlineData(HostRuleId.AllowSpectating, "true")]
	[InlineData(HostRuleId.AllowSpectatorFreeCamera, "false")]
	[InlineData(HostRuleId.SpectatorMirrorEffects, "true")]
	public void ResetWritesOnlyTheChosenCanonicalDefault(HostRuleId id, string expected)
	{
		var current = OnlineUiHostRules.Defaults with
		{
			RemoteBackpackAccess = RemoteBackpackAccess.Deny,
			NativeBindingParity = NativeBindingParity.Allow,
			PiggybackWeightMultiplier = 2f,
			LayerCompleteLivingShare = 0f,
			SaveInventory = false,
			Permadeath = true,
			ManualWorldSpeedPermission = ManualWorldSpeedAccess.Anyone,
			SleepAcceleration = SleepAccelerationMode.Never,
			EnergyRecoveryRate = 3.5f,
			AllowVoluntaryWake = true,
			AllowSleepWhileRiding = true,
			AllowSpectating = false,
			AllowSpectatorFreeCamera = true,
			SpectatorMirrorEffects = false,
		};
		var editor = new CommandConsoleTestSession.StubHostRulesEditor();
		var row = HostRuleCensus.Of(id);
		Assert.False(OnlineUiHostRules.TryReset(editor, false, current, row));
		Assert.False(OnlineUiHostRules.TryReset(editor, true, OnlineUiHostRules.Defaults, row));
		Assert.False(OnlineUiHostRules.TryReset(null, true, current, row));
		Assert.Empty(editor.Applied);
		Assert.True(OnlineUiHostRules.TryReset(editor, true, current, row));
		Assert.Equal((id, expected), Assert.Single(editor.Applied));
		Assert.True(HostRuleValueText.TryParse(row, expected, out var canonical, out _));
		Assert.Equal(expected, canonical);
	}

	[Fact]
	public void ResetUpdatesTheAnnouncedCountOnlyAfterTheEditorAccepts()
	{
		var rules = new MutableOptionsMonitor<HostRulesOptions>(new HostRulesOptions { AllowLateJoin = false });
		var respawn = new MutableOptionsMonitor<RespawnOptions>(new RespawnOptions { Permadeath = true });
		var editor = new CommandConsoleTestSession.StubHostRulesEditor(rules, respawn) { Refusal = "read-only" };
		var (host, guest) = CommandConsoleTestSession.CreateSession(services =>
		{
			services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<HostRulesOptions>>(rules));
			services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<RespawnOptions>>(respawn));
		});
		using var hostNode = host;
		using var guestNode = guest;
		var announced = guest.Services.GetRequiredService<AnnouncedHostRules>();
		var current = HostRuleSet.From(host.Services.GetRequiredService<IHostRules>());
		var group = OnlineUiHostRules.Groups(isHost: false).Single(g => g.Name == "respawn");
		var row = HostRuleCensus.Of(HostRuleId.Permadeath);
		Assert.Equal(current, announced.Current);
		Assert.False(OnlineUiHostRules.TryReset(editor, true, current, row));
		host.Update();
		Assert.Equal(1, group.ChangedCount(announced.Current!.Value));
		editor.Refusal = null;
		Assert.True(OnlineUiHostRules.TryReset(editor, true, current, row));
		host.Update();
		Assert.Equal(current with { Permadeath = false }, announced.Current);
		Assert.Equal(0, group.ChangedCount(announced.Current!.Value));
	}

	[Fact]
	public void ResetVisibilityKeepsThePairedControlsAtTheirOriginalSlotsAndOnTheirOwnLine()
	{
		var paired = OnlineUiElementModel.Paired("Weight",
			OnlineUiElementModel.Slider("weight", "", 0.8f, 0f, 3f, "0.80"),
			OnlineUiElementModel.NumberField("weight.field", "0.80", 0.8f, 0f, 3f));
		var original = paired.WithSettingAction(null);
		var changed = paired.WithSettingAction(OnlineUiElementModel.Button("weight.reset", "Reset", 122f));
		Assert.Equal(OnlineUiElementKind.Label, original.Elements[1].Kind);
		Assert.Empty(original.Elements[1].Id);
		Assert.Equal("weight.reset", changed.Elements[1].Id);
		Assert.Equal(original.Elements.Skip(2), changed.Elements.Skip(2));
		Assert.Equal("weight", changed.Elements[2].Id);
		Assert.Equal("weight.field", changed.Elements[3].Id);
		var breaks = changed.Elements.Select(element => element.NewLine).ToArray();
		var lines = OnlineUiRowLayout.LineOf([0f, 122f, 120f, 120f], breaks, 974f, 8f);
		Assert.Equal([0, 0, 1, 1], lines);
		Assert.Equal([-1, -1, 2, 2], OnlineUiRowLayout.LineOwners(breaks, lines));
		var member = OnlineUiRowModel.Of(OnlineUiElementModel.Label("Weight", OnlineUiTextStyle.Setting), OnlineUiElementModel.Label("0.80"));
		Assert.Null(OnlineUiWindowLayout.RowShade(member));
		Assert.Equal(OnlineUiWindowLayout.RowShade(member), OnlineUiWindowLayout.RowShade(changed));
	}

	[Fact]
	public void ResetActionKeepsAnOrdinarySettingControlAtTheTrailingEdge()
	{
		var dropdown = OnlineUiElementModel.Dropdown("speed", "Manual world speed", ["Disabled", "Host", "Anyone"], 0);
		var unchanged = OnlineUiRowModel.Of(dropdown).WithSettingAction(null);
		var changed = OnlineUiRowModel.Of(dropdown).WithSettingAction(OnlineUiElementModel.Button("speed.reset", "Reset", 122f));

		Assert.False(unchanged.HasSettingAction);
		Assert.Equal([dropdown], unchanged.Elements);
		Assert.True(changed.HasSettingAction);
		Assert.Equal([dropdown, OnlineUiElementModel.Button("speed.reset", "Reset", 122f)], changed.Elements);
	}
}
