using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline;

/// <summary>The chat feed, active prompt and completion menu share a bottom edge in logical pixels.</summary>
internal sealed class CommandConsoleOverlay
{
	private const float Width = 680f;
	private const float Margin = 14f;
	private const float PromptWidth = 18f;
	private const float RowHeight = 24f;
	private const int MaxCandidates = 7;
	private static readonly TimeSpan Hold = TimeSpan.FromSeconds(8);
	private static readonly TimeSpan Fade = TimeSpan.FromSeconds(5);
	private readonly ConsoleInputSession _session;
	private readonly ILogger<CommandConsoleOverlay> _log;
	private readonly ConsoleImeState _ime = new();
	private readonly CommandConsoleInputRenderer _inputRenderer = new();
	private readonly ConsoleScrollback _chat = new();
	private readonly ConsoleScrollback _activity = new();
	private bool _showActivity;
	private ConsoleScrollback History => _showActivity ? _activity : _chat;
	private readonly List<string> _labels = [];
	private readonly List<float> _heights = [];
	private ConsoleLine? _latest;
	private string? _language;
	private float _historyHeight;
	private float _pageHeight;
	private Vector2? _lastPointer;
	private int _slashFrame = -1;
	private IMECompositionMode _previousImeMode;

	internal CommandConsoleOverlay(ConsoleInputSession session, ILogger<CommandConsoleOverlay> log)
	{
		_session = session;
		_session.Closed += OnClosed;
		_log = log;
	}

	internal bool IsOpen => _session.IsOpen;

	internal bool TryClaimEnter() => _ime.TryClaimEnter(Time.frameCount);

	internal void UpdateIme(bool enterPressed)
	{
		var frame = Time.frameCount;
		_ime.Update(Input.compositionString, frame);
		if (enterPressed && _ime.ShouldCloseOnEnter(frame, _session.Input))
		{
			Close();
		}
	}

	internal static Rect LastPromptRect { get; private set; }

	internal static Rect LastInputTextRect { get; private set; }

	internal static Rect LastSuggestionRect { get; private set; }

	internal static Rect LastSuggestionInkRect { get; private set; }
	internal static Rect LastUsageRect { get; private set; }

	internal void Open(bool plainChat = false)
	{
		if (IsOpen)
		{
			return;
		}

		_previousImeMode = Input.imeCompositionMode;
		Input.imeCompositionMode = IMECompositionMode.On;
		_session.Open(plainChat);
		_showActivity = false;
		_chat.Follow();
		_ime.Clear();
		_slashFrame = plainChat ? -1 : Time.frameCount;
		_log.LogDebug("Command console opened by {Key}.", plainChat ? KeyCode.Return : KeyCode.Slash);
	}

	internal void Close() => _session.Close();

	private void OnClosed()
	{
		Input.imeCompositionMode = _previousImeMode;
		_ime.Clear();
		_lastPointer = null;
		_inputRenderer.Reset();
		LastSuggestionRect = LastSuggestionInkRect = LastUsageRect = default;
	}

	internal void Draw(OnlineUiContext ctx)
	{
		var scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
		if (scale <= 0f || Event.current.type == EventType.Layout)
		{
			return;
		}

		var previous = GUI.matrix;
		try
		{
			GUI.matrix = previous * Matrix4x4.Scale(new Vector3(scale, scale, 1f));
			DrawScaled(ctx, (Screen.height - ctx.LowerLeftHudHeight) / scale - Margin);
		}
		finally
		{
			GUI.matrix = previous;
		}
	}

	private void DrawScaled(OnlineUiContext ctx, float bottom)
	{
		if (!IsOpen)
		{
			if (Event.current.type == EventType.Repaint)
			{
				DrawClosedNotifications(ctx, bottom);
			}

			return;
		}

		_ime.Update(Input.compositionString, Time.frameCount);
		HandleKey(Event.current);
		if (!IsOpen)
		{
			return;
		}

		var rect = new Rect(Margin, bottom - 32f, Width, 32f);
		OnlineUiTheme.DrawOverlayBackground(rect);
		LastPromptRect = new Rect(rect.x + 6f, rect.y, PromptWidth, rect.height);
		LastInputTextRect = new Rect(LastPromptRect.xMax, rect.y, rect.width - PromptWidth - 6f, rect.height);
		GUI.Label(LastPromptRect, ">", _inputRenderer.PromptStyle());
		var menuTop = DrawSuggestions(ctx, rect.y - 4f, out var ghost);
		_inputRenderer.Draw(LastInputTextRect, _session, _ime, ghost);
		var historyBottom = menuTop - RowHeight - 6f;
		DrawTabs(ctx, historyBottom + 2f);
		DrawHistory(ctx, historyBottom, Mathf.Min(270f, historyBottom - Margin));
	}

	private void DrawTabs(OnlineUiContext ctx, float y)
	{
		// Keep both targets at fixed positions even when the transcripts differ in height.
		Tab(new Rect(Margin, y, 108f, RowHeight), ctx.T("console.tab.chat"), false, _chat, ctx.Commands.Lines);
		Tab(new Rect(Margin + 110f, y, 140f, RowHeight), ctx.T("console.tab.activity"), true, _activity, ctx.Commands.Activity);

		void Tab(Rect rect, string title, bool activity, ConsoleScrollback history, IReadOnlyList<ConsoleLine> lines)
		{
			var active = activity == _showActivity;
			var pending = active ? 0 : history.Pending(lines);
			var evt = Event.current;
			var hovered = rect.Contains(evt.mousePosition);
			var previous = GUI.color;
			GUI.color = active || hovered ? new Color(0.22f, 0.22f, 0.22f, 0.96f) : OnlineUiTheme.OverlayPanel;
			GUI.DrawTexture(rect, Texture2D.whiteTexture);
			GUI.color = active ? OnlineUiTheme.Accent : OnlineUiTheme.Text;
			GUI.Label(new Rect(rect.x + 10f, rect.y, rect.width - 12f, rect.height),
				pending == 0 ? title : $"{title}  +{pending}", OnlineUiTheme.RowHint());
			GUI.color = previous;
			if (hovered && evt.type == EventType.MouseDown && evt.button == 0)
			{
				_showActivity = activity;
				evt.Use();
			}
		}
	}

	private void DrawClosedNotifications(OnlineUiContext ctx, float bottom)
	{
		var now = new DateTime(ctx.Time.UtcNowTicks, DateTimeKind.Utc);
		var visible = ConsoleNotificationPolicy.Recent(ctx.Commands.Lines, now, Hold, Fade, 5);
		var remaining = 180f;
		foreach (var line in visible)
		{
			var text = ConsoleLineText.Resolve(ctx.T, line);
			var height = Measure(text);
			if (height > remaining && remaining < 180f)
			{
				break;
			}

			// Very long reports remain complete in scrollback, not over the middle of play.
			height = Mathf.Min(height, remaining);
			var age = now - new DateTime(line.CreatedAtUtcTicks, DateTimeKind.Utc);
			var alpha = ConsoleFadePolicy.ComputeAlpha(age, Hold, Fade);
			var rect = new Rect(Margin, bottom - height, Width, height);
			OnlineUiTheme.DrawOverlayBackground(rect, alpha);
			DrawLine(rect, text, line.Kind, alpha);
			remaining -= height;
			bottom -= height;
		}
	}

	private void DrawHistory(OnlineUiContext ctx, float bottom, float height)
	{
		var lines = _showActivity ? ctx.Commands.Activity : ctx.Commands.Lines;
		var latest = lines.Count > 0 ? lines[lines.Count - 1] : null;
		if (!ReferenceEquals(latest, _latest) || _language != ctx.Localization.Language || _labels.Count != lines.Count)
		{
			_latest = latest;
			_language = ctx.Localization.Language;
			_labels.Clear();
			_heights.Clear();
			_historyHeight = 0f;
			foreach (var line in lines)
			{
				var text = ConsoleLineText.Resolve(ctx.T, line);
				_labels.Add(text);
				var measured = Measure(text);
				_heights.Add(measured);
				_historyHeight += measured;
			}
		}

		_pageHeight = height;
		var history = History;
		history.Measure(lines, _heights, height);
		var shown = Mathf.Min(height, Mathf.Max(RowHeight, _historyHeight));
		var rect = new Rect(Margin, bottom - shown, Width, shown);
		if (Event.current.type == EventType.ScrollWheel && rect.Contains(Event.current.mousePosition))
		{
			history.Scroll(-Event.current.delta.y * RowHeight);
			Event.current.Use();
		}

		OnlineUiTheme.DrawOverlayBackground(rect);
		if (lines.Count == 0)
		{
			DrawLine(rect, _showActivity ? ctx.T("console.activity.empty") : ctx.T("console.overlay.empty"), ConsoleLineKind.Info, 0.75f);
			return;
		}

		GUI.BeginClip(rect);
		var y = shown + history.Offset;
		for (var i = lines.Count - 1; i >= 0 && y > 0; i--)
		{
			y -= _heights[i];
			if (y < shown)
			{
				DrawLine(new Rect(0, y, Width, _heights[i]), _labels[i], lines[i].Kind, 1f);
			}
		}

		GUI.EndClip();
		if (_historyHeight > shown)
		{
			DrawThumb(rect, shown, _historyHeight, _historyHeight - shown - history.Offset);
		}

		if (history.Offset > 0)
		{
			var jump = new Rect(rect.xMax + 4f, bottom - RowHeight, 64f, RowHeight);
			var label = history.Unread > 0 ? $"\u2193 +{history.Unread}" : "\u2193";
			if (GUI.Button(jump, label, OnlineUiTheme.Button()))
			{
				history.Follow();
			}
		}
	}

	private static float Measure(string text) => Mathf.Max(RowHeight,
		Mathf.Ceil(OnlineUiTheme.Transcript().CalcHeight(new GUIContent(text), Width - 20f)) + 6f);

	private static void DrawLine(Rect rect, string text, ConsoleLineKind kind, float alpha)
	{
		var color = kind switch
		{
			ConsoleLineKind.Success => OnlineUiTheme.Positive,
			ConsoleLineKind.Observed => OnlineUiTheme.Muted,
			ConsoleLineKind.Error => OnlineUiTheme.Error,
			ConsoleLineKind.Private => OnlineUiTheme.Accent,
			_ => OnlineUiTheme.Text,
		};
		color.a *= alpha;
		var previous = GUI.color;
		GUI.color = color;
		GUI.Label(new Rect(rect.x + 8f, rect.y + 3f, rect.width - 20f, rect.height - 6f), text, OnlineUiTheme.Transcript());
		GUI.color = previous;
	}

	private static float DrawHint(float bottom, string text, ConsoleLineKind kind, bool usage = false)
	{
		var height = Mathf.Min(100f, Measure(text));
		var rect = new Rect(Margin, bottom - height, Width, height);
		OnlineUiTheme.DrawOverlayBackground(rect);
		DrawLine(rect, text, kind, 1f);
		if (usage)
		{
			LastUsageRect = rect;
		}
		return rect.y;
	}

	private float DrawSuggestions(OnlineUiContext ctx, float bottom, out string ghost)
	{
		ghost = "";
		LastSuggestionRect = LastSuggestionInkRect = LastUsageRect = default;
		var evt = Event.current;
		var moved = false;
		if (evt.type == EventType.Repaint || evt.isMouse || evt.type == EventType.ScrollWheel)
		{
			moved = _lastPointer.HasValue && _lastPointer.Value != evt.mousePosition;
			_lastPointer = evt.mousePosition;
		}

		if (_ime.IsComposing)
		{
			return bottom;
		}

		var menu = _session.ShowMenu(MaxCandidates);
		var count = menu.Visible;
		if (count == 0)
		{
			if (_session.Hint is { } hint)
			{
				var kind = hint.Key switch
				{
					"console.hint.usage" or "console.hint.length" => ConsoleLineKind.Info,
					"console.hint.private_to" => ConsoleLineKind.Private,
					_ => ConsoleLineKind.Error,
				};
				return DrawHint(bottom, ctx.Localization.Format(hint.Key, hint.Args), kind, hint.Key == "console.hint.usage");
			}

			return bottom;
		}

		var rect = new Rect(LastInputTextRect.x, bottom - count * RowHeight, LastInputTextRect.width, count * RowHeight);
		LastSuggestionRect = rect;
		LastSuggestionInkRect = new Rect(rect.x + 6f, rect.y, rect.width - 12f, rect.height);
		OnlineUiTheme.DrawOverlayBackground(rect);
		if (HandleSuggestionPointer(menu, rect, evt, moved))
		{
			return rect.y;
		}

		ghost = _session.PreviewSuffix(menu.Rows[menu.Active]);
		var previous = GUI.color;
		var style = OnlineUiTheme.RowHint();
		var split = 166f;
		for (var i = 0; i < count; i++)
		{
			var item = menu.Rows[menu.First + i];
			split = Mathf.Clamp(MeasureCandidate(item.DisplayText ?? item.Text) + (item.PlayerId == 0 ? 20f : 33f), split, 364f);
		}

		string? detail = null;
		for (var i = 0; i < count; i++)
		{
			var index = menu.First + i;
			var item = menu.Rows[index];
			var row = new Rect(rect.x, rect.y + i * RowHeight, rect.width, RowHeight);
			var active = index == menu.Active;
			GUI.color = active ? new Color(0.29f, 0.29f, 0.29f, 0.96f) : new Color(0.09f, 0.09f, 0.09f, 0.77f);
			GUI.DrawTexture(row, Texture2D.whiteTexture);
			var label = item.DisplayText ?? item.Text;
			var description = CommandSuggestionHintText.Of(ctx, item) ?? "";
			var inset = 6f;
			if (item.PlayerId != 0)
			{
				var color = ctx.PlayerColor(item.PlayerId);
				GUI.color = new Color(color.R, color.G, color.B, 1f);
				GUI.DrawTexture(new Rect(row.x + inset, row.y + (RowHeight - 8f) * 0.5f, 8f, 8f), Texture2D.whiteTexture);
				inset += 13f;
				description += item.PlayerId == ctx.Session.LocalSteamId ? ctx.T("member.you")
					: item.PlayerId == ctx.Session.HostSteamId ? ctx.T("member.host") : "";
			}

			var labelWidth = (description.Length == 0 ? row.width : split) - inset - 8f;
			var descriptionWidth = row.width - split - 8f;
			GUI.color = active ? OnlineUiTheme.Accent : Color.white;
			var visibleLabel = item.LabelWithin(labelWidth, MeasureCandidate);
			GUI.Label(new Rect(row.x + inset, row.y, labelWidth, RowHeight), visibleLabel, style);
			GUI.color = OnlineUiTheme.Muted;
			GUI.Label(new Rect(row.x + split, row.y, descriptionWidth, RowHeight), description, style);
			if (active)
			{
				if (visibleLabel != label || MeasureCandidate(label) > labelWidth)
				{
					detail = label;
				}

				if (MeasureCandidate(description) > descriptionWidth || description.Contains('\n'))
				{
					detail = detail == null ? description : detail + "\n" + description;
				}
			}
		}

		GUI.color = previous;
		if (count < menu.Rows.Count)
		{
			DrawThumb(rect, count, menu.Rows.Count, menu.First);
		}

		var top = detail == null ? rect.y : DrawHint(rect.y - 2f, detail, ConsoleLineKind.Info);
		if (_session.Input.IndexOf(' ') >= 0 && _session.Hint is { Key: "console.hint.usage" } usage)
		{
			return DrawHint(top - 2f, ctx.Localization.Format(usage.Key, usage.Args), ConsoleLineKind.Info, usage: true);
		}

		return top;
	}

	private static float MeasureCandidate(string text) => OnlineUiTheme.RowHint().CalcSize(new GUIContent(text)).x;

	private bool HandleSuggestionPointer(ConsoleCompletionMenu menu, Rect rect, Event evt, bool moved)
	{
		var wheel = evt.type == EventType.ScrollWheel;
		var click = evt.type == EventType.MouseDown && evt.button == 0;
		// A stationary mouse over the list must not take a keyboard selection back on repaint.
		if ((!wheel && !click && !moved) || !rect.Contains(evt.mousePosition))
		{
			return false;
		}

		var steps = wheel ? Math.Sign(evt.delta.y) * Mathf.CeilToInt(Mathf.Abs(evt.delta.y)) : 0;
		menu.Point(Mathf.FloorToInt((evt.mousePosition.y - rect.y) / RowHeight), steps);
		if (click)
		{
			_session.AcceptSuggestion(menu.Rows[menu.Active]);
			evt.Use();
			return true;
		}

		if (wheel)
		{
			evt.Use();
		}

		return false;
	}

	private static void DrawThumb(Rect rect, float shown, float total, float start)
	{
		var size = Mathf.Max(12f, rect.height * shown / total);
		var y = rect.y + (rect.height - size) * start / (total - shown);
		var previous = GUI.color;
		GUI.color = OnlineUiTheme.Muted;
		GUI.DrawTexture(new Rect(rect.xMax - 3f, y, 3f, size), Texture2D.whiteTexture);
		GUI.color = previous;
	}

	internal bool HandleKey(Event evt)
	{
		if (!IsOpen || evt == null || evt.type != EventType.KeyDown)
		{
			return false;
		}

		var enter = evt.keyCode is KeyCode.Return or KeyCode.KeypadEnter;
		var frame = Time.frameCount;
		var opening = frame == _slashFrame && (evt.keyCode is KeyCode.Slash or KeyCode.BackQuote || evt.character is '/' or '`' or '~');
		if (enter)
		{
			if (TryClaimEnter())
			{
				_session.SubmitOrClose();
				if (IsOpen)
				{
					_showActivity = false;
					_chat.Follow();
				}
			}
		}
		else if (!opening && !_ime.ConsumesKey(frame, evt.keyCode == KeyCode.Escape))
		{
			Edit(evt);
		}

		evt.Use();
		return true;
	}

	private void Edit(Event evt)
	{
		switch (evt.keyCode)
		{
			case KeyCode.Tab when evt.shift: _session.CycleCompletionBackwards(); break;
			case KeyCode.Tab: _session.CycleCompletion(); break;
			case KeyCode.Backspace when evt.control: _session.BackspaceWord(); break;
			case KeyCode.Backspace: _session.Backspace(); break;
			case KeyCode.Delete when evt.control: _session.DeleteWord(); break;
			case KeyCode.Delete: _session.Delete(); break;
			case KeyCode.A when evt.control: _session.SelectAll(); break;
			case KeyCode.C when evt.control:
			case KeyCode.X when evt.control:
				if (_session.HasSelection)
				{
					GUIUtility.systemCopyBuffer = _session.SelectedText;
					if (evt.keyCode == KeyCode.X)
					{
						_session.DeleteSelection();
					}
				}

				break;
			case KeyCode.V when evt.control: _session.InsertText(GUIUtility.systemCopyBuffer); break;
			case KeyCode.Z when evt.control: _session.Undo(); break;
			case KeyCode.Y when evt.control: _session.Redo(); break;
			case KeyCode.LeftArrow when evt.control: _session.MoveWordLeft(evt.shift); break;
			case KeyCode.RightArrow when evt.control: _session.MoveWordRight(evt.shift); break;
			case KeyCode.LeftArrow: _session.MoveCursorLeft(evt.shift); break;
			case KeyCode.RightArrow: _session.MoveCursorRight(evt.shift); break;
			case KeyCode.Home: _session.MoveHome(evt.shift); break;
			case KeyCode.End: _session.MoveEnd(evt.shift); break;
			case KeyCode.PageUp: History.Scroll(_pageHeight - RowHeight); break;
			case KeyCode.PageDown: History.Scroll(RowHeight - _pageHeight); break;
			case KeyCode.UpArrow when evt.control: _session.PreviousCommand(); break;
			case KeyCode.DownArrow when evt.control: _session.NextCommand(); break;
			case KeyCode.UpArrow:
				if (!_session.MoveSelection(-1))
				{
					_session.PreviousHistory();
				}

				break;
			case KeyCode.DownArrow:
				if (!_session.MoveSelection(1))
				{
					_session.NextHistory();
				}

				break;
			case KeyCode.Escape: Close(); break;
			default: _session.InsertChar(evt.character); break;
		}
	}
}
