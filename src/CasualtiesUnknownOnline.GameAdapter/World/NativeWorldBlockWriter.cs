using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session.World;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>Writes native world cells without resolving the mod-owned command vocabulary.</summary>
internal sealed class NativeWorldBlockWriter : IWorldBlockWritePort
{
	public void Write(DamagedBlock cell)
	{
		var world = WorldGeneration.world;
		var pos = new Vector2Int(cell.X, cell.Y);
		if (cell.Background)
		{
			WorldBackgroundTiles.Write(world, pos, cell.Block);
			return;
		}

		using (CallContext.Enter(CallContext.Origin.BlockEdit))
		{
			BlockDamageCleaner.ClearForAirWrite(world, pos);
			world.SetBlock(pos, cell.Block);
		}
	}
}
