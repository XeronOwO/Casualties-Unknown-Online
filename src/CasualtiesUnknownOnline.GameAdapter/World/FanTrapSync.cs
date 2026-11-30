using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

internal sealed class FanTrapSync(ISessionControl session, IEntitySyncControl entities, ItemUseSync itemUse)
{
	internal bool HasRemoteViewer(Vector2 position, Vector2 halfExtent)
	{
		var players = entities.RemotePlayers;
		for (var i = 0; i < players.Count; i++)
		{
			var player = players[i];
			if (player.StateReceivedMs >= 0 && player.Alive && session.IsRemoteInWorld(player.SteamId)
				&& Mathf.Abs(player.Position.X - position.x) <= halfExtent.x
				&& Mathf.Abs(player.Position.Y - position.y) <= halfExtent.y)
			{
				return true;
			}
		}

		return false;
	}

	internal void ReportWorldItemHit(Item item)
	{
		if (ItemWorldSync.IsStandaloneWorldItem(item) && !ItemWorldSync.HasPendingConditionDestroy(item))
		{
			itemUse.OnItemStateChanged(item);
		}
		// A fatal hit goes through Item.Update's native destruction and the host's ordinary destroy commit.
	}
}
