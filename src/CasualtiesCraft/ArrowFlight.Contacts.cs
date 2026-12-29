using System;
using UnityEngine;

namespace CasualtiesCraft;

internal sealed partial class ArrowFlight
{
	private ArrowPassage? _path;
	private Action? _obstacle;
	private (Vector2 Point, Vector2 Velocity)? _displayed;
	private Vector2? _traced;
	private bool _reported;

	// Remote characters are visual clones with no colliders. Only the real body on this machine can
	// witness contact. Sweep the distance actually displayed, including between two item-stream updates.
	private void LateUpdate()
	{
		if (_spent || _pinned || _reported || transform.parent != null || _id == 0 || _shot.Owner == 0
			|| !_rigid.simulated || !GameBindings.Playing || GameBindings.Active is not { } mod)
		{
			_displayed = null;
			return;
		}
		var session = mod.Context.Session;
		if (session.IsHost || !mod.Bows.Allowed(_shot, session.LocalSteamId))
		{
			_displayed = null;
			return;
		}
		var point = (Vector2)transform.position;
		var last = _displayed;
		_displayed = (point, _rigid.velocity);
		if (last is not { } start
			|| !Archery.SweptForward(start.Velocity.x, start.Velocity.y, point.x - start.Point.x, point.y - start.Point.y)
			|| session.LocalSteamId == _shot.Owner && _age <= Archery.Grace)
		{
			return;
		}
		foreach (var hit in Physics2D.LinecastAll(start.Point, point, Targets))
		{
			if (hit.collider.gameObject.layer == LayerMask.NameToLayer("Ground")
				|| hit.collider.TryGetComponent<BuildingEntity>(out var building) && !building.cantHit)
			{
				break;
			}
			if (TryLocalContact(hit, out var body, out var index))
			{
				_reported = true;
				var motion = body.rb.velocity;
				mod.Bows.Observe(_id, _shot, body.GetInstanceID(), index, hit.point.x, hit.point.y, motion.x, motion.y);
				break;
			}
		}
	}

	private static bool TryLocalContact(RaycastHit2D hit, out Body body, out int index)
	{
		var direct = hit.collider.TryGetComponent<Limb>(out var limb);
		body = direct ? limb.body : hit.collider.GetComponent<Body>();
		index = -1;
		if (body == null || !body.alive || PlayerCamera.main == null || PlayerCamera.main.body != body)
		{
			return false;
		}
		// A hit on the native body collider resolves to its nearest limb at the instant of passage.
		var touched = direct ? limb : body.GetClosestLimb(hit.point);
		if (touched == null || touched.dismembered)
		{
			return false;
		}
		index = Array.IndexOf(body.limbs, touched);
		return index >= 0;
	}

	private void Track(CasualtiesCraftMod mod, Vector2 start, Vector2 end, Vector2 velocity)
	{
		_traced = end;
		if (_shot.Owner == 0 || (_shot.Activation == 0 || _shot.Activation != mod.Context.GameState.PvpActivationId) && !mod.ArrowSelfHarm.Value)
		{
			return;
		}
		var segment = new ArrowPassage.Segment(start.x, start.y, end.x, end.y, velocity.x, velocity.y);
		var now = Environment.TickCount;
		foreach (var player in mod.Context.Session.MemberSteamIds)
		{
			if (mod.Bows.Allowed(_shot, player) && mod.Context.GameState.TryGetPlayerPosition(player, out var x, out var y))
			{
				_path ??= mod.Bows.Begin(_id, _shot);
				_path.Track(player, x, y, segment, now);
			}
		}
	}

	// Keep moving past possible targets. Only a real terminal contact can wait for an earlier report.
	private void Obstacle(CasualtiesCraftMod mod, Action apply)
	{
		if (_path == null)
		{
			apply();
			return;
		}
		_obstacle = apply;
		if (!Resolve(mod))
		{
			StopAtContact();
		}
	}

	private bool Resolve(CasualtiesCraftMod mod)
	{
		if (_path == null)
		{
			return false;
		}
		if (!mod.Bows.Active(_id, _path))
		{
			ForgetFlight();
			return true;
		}
		if (!_path.Ready(Environment.TickCount, out var hit))
		{
			return false;
		}
		if (hit.Player != 0 && mod.Bows.Allowed(_shot, hit.Player))
		{
			var velocity = new Vector2(hit.Vx, hit.Vy);
			_incoming = velocity.normalized;
			Consume(mod, hit.Player, new Vector2(hit.X, hit.Y), Damage(hit.RelativeSpeed));
			return true;
		}
		if (_obstacle == null)
		{
			return false;
		}
		var apply = _obstacle;
		_obstacle = null;
		_rigid.bodyType = RigidbodyType2D.Dynamic;
		apply();
		return true;
	}

	private void ForgetFlight()
	{
		GameBindings.Active?.Bows.End(_id, _path);
		_path = null;
		if ((_obstacle != null || _wall != null) && _rigid != null && _rigid.bodyType == RigidbodyType2D.Static)
		{
			_rigid.bodyType = RigidbodyType2D.Dynamic;
		}
		_wall = null;
		_obstacle = null;
		_displayed = null;
		_traced = null;
		_reported = false;
		_shot = default;
	}

	private void OnDestroy() => GameBindings.Active?.Bows.End(_id, _path);
}
