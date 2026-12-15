using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>
/// Kernel-backed projection for the WorldEntities opened-entity facts.
/// Host writes commit through the kernel; guests rebuild from checkpoints via
/// <see cref="WorldEntityKernelProjection"/>.
/// </summary>
public sealed class OpenedEntityRegistry(
	ISessionControl session,
	ItemKernelAuthority kernelAuthority,
	IItemControl items)
{
	private readonly ISessionControl _session = session;
	private readonly ItemKernelAuthority _kernelAuthority = kernelAuthority;

	internal bool TryOpen(ulong opener, EntityPosition target, IReadOnlyList<TrapDropEntryMsg> drops,
		Func<EntityPosition, IReadOnlyList<TrapDropEntryMsg>, bool>? checkLive)
	{
		var remote = opener != _session.LocalSteamId;
		if (_session.Role == SessionRole.Host && (_kernelAuthority.QueryWorldEntities() ?? WorldEntityState.Empty).CanOpen(target)
			&& BuildingDropClaims.AreFresh(items, drops) && (!remote || checkLive?.Invoke(target, drops) == true)
			&& Commit(opener, target, drops))
		{
			return true;
		}

		if (remote && _session.Role == SessionRole.Host)
		{
			BuildingDropClaims.RejectUncommitted(items, opener, drops);
		}
		return false;
	}

	private bool Commit(ulong opener, EntityPosition target, IReadOnlyList<TrapDropEntryMsg> drops)
	{
		if (drops.Count == 0)
		{
			return Report(target);
		}

		var host = new ActorId(_session.LocalSteamId);
		var epoch = _kernelAuthority.CurrentRunEpoch;
		var commands = new List<GameCommand>(drops.Count + 1)
		{
			new RecordOpenedEntityCommand(_kernelAuthority.NextOperationId(), host, epoch, AuthorityKind.HostOnly, target),
		};
		BuildingDropClaims.AddSpawns(_kernelAuthority, commands, opener, drops);
		var batch = new CompositeGameCommand(_kernelAuthority.NextOperationId(), host, epoch, AuthorityKind.HostOnly, commands);
		return _kernelAuthority.TryExecuteCommand(batch, host.Value, out _, out _);
	}

	/// <summary>Host only: record an opened entity by committing a kernel command.</summary>
	public bool Report(EntityPosition target) => _session.Role == SessionRole.Host
		&& _kernelAuthority.TryRecordOpenedEntity(_session.LocalSteamId, target, out _, out _);

	/// <summary>Host only: a new world layer is generating — the kernel table starts empty again.</summary>
	public void Reset()
	{
		if (_session.Role != SessionRole.Host)
		{
			return;
		}

		_kernelAuthority.TryResetWorldEntities(_session.LocalSteamId, out _, out _);
	}
}
