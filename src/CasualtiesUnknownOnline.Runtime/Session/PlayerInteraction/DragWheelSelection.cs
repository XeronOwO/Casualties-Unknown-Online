using System;
using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>Only deliberate input can change the recipient once the wheel is visible.</summary>
internal sealed class DragWheelSelection
{
	internal const float InnerRadius = 40f;
	internal const float OuterRadius = 118f;
	internal const float ActionRadius = (InnerRadius + OuterRadius) * 0.5f;
	private const float Seam = 2f;

	internal static (float Start, float End) Arc(DragWheelPart part) => part switch
	{
		DragWheelPart.Medical => (-90f + Seam, 90f - Seam),
		DragWheelPart.Backpack => (90f + Seam, 270f - Seam),
		_ => default,
	};

	internal static DragWheelPart PartAt(float x, float y)
	{
		var distance = x * x + y * y;
		if (distance < InnerRadius * InnerRadius || distance > OuterRadius * OuterRadius)
		{
			return DragWheelPart.None;
		}

		var angle = Math.Atan2(y, x) * (180d / Math.PI);
		if (angle < -90f)
		{
			angle += 360d;
		}

		var part = angle < 90 ? DragWheelPart.Medical : DragWheelPart.Backpack;
		var arc = Arc(part);
		return angle >= arc.Start && angle <= arc.End ? part : DragWheelPart.None;
	}

	private readonly List<ulong> _players = [];
	private readonly DragOpenHover _dwell = new(0.18f);
	private DragWheelHit _hit;
	private DragWheelHit _ignoreUntilExit;

	internal ulong Target { get; private set; }
	internal IReadOnlyList<ulong> Players => _players;
	internal float Progress => _dwell.Progress;

	internal bool Lists(ulong id) => Target != 0 && _players.Contains(id);

	internal void Open(ulong target, IReadOnlyList<ulong> players)
	{
		Close();
		_players.AddRange(players);
		Target = target;
	}

	internal void Close()
	{
		_players.Clear();
		Target = 0;
		_hit = default;
		_ignoreUntilExit = default;
		_dwell.Reset();
	}

	internal DragWheelPart Move(DragWheelHit hit, float now, float x, float y, bool enabled = true, float scroll = 0f)
	{
		// Names are laid out from bottom to top. A stationary cursor must not undo
		// a scroll selection or open the panel it happened to be crossing.
		if (scroll != 0 && _players.Count > 1)
		{
			var next = _players.IndexOf(Target) + (scroll > 0 ? 1 : -1);
			Target = _players[(next + _players.Count) % _players.Count];
			_ignoreUntilExit = hit;
			_dwell.Reset();
			_hit = default;
			return DragWheelPart.None;
		}

		if (_ignoreUntilExit.Part != DragWheelPart.None && hit == _ignoreUntilExit)
		{
			return DragWheelPart.None;
		}

		_ignoreUntilExit = default;
		if (!enabled)
		{
			_dwell.Reset();
			_hit = default;
			return DragWheelPart.None;
		}

		if (_hit != hit)
		{
			_hit = hit;
			_dwell.Reset();
		}

		if (Target == 0 || hit.Part == DragWheelPart.None ||
			!_dwell.Advance(Target, now, x, y))
		{
			return DragWheelPart.None;
		}

		if (hit.Part == DragWheelPart.Name)
		{
			if (_players.Contains(hit.Player))
			{
				Target = hit.Player;
			}

			return DragWheelPart.None;
		}

		return hit.Part;
	}
}
