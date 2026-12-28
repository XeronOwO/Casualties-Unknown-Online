using System.Linq;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using Result = CasualtiesUnknownOnline.Runtime.Configuration.ConfigurationProfileStore.Result;

namespace CasualtiesUnknownOnline;

/// <summary>One visit to the host's rule templates. Directory access happens only on user actions.</summary>
internal sealed class OnlineUiRuleTemplates(ConfigurationProfileStore store)
{
	private enum View { List, Preview, Replace, Delete }

	private View _view;
	private string[] _names = [];
	private string _draft = "";
	private string _selected = "";
	private ConfigurationProfilePreview _preview = new();
	private Result _message;
	private bool _error;

	internal static void Open(OnlineUiContext ctx)
	{
		if (OnlineUiAdminDrawer.CanEdit(ctx) && ctx.Profiles is { } store)
		{
			var panel = new OnlineUiRuleTemplates(store);
			ctx.State.Templates = panel;
			panel.List();
		}
	}

	internal void Build(OnlineUiContext ctx, OnlineUiPageBuilder page)
	{
		if (_view == View.List)
		{
			page.Section(ctx.T("admin.templates_title"),
				page.ButtonElement("admin.template_back", ctx.T("admin.template_back"), () => ctx.State.Templates = null, 174f));
			page.Muted(ctx.T("admin.template_scope"));
			page.Row(page.LabelElement(ctx.T("admin.template_name")),
				page.TextFieldElement("admin.template_name", "", _draft, ConfigurationProfileStore.NameLimit, text => _draft = text, 232f),
				page.ButtonElement("admin.template_save", ctx.T("admin.template_save"), () => Save(ctx), 170f));
			if (_message != Result.None)
			{
				page.Status(Message(ctx), _error ? OnlineUiTheme.Error : OnlineUiTheme.Positive);
			}

			if (_names.Length == 0 && !_error)
			{
				page.Muted(ctx.T("admin.templates_empty"));
			}

			for (var index = 0; index < _names.Length; index++)
			{
				var name = _names[index];
				page.Row(page.LabelElement(name),
					page.ButtonElement($"admin.template_review.{index}", ctx.T("admin.template_review"), () => Review(ctx, name), 106f, hoverText: ctx.T("admin.review_help")),
					page.ButtonElement($"admin.template_update.{index}", ctx.T("admin.template_update"), () => Select(ctx, name, View.Replace), 104f, hoverText: ctx.T("admin.replace_help")),
					page.ButtonElement($"admin.template_delete.{index}", ctx.T("admin.template_delete"), () => Select(ctx, name, View.Delete), 94f));
			}

			return;
		}

		page.Section(_selected, page.ButtonElement("admin.template_cancel", ctx.T("admin.template_cancel"), () => List(), 114f));
		if (_view == View.Preview)
		{
			BuildPreview(ctx, page);
			return;
		}

		var remove = _view == View.Delete;
		page.Label(ctx.T(remove ? "admin.template_delete_question" : "admin.template_update_question"));
		page.Button("admin.template_confirm", ctx.T(remove ? "admin.template_delete" : "admin.template_update"), () =>
		{
			if (!Active(ctx))
			{
				return;
			}

			Result error;
			var ok = remove
				? store.TryDelete(_selected, out error)
				: store.TrySave(_selected, ctx.HostRules.Current, true, out error);
			if (ok && !remove)
			{
				_draft = "";
			}

			List(ok ? remove ? Result.Deleted : Result.Saved : error, !ok);
		});
	}

	private void BuildPreview(OnlineUiContext ctx, OnlineUiPageBuilder page)
	{
		var current = ctx.HostRules.Current;
		var changes = HostRuleCensus.Rows.Where(row => HostRuleValueText.Describe(current, row) != _preview[row.Id]).ToArray();
		var modChanges = _preview.ModChanges.ToArray();
		var count = changes.Length + modChanges.Length;
		if (count == 0)
		{
			page.Muted(ctx.T("admin.template_same"));
			return;
		}

		page.Row(page.LabelElement(ctx.F("admin.template_changes", count)),
			page.ButtonElement("admin.template_apply", ctx.T("admin.template_apply"), () =>
			{
				if (!Active(ctx) || ctx.RulesEditor is not { } editor)
				{
					return;
				}

				if (ctx.HostRules.Current != current)
				{
					List(Result.Changed, true);
					return;
				}

				var ok = editor.TryApplyTemplate(store, _selected, _preview, current, out var error);
				List(ok ? Result.Applied : error, !ok);
			}, 162f));
		foreach (var row in changes)
		{
			var from = OnlineUiHostRules.ValueLabel(ctx.Localization, row, HostRuleValueText.Describe(current, row));
			var to = OnlineUiHostRules.ValueLabel(ctx.Localization, row, _preview[row.Id]);
			page.Row(page.LabelElement(ctx.T(row.LabelKey), OnlineUiTextStyle.Setting),
				page.LabelElement(ctx.F("admin.template_change", from, to), alignment: OnlineUiTextAlignment.Trailing));
		}
		foreach (var (entry, oldValue, newValue) in modChanges)
		{
			page.Row(page.LabelElement($"{entry.Title} ({entry.ModId})", OnlineUiTextStyle.Setting),
				page.LabelElement(ctx.F("admin.template_change", entry.Describe(oldValue), entry.Describe(newValue)),
					alignment: OnlineUiTextAlignment.Trailing));
		}
	}

	private bool Active(OnlineUiContext ctx) =>
		ctx.State.Templates == this && ctx.State.Visible && ctx.State.Page == OnlineUiPage.Admin && OnlineUiAdminDrawer.CanEdit(ctx);

	private void Save(OnlineUiContext ctx)
	{
		if (!Active(ctx))
		{
			return;
		}

		_selected = _draft.Trim();
		if (store.TrySave(_selected, ctx.HostRules.Current, false, out var error))
		{
			_draft = "";
			List(Result.Saved);
		}
		else if (error == Result.Exists)
		{
			_view = View.Replace;
		}
		else
		{
			List(error, true);
		}
	}

	private void Select(OnlineUiContext ctx, string name, View view)
	{
		if (Active(ctx))
		{
			_selected = name;
			_view = view;
		}
	}

	private void Review(OnlineUiContext ctx, string name)
	{
		if (!Active(ctx))
		{
			return;
		}

		if (!store.TryRead(name, out _preview, out var error))
		{
			List(error, true);
			return;
		}

		Select(ctx, name, View.Preview);
	}

	private string Message(OnlineUiContext ctx) => _message switch
	{
		Result.Saved => ctx.F("admin.template_saved", _selected),
		Result.Deleted => ctx.F("admin.template_deleted", _selected),
		Result.Applied => ctx.F("admin.template_applied", _selected),
		Result.InvalidName => ctx.T("admin.template_name_error"),
		Result.WriteFailed => ctx.T("admin.template_write_error"),
		Result.Incompatible => ctx.T("admin.template_invalid"),
		Result.ApplyFailed => ctx.T("admin.template_apply_error"),
		Result.RestoreFailed => ctx.T("admin.template_restore_error"),
		Result.Changed => ctx.T("admin.template_changed"),
		_ => ctx.T("admin.template_read_error"),
	};

	private void List(Result message = Result.None, bool error = false)
	{
		_view = View.List;
		_message = message;
		_error = error;
		if (!store.TryList(out _names))
		{
			_message = Result.ReadFailed;
			_error = true;
		}
	}
}
