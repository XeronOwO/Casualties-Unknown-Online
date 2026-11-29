using System;
using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.Entities;

namespace CasualtiesUnknownOnline.Runtime.Session.EntitySync;

/// <summary>Allocates new enemy IDs beside the live and terminal IDs a checkpoint retains.</summary>
internal sealed class EnemyIdAllocator
{
	private ulong _epoch;
	private uint _next;

	internal void Start(ulong epoch) => _epoch = epoch;
	internal NetworkEntityId Allocate() => new(_epoch, _next++, 0);

	internal void Reserve(EnemyStateTable? table)
	{
		if (table is null)
		{
			return;
		}

		var ids = table.Enemies.Select(enemy => enemy.EntityId).Concat(table.Removed).ToLookup(id => id.Epoch);
		var next = ids[_epoch].Select(id => (ulong)id.Counter + 1).DefaultIfEmpty().Max();
		if (next > uint.MaxValue)
		{
			do
			{
				_epoch++;
			} while (ids.Contains(_epoch));
			_next = 0;
		}
		else
		{
			_next = Math.Max(_next, (uint)next);
		}
	}
}
