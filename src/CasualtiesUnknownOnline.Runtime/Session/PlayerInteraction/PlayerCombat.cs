using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Time;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>
/// The host retains the original strike. Every potential victim answers for its
/// own body, including a miss. Resolve the nearest unobstructed contact as soon
/// as everyone answers. Missing observations never count as hits.
/// </summary>
public sealed class PlayerCombat(
	ISessionControl session, PlayerCombatRules rules, ItemKernelAuthority kernel, ITimeSource time) : ICuoService, ISessionReset
{
	private const int Request = 1, Offer = 2, Answer = 3, Apply = 4, Receipt = 5;
	private const int ObservationMs = 400, LifetimeMs = 1600;
	private readonly record struct Key(ulong Attacker, ulong Sequence);
	private readonly record struct Scene(ulong Activation, ulong Run, int Layer, int Depth, int Loop);
	private sealed class Pending(PlayerStrike strike, long at, ulong[] targets)
	{
		internal readonly PlayerStrike Strike = strike;
		internal readonly long At = at;
		internal readonly HashSet<ulong> Waiting = new(targets);
		internal ulong Closest;
		internal float Distance = float.MaxValue;
		internal float X, Y;
		internal bool Decided;
	}

	private readonly Dictionary<Key, Pending> _pending = [];
	private readonly Dictionary<Key, (long At, PlayerStrike Strike, PlayerContact Contact)> _observations = [];
	private readonly Dictionary<ulong, (long At, Action<float, float> Confirm)> _outgoing = [];
	private readonly Dictionary<ulong, ulong> _latest = [];
	private Scene _scene;
	private ulong _next;

	public IPlayerCombatWorld? World { get; set; }
	public bool Enabled => rules.Current != 0 && World != null;

	public void Initialize()
	{
		session.SessionEnded += ResetSessionState;
		session.MemberRemoved += ForgetMember;
		session.RemoteSceneChanged += SceneChanged;
		session.LocalSceneReported += LocalScene;
	}

	public void Start() { }
	public void Stop() => ResetSessionState();

	public void Dispose()
	{
		session.SessionEnded -= ResetSessionState;
		session.MemberRemoved -= ForgetMember;
		session.RemoteSceneChanged -= SceneChanged;
		session.LocalSceneReported -= LocalScene;
		ResetSessionState();
	}

	private void LocalScene(SceneStateType state)
	{
		if (state != SceneStateType.InWorld)
		{
			ResetSessionState();
		}
	}

	// A quick reconnect may keep membership and go straight back into
	// the world. Both scene edges retire the previous attack stream.
	private void SceneChanged(ulong member, bool inWorld) => ForgetMember(member);

	private void ForgetMember(ulong member)
	{
		_latest.Remove(member);
		foreach (var key in _pending.Keys.ToArray())
		{
			if (!_pending.TryGetValue(key, out var pending))
			{
				continue;
			}
			if (key.Attacker == member || pending.Closest == member)
			{
				_pending.Remove(key);
			}
			else
			{
				pending.Waiting.Remove(member);
			}
		}
		foreach (var key in _observations.Keys.Where(k => k.Attacker == member).ToArray())
		{
			_observations.Remove(key);
		}
	}

	public void ResetSessionState()
	{
		_pending.Clear();
		_observations.Clear();
		_outgoing.Clear();
		_latest.Clear();
		_scene = default;
	}

	private bool Ready()
	{
		var current = rules.Current != 0 && World != null && kernel.QueryRun() is { } run
			? new Scene(rules.Current, run.RunId, run.LayerIndex, run.BiomeDepth, run.EndlessLoops) : default;
		if (_scene != current)
		{
			ResetSessionState();
			_scene = current;
		}
		return current != default;
	}

	private bool Expired(long at, int limit = LifetimeMs) => unchecked((uint)(time.NowMs - at)) >= limit;

	public void Update()
	{
		if ((_pending.Count | _observations.Count | _outgoing.Count) == 0 || !Ready())
		{
			return;
		}
		if (_pending.Count != 0)
		{
			foreach (var key in _pending.Keys.ToArray())
			{
				if (!_pending.TryGetValue(key, out var pending))
				{
					continue;
				}
				if (Expired(pending.At))
				{
					_pending.Remove(key);
				}
				else if (!pending.Decided && (pending.Waiting.Count == 0 || Expired(pending.At, ObservationMs)))
				{
					Decide(key, pending);
				}
			}
		}
		Expire(_observations, entry => entry.At);
		Expire(_outgoing, entry => entry.At);
	}

	private void Expire<TKey, TValue>(Dictionary<TKey, TValue> rows, Func<TValue, long> at) where TKey : notnull
	{
		List<TKey>? stale = null;
		foreach (var pair in rows)
		{
			if (Expired(at(pair.Value)))
			{
				(stale ??= []).Add(pair.Key);
			}
		}
		if (stale != null)
		{
			foreach (var id in stale)
			{
				rows.Remove(id);
			}
		}
	}

	public void Attack(PlayerStrike strike, Action<float, float> confirm)
	{
		if (!strike.Valid || !Ready() || !session.InWorldRemoteSteamIds().Any())
		{
			return;
		}
		var key = new Key(session.LocalSteamId, ++_next);
		_outgoing[key.Sequence] = (time.NowMs, confirm);
		var request = Message(key, Request, strike);
		Send(session.HostSteamId, request);
	}

	private PlayerStrikeMsg Message(Key key, int phase, PlayerStrike strike = default) => new()
	{
		Attacker = key.Attacker,
		Sequence = key.Sequence,
		Phase = phase,
		Activation = _scene.Activation,
		Run = _scene.Run,
		Layer = _scene.Layer,
		Depth = _scene.Depth,
		Loop = _scene.Loop,
		Kind = (int)strike.Kind,
		X = strike.X,
		Y = strike.Y,
		Dx = strike.Dx,
		Dy = strike.Dy,
		Reach = strike.Reach,
		Power = strike.Power,
		Impulse = strike.Impulse,
	};

	private void Send(ulong to, PlayerStrikeMsg msg)
	{
		if (to == session.LocalSteamId)
		{
			Receive(to, msg);
		}
		else
		{
			session.SendTo(to, NetMsg.PlayerStrike, msg);
		}
	}

	internal void Receive(ulong sender, PlayerStrikeMsg msg)
	{
		if (!Ready() || _scene != new Scene(msg.Activation, msg.Run, msg.Layer, msg.Depth, msg.Loop)
			|| msg.Sequence == 0 || msg.Attacker == 0)
		{
			return;
		}
		var key = new Key(msg.Attacker, msg.Sequence);
		var host = session.Role == SessionRole.Host;
		var fromHost = sender == session.HostSteamId;
		var local = session.LocalSteamId;
		if (host && sender != local && !session.IsRemoteInWorld(sender))
		{
			return;
		}
		if (msg.Phase is Request or Offer)
		{
			var strike = new PlayerStrike((StrikeKind)msg.Kind, msg.X, msg.Y, msg.Dx, msg.Dy, msg.Reach, msg.Power, msg.Impulse);
			if (!strike.Valid)
			{
				return;
			}
			if (msg.Phase == Request && host && sender == key.Attacker && Fresh(key))
			{
				Open(key, strike);
			}
			else if (msg.Phase == Offer && fromHost && key.Attacker != local && (host || Fresh(key)))
			{
				Observe(key, strike);
			}
			return;
		}
		if (msg.Phase == Apply && fromHost && _observations.Remove(key, out var seen) && !Expired(seen.At)
			&& World!.Injure(seen.Strike, seen.Contact))
		{
			Send(session.HostSteamId, Message(key, Receipt));
			return;
		}
		if (msg.Phase == Receipt && fromHost && key.Attacker == local)
		{
			if (_outgoing.Remove(key.Sequence, out var swing) && !Expired(swing.At))
			{
				swing.Confirm(msg.HitX, msg.HitY);
			}
			return;
		}
		if (!host || !_pending.TryGetValue(key, out var pending) || Expired(pending.At))
		{
			return;
		}
		if (msg.Phase == Answer && !pending.Decided && pending.Waiting.Remove(sender))
		{
			Consider(key, pending, sender, msg);
		}
		else if (msg.Phase == Receipt && pending.Decided && sender == pending.Closest)
		{
			_pending.Remove(key);
			var feedback = Message(key, Receipt);
			feedback.HitX = pending.X;
			feedback.HitY = pending.Y;
			Send(key.Attacker, feedback);
		}
	}

	private bool Fresh(Key key)
	{
		if (_latest.TryGetValue(key.Attacker, out var last) && key.Sequence <= last)
		{
			return false;
		}
		_latest[key.Attacker] = key.Sequence;
		return true;
	}

	private void Open(Key key, PlayerStrike strike)
	{
		var targets = session.InWorldRemoteSteamIds().Append(session.LocalSteamId).Where(id => id != key.Attacker).ToArray();
		if (targets.Length == 0)
		{
			return;
		}
		_pending.Add(key, new Pending(strike, time.NowMs, targets));
		var offer = Message(key, Offer, strike);
		foreach (var target in targets)
		{
			Send(target, offer);
		}
	}

	private void Observe(Key key, PlayerStrike strike)
	{
		var answer = Message(key, Answer);
		answer.Limb = -1;
		if (World!.Observe(strike) is { } hit && strike.Contains(hit.Limb, hit.X, hit.Y))
		{
			_observations[key] = (time.NowMs, strike, hit);
			answer.Limb = hit.Limb;
			answer.HitX = hit.X;
			answer.HitY = hit.Y;
		}
		Send(session.HostSteamId, answer);
	}

	private void Consider(Key key, Pending pending, ulong sender, PlayerStrikeMsg answer)
	{
		var strike = pending.Strike;
		var distance = strike.Distance(answer.HitX, answer.HitY);
		if (!Expired(pending.At, ObservationMs) && strike.Contains(answer.Limb, answer.HitX, answer.HitY)
			&& (distance < pending.Distance || distance == pending.Distance && sender < pending.Closest)
			&& World!.Clear(strike, answer.HitX, answer.HitY))
		{
			pending.Distance = distance;
			pending.Closest = sender;
			pending.X = answer.HitX;
			pending.Y = answer.HitY;
		}
		if (pending.Waiting.Count == 0)
		{
			Decide(key, pending);
		}
	}

	private void Decide(Key key, Pending pending)
	{
		if (pending.Closest == 0)
		{
			_pending.Remove(key);
			return;
		}
		pending.Decided = true;
		Send(pending.Closest, Message(key, Apply));
	}
}
