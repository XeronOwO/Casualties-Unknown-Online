using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>Admit a guest trigger before observing native side effects, then commit before publishing.</summary>
internal sealed class TrapEventRelay(IWorldControl world, TrapStateRegistry state, IItemControl items, TrapDropPendingState pending, ILogger log)
{
	internal readonly record struct Observation(float? Health, IReadOnlyList<BuildingEntityHealthEntryMsg>? AdditionalHealth);
	private readonly HashSet<(EntityEventKind Kind, EntityPosition Position)> _played = [];
	private WorldReportGeneration? _generation;

	internal void Reset()
	{
		_played.Clear();
		_generation = null;
	}

	// A guest may have fired locally before the winning relay arrived. The kernel batch
	// is not evidence of playback: it normally arrives before the first visual message.
	internal bool BeginEffect(WorldGenerationMsg generation, EntityEventKind kind, float x, float y)
	{
		if (!EntityEventProfiles.IsOneShotConsumption(kind))
		{
			return true;
		}

		var current = new WorldReportGeneration(generation.RunEpoch, generation.LayerIndex);
		if (_generation != current)
		{
			_played.Clear();
			_generation = current;
		}

		return _played.Add((kind, EntityEventProfiles.TriggerPosition(kind, x, y)));
	}

	internal bool AlreadyConsumed(EntityEventKind kind, float x, float y) => state.AlreadyConsumed(kind, EntityEventProfiles.TriggerPosition(kind, x, y));

	internal bool IsCurrent(ulong sender, EntityEventMsg msg)
	{
		var current = world.CurrentGeneration;
		return current is not null && WorldReportGenerationGate.Relate(msg.Generation,
			new WorldReportGeneration(current.RunEpoch, current.LayerIndex), "entity event", sender, log) == WorldGenerationRelation.Current;
	}

	internal bool TryRelay(ulong sender, EntityEventMsg msg, Action apply, Func<Observation?> observe, bool canPress = false)
	{
		if (!IsCurrent(sender, msg))
		{
			// Never send an item rejection into a different generation.
			return false;
		}

		var destructive = TrapDamageProfiles.IsDestructive(msg.Kind);
		var position = EntityEventProfiles.TriggerPosition(msg.Kind, msg.Position.X, msg.Position.Y);
		// Guests report contact. The host's native timer and destruction callbacks own the outcome.
		if (!EntityEventProfiles.ValidLaunch(msg, host: false) || msg.Kind == EntityEventKind.MineExploded || (msg.Kind == EntityEventKind.MinePressed
			&& (!canPress || msg.Drops.Count != 0 || state.AlreadyConsumed(EntityEventKind.MineExploded, position)
				|| pending.Contains(EntityEventKind.MineExploded, position, msg.Generation))))
		{
			RejectUncommitted(items, sender, msg.Drops);
			return false;
		}

		// A joining client's native simulation can fire the same mechanism before the snapshot is projected.
		// Destructive events still need the drop-claim checks below.
		if (!destructive && state.AlreadyConsumed(msg.Kind, position))
		{
			RejectUncommitted(items, sender, msg.Drops);
			return false;
		}

		if (destructive && (pending.Contains(msg.Kind, position, msg.Generation) || !state.CanObserveDestruction(msg.Kind, position)
			|| !FreshClaims(msg.Drops)))
		{
			RejectUncommitted(items, sender, msg.Drops);
			return false;
		}

		// Observation may remove and answer claims the host's own drop tables cannot produce.
		if (observe() is not { } result)
		{
			RejectUncommitted(items, sender, msg.Drops);
			return false;
		}
		if (!world.ReportTrapEvent(msg.Kind, msg.Position.X, msg.Position.Y, msg.Extra,
			result.Health, result.AdditionalHealth, msg.Drops, sender))
		{
			RejectUncommitted(items, sender, msg.Drops);
			log.LogWarning("[TrapEvent] {Kind} from {Sender} rejected after observation. Native effects ran: {Applied}.",
				msg.Kind, sender, destructive);
			return false;
		}

		if (!destructive)
		{
			apply();
		}

		world.BroadcastEntityEvent(sender, msg);
		return true;
	}

	private bool FreshClaims(IReadOnlyList<TrapDropEntryMsg> drops)
	{
		HashSet<ulong>? seen = drops.Count > 1 ? [] : null;
		foreach (var drop in drops)
		{
			if (drop.ItemId == 0 || seen?.Add(drop.ItemId) == false || items.FindJudgedItem(drop.ItemId) is not null
				|| drop.Item is not { } item || string.IsNullOrWhiteSpace(item.ItemId)
				|| (item.InstanceId != 0 && item.InstanceId != drop.ItemId) || !float.IsFinite(item.Condition)
				|| !float.IsFinite(drop.Position.X) || !float.IsFinite(drop.Position.Y)
				|| !float.IsFinite(drop.Velocity.X) || !float.IsFinite(drop.Velocity.Y)
				|| !float.IsFinite(drop.Rotation) || !float.IsFinite(drop.AngularVelocity))
			{
				return false;
			}
		}

		return true;
	}

	internal static void RejectUncommitted(IItemControl items, ulong sender, IReadOnlyList<TrapDropEntryMsg> drops)
	{
		HashSet<ulong>? seen = drops.Count > 1 ? [] : null;
		foreach (var drop in drops)
		{
			// A retransmission can name the winning item even after pickup. Never tombstone it.
			if (drop.ItemId != 0 && seen?.Add(drop.ItemId) != false && items.FindJudgedItem(drop.ItemId) is null)
			{
				items.SendItemReject(sender, drop.ItemId, ItemRejectMsg.Reason.TrapDropUnaccounted);
			}
		}
	}
}
