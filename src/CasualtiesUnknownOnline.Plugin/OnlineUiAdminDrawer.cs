using System;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using UnityEngine;

namespace CasualtiesUnknownOnline;

/// <summary>One grouped view of the rules in force, editable only by the active host.</summary>
internal static class OnlineUiAdminDrawer
{
	internal static void Build(OnlineUiContext ctx, OnlineUiPageBuilder page)
	{
		var isHost = IsHost(ctx);
		if (CanEdit(ctx) && ctx.Profiles is not null)
		{
			if (ctx.State.Templates is { } templates)
			{
				templates.Build(ctx, page);
				return;
			}

			page.Section(ctx.T("admin.host_rules"),
				page.ButtonElement("admin.templates", ctx.T("admin.templates"), () => OnlineUiRuleTemplates.Open(ctx), 182f, hoverText: ctx.T("admin.templates_help")));
		}

		BuildRules(ctx, page, isHost);
		BuildMembers(ctx, page);

		page.Section(ctx.T("admin.ban_list"));
		var bans = ctx.HostBan.BannedSteamIds;
		if (bans.Count == 0)
		{
			page.Muted(ctx.T("admin.no_bans"));
		}

		foreach (var steamId in bans)
		{
			var entry = $"{ctx.DisplayName(steamId)} [{steamId:X}]";
			if (!isHost)
			{
				page.Label(entry);
				continue;
			}

			page.Row(
				page.LabelElement(entry),
				page.ButtonElement($"admin.unban.{steamId:X}", ctx.T("admin.unban"), () => ctx.UnbanMember?.Invoke(steamId), width: 70f));
		}
	}

	private static void BuildMembers(OnlineUiContext ctx, OnlineUiPageBuilder page)
	{
		page.Section(ctx.T("admin.members"));
		var rows = OnlineUiMemberListDrawer.BuildRows(ctx);
		if (rows.Count == 0)
		{
			page.Muted(ctx.T("member.no_members"));
			return;
		}

		if (IsHost(ctx))
		{
			page.Muted(ctx.T("admin.cheat.auto_hint"));
		}

		foreach (var row in rows)
		{
			page.Label(OnlineUiMemberListDrawer.Identity(ctx, row));
			page.Muted(OnlineUiMemberListDrawer.RosterStatus(ctx, row));
			if (IsHost(ctx))
			{
				if (!row.IsLocal && row.Handshaken)
				{
					page.Muted(OnlineUiMemberListDrawer.CheatStatus(ctx, row));
				}
			}
			else if (row.IsLocal && ctx.Session.Role == SessionRole.Guest && ctx.Session.SessionActive)
			{
				page.Muted(OnlineUiMemberListDrawer.LocalCheatStatus(ctx, row.SteamId));
			}

			var actions = OnlineUiMemberListDrawer.AdminActions(ctx, row);
			if (actions.Count > 0)
			{
				page.Row(actions.Select(action => page.ButtonElement(action.Id, action.Label, action.Invoke, action.Width, hoverText: action.HoverText)).ToArray());
			}
		}
	}

	internal static bool CanEdit(OnlineUiContext ctx) => IsHost(ctx) && ctx.RulesEditor is not null;

	private static bool IsHost(OnlineUiContext ctx) => ctx.Session.Role == SessionRole.Host && ctx.Session.SessionActive;

	private static void BuildRules(OnlineUiContext ctx, OnlineUiPageBuilder page, bool isHost)
	{
		// Before the first announcement HostRules.Current falls back to local config. Don't count
		// those settings as changes made by someone else's host.
		var snapshot = ctx.Session.Role == SessionRole.Guest ? ctx.AnnouncedRules.Current : ctx.HostRules.Current;
		if (snapshot is not { } current)
		{
			page.Section(ctx.T("admin.host_rules"));
			page.Muted(ctx.T("admin.waiting"));
			return;
		}

		var editor = isHost ? ctx.RulesEditor : null;
		if (editor is null)
		{
			page.Muted(ctx.T("admin.host_only"));
		}

		foreach (var group in OnlineUiHostRules.Groups(isHost))
		{
			var name = ctx.T($"admin.group.{group.Name}");
			page.Section(ctx.F("admin.group_count", name, group.ChangedCount(current), group.Rows.Count));
			foreach (var row in group.Rows)
			{
				var label = ctx.T(row.LabelKey);
				var changed = OnlineUiHostRules.IsChanged(current, row);
				if (editor is null)
				{
					var value = ReadOnlyValue(ctx, current, row);
					if (changed)
					{
						value = ctx.F("admin.with_default", value, ReadOnlyValue(ctx, OnlineUiHostRules.Defaults, row));
					}

					page.Row(
						page.LabelElement(label, OnlineUiTextStyle.Setting) with { HoverText = RuleHelp(ctx, row.Id) },
						page.LabelElement(value, alignment: OnlineUiTextAlignment.Trailing) with { HoverText = RuleHelp(ctx, row.Id) });
					continue;
				}

				void Reset()
				{
					if (!OnlineUiHostRules.TryReset(ctx.RulesEditor, IsHost(ctx), ctx.HostRules.Current, row))
					{
						ctx.Notify?.Invoke(ctx.F("admin.rule_refused", label));
					}
				}

				OnlineUiElementModel? reset = changed
					? page.ButtonElement($"{row.LabelKey}.reset", ctx.T("admin.reset"), Reset, width: 122f)
					: null;
				BuildEditableRule(ctx, page, current, row, label, reset);
			}
		}
	}

	private static string? RuleHelp(OnlineUiContext ctx, HostRuleId id) => id switch
	{
		HostRuleId.AllowMemberCheatVerbs => ctx.T("admin.cheat.switch_help"),
		HostRuleId.AllowLateJoin => ctx.T("admin.join_help"),
		HostRuleId.WidenRunSettings => ctx.T("admin.widen_help"),
		HostRuleId.PiggybackWeightMultiplier => ctx.T("admin.weight_help"),
		HostRuleId.RemoteBackpackAccess => ctx.T("admin.pack_help"),
		HostRuleId.SaveInventory => ctx.T("admin.keep_help"),
		HostRuleId.ReviveFromTrader => ctx.T("admin.trader_help"),
		HostRuleId.ReviveOnNextLevel => ctx.T("admin.next_help"),
		HostRuleId.Permadeath => ctx.T("admin.death_help"),
		HostRuleId.LayerCompleteLivingShare => ctx.T("admin.share_help"),
		HostRuleId.AllowAlwaysCarry => ctx.T("admin.carry_help"),
		HostRuleId.ManualWorldSpeedPermission => ctx.T("admin.speed_help"),
		HostRuleId.AllowVoluntaryWake => ctx.T("admin.wake_help"),
		HostRuleId.AllowSleepWhileRiding => ctx.T("admin.ride_help"),
		HostRuleId.ShareBlueprintUnlocks => ctx.T("admin.blueprints_help"),
		HostRuleId.NativeBindingParity => ctx.T("admin.parity_help"),
		HostRuleId.EnergyRecoveryRate => ctx.T("admin.recovery_help"),
		HostRuleId.AllowSpectating => ctx.T("admin.watch_help"),
		HostRuleId.AllowSpectatorFreeCamera => ctx.T("admin.camera_help"),
		HostRuleId.SpectatorMirrorEffects => ctx.T("admin.effects_help"),
		_ => null,
	};

	private static void BuildEditableRule(
		OnlineUiContext ctx,
		OnlineUiPageBuilder page,
		HostRuleSet current,
		HostRuleCensus.Row row,
		string label,
		OnlineUiElementModel? reset)
	{
		void Write(string value)
		{
			if (IsHost(ctx) && ctx.RulesEditor is { } editor && !editor.TrySet(row.Id, value, out _))
			{
				ctx.Notify?.Invoke(ctx.F("admin.rule_refused", label));
			}
		}

		var key = row.LabelKey;
		switch (row.Kind)
		{
			case HostRuleKind.Boolean:
				page.Toggle(key, label, current.Boolean(row.Id), value => Write(value ? "true" : "false"), reset, RuleHelp(ctx, row.Id));
				break;
			case HostRuleKind.Number:
				var range = row.Range ?? throw new InvalidOperationException($"No value range for {row.Name}");
				page.NumberRule(key, label, current.Number(row.Id), range.Minimum, range.Maximum,
					value => Write(HostRuleValueText.FormatNumber(value)), format: value => OnlineUiHostRules.NumberText(row, value), action: reset, hoverText: RuleHelp(ctx, row.Id));
				break;
			case HostRuleKind.Parity:
			case HostRuleKind.Access:
			case HostRuleKind.ManualWorldSpeed:
				var choices = HostRuleValueText.Choices(row);
				var labels = choices.Select(value => OnlineUiHostRules.ValueLabel(ctx.Localization, row, value)).ToArray();
				var selected = HostRuleValueText.Describe(current, row);
				page.Dropdown(key, label, labels, choices.TakeWhile(value => value != selected).Count(),
					index =>
					{
						if (index >= 0 && index < choices.Count)
						{
							Write(choices[index]);
						}
					}, width: 270f, action: reset, hoverText: RuleHelp(ctx, row.Id));
				break;
			default:
				throw new ArgumentOutOfRangeException(nameof(row), row.Kind, "Unknown host rule kind");
		}
	}

	private static string ReadOnlyValue(OnlineUiContext ctx, HostRuleSet set, HostRuleCensus.Row row)
	{
		if (row.Kind == HostRuleKind.Number)
		{
			return OnlineUiHostRules.NumberText(row, set.Number(row.Id));
		}

		var text = OnlineUiHostRules.ValueLabel(ctx.Localization, row, HostRuleValueText.Describe(set, row));
		if (row.Kind != HostRuleKind.Boolean)
		{
			return text;
		}

		var color = set.Boolean(row.Id) ? OnlineUiTheme.Positive : OnlineUiTheme.Muted;
		return $"<color=#{ColorUtility.ToHtmlStringRGBA(color)}>{text}</color>";
	}
}
