using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter;

/// <summary>
/// Game-backed direct player-interaction visibility oracle. It resolves the two
/// players' world positions from the authoritative entity stream (the local
/// body when available) and runs the same Ground-only linecast the vanilla
/// pickup check uses. Missing evidence is deliberately NOT treated as a block:
/// the gate only stops an action when a wall is confirmed between the pair,
/// keeping the accept-first/no-missing-sync-blocking model intact.
/// </summary>
public sealed class PlayerInteractionVisibility(
	ISessionControl session,
	IEntitySyncControl entities,
	IWorldControl world,
	ILogger<PlayerInteractionVisibility> log) : IPlayerInteractionVisibility
{
	private readonly ISessionControl _session = session;
	private readonly IEntitySyncControl _entities = entities;
	private readonly ILogger<PlayerInteractionVisibility> _log = log;

	public bool HasLineOfSight(ulong observerSteamId, ulong targetSteamId)
	{
		if (world.Story.HasDeparted(observerSteamId) || world.Story.HasDeparted(targetSteamId))
		{
			return false;
		}

		if (!TryGetPosition(observerSteamId, out var observer)
			|| !TryGetPosition(targetSteamId, out var target))
		{
			_log.LogDebug(
				"[Visibility] no world position for {Observer}/{Target} — interaction not blocked by visibility.",
				observerSteamId, targetSteamId);
			return true;
		}

		var hit = Physics2D.Linecast(observer, target, LayerMask.GetMask("Ground"));
		if (hit)
		{
			// Two bodies standing on top of each other have no wall between them, but a
			// zero-length linecast can still land on the floor cell their feet share (the
			// engine reports the hosts' own body position and the member's synced entity
			// position a few centimetres apart). The row that put the pair together read
			// "it still stands 0.0 units away, and the host's own line of sight reads
			// blocked" at (7.5,454.9) on 2026-11-26 01:07 (`.acceptance/sc-6`), and wf-7
			// read the same at 0.0 units. The gate exists to stop an interaction THROUGH a
			// wall, so a pair inside one body width is never blocked by it.
			var gap = Vector2.Distance(observer, target);
			if (gap <= 0.9f)
			{
				_log.LogDebug(
					"[Visibility] clear {Observer} → {Target}: the pair is {Gap:F2} units apart, inside one body width.",
					observerSteamId, targetSteamId, gap);
				return true;
			}

			_log.LogDebug(
				"[Visibility] blocked {Observer} → {Target} by ground at ({HitX:F1},{HitY:F1}).",
				observerSteamId, targetSteamId, hit.point.x, hit.point.y);
			return false;
		}

		_log.LogDebug("[Visibility] clear {Observer} → {Target}.", observerSteamId, targetSteamId);
		return true;
	}

	private bool TryGetPosition(ulong steamId, out Vector2 position)
	{
		if (steamId == _session.LocalSteamId)
		{
			var body = PlayerCamera.main != null ? PlayerCamera.main.body : null; // Unity object — ==
			if (body != null) // Unity object — ==
			{
				position = body.transform.position;
				return true;
			}
		}

		var entity = steamId == _session.LocalSteamId
			? _entities.LocalPlayer
			: _entities.GetRemotePlayer(steamId);
		if (entity is null)
		{
			position = default;
			return false;
		}

		position = new Vector2(entity.Position.X, entity.Position.Y);
		return true;
	}
}
