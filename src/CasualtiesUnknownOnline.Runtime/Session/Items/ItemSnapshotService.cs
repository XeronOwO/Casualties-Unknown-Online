using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Protocol.Wire;
using CasualtiesUnknownOnline.Runtime.Session.World;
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
	ILogger log,
	INativeWorldFacts? native = null)
{
	private readonly ISessionControl _session = session;
	private readonly Func<IReadOnlyCollection<WorldItem>> _worldItems = worldItems;
	private readonly IKernelProtocolControl _kernelProtocol = kernelProtocol;
	private readonly ILogger _log = log;
	private bool _generationPending = true;

	// Reset and restore temporarily expose a table that is still being built. Once complete, even
	// an empty table is authoritative and must clear the guest's local generation or stale last item.
	internal void BeginGeneration() => _generationPending = true;
	internal void CompleteGeneration() => _generationPending = false;

	public event Action<IReadOnlyList<WorldItem>>? ItemSnapshotReceived;

	public event Action<IReadOnlyList<WorldItem>, ulong>? WorldItemsSnapshotReceived;

	public void FireItemSnapshotReceived(ulong sender, IReadOnlyList<WorldItem> items)
	{
		_log.LogInformation("World-item snapshot received ({Count} items).", items.Count);
		ItemSnapshotReceived?.Invoke(items);
	}

	internal void FireWorldItemsSnapshotReceived(IReadOnlyList<WorldItem> items, ulong revision)
		=> WorldItemsSnapshotReceived?.Invoke(items, revision);

	public void SendItemSnapshot(ulong targetSteamId)
	{
		if (_session.Role != SessionRole.Host || _generationPending)
		{
			return;
		}

		var entries = _worldItems();
		_kernelProtocol.SendItemStateStreamTo(
			targetSteamId,
			[.. entries.Select(item => WorldItemConditions.Snapshot(item, native))],
			WirePayloadType.ItemSnapshotStream,
			reliable: true);
		_log.LogInformation("Sent world-item snapshot ({Count} items) to {Peer}.", entries.Count, targetSteamId);
	}

	/// <summary>
	/// Host only: periodically re-send the full table over the unreliable
	/// channel — drops are harmless (the next tick overwrites; the receiver
	/// reconciles), and settled items get their drifted positions re-aligned.
	/// Delivered to the in-world members only: the table is a world fact, and a
	/// member in the menu has no world scene to apply it to (batch 20261002-h).
	/// </summary>
	public void SendPeriodicItemSnapshot(IReadOnlyList<ulong>? recipients = null)
	{
		if (_session.Role != SessionRole.Host || _generationPending || !_session.SessionActive)
		{
			return;
		}

		var targets = _session.InWorldRemoteSteamIds()
			.Where(peer => recipients is null || recipients.Contains(peer)).ToList();
		if (targets.Count == 0)
		{
			_log.LogDebug("[ItemKeyframe] skipped: no in-world member to deliver {Count} item(s) to.", _worldItems().Count);
			return;
		}

		var entries = _worldItems();
		_kernelProtocol.BroadcastItemStateStreamTo(
			targets,
			[.. entries.Select(item => item.ParentItemId == 0
				? WireItemStateMapper.ToWire(item) : WorldItemConditions.Snapshot(item, native))],
			WirePayloadType.ItemSnapshotStream,
			reliable: false);
		_log.LogDebug("[ItemKeyframe] sent {Count} item(s) to {Targets} in-world member(s).", entries.Count, targets.Count);
	}
}
