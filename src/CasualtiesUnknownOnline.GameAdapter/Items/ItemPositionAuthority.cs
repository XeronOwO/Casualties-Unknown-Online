using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Protocol.Wire;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.AdaptiveSync;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Items;

/// <summary>
/// Host-side world-item position authority: the host's physics is the single
/// simulation. Its 10 Hz position stream (EVERY standalone world item,
/// sleeping included) feeds the guests' local simulations — they simulate the
/// same trajectory and the stream soft-corrects (velocity sync + snap past a
/// threshold, see <see cref="ItemPositionFollow"/>). The 5 s keyframe
/// refreshes the authoritative table before re-sending it. The host's role
/// gate lives in the caller (GameAdapter dispatches by session mode);
/// IItemControl re-checks on send. The settled throttle (which items ride the
/// 1 Hz round — <see cref="SettledStreamThrottle"/>) is pure; this class is
/// the scene-read shell. The send rates now come from the shared adaptive
/// rate service so network pressure can lower the 10 Hz movement stream and
/// lengthen the 5 s keyframe fallback. Both streams target the in-world
/// members only: the table and the moves are world facts, and a member in the
/// menu has no world scene to apply them to (batch 20261002-h).
/// </summary>
internal sealed class ItemPositionAuthority(
	IItemControl items,
	ISessionControl session,
	AdaptiveStreamRateService adaptiveRates)
{
	private readonly IItemControl _items = items;
	private readonly ISessionControl _session = session;
	private readonly AdaptiveStreamRateService _adaptiveRates = adaptiveRates;

	private long _nextItemMoveMs;
	private long _nextItemSnapshotMs;

	private readonly SettledStreamThrottle _throttle = new();

	internal void Update()
	{
		var now = Environment.TickCount;
		if (now >= _nextItemMoveMs)
		{
			_nextItemMoveMs = now + _adaptiveRates.GetSendIntervalMs(
				AdaptiveStreamId.WorldItemMoveStream,
				_session.InWorldRemoteSteamIds());
			SendMovingItemMoves();
		}

		if (now >= _nextItemSnapshotMs)
		{
			_nextItemSnapshotMs = now + _adaptiveRates.GetSendIntervalMs(
				AdaptiveStreamId.WorldItemSnapshotStream,
				_session.InWorldRemoteSteamIds());
			RefreshWorldItemStates();
			_items.SendPeriodicItemSnapshot();
		}
	}

	internal void ResetSessionState()
	{
		_nextItemMoveMs = 0;
		_nextItemSnapshotMs = 0;
		_throttle.Reset();
	}

	/// <summary>
	/// Broadcast every world item's authoritative position (10 Hz, unreliable —
	/// a lost tick is overwritten by the next), moving and settled alike, but a
	/// SETTLED item (at rest below the noise floor) re-aligns at 1 Hz instead.
	/// Throttling, never filtering: the "filter sleeping items" attempt REMOVED
	/// them from the stream and a settled copy diverged again (the keyframe
	/// kept yanking it back — "bounces back every few seconds"); a settled item
	/// still rides the stream, just at 1/10 the rate — its payload is identical
	/// every tick anyway. A host-side physics nudge (earthquake, a push) makes
	/// it moving again and it is back on the full rate within a second.
	/// </summary>
	private void SendMovingItemMoves()
	{
		var entries = new List<WireItemMoveEntry>();
		_throttle.BeginPump();
		foreach (var item in Item.allItems)
		{
			var idComp = item.GetComponent<ItemInstanceId>();
			if (idComp == null || idComp.Id == 0 || !ItemWorldSync.IsStandaloneWorldItem(item)) // Unity object — ==
			{
				continue;
			}

			// At rest: velocity below the noise floor AND no spin. The guest
			// copy simulates locally and stops by itself, so the 1 Hz re-align
			// only has to close the residual gap (and catch host-side nudges).
			// The motion→rest edge forces one immediate tick (the throttle's
			// first send for a settled id).
			var (vx, vy, spin) = ReadMotion(item.rb);
			var settled = ItemMotionState.IsSettled(vx * vx + vy * vy, Mathf.Abs(spin));
			if (!_throttle.ShouldSend(idComp.Id, settled))
			{
				continue;
			}

			var pos = item.transform.position;
			entries.Add(new WireItemMoveEntry
			{
				ItemId = idComp.Id,
				X = pos.x,
				Y = pos.y,
				VelX = vx,
				VelY = vy,
				Rotation = item.transform.eulerAngles.z,
				AngularVelocity = spin,
			});
		}

		_items.SendItemMove(entries);
	}

	private static (float X, float Y, float Spin) ReadMotion(Rigidbody2D rb)
	{
		var velocity = rb.velocity;
		return ItemMotionState.ForStream(velocity.x, velocity.y, rb.angularVelocity, rb.simulated);
	}

	/// <summary>Push every world item's live state into the authoritative table
	/// before the periodic keyframe — the entries otherwise hold the
	/// spawn-time positions and the keyframe would yank settled items around.
	/// The host's physics is the single position authority (the guests' copies
	/// follow the position stream), so the table always mirrors it.</summary>
	private void RefreshWorldItemStates()
	{
		foreach (var item in Item.allItems)
		{
			var idComp = item.GetComponent<ItemInstanceId>();
			if (idComp == null || idComp.Id == 0 || !ItemWorldSync.IsStandaloneWorldItem(item)
				|| ItemWorldSync.HasPendingConditionDestroy(item)) // Unity object — ==
			{
				continue;
			}

			var (vx, vy, _) = ReadMotion(item.rb);
			_items.RefreshItemState(idComp.Id,
				new NetVector2(item.transform.position.x, item.transform.position.y),
				new NetVector2(vx, vy),
				item.transform.eulerAngles.z,
				item.condition); // decay advances on the host too — the keyframe carries the CURRENT condition or the peers re-align to a stale one
		}
	}
}
