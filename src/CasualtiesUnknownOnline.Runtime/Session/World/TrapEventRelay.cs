using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>Host publication of a guest trigger after the adapter has bounded its drops.</summary>
internal static class TrapEventRelay
{
	internal static bool TryRelay(
		IWorldControl world, ulong sender, EntityEventMsg msg,
		Action apply, Action<IReadOnlyList<TrapDropEntryMsg>> presentDrops,
		float? buildingHealth = null, IReadOnlyList<BuildingEntityHealthEntryMsg>? additionalHealth = null)
	{
		if (!world.ReportTrapEvent(msg.Kind, msg.Position.X, msg.Position.Y, msg.Extra,
			buildingHealth, additionalHealth, msg.Drops, sender))
		{
			return false;
		}

		// Destructive events already ran to obtain the host's health and drop observations.
		if (!TrapDamageProfiles.IsDestructive(msg.Kind))
		{
			apply();
		}

		world.BroadcastEntityEvent(sender, msg);
		if (msg.Drops.Count > 0)
		{
			presentDrops(msg.Drops);
		}

		return true;
	}
}
