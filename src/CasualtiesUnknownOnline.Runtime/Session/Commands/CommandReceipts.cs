using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Time;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>Hold the host's result until each selected body has actually tried the action.</summary>
public sealed class CommandReceipts : ISessionReset, IDisposable
{
	private sealed record Batch(ulong Actor, string Verb, WorldGenerationMsg Generation, long Deadline, ConsoleAnswer Result, HashSet<ulong> Waiting, string? ModId)
	{
		internal List<ulong> Applied { get; } = [];
		internal bool Partial { get; set; }
	}

	private const int MaximumOutstanding = 256;
	private const int TimeoutMs = 30_000;
	private readonly Dictionary<ulong, Batch> _pending = [];
	private readonly ISessionControl _session;
	private readonly ITimeSource _time;
	private readonly CommandRelayHub _relay;
	private ulong _nextId;

	public CommandReceipts(ISessionControl session, ITimeSource time, CommandRelayHub relay)
	{
		_session = session;
		_time = time;
		_relay = relay;
		relay.Expiring += Expire;
		_session.MemberRemoved += Leave;
		_session.SessionEnded += ResetSessionState;
	}

	internal ConsoleAnswer Run(ulong actor, string verb, WorldGenerationMsg generation, IEnumerable<ulong> targets,
		ConsoleAnswer result, Func<ulong, ulong, bool> applyOrSend, string? modId = null)
	{
		var selected = targets.Distinct().ToArray();
		if (selected.Length == 1 && selected[0] == _session.LocalSteamId)
		{
			return applyOrSend(selected[0], 0) ? result : Failure(verb, selected[0], false);
		}

		if (selected.Length == 0 || _pending.Count >= MaximumOutstanding)
		{
			return ConsoleAnswer.Refused("This player or world is not ready.", "travel.unavailable");
		}

		var id = ++_nextId;
		var batch = new Batch(actor, verb, generation, _time.NowMs + TimeoutMs, result, [.. selected], modId);
		_pending.Add(id, batch);
		foreach (var target in selected)
		{
			var accepted = applyOrSend(target, id);
			if (!accepted || target == _session.LocalSteamId)
			{
				Finish(id, batch, target, accepted);
			}
		}

		return ConsoleAnswer.Silent;
	}

	internal void Accept(ulong sender, CommandAppliedMsg result, WorldGenerationMsg? generation)
	{
		if (_session is not { Role: SessionRole.Host, SessionActive: true } || sender == _session.LocalSteamId
			|| !_pending.TryGetValue(result.ReceiptId, out var batch) || batch.ModId != result.ModId || generation is null
			|| generation.RunEpoch != batch.Generation.RunEpoch || generation.LayerIndex != batch.Generation.LayerIndex)
		{
			return;
		}

		var expired = _time.NowMs >= batch.Deadline;
		Finish(result.ReceiptId, batch, sender, result.Applied && !expired, expired);
	}

	private void Finish(ulong id, Batch batch, ulong target, bool applied, bool timeout = false)
	{
		if (!batch.Waiting.Remove(target))
		{
			return;
		}

		if (applied)
		{
			batch.Applied.Add(target);
		}
		else
		{
			batch.Partial = true;
			_relay.Feedback.Complete(batch.Actor, Failure(batch.Verb, target, timeout));
		}

		if (batch.Waiting.Count > 0 || !_pending.Remove(id))
		{
			return;
		}

		if (!batch.Partial)
		{
			_relay.Feedback.Complete(batch.Actor, batch.Result);
			return;
		}

		foreach (var player in batch.Applied)
		{
			_relay.Feedback.Complete(batch.Actor, ConsoleAnswer.Ok($"Applied /{batch.Verb}.", "native.applied",
				batch.Verb, player.ToString(CultureInfo.InvariantCulture)));
		}
	}

	private static ConsoleAnswer Failure(string verb, ulong target, bool timeout) =>
		timeout
			? ConsoleAnswer.Refused($"Could not confirm /{verb}.", "command.owner_timeout", verb, target.ToString(CultureInfo.InvariantCulture))
			: ConsoleAnswer.Refused($"Could not apply /{verb}.", "command.owner_failed", verb, target.ToString(CultureInfo.InvariantCulture));

	private void Expire(long now)
	{
		if (_pending.Count == 0)
		{
			return;
		}

		foreach (var entry in _pending.Where(entry => now >= entry.Value.Deadline).ToArray())
		{
			foreach (var target in entry.Value.Waiting.ToArray())
			{
				Finish(entry.Key, entry.Value, target, false, timeout: true);
			}
		}
	}

	private void Leave(ulong player)
	{
		foreach (var entry in _pending.ToArray())
		{
			if (entry.Value.Actor == player)
			{
				_pending.Remove(entry.Key);
			}
			else
			{
				Finish(entry.Key, entry.Value, player, false, timeout: true);
			}
		}
	}

	public void ResetSessionState() => _pending.Clear();

	public void Dispose()
	{
		_relay.Expiring -= Expire;
		_session.MemberRemoved -= Leave;
		_session.SessionEnded -= ResetSessionState;
	}
}
