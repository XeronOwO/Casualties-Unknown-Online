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
/// simulation. Its real-time position stream (EVERY standalone world item,
/// sleeping included) feeds the guests' local simulations — they simulate the
/// same trajectory and the stream soft-corrects (velocity sync + snap past a
/// threshold, see <see cref="ItemPositionFollow"/>). The 5 s keyframe
/// refreshes the authoritative table before re-sending it. The host's role
/// gate lives in the caller (GameAdapter dispatches by session mode);
/// IItemControl re-checks on send. The settled throttle (which items ride the
/// 1 Hz round — <see cref="SettledStreamThrottle"/>) is pure; this class is
/// the scene-read shell. The send rates now come from the shared adaptive
/// rate service so network pressure can lower the outgoing movement rate and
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

	private readonly PeerSendSchedule<Motion> _moves = new(AdaptiveStreamId.WorldItemMoveStream);
	private readonly PeerSendSchedule<ValueTuple> _snapshots = new(AdaptiveStreamId.WorldItemSnapshotStream);

	private sealed class Motion
	{
		internal readonly SettledStreamThrottle Throttle = new();
		internal readonly List<WireItemMoveEntry> Entries = [];
	}

	internal void Update()
	{
		var now = Environment.TickCount;
		var moves = _moves.Due(now, _adaptiveRates, _session.InWorldRemoteSteamIds());
		if (moves.Count > 0)
		{
			SendMovingItemMoves(now, moves);
		}

		var snapshots = _snapshots.Due(now, _adaptiveRates, _session.InWorldRemoteSteamIds());
		if (snapshots.Count > 0)
		{
			RefreshWorldItemStates();
			_items.SendPeriodicItemSnapshotTo(snapshots);
		}
	}

	internal void ResetSessionState()
	{
		_moves.Reset();
		_snapshots.Reset();
	}

	private void SendMovingItemMoves(long now, IReadOnlyList<ulong> targets)
	{
		foreach (var peer in targets)
		{
			var motion = _moves[peer];
			motion.Entries.Clear();
			motion.Throttle.BeginPump(now);
		}

		// Sample native physics once. Each peer decides whether it needs the immutable
		// sample from its own most recent motion or resting state.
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
			WireItemMoveEntry? sample = null;
			for (var i = 0; i < targets.Count; i++)
			{
				var motion = _moves[targets[i]];
				if (!motion.Throttle.ShouldSend(idComp.Id, settled))
				{
					continue;
				}

				if (sample is null)
				{
					var pos = item.transform.position;
					sample = new WireItemMoveEntry
					{
						ItemId = idComp.Id,
						X = pos.x,
						Y = pos.y,
						VelX = vx,
						VelY = vy,
						Rotation = item.transform.eulerAngles.z,
						AngularVelocity = spin,
					};
				}

				motion.Entries.Add(sample);
			}
		}

		foreach (var peer in targets)
		{
			_items.SendItemMoveTo(peer, _moves[peer].Entries);
		}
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
