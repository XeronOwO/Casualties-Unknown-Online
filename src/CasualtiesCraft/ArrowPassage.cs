using System;
using System.Collections.Generic;

namespace CasualtiesCraft;

/// <summary>A single live shaft. Only the host supplies geometry, order and speed.</summary>
internal sealed class ArrowPassage
{
	// Longer than the normal item stream and return trip. Silence never becomes a hit.
	internal const int Window = 350;
	private const float Proximity = 6f;
	private const float PathTolerance = 0.5f;
	private readonly List<(ulong Player, Segment Step, int Time, int Order)> _pending = [];
	private readonly Dictionary<ulong, Contact> _confirmed = [];
	private int _order;
	private Segment _last;

	internal bool Empty => _pending.Count == 0 && _confirmed.Count == 0;

	internal readonly struct Segment(float x, float y, float endX, float endY, float vx, float vy)
	{
		internal readonly float X = x, Y = y, Dx = endX - x, Dy = endY - y, Vx = vx, Vy = vy;

		internal bool Near(float px, float py, float tolerance, bool clip, out float fraction)
		{
			var length = Dx * Dx + Dy * Dy;
			var t = length > 0f ? ((px - X) * Dx + (py - Y) * Dy) / length : 0f;
			fraction = Math.Clamp(t, 0f, 1f);
			var ax = px - (X + fraction * Dx);
			var ay = py - (Y + fraction * Dy);
			return length > 0f && (!clip || t is >= 0f and <= 1f) && ax * ax + ay * ay <= tolerance * tolerance;
		}
	}

	internal readonly struct Contact(ulong player, int limb, Segment step, int order, float fraction, float bodyVx, float bodyVy)
	{
		internal readonly ulong Player = player;
		internal readonly int Limb = limb, Order = order;
		internal readonly float Fraction = fraction;
		internal readonly float X = step.X + step.Dx * fraction, Y = step.Y + step.Dy * fraction;
		internal readonly float Vx = step.Vx, Vy = step.Vy;
		internal readonly float RelativeSpeed = Archery.RelativeSpeed(step.Vx, step.Vy, bodyVx, bodyVy);

		internal bool Before(Contact other) => Order < other.Order || Order == other.Order
			&& (Fraction < other.Fraction || Fraction == other.Fraction && Player < other.Player);
	}

	internal void Track(ulong player, float x, float y, Segment step, int now)
	{
		if (_confirmed.ContainsKey(player) || !step.Near(x, y, Proximity, false, out _))
		{
			return;
		}
		if (step.X != _last.X || step.Y != _last.Y || step.Dx != _last.Dx || step.Dy != _last.Dy)
		{
			_order++;
			_last = step;
		}
		_pending.Add((player, step, now, _order));
	}

	internal bool Report(ulong player, int limb, float x, float y, int now, float bodyVx = 0, float bodyVy = 0)
	{
		// Bound a reported body impulse by the mod explosion API's maximum launch speed.
		if (limb is < 0 or >= 64 || _confirmed.ContainsKey(player)
			|| !(bodyVx * bodyVx + bodyVy * bodyVy <= 1000f * 1000f))
		{
			return false;
		}
		foreach (var pass in _pending)
		{
			if (player == pass.Player && Fresh(now, pass.Time)
				&& pass.Step.Near(x, y, PathTolerance, true, out var fraction))
			{
				_confirmed.Add(player, new Contact(player, limb, pass.Step, pass.Order, fraction, bodyVx, bodyVy));
				return true;
			}
		}
		return false;
	}

	internal void Remove(ulong player)
	{
		_confirmed.Remove(player);
		_pending.RemoveAll(row => row.Player == player);
	}

	// False keeps the shaft in flight. A true result without a player releases any deferred wall or body contact.
	internal bool Ready(int now, out Contact first)
	{
		first = default;
		foreach (var hit in _confirmed.Values)
		{
			if (first.Player == 0 || hit.Before(first))
			{
				first = hit;
			}
		}

		var wait = false;
		for (var i = _pending.Count - 1; i >= 0; i--)
		{
			var pass = _pending[i];
			if (!Fresh(now, pass.Time) || _confirmed.ContainsKey(pass.Player))
			{
				_pending.RemoveAt(i);
			}
			else if (first.Player == 0 || pass.Order <= first.Order)
			{
				wait = true;
			}
		}
		return !wait;
	}

	private static bool Fresh(int now, int then) => unchecked((uint)(now - then)) <= Window;
}
