using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using UnityEngine;

namespace CasualtiesUnknownOnline;

/// <summary>
/// Keeps one registration snapshot for a complete IMGUI layout/input/repaint cycle.
/// A callback can unregister a window without changing the control order mid-pass.
/// </summary>
internal sealed class ModUiDrawing(IModUiControl control, Action<Exception> onError)
{
	private readonly ModWindowLayout _layout = new();
	private readonly ModUiRenderer _renderer = new();
	private readonly ConsoleImeState _ime = new();
	private IReadOnlyList<ModUiWindow> _windows = [];
	private int _editingControl;

	internal bool HasTextFocus => _editingControl != 0;

	internal bool PointerOverWindow => _windows.Count > 0 && Contains(Input.mousePosition.x, Screen.height - Input.mousePosition.y);

	private bool Contains(float x, float y)
	{
		for (var i = 0; i < _windows.Count; i++)
		{
			if (Bounds(_layout.Windows[i]).Contains(new Vector2(x, y)))
			{
				return true;
			}
		}

		return false;
	}

	internal void Hide()
	{
		_windows = [];
		ReleaseTextFocus();
	}

	internal void DrawAll(bool hidden)
	{
		if (hidden)
		{
			Hide();
			return;
		}

		var evt = Event.current;
		if (evt.type == EventType.Layout)
		{
			_windows = control.Windows;
			_layout.Arrange(_windows, Screen.width, Screen.height);
		}

		if (_windows.Count == 0)
		{
			ReleaseTextFocus();
			return;
		}

		if (HasTextFocus)
		{
			_ime.Update(Input.compositionString, Time.frameCount);
		}

		if (evt.rawType == EventType.MouseDown)
		{
			ReleaseTextFocus();
			if (evt.type == EventType.MouseDown && evt.button == 1 && Contains(evt.mousePosition.x, evt.mousePosition.y))
			{
				evt.Use(); // The world player menu must not open through this window.
			}
		}
		else if (HasTextFocus && evt.type == EventType.KeyDown && !_ime.IsComposing
			&& evt.keyCode is KeyCode.Return or KeyCode.KeypadEnter or KeyCode.Escape)
		{
			if (!_ime.ConsumesKey(Time.frameCount, enterOrEscape: true))
			{
				ReleaseTextFocus();
			}

			evt.Use();
		}

		for (var i = 0; i < _windows.Count; i++)
		{
			var registration = _windows[i];
			var window = _layout.Windows[i];
			var rect = GUI.Window(window.Id, Bounds(window), _ => DrawWindow(window, registration), GUIContent.none, GUIStyle.none);
			_layout.Move(window, rect.x, rect.y);
		}

		if (evt.type == EventType.Repaint)
		{
			_editingControl = GUI.GetNameOfFocusedControl() == ModUiRenderer.FieldName ? GUIUtility.keyboardControl : 0;
			if (!HasTextFocus)
			{
				_ime.Clear();
			}
		}
	}

	private void ReleaseTextFocus()
	{
		if (HasTextFocus && GUIUtility.keyboardControl == _editingControl)
		{
			GUIUtility.keyboardControl = 0;
		}

		_editingControl = 0;
		_ime.Clear();
	}

	private Rect Bounds(ModWindowLayout.Window window) => new(window.X, window.Y, _layout.Width, _layout.Height);

	private void DrawWindow(ModWindowLayout.Window window, ModUiWindow registration)
	{
		const float titleHeight = OnlineUiWindowLayout.TitleHeight;
		const float padding = OnlineUiWindowLayout.Padding;
		var width = _layout.Width;
		var height = _layout.Height;
		var title = new Rect(1, 1, width - 2, titleHeight);
		Fill(new Rect(0, 0, width, height), 190);
		Fill(new Rect(1, 1, width - 2, height - 2), OnlineUiWindowLayout.PanelShade);
		Fill(title, OnlineUiWindowLayout.HeadingShade);
		GUI.Label(new Rect(padding, 1, width - (2 * padding), titleHeight), registration.Title, OnlineUiTheme.RowHint());
		GUI.DragWindow(title);

		GUILayout.BeginArea(new Rect(padding, titleHeight + padding, width - (2 * padding), height - titleHeight - (2 * padding)));
		var scroll = GUILayout.BeginScrollView(new Vector2(window.Scroll.X, window.Scroll.Y), false, false,
			GUI.skin.horizontalScrollbar, GUI.skin.verticalScrollbar, GUIStyle.none);
		window.Scroll = (scroll.x, scroll.y);
		try
		{
			registration.Draw(_renderer);
		}
		catch (Exception e)
		{
			onError(e);
			_renderer.Label($"Mod UI error: {e.Message}");
		}
		finally
		{
			GUILayout.EndScrollView();
			GUILayout.EndArea();
		}
	}

	private static void Fill(Rect rect, byte shade) =>
		GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color32(shade, shade, shade, 255), 0f, 0f);
}
