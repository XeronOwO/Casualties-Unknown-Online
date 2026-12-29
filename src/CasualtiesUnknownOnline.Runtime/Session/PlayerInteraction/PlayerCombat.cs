using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using CasualtiesUnknownOnline.Runtime.Session.Items;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>
/// A swing, pulse or hitscan ray has no flight interval. Only the attacker
/// sees the pose it struck. Route one result through the host, with no
/// second aim check or round trip. Flying arrows have a separate path.
/// </summary>
public sealed class PlayerCombat(
	ISessionControl session, PlayerCombatRules rules, ItemKernelAuthority kernel) : ICuoService, ISessionReset
{
	private readonly record struct Scene(ulong Activation, ulong Run, int Layer, int Depth, int Loop);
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

	private void ForgetMember(ulong member) => _latest.Remove(member);

	public void ResetSessionState()
	{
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

	public void Update() { }

	// Resolve before native mining or firing can destroy cover. The trace
	// belongs to the current call and never survives as a pending attack.
	internal PlayerContact? Trace(PlayerStrike strike)
	{
		if (!strike.Valid || !Ready())
		{
			return null;
		}

		PlayerContact? closest = null;
		var best = float.MaxValue;
		foreach (var member in session.InWorldRemoteSteamIds())
		{
			if (World!.Trace(member, strike) is not { } hit || hit.Target != member || hit.Body == 0
				|| !strike.Contains(hit.Limb, hit.X, hit.Y))
			{
				continue;
			}
			var distance = strike.Distance(hit.X, hit.Y);
			if (distance < best || distance == best && member < closest?.Target)
			{
				best = distance;
				closest = hit;
			}
		}
		return closest;
	}

	// The native call can still decline the attack or change its power.
	// A successful action has its final contact before this method returns.
	internal bool Commit(PlayerStrike strike, PlayerContact hit)
	{
		if (!strike.Valid || !Ready() || hit.Body == 0 || !session.IsRemoteInWorld(hit.Target)
			|| !strike.Contains(hit.Limb, hit.X, hit.Y))
		{
			return false;
		}

		var message = new PlayerStrikeMsg
		{
			Attacker = session.LocalSteamId,
			Sequence = ++_next,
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
			Target = hit.Target,
			Body = hit.Body,
			Limb = hit.Limb,
			HitX = hit.X,
			HitY = hit.Y,
		};
		session.SendTo(session.Role == SessionRole.Host ? hit.Target : session.HostSteamId, NetMsg.PlayerStrike, message);
		return true;
	}

	internal void Receive(ulong sender, PlayerStrikeMsg msg)
	{
		if (!Ready() || _scene != new Scene(msg.Activation, msg.Run, msg.Layer, msg.Depth, msg.Loop)
			|| msg.Sequence == 0 || msg.Attacker == 0 || msg.Target == 0 || msg.Body == 0
			|| msg.Attacker == msg.Target || msg.Attacker == session.LocalSteamId)
		{
			return;
		}

		var host = session.Role == SessionRole.Host;
		var localTarget = msg.Target == session.LocalSteamId;
		if (host ? sender != msg.Attacker || !session.IsRemoteInWorld(sender)
				|| !localTarget && !session.IsRemoteInWorld(msg.Target)
			: sender != session.HostSteamId || !localTarget)
		{
			return;
		}

		var strike = new PlayerStrike((StrikeKind)msg.Kind, msg.X, msg.Y, msg.Dx, msg.Dy, msg.Reach, msg.Power, msg.Impulse);
		if (!strike.Valid || !strike.Contains(msg.Limb, msg.HitX, msg.HitY)
			|| _latest.TryGetValue(msg.Attacker, out var last) && msg.Sequence <= last)
		{
			return;
		}

		_latest[msg.Attacker] = msg.Sequence;
		if (localTarget)
		{
			World!.Injure(strike, new PlayerContact(msg.Target, msg.Body, msg.Limb, msg.HitX, msg.HitY));
		}
		else
		{
			session.SendTo(msg.Target, NetMsg.PlayerStrike, msg);
		}
	}
}
