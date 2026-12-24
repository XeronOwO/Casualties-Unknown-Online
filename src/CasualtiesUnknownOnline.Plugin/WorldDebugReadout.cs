using System;
using System.Globalization;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using UnityEngine;
using UnityApp = UnityEngine.Application;

namespace CasualtiesUnknownOnline;

/// <summary>A local opt-in overlay. It owns neither keyboard focus nor pointer events.</summary>
internal sealed class WorldDebugReadout(IWorldCommandView view, ILocalizationService language)
{
	private readonly WorldDebugShortcut _keys = new();
	private GUIStyle? _label;
	private bool _canDraw;
	private string _notice = "";
	private float _noticeUntil;
	private string _body = "";
	private string _pointer = "";
	private string _layer = "";

	internal void Update(bool active, bool inWorld, bool gameplay, bool unobstructed, bool reserved)
	{
		var ready = active && inWorld && unobstructed && UnityApp.isFocused;
		var pressed = ready && Input.GetKeyDown(KeyCode.F3);
		var held = ready && Input.GetKey(KeyCode.F3);
		var released = ready && Input.GetKeyUp(KeyCode.F3);
		var canRead = ready && gameplay && !reserved && (!(pressed || held || released) || view.DebugKeyAvailable);
		var copy = _keys.Step(active, canRead, pressed, held, released, held && Input.GetKeyDown(KeyCode.C));
		_canDraw = false;
		if (!active)
		{
			_noticeUntil = 0;
		}

		if (!ready || (!copy && !_keys.Visible && Time.realtimeSinceStartup >= _noticeUntil))
		{
			return;
		}

		if (!view.TryRead(out var grid, out var body, out var cursor))
		{
			return;
		}

		if (copy)
		{
			CopyPosition(grid, body, Copy);
		}

		_canDraw = true;
		if (_keys.Visible)
		{
			_layer = language.Format("debug.position.layer", view.LayerIndex + 1);
			_body = Format(body);
			_pointer = cursor is { } point ? Format(point) : language.T("debug.position.off_map");
		}
	}

	private Action<string> Copy { get; set; } = static command => GUIUtility.systemCopyBuffer = command;

	private void CopyPosition(WorldCoordinates grid, NetVector2 point, Action<string> write)
	{
		if (!grid.TryCell(point, out _))
		{
			_notice = language.T("travel.outside");
		}
		else
		{
			try
			{
				write(WorldCoordinates.TeleportCommand(point));
				_notice = language.T("debug.position.copied");
			}
			catch (Exception)
			{
				_notice = language.T("debug.position.copy_failed");
			}
		}

		_noticeUntil = Time.realtimeSinceStartup + 2f;
	}

	private static string Format(NetVector2 point) => string.Format(CultureInfo.InvariantCulture,
		"{0:0.000}  {1:0.000}     [{2}]", point.X, point.Y, WorldCoordinates.CellText(point));

	internal void Draw()
	{
		if (!_canDraw || Event.current.type != EventType.Repaint)
		{
			return;
		}

		var notice = Time.realtimeSinceStartup < _noticeUntil;
		if (!_keys.Visible && !notice)
		{
			return;
		}

		_label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
		var scale = Mathf.Clamp(Screen.width / 1280f, 0.82f, 1.35f);
		var height = 22f * scale;
		// Native depth labels sit immediately inside the right-hand scale.
		var margin = Mathf.Max(74f, 78f * scale);
		var width = Mathf.Min(372f * scale, Screen.width - margin - 10f);
		var rect = new Rect(Screen.width - margin - width, 44f * scale,
			width, (_keys.Visible ? 3 : 1) * height + 12f);
		var mouse = Input.mousePosition;
		if (rect.Contains(new Vector2(mouse.x, Screen.height - mouse.y)))
		{
			rect.x = 16f;
			rect.y = 80f * scale;
		}

		var previous = GUI.color;
		GUI.color = new Color(0.025f, 0.04f, 0.06f, 0.83f);
		GUI.DrawTexture(rect, Texture2D.whiteTexture);
		GUI.color = Color.white;
		_label.fontSize = Mathf.RoundToInt(14f * scale);
		_label.normal.textColor = new Color(0.54f, 0.91f, 0.89f);
		GUI.Label(new Rect(rect.x + 10f, rect.y + 6f, width - 16f, height),
			notice ? _notice : _layer, _label);
		if (_keys.Visible)
		{
			DrawRow(1, language.T("debug.position.player"), _body);
			DrawRow(2, language.T("debug.position.pointer"), _pointer);
		}

		GUI.color = previous;

		void DrawRow(int row, string title, string value)
		{
			var labelWidth = 76f * scale;
			var y = rect.y + 6f + row * height;
			_label.normal.textColor = new Color(0.79f, 0.83f, 0.86f);
			GUI.Label(new Rect(rect.x + 10f, y, labelWidth, height), title, _label);
			_label.normal.textColor = Color.white;
			GUI.Label(new Rect(rect.x + labelWidth, y, width - labelWidth - 4f, height), value, _label);
		}
	}
}
