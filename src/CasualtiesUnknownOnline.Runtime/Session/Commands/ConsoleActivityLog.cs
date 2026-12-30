using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Time;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>Local, participant-only record of settled actions. It never publishes to the chat channel.</summary>
internal sealed class ConsoleActivityLog : IDisposable, ISessionReset
{
	private const int Capacity = 100;
	private readonly ISessionControl _session;
	private readonly ITimeSource _time;
	private readonly ItemKernelAuthority _kernel;
	private readonly List<ConsoleLine> _lines = [];
	private readonly HashSet<(RunEpoch, ulong)> _seen = [];
	private readonly Queue<(RunEpoch, ulong)> _order = new();
	private RunEpoch _checkpointEpoch;
	private ulong _checkpointRevision;

	public ConsoleActivityLog(ISessionControl session, ITimeSource time, ItemKernelAuthority kernel)
	{
		_session = session;
		_time = time;
		_kernel = kernel;
		kernel.BatchCommitted += OnCommitted;
		kernel.BatchApplied += OnApplied;
		kernel.CheckpointRestored += OnRestored;
		session.SessionEnded += ResetSessionState;
	}

	internal IReadOnlyList<ConsoleLine> Lines => _lines;

	public void Dispose()
	{
		_kernel.BatchCommitted -= OnCommitted;
		_kernel.BatchApplied -= OnApplied;
		_kernel.CheckpointRestored -= OnRestored;
		_session.SessionEnded -= ResetSessionState;
	}

	internal void Clear() => _lines.Clear();

	public void ResetSessionState()
	{
		Clear();
		_seen.Clear();
		_order.Clear();
		_checkpointEpoch = default;
		_checkpointRevision = 0;
	}

	private void OnRestored(GameCheckpoint checkpoint)
	{
		_checkpointEpoch = checkpoint.RunEpoch;
		_checkpointRevision = checkpoint.GlobalRevision;
	}

	private void OnCommitted(CommittedBatch batch)
	{
		if (_session.Role == SessionRole.Host)
		{
			Record(batch);
		}
	}

	private void OnApplied(CommittedBatch batch)
	{
		if (_session.Role == SessionRole.Guest)
		{
			Record(batch);
		}
	}

	internal void Record(CommittedBatch batch)
	{
		if (!_session.SessionActive || !_session.LocalInWorld ||
			(batch.RunEpoch == _checkpointEpoch && batch.GlobalRevision <= _checkpointRevision))
		{
			return;
		}

		// Nested host commits can be delivered out of order. Remember batches that actually produced lines.
		var identity = (batch.RunEpoch, batch.GlobalRevision);
		var recorded = false;
		foreach (var entry in batch.Events)
		{
			var key = ActivityKey(entry);
			if (key.Length == 0)
			{
				continue;
			}

			switch (entry)
			{
				case PlayerInventoryTransferEvent transfer:
					Add(transfer.FromSteamId, transfer.ToSteamId, key, transfer.Item.Identity.DefinitionId);
					break;
				case PlayerHealResultEvent heal:
					Add(heal.OperatorSteamId == 0 ? heal.HealerSteamId : heal.OperatorSteamId, heal.TargetSteamId, key);
					break;
				case PlayerItemUseResultEvent use:
					Add(use.OperatorSteamId == 0 ? use.UserSteamId : use.OperatorSteamId, use.TargetSteamId, key, use.WornItem?.Identity.DefinitionId);
					break;
			}
		}

		void Add(ulong from, ulong to, string key, string? item = null)
		{
			if (from == 0 || to == 0 || from == to || (from != _session.LocalSteamId && to != _session.LocalSteamId))
			{
				return;
			}

			if (!recorded)
			{
				if (!_seen.Add(identity))
				{
					return;
				}

				recorded = true;
				_order.Enqueue(identity);
				if (_order.Count > Capacity)
				{
					_seen.Remove(_order.Dequeue());
				}
			}

			var sender = ConsolePlayerName.Capture(_session, from);
			var target = ConsolePlayerName.Capture(_session, to);
			string[] args = item is null ? [sender.Label(null), target.Label(null)] : [sender.Label(null), target.Label(null), item];
			_lines.Add(new ConsoleLine(ConsoleLineKind.Info, $"{args[0]} -> {args[1]}: {item ?? key}", _time.UtcNowTicks, false, key, args)
			{
				LocalizedArgs = lookup => item is null ? [sender.Render(lookup), target.Render(lookup)] : [sender.Render(lookup), target.Render(lookup), item],
			});
			if (_lines.Count > Capacity)
			{
				_lines.RemoveAt(0);
			}
		}
	}

	private static string ActivityKey(GameEvent entry)
	{
		// A native action request, item-only settlement or unverified rebuilder payment isn't a confirmed effect.
		return entry switch
		{
			PlayerInventoryTransferEvent transfer => transfer.Returned ? "console.activity.returned" : "console.activity.transfer",
			PlayerHealResultEvent => "console.activity.heal",
			PlayerItemUseResultEvent use when use.TargetEatsTheItem || use.TargetRunsLimbAction || use.FleshRebuilder != null => "",
			PlayerItemUseResultEvent { WornItem: not null } => "console.activity.wear",
			PlayerItemUseResultEvent { BloodVolumeAfterDraw: not null } => "console.activity.draw",
			PlayerItemUseResultEvent { DrinkDose.Count: > 0 } => "console.activity.drink",
			PlayerItemUseResultEvent { AppliedDose.Count: > 0 } => "console.activity.topical",
			_ => "",
		};
	}
}
