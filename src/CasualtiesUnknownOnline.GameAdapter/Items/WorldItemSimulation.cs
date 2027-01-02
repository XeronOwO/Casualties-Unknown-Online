using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Items;

/// <summary>World-item physics stays active near in-world players even when the host does not render their chunk.</summary>
internal sealed class WorldItemSimulation(ISessionControl session, IEntitySyncControl entities, ItemUseSync itemUse)
{
	private const float FanSweepReach = 6.5f;
	private readonly List<Vector2> _viewerPositions = [];
	private int _viewerFrame = -1;
	private Vector2 _halfExtent;

	internal bool HasRemoteViewer(Vector2 position)
	{
		RefreshViewers();
		foreach (var viewer in _viewerPositions)
		{
			if (Mathf.Abs(viewer.x - position.x) <= _halfExtent.x && Mathf.Abs(viewer.y - position.y) <= _halfExtent.y)
			{
				return true;
			}
		}

		return false;
	}

	internal bool HasRemoteWithin(Vector2 position, float distance)
	{
		RefreshViewers();
		foreach (var viewer in _viewerPositions)
		{
			if ((viewer - position).sqrMagnitude < distance * distance)
			{
				return true;
			}
		}
		return false;
	}

	internal bool ShouldSimulate(Item item) => HasRemoteViewer(item.transform.position) && ItemWorldSync.IsStandaloneWorldItem(item);

	private void RefreshViewers()
	{
		var frame = Time.frameCount;
		if (_viewerFrame == frame)
		{
			return;
		}

		_viewerFrame = frame;
		_viewerPositions.Clear();
		var players = entities.RemotePlayers;
		if (players.Count == 0 || Camera.main is not { } camera || camera == null) // Unity object — ==
		{
			return;
		}

		// Include blade reach at the edge of a member's view so an active fan can still find its target.
		_halfExtent = new Vector2(camera.orthographicSize * camera.aspect, camera.orthographicSize) + Vector2.one * FanSweepReach;
		for (var i = 0; i < players.Count; i++)
		{
			var player = players[i];
			if (player.StateReceivedMs >= 0 && player.Alive && session.IsRemoteInWorld(player.SteamId))
			{
				_viewerPositions.Add(new Vector2(player.Position.X, player.Position.Y));
			}
		}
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
