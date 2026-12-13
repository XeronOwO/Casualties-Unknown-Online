using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Protocol.Wire;
using Microsoft.Extensions.Logging;
using CasualtiesUnknownOnline.Application.Kernel;

namespace CasualtiesUnknownOnline.Runtime.Session.Items;

/// <summary>
/// Reliable world entry and periodic in-world item reconciliation. Generation decisions belong to the run.
/// </summary>
public sealed class ItemSnapshotService(
	ISessionControl session,
	Func<IReadOnlyCollection<WorldItem>> worldItems,
	IKernelProtocolControl kernelProtocol,
	ILogger log)
{
	private readonly ISessionControl _session = session;
	private readonly Func<IReadOnlyCollection<WorldItem>> _worldItems = worldItems;
	private readonly IKernelProtocolControl _kernelProtocol = kernelProtocol;
	private readonly ILogger _log = log;

	public event Action<IReadOnlyList<WorldItem>>? ItemSnapshotReceived;

	public event Action<IReadOnlyList<WorldItem>>? WorldItemsSnapshotReceived;

	public void FireItemSnapshotReceived(ulong sender, IReadOnlyList<WorldItem> items)
	{
		_log.LogInformation("World-item snapshot received ({Count} items).", items.Count);
		ItemSnapshotReceived?.Invoke(items);
	}

	public void FireWorldItemsSnapshotReceived(ulong sender, IReadOnlyList<WorldItem> items)
		=> WorldItemsSnapshotReceived?.Invoke(items);

	public void SendItemSnapshot(ulong targetSteamId)
	{
		if (_session.Role != SessionRole.Host || _worldItems().Count == 0)
		{
			return;
		}

		_kernelProtocol.SendItemStateStreamTo(
			targetSteamId,
			[.. _worldItems().Select(WireItemStateMapper.ToWire)],
			WirePayloadType.ItemSnapshotStream,
			reliable: true);
		_log.LogInformation("Sent world-item snapshot ({Count} items) to {Peer}.", _worldItems().Count, targetSteamId);
	}

	/// <summary>
	/// Host only: periodically re-send the full table over the unreliable
	/// channel — drops are harmless (the next tick overwrites; the receiver
	/// reconciles), and settled items get their drifted positions re-aligned.
	/// Delivered to the in-world members only: the table is a world fact, and a
	/// member in the menu has no world scene to apply it to (batch 20261002-h).
	/// </summary>
	public void SendPeriodicItemSnapshot()
	{
		if (_session.Role != SessionRole.Host || _worldItems().Count == 0 || !_session.SessionActive)
		{
			return;
		}

		var targets = _session.InWorldRemoteSteamIds().ToList();
		if (targets.Count == 0)
		{
			_log.LogDebug("[ItemKeyframe] skipped: no in-world member to deliver {Count} item(s) to.", _worldItems().Count);
			return;
		}

		_kernelProtocol.BroadcastItemStateStreamTo(
			targets,
			[.. _worldItems().Select(WireItemStateMapper.ToWire)],
			WirePayloadType.ItemSnapshotStream,
			reliable: false);
		_log.LogDebug("[ItemKeyframe] sent {Count} item(s) to {Targets} in-world member(s).", _worldItems().Count, targets.Count);
	}
}
