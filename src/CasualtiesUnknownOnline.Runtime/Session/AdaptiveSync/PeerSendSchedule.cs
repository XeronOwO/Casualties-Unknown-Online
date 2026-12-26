using System;
using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.Session.AdaptiveSync;

/// <summary>Each recipient has its own send clock and history. The returned list lasts until the next update.</summary>
internal sealed class PeerSendSchedule<T>(AdaptiveStreamId stream) where T : new()
{
	private sealed class Recipient
	{
		internal readonly PeriodicSendSchedule Timer = new();
		internal readonly T State = new();
		internal int Seen;
	}

	private readonly Dictionary<ulong, Recipient> _peers = [];
	private readonly List<ulong> _due = [];
	private readonly List<ulong> _departed = [];
	private int _generation;

	internal T this[ulong peer] => _peers[peer].State;

	internal IReadOnlyList<ulong> Due(long nowMs, AdaptiveStreamRateService rates, IEnumerable<ulong> peers)
	{
		_due.Clear();
		_generation++;
		var seen = 0;
		foreach (var peer in peers)
		{
			if (!_peers.TryGetValue(peer, out var recipient))
			{
				recipient = new Recipient();
				_peers.Add(peer, recipient);
			}

			recipient.Seen = _generation;
			seen++;
			if (recipient.Timer.TryTake(nowMs, rates, stream, peer))
			{
				_due.Add(peer);
			}
		}

		if (seen < _peers.Count)
		{
			_departed.Clear();
			foreach (var pair in _peers)
			{
				if (pair.Value.Seen != _generation)
				{
					_departed.Add(pair.Key);
				}
			}

			foreach (var peer in _departed)
			{
				_peers.Remove(peer);
			}
		}

		return _due;
	}

	// Make the next update due without dropping the recipient's delta history.
	internal void ExpediteWhen(Predicate<T> needsUpdate)
	{
		foreach (var peer in _peers.Values)
		{
			if (needsUpdate(peer.State))
			{
				peer.Timer.Reset();
			}
		}
	}

	internal void Remove(ulong peer) => _peers.Remove(peer);

	internal void Reset()
	{
		_peers.Clear();
		_due.Clear();
		_departed.Clear();
	}
}
