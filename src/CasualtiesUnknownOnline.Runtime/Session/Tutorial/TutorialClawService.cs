using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.AdaptiveSync;
using CasualtiesUnknownOnline.Runtime.Time;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Tutorial;

/// <summary>
/// The tutorial-claw presentation stream (host-authoritative, reusing the
/// enemy-stream pattern): the Game Adapter publishes the host's
/// <c>TutorialHandler</c> claw state; this service broadcasts it at the
/// configured state-stream cadence (default 20 Hz, unreliable, seq-gated) to
/// in-world guests. A guest not running its own tutorial course uses it to
/// render the same claw flow as the host. No course/prop state travels in this
/// slice — per-side tutorial course state and per-player claw props remain by
/// design.
/// </summary>
public sealed class TutorialClawService : ICuoService, ITutorialClawControl, ISessionReset
{
	private readonly ISessionControl _session;
	private readonly PacketSender _sender;
	private readonly ITimeSource _time;
	private readonly AdaptiveStreamRateService _adaptiveRates;
	private readonly ILogger<TutorialClawService> _log;

	private TutorialClawStateMsg? _latest;
	private uint _nextSeq; // host: the broadcast seq
	private uint _lastSeq; // guest: the last applied seq (unreliable-stream gate)
	private readonly PeerSendSchedule<ValueTuple> _sends = new(AdaptiveStreamId.TutorialClawBroadcast);

	public TutorialClawService(ISessionControl session, PacketSender sender, ITimeSource time,
		AdaptiveStreamRateService adaptiveRates, ILogger<TutorialClawService> log)
	{
		_session = session;
		_sender = sender;
		_time = time;
		_adaptiveRates = adaptiveRates;
		_log = log;
		_session.SessionEnded += ResetSessionState;
	}

	public event Action<TutorialClawStateMsg>? TutorialClawStateReceived;

	public void PublishTutorialClawState(TutorialClawStateMsg msg)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive)
		{
			return;
		}

		_latest = msg;
	}

	public void ClearTutorialClawState()
	{
		_sends.Reset();
		_latest = null;
	}

	public void ApplyTutorialClawState(TutorialClawStateMsg msg)
	{
		// Unreliable stream: drop stale/duplicate snapshots (single source — the host).
		if (msg.Seq <= _lastSeq)
		{
			return;
		}

		_lastSeq = msg.Seq;
		TutorialClawStateReceived?.Invoke(msg);
	}

	void ICuoService.Initialize()
	{
	}

	void ICuoService.Start()
	{
	}

	void ICuoService.Update()
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive || _latest is null)
		{
			return;
		}

		var targets = _sends.Due(_time.NowMs, _adaptiveRates, _session.Members
			.Where(m => m.Handshaken && m.InWorld && m.SteamId != _session.LocalSteamId)
			.Select(m => m.SteamId));
		if (targets.Count > 0)
		{
			Broadcast(targets);
		}
	}

	void ICuoService.Stop()
	{
	}

	public void Dispose() => _session.SessionEnded -= ResetSessionState;

	private void Broadcast(IReadOnlyList<ulong> targets)
	{
		var msg = _latest!;
		msg.Seq = ++_nextSeq;

		foreach (var target in targets)
		{
			_sender.Send(target, NetMsg.TutorialClawState, msg, reliable: false);
		}

		_log.LogDebug("[TutorialClaw] published seq {Seq} at ({X:F1},{Y:F1}) -> ({CX:F1},{CY:F1}).",
			msg.Seq, msg.HandPosX, msg.HandPosY, msg.HandPosCurrentX, msg.HandPosCurrentY);
	}

	public void ResetSessionState()
	{
		_sends.Reset();
		_latest = null;
		_lastSeq = 0;
		_nextSeq = 0;
	}
}
