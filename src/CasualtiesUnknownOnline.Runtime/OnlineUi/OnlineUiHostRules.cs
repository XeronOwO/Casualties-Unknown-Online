using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;

namespace CasualtiesUnknownOnline.Runtime.OnlineUi;

/// <summary>Admin groups only affect display order. The census still owns membership and command order.</summary>
public static class OnlineUiHostRules
{
	public sealed record Group(string Name, IReadOnlyList<HostRuleCensus.Row> Rows)
	{
		public int ChangedCount(HostRuleSet current)
		{
			var count = 0;
			for (var index = 0; index < Rows.Count; index++)
			{
				if (IsChanged(current, Rows[index]))
				{
					count++;
				}
			}

			return count;
		}
	}

	// A fresh configuration, not this user's previous lobby or the fallback for malformed config text.
	public static HostRuleSet Defaults { get; } = HostRuleSet.FromOptions(new HostRulesOptions(), new RespawnOptions());

	private static readonly IReadOnlyList<Group> HostGroups = GroupRows(HostRuleCensus.Rows);
	private static readonly IReadOnlyList<Group> MemberGroups = GroupRows(HostRuleCensus.MemberRows);

	public static IReadOnlyList<Group> Groups(bool isHost) => isHost ? HostGroups : MemberGroups;

	/// <summary>Admin and command hints share labels. The editor always keeps the original token.</summary>
	public static string ValueLabel(ILocalizationService language, HostRuleCensus.Row row, string value) => (row.Kind, value) switch
	{
		(HostRuleKind.Boolean, "true") => language.T("admin.rule_enabled"),
		(HostRuleKind.Boolean, "false") => language.T("admin.rule_disabled"),
		(HostRuleKind.Access, "allow") => language.T("admin.access_allow"),
		(HostRuleKind.Access, "unconscious_or_dead") => language.T("admin.access_unconscious_or_dead"),
		(HostRuleKind.Access, "deny") => language.T("admin.access_deny"),
		(HostRuleKind.Parity, "allow") => language.T("admin.parity_allow"),
		(HostRuleKind.Parity, "warn") => language.T("admin.parity_warn"),
		(HostRuleKind.Parity, "require") => language.T("admin.parity_require"),
		(HostRuleKind.ManualWorldSpeed, "disabled") => language.T("admin.rule_disabled"),
		(HostRuleKind.ManualWorldSpeed, "host_only") => language.T("admin.speed_host_only"),
		(HostRuleKind.ManualWorldSpeed, "anyone") => language.T("admin.speed_anyone"),
		(HostRuleKind.SleepAcceleration, "unconscious") => language.T("admin.speed_unconscious"),
		(HostRuleKind.SleepAcceleration, "sleeping") => language.T("admin.speed_sleeping"),
		(HostRuleKind.SleepAcceleration, "never") => language.T("admin.speed_never"),
		_ => value,
	};

	internal static IReadOnlyList<Group> GroupRows(IEnumerable<HostRuleCensus.Row> rows) =>
		[.. rows.GroupBy(row => Category(row.Id)).OrderBy(group => group.Key.Order)
			.Select(group => new Group(group.Key.Name, [.. group]))];

	private static (int Order, string Name) Category(HostRuleId id) => id switch
	{
		HostRuleId.AllowLateJoin or HostRuleId.AllowMemberCheatVerbs or HostRuleId.NativeBindingParity => (0, "access"),
		HostRuleId.RemoteBackpackAccess or HostRuleId.PiggybackWeightMultiplier
			or HostRuleId.PvpEnabled or HostRuleId.AllowPush or HostRuleId.AllowAlwaysCarry
			or HostRuleId.EnergyRecoveryRate or HostRuleId.AllowVoluntaryWake or HostRuleId.AllowSleepWhileRiding
			or HostRuleId.ShareBlueprintUnlocks => (1, "players"),
		HostRuleId.AllowSpectating or HostRuleId.AllowSpectatorFreeCamera or HostRuleId.SpectatorMirrorEffects => (2, "spectator"),
		HostRuleId.WidenRunSettings or HostRuleId.RadiationLineStopsAboveTheFloor
			or HostRuleId.LayerCompleteLivingShare or HostRuleId.ManualWorldSpeedPermission or HostRuleId.SleepAcceleration => (3, "world"),
		HostRuleId.SaveInventory or HostRuleId.ReviveFromTrader or HostRuleId.ReviveOnNextLevel or HostRuleId.Permadeath => (4, "respawn"),
		_ => throw new ArgumentOutOfRangeException(nameof(id), id, "host rule has no Admin group"),
	};

	// Compare actual values, not the two-place text shown beside a slider.
	public static bool IsChanged(HostRuleSet current, HostRuleCensus.Row row) => row.Kind switch
	{
		HostRuleKind.Boolean => current.Boolean(row.Id) != Defaults.Boolean(row.Id),
		HostRuleKind.Number => !current.Number(row.Id).Equals(Defaults.Number(row.Id)),
		HostRuleKind.Parity => current.Parity(row.Id) != Defaults.Parity(row.Id),
		HostRuleKind.Access => current.Access(row.Id) != Defaults.Access(row.Id),
		HostRuleKind.ManualWorldSpeed => current.ManualWorldSpeedPermission != Defaults.ManualWorldSpeedPermission,
		HostRuleKind.SleepAcceleration => current.SleepAcceleration != Defaults.SleepAcceleration,
		_ => throw new ArgumentOutOfRangeException(nameof(row), row.Kind, "host rule has no value shape"),
	};
	/// <summary>Keep the usual two places unless rounding would hide the difference from the default.</summary>
	public static string NumberText(HostRuleCensus.Row row, float value)
	{
		var baseline = Defaults.Number(row.Id);
		var text = value.ToString("F2", CultureInfo.InvariantCulture);
		return !value.Equals(baseline) && text == baseline.ToString("F2", CultureInfo.InvariantCulture)
			? HostRuleValueText.FormatNumber(value)
			: text;
	}

	/// <summary>Recheck the role when the queued action arrives. A reset writes only the chosen entry.</summary>
	public static bool TryReset(IHostRulesEditor? editor, bool isHost, HostRuleSet current, HostRuleCensus.Row row) =>
		isHost && editor is not null && IsChanged(current, row)
		&& editor.TrySet(row.Id, HostRuleValueText.Describe(Defaults, row), out _);
}
