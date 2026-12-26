using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.EntitySync;

/// <summary>
/// A notice may precede the guest's enemy copy. Claim the sequence on arrival
/// so a duplicate cannot deal damage later, even after a miss or a timeout.
/// </summary>
public sealed class EnemyAttackLedger
{
	private const int BindingWindowMs = 250;
	private const int Capacity = 128;
	private readonly Dictionary<NetworkEntityId, uint> _lastReceived = [];
	private readonly List<(NetworkEntityId Id, EnemyAttackMsg Attack, long ReceivedMs)> _pending = [];

	public bool HasPending => _pending.Count > 0;

	public void Receive(EnemyAttackMsg attack, long nowMs)
	{
		var id = attack.EnemyId.ToNetworkEntityId();
		if (!ShouldJudge(id, attack.AttackSeq))
		{
			return;
		}

		if (_pending.Count == Capacity)
		{
			_pending.RemoveAt(0);
		}
		_pending.Add((id, attack, nowMs));
	}

	public void Drain(long nowMs, Func<NetworkEntityId, bool> bound, Action<EnemyAttackMsg> judge)
	{
		for (var i = 0; i < _pending.Count;)
		{
			var (id, attack, receivedMs) = _pending[i];
			var age = unchecked((int)(nowMs - receivedMs));
			if (age is < 0 or >= BindingWindowMs)
			{
				_pending.RemoveAt(i);
				continue;
			}
			if (!bound(id))
			{
				i++;
				continue;
			}

			// Remove before invoking game code, including any nested callbacks.
			_pending.RemoveAt(i);
			judge(attack);
		}
	}

	public void Remove(NetworkEntityId enemyId) => _pending.RemoveAll(entry => entry.Id == enemyId);

	public void ClearPending() => _pending.Clear();

	public void Reset()
	{
		ClearPending();
		_lastReceived.Clear();
	}

	public bool ShouldJudge(NetworkEntityId enemyId, uint attackSeq)
	{
		if (attackSeq == 0)
		{
			return false;
		}

		if (_lastReceived.TryGetValue(enemyId, out var lastJudged) && attackSeq <= lastJudged)
		{
			return false;
		}

		_lastReceived[enemyId] = attackSeq;
		return true;
	}
}
