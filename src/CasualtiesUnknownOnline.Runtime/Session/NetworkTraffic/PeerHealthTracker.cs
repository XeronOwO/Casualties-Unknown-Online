using System;
using System.Collections.Generic;
using System.Linq;

namespace CasualtiesUnknownOnline.Runtime.Session.NetworkTraffic;

/// <summary>
/// Pure per-peer diagnostics for the ping/pong probe loop: rolling RTT samples,
/// jitter (packet-delay variation), probe loss and completed/lost counters.
/// Probes are matched by the ping's original tick stamp, so a late pong from an
/// already-lost probe can never be mistaken for the current outstanding probe.
/// It owns no transport/session state and is fed only by
/// <see cref="NetworkTrafficMonitor"/> from the session's ping callbacks.
/// It does not make route/retry decisions itself; the adaptive rate layer
/// may consume the snapshots for loss-tolerant stream cadence changes.
/// </summary>
internal sealed class PeerHealthTracker
{
	private const int MaxRttSamples = 16;
	private const int RateProbeWindow = 8;

	private readonly Dictionary<ulong, PeerHealthState> _peers = [];

	internal void RecordPingSent(ulong peer, long sendTicks, long nowMs)
	{
		var state = GetOrCreate(peer);
		if (state.PendingPingSentMs >= 0)
		{
			// The previous probe was still unanswered when the next probe went
			// out — count it as lost (the reliable Steam channel retransmits, so
			// this is a probe-loss / peer-reachability signal, not raw packet loss).
			state.PingsLost++;
			state.ObserveProbe(lost: true);
		}

		state.PendingPingTicks = sendTicks;
		state.PendingPingSentMs = nowMs;
		state.PingsSent++;
	}

	internal void RecordPong(ulong peer, float rttMs, long echoTicks)
	{
		var state = GetOrCreate(peer);
		state.LastRttMs = rttMs;
		if (state.PendingPingSentMs < 0 || state.PendingPingTicks != echoTicks)
		{
			return; // duplicate/late pong for an already-closed or different probe — keep the RTT but no sample double-count
		}

		state.PendingPingSentMs = -1;
		state.PendingPingTicks = -1;
		state.PingsCompleted++;
		state.ObserveProbe(lost: false);
		state.RttSamples.Add(rttMs);
		if (state.RttSamples.Count > MaxRttSamples)
		{
			state.RttSamples.RemoveAt(0);
		}

		if (state.RttSamples.Count >= 2)
		{
			state.JitterMs = Math.Abs(
				state.RttSamples[state.RttSamples.Count - 1]
				- state.RttSamples[state.RttSamples.Count - 2]);
		}

		state.AverageRttMs = state.RttSamples.Average();
	}

	internal bool TryGetSnapshot(ulong peer, out PeerHealthSnapshot snapshot, bool forRate = false)
	{
		if (_peers.TryGetValue(peer, out var state))
		{
			snapshot = BuildSnapshot(state, forRate);
			return true;
		}

		snapshot = null!;
		return false;
	}

	internal IReadOnlyList<PeerHealthSnapshot> Snapshots() =>
		[.. _peers.Select(kv => BuildSnapshot(kv.Value)).OrderBy(x => x.SteamId)];

	internal void Reset() => _peers.Clear();

	private PeerHealthState GetOrCreate(ulong peer)
	{
		if (!_peers.TryGetValue(peer, out var state))
		{
			state = new PeerHealthState { SteamId = peer };
			_peers[peer] = state;
		}

		return state;
	}

	private static PeerHealthSnapshot BuildSnapshot(PeerHealthState state, bool forRate = false)
	{
		var denominator = state.PingsCompleted + state.PingsLost;
		var lossPercent = denominator == 0 ? 0f : state.PingsLost * 100f / denominator;
		var average = state.AverageRttMs;
		if (forRate)
		{
			// Keep the long average and cumulative losses for diagnostics. One stalled
			// loading frame must not cap a recovered connection for sixteen probes.
			var count = state.RttSamples.Count;
			if (count >= 2)
			{
				average = (state.RttSamples[count - 1] + state.RttSamples[count - 2]) / 2f;
			}

			lossPercent = state.RecentLossPercent;
		}

		return new PeerHealthSnapshot(
			state.SteamId,
			state.LastRttMs,
			average,
			state.JitterMs,
			state.PingsSent,
			state.PingsCompleted,
			state.PingsLost,
			lossPercent);
	}

	internal sealed record PeerHealthSnapshot(
		ulong SteamId,
		float LastRttMs,
		float AverageRttMs,
		float JitterMs,
		int PingsSent,
		int PingsCompleted,
		int PingsLost,
		float LossPercent);

	private sealed class PeerHealthState
	{
		public ulong SteamId;
		public long PendingPingTicks = -1;
		public long PendingPingSentMs = -1;
		public float LastRttMs = -1f;
		public float AverageRttMs = -1f;
		public float JitterMs;
		public int PingsSent;
		public int PingsCompleted;
		public int PingsLost;
		public List<float> RttSamples = [];
		private readonly Queue<bool> _recent = new();
		private int _lost;

		internal float RecentLossPercent => _recent.Count == 0 ? 0f : _lost * 100f / _recent.Count;

		internal void ObserveProbe(bool lost)
		{
			if (_recent.Count == RateProbeWindow && _recent.Dequeue())
			{
				_lost--;
			}

			_recent.Enqueue(lost);
			if (lost)
			{
				_lost++;
			}
		}
	}
}
