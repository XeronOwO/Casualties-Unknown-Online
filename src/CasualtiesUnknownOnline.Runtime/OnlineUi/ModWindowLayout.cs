using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Session.Mods;

namespace CasualtiesUnknownOnline.Runtime.OnlineUi;

/// <summary>Local window state belongs to a registration, never its index in a mod discovery snapshot.</summary>
public sealed class ModWindowLayout
{
	private const int Gap = 8;
	private const int PreferredWidth = 260;
	private const int PreferredHeight = 220;
	private const int MinimumHeight = 100;
	private readonly List<Window> _ordered = [];
	private Dictionary<(string Mod, string Id), Window> _active = [];
	private Dictionary<(string Mod, string Id), Window> _next = [];
	private int _nextId = 2000;
	private int _screenWidth;
	private int _screenHeight;

	public sealed class Window(int id)
	{
		public int Id { get; } = id;
		public float X { get; internal set; }
		public float Y { get; internal set; }
		public (float X, float Y) Scroll { get; set; }
		internal (float X, float Y)? DraggedTo { get; set; }
		internal bool Placed { get; set; }
	}

	public int Width { get; private set; }
	public int Height { get; private set; }
	public IReadOnlyList<Window> Windows => _ordered;

	/// <summary>Reconcile registrations on the layout pass. Unregistering frees the space and drops the scroll state.</summary>
	public void Arrange(IReadOnlyList<ModUiWindow> registrations, int screenWidth, int screenHeight)
	{
		_ordered.Clear();
		for (var i = 0; i < registrations.Count; i++)
		{
			var key = (registrations[i].ModId, registrations[i].Id);
			var window = _active.TryGetValue(key, out var existing) ? existing : new Window(_nextId++);
			_next.Add(key, window);
			_ordered.Add(window);
		}

		(_active, _next) = (_next, _active);
		_next.Clear();
		if (_ordered.Count == 0)
		{
			return;
		}

		// Leave the top-right launcher clear. Shrink the scrollable bodies before overlapping any title bars.
		var margin = screenWidth >= PreferredWidth + 24 ? 12 : 0;
		var top = screenHeight >= MinimumHeight + 52 ? 40 : 0;
		var availableWidth = Math.Max(1, screenWidth - (2 * margin));
		var availableHeight = Math.Max(1, screenHeight - top - (top == 0 ? 0 : 12));
		var columns = Math.Max(1, (availableWidth + Gap) / (PreferredWidth + Gap));
		var rows = ((_ordered.Count - 1) / columns) + 1;
		var height = Math.Min(availableHeight, Math.Max(MinimumHeight, Math.Min(PreferredHeight, ((availableHeight + Gap) / rows) - Gap)));
		var resize = _screenWidth != screenWidth || _screenHeight != screenHeight || height != Height;
		_screenWidth = Math.Max(1, screenWidth);
		_screenHeight = Math.Max(1, screenHeight);
		Width = Math.Min(availableWidth, PreferredWidth);
		Height = height;

		// Reserve all surviving positions before placing newcomers, even when their registrations come first.
		foreach (var window in _ordered)
		{
			if (window.DraggedTo is { } point)
			{
				Place(window, point.X, point.Y);
			}
			else if (resize)
			{
				window.Placed = false;
			}
		}

		var slot = 0;
		for (var i = 0; i < _ordered.Count; i++)
		{
			var window = _ordered[i];
			if (window.Placed)
			{
				continue;
			}

			var right = _screenWidth - margin - Width;
			var maxY = top + availableHeight - Height;
			while (!window.Placed)
			{
				var x = right - ((slot % columns) * (Width + Gap));
				var y = top + ((slot / columns) * (Height + Gap));
				slot++;
				if (y > maxY)
				{
					// No free cell: cascade within the viewport so another title can still be grabbed.
					Place(window, right - ((i % columns) * (Width + Gap)), top + ((i * 28) % (maxY - top + 1)));
				}
				else if (IsFree(x, y))
				{
					Place(window, x, y);
				}
			}
		}
	}

	public void Move(Window window, float x, float y)
	{
		if (window.X != x || window.Y != y)
		{
			Place(window, x, y);
			window.DraggedTo = (window.X, window.Y);
		}
	}

	private void Place(Window window, float x, float y)
	{
		window.X = Math.Max(0, Math.Min(x, _screenWidth - Width));
		window.Y = Math.Max(0, Math.Min(y, _screenHeight - Height));
		window.Placed = true;
	}

	private bool IsFree(int x, int y)
	{
		foreach (var window in _ordered)
		{
			if (window.Placed && Math.Abs(window.X - x) < Width && Math.Abs(window.Y - y) < Height)
			{
				return false;
			}
		}

		return true;
	}
}
