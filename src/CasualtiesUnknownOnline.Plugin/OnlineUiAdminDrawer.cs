using System;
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
		BuildRules(ctx, page, isHost);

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

					page.Row(page.LabelElement(label, OnlineUiTextStyle.Setting), page.LabelElement(value));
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
				page.Toggle(key, label, current.Boolean(row.Id), value => Write(value ? "true" : "false"), reset);
				break;
			case HostRuleKind.Number:
				var range = row.Range ?? throw new InvalidOperationException($"No value range for {row.Name}");
				page.NumberRule(key, label, current.Number(row.Id), range.Minimum, range.Maximum,
					value => Write(HostRuleValueText.FormatNumber(value)), format: value => OnlineUiHostRules.NumberText(row, value), action: reset);
				break;
			case HostRuleKind.Parity:
			case HostRuleKind.Access:
				var choices = HostRuleValueText.Choices(row);
				var parity = row.Kind == HostRuleKind.Parity;
				page.Dropdown(key, label, parity ? ParityLabels(ctx) : AccessLabels(ctx),
					parity ? (int)current.Parity(row.Id) : (int)current.Access(row.Id),
					index =>
					{
						if (index >= 0 && index < choices.Count)
						{
							Write(choices[index]);
						}
					}, width: 270f, action: reset);
				break;
			default:
				throw new ArgumentOutOfRangeException(nameof(row), row.Kind, "Unknown host rule kind");
		}
	}

	private static string ReadOnlyValue(OnlineUiContext ctx, HostRuleSet set, HostRuleCensus.Row row) => row.Kind switch
	{
		HostRuleKind.Number => OnlineUiHostRules.NumberText(row, set.Number(row.Id)),
		HostRuleKind.Parity => ParityLabels(ctx)[(int)set.Parity(row.Id)],
		HostRuleKind.Access => AccessLabels(ctx)[(int)set.Access(row.Id)],
		_ => TwoTone(ctx, set.Boolean(row.Id)),
	};

	private static string TwoTone(OnlineUiContext ctx, bool value)
	{
		var text = ctx.T(value ? "admin.rule_enabled" : "admin.rule_disabled");
		var color = value ? OnlineUiTheme.Positive : OnlineUiTheme.Muted;
		return $"<color=#{ColorUtility.ToHtmlStringRGBA(color)}>{text}</color>";
	}

	private static string[] ParityLabels(OnlineUiContext ctx) =>
		[ctx.T("admin.parity_allow"), ctx.T("admin.parity_warn"), ctx.T("admin.parity_require")];

	private static string[] AccessLabels(OnlineUiContext ctx) =>
		[ctx.T("admin.access_allow"), ctx.T("admin.access_unconscious_or_dead"), ctx.T("admin.access_deny")];
}
